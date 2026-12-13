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
    Ksud,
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
            EnvComponentId.Ksud => File.Exists(Config.UserKsudPath)
                && File.Exists(Config.UserKsuInitPath),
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
            EnvComponentId.Ksud => File.Exists(Config.UserKsudPath) ? Config.UserKsudPath : string.Empty,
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
                Id = EnvComponentId.Ksud,
                Title = "KernelSU PC 修补引擎 (ksud.exe + ksuinit)",
                Description = "用于从四代/五代任意版本官包自动提取 init_boot 并修补生成匹配版本的 Root 镜像。",
                SourceHint = "GitHub 官方 (tiann/KernelSU)",
                SizeHint = "约 8.6 MB",
                IsRequired = false,
                IsInstalled = IsComponentInstalled(EnvComponentId.Ksud),
                InstalledPath = GetInstalledPath(EnvComponentId.Ksud)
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
            EnvComponentId.Ksud => await DownloadKsudToolchainAsync(useChinaMirror, onProgress, onStatus, log, ct),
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

    private static string KsudTagFilePath => Path.Combine(Config.UserKsudDir, "ksud.tag");

    private static string GetLkmTagFilePath(string cleanKmi) =>
        Path.Combine(Config.UserKsudDir, $"lkm_{cleanKmi}.tag");

    private static string? ReadCachedTag(string tagPath)
    {
        try
        {
            if (!File.Exists(tagPath)) return null;
            string t = File.ReadAllText(tagPath).Trim();
            return string.IsNullOrWhiteSpace(t) ? null : t;
        }
        catch
        {
            return null;
        }
    }

    private static void WriteCachedTag(string tagPath, string tag)
    {
        try
        {
            if (string.IsNullOrWhiteSpace(tag)) return;
            Directory.CreateDirectory(Config.UserKsudDir);
            File.WriteAllText(tagPath, tag.Trim());
        }
        catch
        {
        }
    }

    public static async Task<string?> GetLatestKernelSuTagAsync(CancellationToken ct)
    {
        string? tag = await TryGetTagViaRedirectAsync(Config.KernelSuReleasesLatestPage, ct);
        if (!string.IsNullOrWhiteSpace(tag))
        {
            return tag;
        }

        try
        {
            using HttpRequestMessage apiReq = new(HttpMethod.Get, Config.KernelSuReleasesLatestApi);
            apiReq.Headers.Accept.ParseAdd("application/vnd.github+json");
            using HttpResponseMessage apiResp = await ProbeClient.SendAsync(apiReq, ct);
            if (apiResp.IsSuccessStatusCode)
            {
                string json = await apiResp.Content.ReadAsStringAsync(ct);
                using JsonDocument doc = JsonDocument.Parse(json);
                if (doc.RootElement.TryGetProperty("tag_name", out JsonElement tagEl))
                {
                    string? apiTag = tagEl.GetString();
                    if (!string.IsNullOrWhiteSpace(apiTag)) return apiTag.Trim();
                }
            }
        }
        catch
        {
        }

        return null;
    }

    public static async Task<(bool Success, string Message)> EnsureKsudToolchainAsync(
        bool useChinaMirror,
        Action<int, long, long?>? onProgress,
        Action<string>? onStatus,
        Action<string>? log,
        CancellationToken ct)
    {
        bool hasLocal = IsComponentInstalled(EnvComponentId.Ksud);
        string? cachedTag = ReadCachedTag(KsudTagFilePath);

        onStatus?.Invoke("正在检查 KernelSU (ksud) 最新版本...");
        string? latestTag = await GetLatestKernelSuTagAsync(ct);

        if (hasLocal)
        {
            if (string.IsNullOrWhiteSpace(latestTag))
            {
                log?.Invoke($"[修补引擎] 无法联网检查 ksud 更新，使用本地缓存 ({cachedTag ?? "未知版本"})");
                return (true, $"ksud 已就绪（本地缓存 {cachedTag ?? "未知"}）");
            }
            if (!string.IsNullOrWhiteSpace(cachedTag)
                && string.Equals(cachedTag, latestTag, StringComparison.OrdinalIgnoreCase))
            {
                log?.Invoke($"[修补引擎] ksud 已是最新版本 ({latestTag})");
                return (true, $"ksud 已是最新版 ({latestTag})");
            }
            log?.Invoke($"[修补引擎] 发现新版 KernelSU：{cachedTag ?? "旧版"} -> {latestTag}，正在自动更新 ksud...");
        }

        (bool ok, string msg) = await DownloadKsudToolchainAsync(useChinaMirror, onProgress, onStatus, log, ct);
        if (ok)
        {
            return (true, msg);
        }

        if (hasLocal)
        {
            log?.Invoke($"[修补引擎] ksud 在线更新失败（{msg}），回退使用本地缓存 ({cachedTag ?? "未知版本"})");
            return (true, $"更新失败，已使用本地缓存 ({cachedTag ?? "未知"})");
        }

        return (false, msg);
    }

    public static async Task<(bool Success, string Message)> DownloadKsudToolchainAsync(
        bool useChinaMirror,
        Action<int, long, long?>? onProgress,
        Action<string>? onStatus,
        Action<string>? log,
        CancellationToken ct)
    {
        Directory.CreateDirectory(Config.UserKsudDir);

        onStatus?.Invoke("正在解析 GitHub 官方 KernelSU ksud.exe 最新版...");
        (string tag, string ksudName, string ksudUrl) = await ResolveLatestGitHubAssetByPredicateAsync(
            Config.KernelSuReleasesLatestPage,
            Config.KernelSuReleasesLatestApi,
            name => name.Equals("ksud-x86_64-pc-windows-gnu.exe", StringComparison.OrdinalIgnoreCase)
                || (name.Contains("ksud", StringComparison.OrdinalIgnoreCase)
                    && name.Contains("windows", StringComparison.OrdinalIgnoreCase)
                    && name.EndsWith(".exe", StringComparison.OrdinalIgnoreCase)),
            Config.KernelSuFallbackTag,
            "ksud-x86_64-pc-windows-gnu.exe",
            Config.KernelSuFallbackKsudUrl,
            useChinaMirror,
            log,
            ct);

        onStatus?.Invoke($"正在下载 ksud ({tag}: {ksudName})...");
        List<string> ksudUrls = Config.BuildGitHubDownloadCandidates(ksudUrl, useChinaMirror);
        (bool ksudOk, string ksudErr) = await DownloadWithFallbackAsync(
            ksudUrls,
            Config.UserKsudPath,
            requirePeHeader: true,
            minBytes: 1_000_000,
            (pct, read, total) => onProgress?.Invoke((int)(pct * 0.85), read, total),
            log,
            ct);

        if (!ksudOk)
        {
            return (false, $"ksud.exe 下载失败：{ksudErr}");
        }

        onStatus?.Invoke($"正在解析并下载 ksuinit-aarch64 ({tag})...");
        (_, _, string initUrl) = await ResolveLatestGitHubAssetByPredicateAsync(
            Config.KernelSuReleasesLatestPage,
            Config.KernelSuReleasesLatestApi,
            name => name.Equals("ksuinit-aarch64", StringComparison.OrdinalIgnoreCase),
            Config.KernelSuFallbackTag,
            "ksuinit-aarch64",
            Config.KernelSuFallbackKsuInitUrl,
            useChinaMirror,
            log,
            ct);

        List<string> initUrls = Config.BuildGitHubDownloadCandidates(initUrl, useChinaMirror);
        (bool initOk, string initErr) = await DownloadWithFallbackAsync(
            initUrls,
            Config.UserKsuInitPath,
            requirePeHeader: false,
            minBytes: 100_000,
            (pct, read, total) => onProgress?.Invoke(85 + (int)(pct * 0.15), read, total),
            log,
            ct);

        if (!initOk)
        {
            return (false, $"ksuinit-aarch64 下载失败：{initErr}");
        }

        WriteCachedTag(KsudTagFilePath, tag);
        onProgress?.Invoke(100, new FileInfo(Config.UserKsudPath).Length, null);
        return (true, $"已就绪 ({tag})");
    }

    public static async Task<(bool Success, string LocalPath, string Tag, string Message)> EnsureLkmModuleAsync(
        string kmi,
        bool useChinaMirror,
        Action<int, long, long?>? onProgress,
        Action<string>? onStatus,
        Action<string>? log,
        CancellationToken ct)
    {
        string cleanKmi = kmi.Trim();
        if (string.IsNullOrEmpty(cleanKmi))
        {
            return (false, string.Empty, string.Empty, "未指定有效的内核 KMI 版本。");
        }

        Directory.CreateDirectory(Config.UserKsudDir);
        string expectedFileName = $"lkm-aarch64-{cleanKmi}_kernelsu.ko";
        string destPath = Path.Combine(Config.UserKsudDir, expectedFileName);
        string tagPath = GetLkmTagFilePath(cleanKmi);
        bool hasLocal = File.Exists(destPath) && new FileInfo(destPath).Length > 50_000;
        string? cachedTag = ReadCachedTag(tagPath);

        onStatus?.Invoke($"正在检查 {cleanKmi} LKM 模块最新版本...");
        string? latestTag = await GetLatestKernelSuTagAsync(ct);

        if (hasLocal)
        {
            if (string.IsNullOrWhiteSpace(latestTag))
            {
                log?.Invoke($"[修补引擎] 无法联网检查 LKM 更新，使用本地缓存：{destPath} ({cachedTag ?? "未知版本"})");
                return (true, destPath, cachedTag ?? Config.KernelSuFallbackTag, $"已缓存 ({expectedFileName})");
            }
            if (!string.IsNullOrWhiteSpace(cachedTag)
                && string.Equals(cachedTag, latestTag, StringComparison.OrdinalIgnoreCase))
            {
                log?.Invoke($"[修补引擎] LKM 模块已是最新版本 ({latestTag})：{destPath}");
                return (true, destPath, latestTag, $"已是最新版 ({latestTag}: {expectedFileName})");
            }
            log?.Invoke($"[修补引擎] 发现新版 LKM ({cleanKmi})：{cachedTag ?? "旧版"} -> {latestTag}，正在自动更新...");
        }

        onStatus?.Invoke($"正在解析 {cleanKmi} 对应的 KernelSU LKM 模块...");
        (string tag, string assetName, string assetUrl) = await ResolveLatestGitHubAssetByPredicateAsync(
            Config.KernelSuReleasesLatestPage,
            Config.KernelSuReleasesLatestApi,
            name => name.Equals(expectedFileName, StringComparison.OrdinalIgnoreCase),
            Config.KernelSuFallbackTag,
            expectedFileName,
            Config.GetKernelSuFallbackLkmUrl(cleanKmi),
            useChinaMirror,
            log,
            ct);

        onStatus?.Invoke($"正在下载 {assetName} ({tag})...");
        List<string> urls = Config.BuildGitHubDownloadCandidates(assetUrl, useChinaMirror);
        (bool ok, string err) = await DownloadWithFallbackAsync(
            urls,
            destPath,
            requirePeHeader: false,
            minBytes: 50_000,
            onProgress,
            log,
            ct);

        if (ok)
        {
            WriteCachedTag(tagPath, tag);
            return (true, destPath, tag, $"已更新 ({tag}: {assetName})");
        }

        if (hasLocal)
        {
            log?.Invoke($"[修补引擎] LKM 在线更新失败（{err}），回退使用本地缓存：{destPath}");
            return (true, destPath, cachedTag ?? Config.KernelSuFallbackTag, $"更新失败，已使用本地缓存 ({cachedTag ?? "未知"})");
        }

        return (false, string.Empty, string.Empty, $"下载 LKM 模块 ({expectedFileName}) 失败：{err}");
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

    private static Task<(string Tag, string FileName, string DownloadUrl)> ResolveLatestGitHubAssetAsync(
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
        return ResolveLatestGitHubAssetByPredicateAsync(
            latestPageUrl,
            latestApiUrl,
            name => name.EndsWith(assetExt, StringComparison.OrdinalIgnoreCase),
            fallbackTag,
            fallbackFileName,
            fallbackUrl,
            useChinaMirror,
            log,
            ct);
    }

    private static async Task<(string Tag, string FileName, string DownloadUrl)> ResolveLatestGitHubAssetByPredicateAsync(
        string latestPageUrl,
        string latestApiUrl,
        Func<string, bool> namePredicate,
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
                        MatchCollection matches = Regex.Matches(html, @"href=""([^""]*/releases/download/[^""]+)""", RegexOptions.IgnoreCase);
                        foreach (Match m in matches)
                        {
                            string href = WebUtility.HtmlDecode(m.Groups[1].Value);
                            string fullUrl = href.StartsWith("http", StringComparison.OrdinalIgnoreCase)
                                ? href
                                : "https://github.com" + href;
                            // 若经镜像抓取网页，href 可能被前缀污染，剥离镜像前缀恢复原始 GitHub 链接
                            int ghIdx = fullUrl.IndexOf("https://github.com/", StringComparison.OrdinalIgnoreCase);
                            if (ghIdx > 0) fullUrl = fullUrl[ghIdx..];
                            string fileName = Path.GetFileName(new Uri(fullUrl).AbsolutePath);
                            if (namePredicate(fileName))
                            {
                                log?.Invoke($"[环境解析] {tag} -> {fileName}");
                                return (tag, fileName, fullUrl);
                            }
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
                            if (namePredicate(name) && !string.IsNullOrEmpty(url))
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
