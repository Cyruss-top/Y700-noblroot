using System.IO;
using System.IO.Compression;
using System.Net;
using System.Net.Http;
using System.Text.Json;
using System.Text.RegularExpressions;

namespace Y700FlashTool;

internal enum EnvComponentId
{
    Adb,
    SevenZr,
    Ndm,
    KsuApk,
    Violet
}

internal sealed class EnvComponentSpec
{
    public EnvComponentId Id { get; init; }
    public string Title { get; init; } = string.Empty;
    public string Description { get; init; } = string.Empty;
    public string SourceHint { get; init; } = string.Empty;
    public string SizeHint { get; init; } = string.Empty;
    public bool IsRequired { get; init; }
    public bool IsInstalled { get; set; }
    public string InstalledPath { get; set; } = string.Empty;
}

internal static class EnvironmentManager
{
    private static readonly HttpClient DownloadClient = CreateClient(TimeSpan.FromMinutes(5), allowAutoRedirect: true);
    private static readonly HttpClient NoRedirectClient = CreateClient(TimeSpan.FromSeconds(6), allowAutoRedirect: false);
    private static readonly HttpClient ProbeClient = CreateClient(TimeSpan.FromSeconds(7), allowAutoRedirect: true);

    private static HttpClient CreateClient(TimeSpan timeout, bool allowAutoRedirect)
    {
        HttpClientHandler handler = new()
        {
            AllowAutoRedirect = allowAutoRedirect,
            AutomaticDecompression = DecompressionMethods.GZip | DecompressionMethods.Deflate
        };
        HttpClient client = new(handler) { Timeout = timeout };
        client.DefaultRequestHeaders.UserAgent.ParseAdd("Mozilla/5.0 (Windows NT 10.0; Win64; x64) Y700FlashTool/" + Config.Version);
        return client;
    }

    public static bool IsComponentInstalled(EnvComponentId id)
    {
        return id switch
        {
            EnvComponentId.Adb => File.Exists(Config.AdbPath)
                && File.Exists(Path.Combine(Path.GetDirectoryName(Config.AdbPath) ?? string.Empty, "AdbWinApi.dll")),
            EnvComponentId.SevenZr => File.Exists(Config.SevenZrPath),
            EnvComponentId.Ndm => File.Exists(Config.NdmPath),
            EnvComponentId.KsuApk => Config.GetLatestCachedKsuApkPath() != null
                || File.Exists(Config.KsuBackupApkPath)
                || File.Exists(Config.KsuApkPath),
            EnvComponentId.Violet => File.Exists(Config.VioletToolPath),
            _ => false
        };
    }

    public static string GetInstalledPath(EnvComponentId id)
    {
        return id switch
        {
            EnvComponentId.Adb => File.Exists(Config.AdbPath) ? Config.AdbPath : string.Empty,
            EnvComponentId.SevenZr => File.Exists(Config.SevenZrPath) ? Config.SevenZrPath : string.Empty,
            EnvComponentId.Ndm => File.Exists(Config.NdmPath) ? Config.NdmPath : string.Empty,
            EnvComponentId.KsuApk => Config.GetLatestCachedKsuApkPath()
                ?? (File.Exists(Config.KsuBackupApkPath) ? Config.KsuBackupApkPath : (File.Exists(Config.KsuApkPath) ? Config.KsuApkPath : string.Empty)),
            EnvComponentId.Violet => File.Exists(Config.VioletToolPath) ? Config.VioletToolPath : string.Empty,
            _ => string.Empty
        };
    }

    public static List<EnvComponentSpec> GetComponentSpecs()
    {
        return new List<EnvComponentSpec>
        {
            new()
            {
                Id = EnvComponentId.Adb,
                Title = "ADB 平台调试工具 (adb.exe)",
                Description = "机型校验、自动进 9008、Root 验证与安装 KSU 管理器核心必选组件。",
                SourceHint = "Google 官方直链 (dl.google.com)",
                SizeHint = "约 7.8 MB",
                IsRequired = true,
                IsInstalled = IsComponentInstalled(EnvComponentId.Adb),
                InstalledPath = GetInstalledPath(EnvComponentId.Adb)
            },
            new()
            {
                Id = EnvComponentId.SevenZr,
                Title = "7-Zip 命令行解压引擎 (7zr.exe)",
                Description = "第 1 步免密自动解压官方 .7z 线刷包所需引擎。",
                SourceHint = "7-Zip 官方直链 (7-zip.org)",
                SizeHint = "约 0.6 MB",
                IsRequired = false,
                IsInstalled = IsComponentInstalled(EnvComponentId.SevenZr),
                InstalledPath = GetInstalledPath(EnvComponentId.SevenZr)
            },
            new()
            {
                Id = EnvComponentId.Ndm,
                Title = "Neat Download Manager (NDM)",
                Description = "一键多线程断点续传下载 9.5 GB 推荐系统包或自定义系统直链。",
                SourceHint = "NFD 云解析直链 (小飞机网盘)",
                SizeHint = "约 1.6 MB",
                IsRequired = false,
                IsInstalled = IsComponentInstalled(EnvComponentId.Ndm),
                InstalledPath = GetInstalledPath(EnvComponentId.Ndm)
            },
            new()
            {
                Id = EnvComponentId.KsuApk,
                Title = "KernelSU 管理器 APK",
                Description = "刷完 Root 后安装到平板的管理端 App，支持官方最新版（兜底 v3.3.1）。",
                SourceHint = "GitHub 官方 (tiann/KernelSU)",
                SizeHint = "约 13.0 MB",
                IsRequired = false,
                IsInstalled = IsComponentInstalled(EnvComponentId.KsuApk),
                InstalledPath = GetInstalledPath(EnvComponentId.KsuApk)
            },
            new()
            {
                Id = EnvComponentId.Violet,
                Title = "紫罗兰工具箱 (装 9008 驱动 / 辅助)",
                Description = "电脑未装高通 9008 驱动时使用，按需从作者 GitHub 开源发布页获取最新版。",
                SourceHint = "GitHub 官方 (Smart-Paocai/VioletToolBox)",
                SizeHint = "约 33.3 MB",
                IsRequired = false,
                IsInstalled = IsComponentInstalled(EnvComponentId.Violet),
                InstalledPath = GetInstalledPath(EnvComponentId.Violet)
            }
        };
    }

    public static async Task<(bool Success, string Message)> DownloadComponentAsync(
        EnvComponentId id,
        bool useChinaMirror,
        Action<int, long, long?>? onProgress,
        Action<string>? onStatus,
        Action<string>? log,
        CancellationToken ct)
    {
        return id switch
        {
            EnvComponentId.Adb => await DownloadAdbAsync(onProgress, onStatus, log, ct),
            EnvComponentId.SevenZr => await DownloadBinaryAsync(
                "7zr.exe",
                new[] { Config.SevenZrDirectUrl },
                Config.UserSevenZrPath,
                requirePeHeader: true,
                minBytes: 100_000,
                onProgress,
                onStatus,
                log,
                ct),
            EnvComponentId.Ndm => await DownloadBinaryAsync(
                "NeatDM.exe",
                new[] { Config.NdmDirectUrl },
                Config.UserNdmPath,
                requirePeHeader: true,
                minBytes: 500_000,
                onProgress,
                onStatus,
                log,
                ct),
            EnvComponentId.KsuApk => await DownloadKsuApkAsync(useChinaMirror, onProgress, onStatus, log, ct),
            EnvComponentId.Violet => await DownloadVioletAsync(useChinaMirror, onProgress, onStatus, log, ct),
            _ => (false, "未知组件")
        };
    }

    private static async Task<(bool Success, string Message)> DownloadAdbAsync(
        Action<int, long, long?>? onProgress,
        Action<string>? onStatus,
        Action<string>? log,
        CancellationToken ct)
    {
        string tempZip = Path.Combine(Path.GetTempPath(), $"y700_platform_tools_{Guid.NewGuid():N}.zip");
        try
        {
            onStatus?.Invoke("正在从 Google 官方源下载 Android Platform-Tools...");
            log?.Invoke($"[环境] 开始下载 ADB：{Config.AdbPlatformToolsUrl}");

            (bool ok, string err) = await DownloadWithFallbackAsync(
                new[] { Config.AdbPlatformToolsUrl },
                tempZip,
                requirePeHeader: false,
                minBytes: 1_000_000,
                onProgress,
                log,
                ct);

            if (!ok)
            {
                return (false, $"ADB 下载失败：{err}");
            }

            onStatus?.Invoke("正在解压 adb.exe 与依赖库...");
            Directory.CreateDirectory(Config.UserAdbDir);

            HashSet<string> needed = new(StringComparer.OrdinalIgnoreCase)
            {
                "adb.exe",
                "AdbWinApi.dll",
                "AdbWinUsbApi.dll"
            };

            int extractedCount = 0;
            using (ZipArchive zip = ZipFile.OpenRead(tempZip))
            {
                foreach (ZipArchiveEntry entry in zip.Entries)
                {
                    if (string.IsNullOrEmpty(entry.Name) || !needed.Contains(entry.Name)) continue;
                    string dest = Path.Combine(Config.UserAdbDir, entry.Name);
                    entry.ExtractToFile(dest, overwrite: true);
                    extractedCount++;
                }
            }

            if (extractedCount < 3 || !File.Exists(Config.UserAdbPath))
            {
                return (false, "platform-tools 压缩包中未找到完整的 adb.exe / AdbWinApi.dll。");
            }

            onProgress?.Invoke(100, new FileInfo(Config.UserAdbPath).Length, null);
            log?.Invoke($"[环境] ADB 安装完成：{Config.UserAdbPath}");
            return (true, "已就绪 (Google 官方最新)");
        }
        catch (OperationCanceledException)
        {
            return (false, "已取消下载");
        }
        catch (Exception ex)
        {
            return (false, $"ADB 解压失败：{ex.Message}");
        }
        finally
        {
            try { if (File.Exists(tempZip)) File.Delete(tempZip); } catch { }
        }
    }

    private static async Task<(bool Success, string Message)> DownloadKsuApkAsync(
        bool useChinaMirror,
        Action<int, long, long?>? onProgress,
        Action<string>? onStatus,
        Action<string>? log,
        CancellationToken ct)
    {
        onStatus?.Invoke("正在解析 GitHub 官方 KernelSU 最新版...");
        (string tag, string apkName, string originalUrl) = await ResolveLatestGitHubAssetAsync(
            Config.KernelSuReleasesLatestPage,
            Config.KernelSuReleasesLatestApi,
            ".apk",
            Config.KernelSuFallbackTag,
            Config.KernelSuFallbackApkName,
            Config.KernelSuFallbackApkUrl,
            useChinaMirror,
            log,
            ct);

        Directory.CreateDirectory(Config.CacheDir);
        string destPath = Path.Combine(Config.CacheDir, apkName);
        if (File.Exists(destPath) && new FileInfo(destPath).Length > 100_000)
        {
            onProgress?.Invoke(100, new FileInfo(destPath).Length, new FileInfo(destPath).Length);
            log?.Invoke($"[环境] KernelSU {tag} 已存在于缓存：{destPath}");
            return (true, $"已就绪 ({tag})");
        }

        List<string> urls = Config.BuildGitHubDownloadCandidates(originalUrl, useChinaMirror);
        onStatus?.Invoke($"正在下载 KernelSU {tag} ({apkName})...");
        (bool ok, string err) = await DownloadWithFallbackAsync(
            urls,
            destPath,
            requirePeHeader: false,
            minBytes: 1_000_000,
            onProgress,
            log,
            ct);

        return ok
            ? (true, $"已下载 ({tag})")
            : (false, $"KernelSU 下载失败：{err}");
    }

    private static async Task<(bool Success, string Message)> DownloadVioletAsync(
        bool useChinaMirror,
        Action<int, long, long?>? onProgress,
        Action<string>? onStatus,
        Action<string>? log,
        CancellationToken ct)
    {
        onStatus?.Invoke("正在解析紫罗兰工具箱 GitHub 最新版...");
        (string tag, string fileName, string originalUrl) = await ResolveLatestGitHubAssetAsync(
            Config.VioletReleasesLatestPage,
            Config.VioletReleasesLatestApi,
            ".exe",
            Config.VioletFallbackTag,
            "V3.7_Release.exe",
            Config.VioletFallbackExeUrl,
            useChinaMirror,
            log,
            ct);

        List<string> urls = Config.BuildGitHubDownloadCandidates(originalUrl, useChinaMirror);
        onStatus?.Invoke($"正在下载紫罗兰工具箱 {tag} ({fileName})...");
        (bool ok, string err) = await DownloadWithFallbackAsync(
            urls,
            Config.UserVioletToolPath,
            requirePeHeader: true,
            minBytes: 1_000_000,
            onProgress,
            log,
            ct);

        return ok
            ? (true, $"已下载 ({tag})")
            : (false, $"紫罗兰工具箱下载失败：{err}");
    }

    private static async Task<(bool Success, string Message)> DownloadBinaryAsync(
        string displayName,
        IReadOnlyList<string> candidateUrls,
        string destPath,
        bool requirePeHeader,
        long minBytes,
        Action<int, long, long?>? onProgress,
        Action<string>? onStatus,
        Action<string>? log,
        CancellationToken ct)
    {
        onStatus?.Invoke($"正在下载 {displayName}...");
        (bool ok, string err) = await DownloadWithFallbackAsync(
            candidateUrls,
            destPath,
            requirePeHeader,
            minBytes,
            onProgress,
            log,
            ct);

        return ok
            ? (true, "已就绪")
            : (false, $"{displayName} 下载失败：{err}");
    }

    public static (string Tag, string FileName, string DownloadUrl) ResolveLatestKernelSuAssetSync(
        bool useChinaMirror,
        Action<string>? log)
    {
        return ResolveLatestGitHubAssetAsync(
            Config.KernelSuReleasesLatestPage,
            Config.KernelSuReleasesLatestApi,
            ".apk",
            Config.KernelSuFallbackTag,
            Config.KernelSuFallbackApkName,
            Config.KernelSuFallbackApkUrl,
            useChinaMirror,
            log,
            CancellationToken.None).GetAwaiter().GetResult();
    }

    private static async Task<(string Tag, string FileName, string DownloadUrl)> ResolveLatestGitHubAssetAsync(
        string latestPageUrl,
        string latestApiUrl,
        string assetExt,
        string fallbackTag,
        string fallbackFileName,
        string fallbackUrl,
        bool useChinaMirror,
        Action<string>? log,
        CancellationToken ct)
    {
        try
        {
            string? tag = await TryGetTagViaRedirectAsync(latestPageUrl, ct);
            if (!string.IsNullOrWhiteSpace(tag))
            {
                string repoBase = latestPageUrl[..latestPageUrl.IndexOf("/releases/", StringComparison.OrdinalIgnoreCase)];
                string expandedUrl = $"{repoBase}/releases/expanded_assets/{Uri.EscapeDataString(tag)}";

                List<string> pageCandidates = Config.BuildGitHubDownloadCandidates(expandedUrl, useChinaMirror);
                foreach (string pageUrl in pageCandidates)
                {
                    try
                    {
                        string html = await ProbeClient.GetStringAsync(pageUrl, ct);
                        string escapedExt = Regex.Escape(assetExt);
                        Match m = Regex.Match(html, $@"href=""([^""]*/releases/download/[^""]+{escapedExt})""", RegexOptions.IgnoreCase);
                        if (m.Success)
                        {
                            string href = WebUtility.HtmlDecode(m.Groups[1].Value);
                            string fullUrl = href.StartsWith("http", StringComparison.OrdinalIgnoreCase)
                                ? href
                                : "https://github.com" + href;
                            // 若经镜像抓取网页，href 可能被前缀污染，剥离镜像前缀恢复原始 GitHub 链接
                            int ghIdx = fullUrl.IndexOf("https://github.com/", StringComparison.OrdinalIgnoreCase);
                            if (ghIdx > 0) fullUrl = fullUrl[ghIdx..];
                            string fileName = Path.GetFileName(new Uri(fullUrl).AbsolutePath);
                            log?.Invoke($"[环境解析] {tag} -> {fileName}");
                            return (tag, fileName, fullUrl);
                        }
                    }
                    catch
                    {
                    }
                }
            }

            try
            {
                using HttpRequestMessage apiReq = new(HttpMethod.Get, latestApiUrl);
                apiReq.Headers.Accept.ParseAdd("application/vnd.github+json");
                using HttpResponseMessage apiResp = await ProbeClient.SendAsync(apiReq, ct);
                if (apiResp.IsSuccessStatusCode)
                {
                    string json = await apiResp.Content.ReadAsStringAsync(ct);
                    using JsonDocument doc = JsonDocument.Parse(json);
                    string apiTag = doc.RootElement.TryGetProperty("tag_name", out JsonElement tagEl)
                        ? (tagEl.GetString() ?? fallbackTag)
                        : fallbackTag;
                    if (doc.RootElement.TryGetProperty("assets", out JsonElement assetsEl) && assetsEl.ValueKind == JsonValueKind.Array)
                    {
                        foreach (JsonElement asset in assetsEl.EnumerateArray())
                        {
                            string name = asset.TryGetProperty("name", out JsonElement nEl) ? (nEl.GetString() ?? string.Empty) : string.Empty;
                            string url = asset.TryGetProperty("browser_download_url", out JsonElement uEl) ? (uEl.GetString() ?? string.Empty) : string.Empty;
                            if (name.EndsWith(assetExt, StringComparison.OrdinalIgnoreCase) && !string.IsNullOrEmpty(url))
                            {
                                log?.Invoke($"[环境解析] API {apiTag} -> {name}");
                                return (apiTag, name, url);
                            }
                        }
                    }
                }
            }
            catch
            {
            }
        }
        catch (Exception ex)
        {
            log?.Invoke($"[环境解析] 查询最新版本失败，将使用兜底 {fallbackTag}：{ex.Message}");
        }

        return (fallbackTag, fallbackFileName, fallbackUrl);
    }

    private static async Task<string?> TryGetTagViaRedirectAsync(string latestPageUrl, CancellationToken ct)
    {
        try
        {
            using HttpRequestMessage req = new(HttpMethod.Get, latestPageUrl);
            using HttpResponseMessage resp = await NoRedirectClient.SendAsync(req, HttpCompletionOption.ResponseHeadersRead, ct);
            if ((int)resp.StatusCode is >= 300 and < 400 && resp.Headers.Location != null)
            {
                string loc = resp.Headers.Location.IsAbsoluteUri
                    ? resp.Headers.Location.ToString()
                    : new Uri(new Uri("https://github.com"), resp.Headers.Location).ToString();
                int idx = loc.LastIndexOf("/releases/tag/", StringComparison.OrdinalIgnoreCase);
                if (idx >= 0)
                {
                    string raw = loc[(idx + "/releases/tag/".Length)..].TrimEnd('/');
                    int q = raw.IndexOf('?');
                    if (q >= 0) raw = raw[..q];
                    return Uri.UnescapeDataString(raw);
                }
            }
        }
        catch
        {
        }
        return null;
    }

    public static async Task<(bool Success, string Error)> DownloadWithFallbackAsync(
        IReadOnlyList<string> urls,
        string destPath,
        bool requirePeHeader,
        long minBytes,
        Action<int, long, long?>? onProgress,
        Action<string>? log,
        CancellationToken ct)
    {
        string? dir = Path.GetDirectoryName(destPath);
        if (!string.IsNullOrEmpty(dir)) Directory.CreateDirectory(dir);

        string lastError = "未提供有效下载地址";
        foreach (string url in urls)
        {
            ct.ThrowIfCancellationRequested();
            string partPath = destPath + ".part";
            try
            {
                log?.Invoke($"[下载] 尝试：{url}");
                using HttpResponseMessage resp = await DownloadClient.GetAsync(url, HttpCompletionOption.ResponseHeadersRead, ct);
                if (!resp.IsSuccessStatusCode)
                {
                    lastError = $"HTTP {(int)resp.StatusCode}";
                    log?.Invoke($"[下载] 跳过失败源（{lastError}）：{url}");
                    continue;
                }

                long? totalBytes = resp.Content.Headers.ContentLength;
                await using (Stream input = await resp.Content.ReadAsStreamAsync(ct))
                await using (FileStream output = new(partPath, FileMode.Create, FileAccess.Write, FileShare.None, 81920, true))
                {
                    byte[] buffer = new byte[81920];
                    long readTotal = 0;
                    int lastPct = -1;
                    long lastReportedBytes = 0;

                    while (true)
                    {
                        int n = await input.ReadAsync(buffer, 0, buffer.Length, ct);
                        if (n <= 0) break;
                        await output.WriteAsync(buffer, 0, n, ct);
                        readTotal += n;

                        if (totalBytes.HasValue && totalBytes.Value > 0)
                        {
                            int pct = (int)Math.Clamp(readTotal * 100L / totalBytes.Value, 0, 100);
                            if (pct != lastPct || readTotal - lastReportedBytes >= 131_072)
                            {
                                lastPct = pct;
                                lastReportedBytes = readTotal;
                                onProgress?.Invoke(pct, readTotal, totalBytes);
                            }
                        }
                        else if (readTotal - lastReportedBytes >= 131_072)
                        {
                            lastReportedBytes = readTotal;
                            onProgress?.Invoke(0, readTotal, null);
                        }
                    }
                }

                FileInfo fi = new(partPath);
                if (fi.Length < minBytes)
                {
                    lastError = $"文件过小（{fi.Length} B），可能返回了错误页";
                    try { File.Delete(partPath); } catch { }
                    continue;
                }

                if (requirePeHeader)
                {
                    byte[] magic = new byte[2];
                    using (FileStream checkFs = File.OpenRead(partPath))
                    {
                        int readMagic = checkFs.Read(magic, 0, 2);
                        if (readMagic < 2 || magic[0] != 0x4D || magic[1] != 0x5A)
                        {
                            lastError = "下载文件不是有效的 Windows 可执行文件 (MZ)";
                            try { File.Delete(partPath); } catch { }
                            continue;
                        }
                    }
                }

                if (File.Exists(destPath)) File.Delete(destPath);
                File.Move(partPath, destPath);
                onProgress?.Invoke(100, fi.Length, totalBytes ?? fi.Length);
                log?.Invoke($"[下载成功] {destPath}（{fi.Length:N0} 字节）");
                return (true, string.Empty);
            }
            catch (OperationCanceledException)
            {
                try { if (File.Exists(partPath)) File.Delete(partPath); } catch { }
                throw;
            }
            catch (Exception ex)
            {
                lastError = ex.Message;
                log?.Invoke($"[下载] 源异常（{ex.Message}）：{url}");
                try { if (File.Exists(partPath)) File.Delete(partPath); } catch { }
            }
        }

        return (false, lastError);
    }
}
