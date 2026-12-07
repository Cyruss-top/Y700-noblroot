using System.Diagnostics;
using System.IO;
using System.IO.Compression;
using System.Management;
using System.Net;
using System.Net.Http;
using System.Text;
using System.Text.Json;
using System.Text.RegularExpressions;
using System.Xml.Linq;

namespace Y700FlashTool;

internal static class CoreEngine
{
    public static OfficialPackageInfo FindOfficialPackage(string? customDir, string? extraSearchDir = null)
    {
        List<string> candidates = new();

        void AddCandidatesFromRoot(string? dir)
        {
            if (string.IsNullOrWhiteSpace(dir)) return;
            string clean = dir.Trim().Trim('"').TrimEnd('\\', '/');
            candidates.Add(clean);
            candidates.Add(Path.Combine(clean, "TB323_ZUXOS_2.0.12.088_Tool"));
            candidates.Add(Path.Combine(clean, "TB323_ZUXOS_2.0.12.088_Tool", "TB323_ZUXOS_2.0.12.088_Tool"));
            if (Directory.Exists(clean))
            {
                try
                {
                    foreach (string path in Directory.GetFiles(clean, "QSaharaServer.exe", SearchOption.AllDirectories))
                    {
                        string? toolDir = Path.GetDirectoryName(path);
                        if (!string.IsNullOrEmpty(toolDir))
                        {
                            candidates.Add(toolDir);
                            DirectoryInfo? parent = Directory.GetParent(toolDir);
                            if (parent != null)
                            {
                                candidates.Add(parent.FullName);
                            }
                        }
                    }
                }
                catch
                {
                }
            }
        }

        AddCandidatesFromRoot(customDir);
        AddCandidatesFromRoot(extraSearchDir);

        string officialDir = Config.OfficialDir;
        if (Directory.Exists(officialDir))
        {
            AddCandidatesFromRoot(officialDir);
            try
            {
                foreach (string path in Directory.GetFiles(officialDir, "QSaharaServer.exe", SearchOption.AllDirectories))
                {
                    DirectoryInfo? parent = Directory.GetParent(Path.GetDirectoryName(path) ?? string.Empty);
                    if (parent != null)
                    {
                        candidates.Add(parent.FullName);
                    }
                }
            }
            catch
            {
            }
        }

        if (!string.IsNullOrWhiteSpace(extraSearchDir) && Directory.Exists(extraSearchDir))
        {
            try
            {
                foreach (string path in Directory.GetFiles(extraSearchDir, "QSaharaServer.exe", SearchOption.AllDirectories))
                {
                    DirectoryInfo? parent = Directory.GetParent(Path.GetDirectoryName(path) ?? string.Empty);
                    if (parent != null)
                    {
                        candidates.Add(parent.FullName);
                    }
                }
            }
            catch
            {
            }
        }

        try
        {
            DirectoryInfo? kitParent = Directory.GetParent(Config.KitDir);
            if (kitParent != null && kitParent.Exists)
            {
                candidates.Add(Path.Combine(kitParent.FullName, "TB323_ZUXOS_2.0.12.088_Tool"));
                candidates.Add(Path.Combine(kitParent.FullName, "TB323_ZUXOS_2.0.12.088_Tool", "TB323_ZUXOS_2.0.12.088_Tool"));
                foreach (string pattern in new[] { "*088*", "*TB323*", "*ZUXOS*" })
                {
                    foreach (string dir in Directory.GetDirectories(kitParent.FullName, pattern))
                    {
                        candidates.Add(dir);
                        candidates.Add(Path.Combine(dir, "TB323_ZUXOS_2.0.12.088_Tool"));
                    }
                }
            }
        }
        catch
        {
        }

        HashSet<string> visited = new(StringComparer.OrdinalIgnoreCase);
        foreach (string item in candidates)
        {
            if (string.IsNullOrWhiteSpace(item)) continue;
            string fullPath;
            try
            {
                fullPath = Path.GetFullPath(item);
            }
            catch
            {
                continue;
            }

            if (visited.Add(fullPath))
            {
                OfficialPackageInfo info = ValidateOfficialDir(fullPath);
                if (info.IsValid)
                {
                    return info;
                }
            }
        }

        return new OfficialPackageInfo { IsValid = false };
    }

    private static OfficialPackageInfo ValidateOfficialDir(string dir)
    {
        OfficialPackageInfo info = new()
        {
            RootPath = dir,
            PackageName = new DirectoryInfo(dir).Name,
            IsValid = false
        };

        if (!Directory.Exists(dir)) return info;

        string imageDir = Path.Combine(dir, "image");
        if (!Directory.Exists(imageDir) && File.Exists(Path.Combine(dir, "multi_image_qti.mbn")))
        {
            imageDir = dir;
        }
        if (!Directory.Exists(imageDir)) return info;

        string saharaPath = File.Exists(Path.Combine(dir, "tool", "QSaharaServer.exe"))
            ? Path.Combine(dir, "tool", "QSaharaServer.exe")
            : Path.Combine(dir, "QSaharaServer.exe");
        string fhLoaderPath = File.Exists(Path.Combine(dir, "tool", "fh_loader.exe"))
            ? Path.Combine(dir, "tool", "fh_loader.exe")
            : Path.Combine(dir, "fh_loader.exe");

        bool hasBootFirehose = File.Exists(Path.Combine(imageDir, "multi_image_qti.mbn"))
            && File.Exists(Path.Combine(imageDir, "prog_firehose_ddr.elf"));
        if (!hasBootFirehose) return info;
        if (!File.Exists(saharaPath) || !File.Exists(fhLoaderPath)) return info;

        List<string> rawPrograms = new();
        foreach (string lun0 in new[] { "rawprogram_save_persist_unsparse0.xml", "rawprogram_unsparse0.xml", "rawprogram0.xml" })
        {
            if (File.Exists(Path.Combine(imageDir, lun0)))
            {
                rawPrograms.Add(lun0);
                break;
            }
        }
        for (int i = 1; i <= 5; i++)
        {
            string normal = $"rawprogram{i}.xml";
            string unsparse = $"rawprogram_unsparse{i}.xml";
            if (File.Exists(Path.Combine(imageDir, normal)))
            {
                rawPrograms.Add(normal);
            }
            else if (File.Exists(Path.Combine(imageDir, unsparse)))
            {
                rawPrograms.Add(unsparse);
            }
        }
        if (rawPrograms.Count == 0)
        {
            try
            {
                foreach (string xml in Directory.GetFiles(imageDir, "rawprogram*.xml").OrderBy(p => p, StringComparer.OrdinalIgnoreCase))
                {
                    rawPrograms.Add(Path.GetFileName(xml));
                }
            }
            catch
            {
            }
        }
        if (rawPrograms.Count == 0) return info;

        List<string> patches = new();
        for (int i = 0; i <= 5; i++)
        {
            string pName = $"patch{i}.xml";
            if (File.Exists(Path.Combine(imageDir, pName)))
            {
                patches.Add(pName);
            }
        }
        if (patches.Count == 0)
        {
            try
            {
                foreach (string xml in Directory.GetFiles(imageDir, "patch*.xml").OrderBy(p => p, StringComparer.OrdinalIgnoreCase))
                {
                    patches.Add(Path.GetFileName(xml));
                }
            }
            catch
            {
            }
        }

        int imageFileCount = 0;
        try
        {
            imageFileCount = Directory.GetFiles(imageDir).Length;
        }
        catch
        {
        }

        info.ImageDir = imageDir;
        info.SaharaPath = saharaPath;
        info.FhLoaderPath = fhLoaderPath;
        info.ImageFileCount = imageFileCount;
        info.RawProgramXmls = rawPrograms;
        info.PatchXmls = patches;
        info.IsRecommended088 = dir.IndexOf("2.0.12.088", StringComparison.OrdinalIgnoreCase) >= 0
            || dir.IndexOf("088", StringComparison.OrdinalIgnoreCase) >= 0;
        info.IsValid = true;
        return info;
    }

    public static ArchiveInfo? FindArchive7z(string? customFile)
    {
        if (!string.IsNullOrWhiteSpace(customFile))
        {
            string trimmed = customFile.Trim().Trim('"');
            try
            {
                string fullCustom = Path.GetFullPath(trimmed);
                if (File.Exists(fullCustom))
                {
                    FileInfo fi = new(fullCustom);
                    bool locked = IsFileLocked(fullCustom);
                    bool is088 = string.Equals(fi.Name, Config.ArchiveName, StringComparison.OrdinalIgnoreCase);
                    return new ArchiveInfo
                    {
                        FilePath = fullCustom,
                        FileName = fi.Name,
                        SizeBytes = fi.Length,
                        IsRecommended088 = is088,
                        IsComplete = !locked && (is088 ? fi.Length == Config.ExpectedArchiveSize : fi.Length > 1024),
                        IsLocked = locked
                    };
                }
            }
            catch
            {
            }
        }

        List<string> candidates = new();
        void AddSearchDir(string? dir)
        {
            if (string.IsNullOrWhiteSpace(dir) || !Directory.Exists(dir)) return;
            candidates.Add(Path.Combine(dir, Config.ArchiveName));
            try
            {
                foreach (string pat in new[] { "TB323*.7z", "*ZUXOS*.7z", "TB323*.zip", "*ZUXOS*.zip" })
                {
                    foreach (string f in Directory.GetFiles(dir, pat))
                    {
                        candidates.Add(f);
                    }
                }
            }
            catch
            {
            }
        }

        AddSearchDir(Config.OfficialDir);
        try
        {
            DirectoryInfo? kitParent = Directory.GetParent(Config.KitDir);
            if (kitParent != null) AddSearchDir(kitParent.FullName);
        }
        catch
        {
        }

        string userProfile = Environment.GetFolderPath(Environment.SpecialFolder.UserProfile);
        if (!string.IsNullOrEmpty(userProfile))
        {
            AddSearchDir(Path.Combine(userProfile, "Downloads"));
            AddSearchDir(Path.Combine(userProfile, "Downloads", "Compressed"));
        }

        string desktopDir = Environment.GetFolderPath(Environment.SpecialFolder.DesktopDirectory);
        if (!string.IsNullOrEmpty(desktopDir))
        {
            AddSearchDir(desktopDir);
        }

        ArchiveInfo? bestPartial = null;
        HashSet<string> visited = new(StringComparer.OrdinalIgnoreCase);

        foreach (string item in candidates)
        {
            if (string.IsNullOrWhiteSpace(item)) continue;
            string fullPath;
            try
            {
                fullPath = Path.GetFullPath(item);
            }
            catch
            {
                continue;
            }

            if (visited.Add(fullPath) && File.Exists(fullPath))
            {
                FileInfo fi = new(fullPath);
                bool locked = IsFileLocked(fullPath);
                bool is088 = string.Equals(fi.Name, Config.ArchiveName, StringComparison.OrdinalIgnoreCase);
                ArchiveInfo candidate = new()
                {
                    FilePath = fullPath,
                    FileName = fi.Name,
                    SizeBytes = fi.Length,
                    IsRecommended088 = is088,
                    IsComplete = !locked && (is088 ? fi.Length == Config.ExpectedArchiveSize : fi.Length > 1024),
                    IsLocked = locked
                };

                if (candidate.IsComplete)
                {
                    return candidate;
                }

                if (bestPartial == null || candidate.SizeBytes > bestPartial.SizeBytes)
                {
                    bestPartial = candidate;
                }
            }
        }

        return bestPartial;
    }

    private static bool IsFileLocked(string path)
    {
        try
        {
            using FileStream _ = new(path, FileMode.Open, FileAccess.ReadWrite, FileShare.None);
            return false;
        }
        catch
        {
            return true;
        }
    }

    public static bool LaunchNdmDownload(Action<string>? log)
        => LaunchNdmDownload(null, log);

    public static bool LaunchNdmDownload(string? customUrl, Action<string>? log)
    {
        if (!File.Exists(Config.NdmPath))
        {
            log?.Invoke("[错误] 找不到 NeatDM.exe：" + Config.NdmPath);
            return false;
        }

        string targetUrl = string.IsNullOrWhiteSpace(customUrl)
            ? Config.DownloadUrlEncoded
            : customUrl.Trim();

        try
        {
            ProcessStartInfo psi = new(Config.NdmPath, targetUrl)
            {
                UseShellExecute = true,
                WorkingDirectory = Path.GetDirectoryName(Config.NdmPath) ?? Config.ToolsDir
            };
            Process.Start(psi);
            log?.Invoke($"[NDM] 已启动 NeatDM 并传入下载链接：{targetUrl}");
            return true;
        }
        catch (Exception ex)
        {
            log?.Invoke("[错误] 启动 NeatDM 失败：" + ex.Message);
            return false;
        }
    }

    public static bool ExtractArchiveSync(
        string archivePath,
        string? targetRootDir,
        string? password,
        Action<int>? onProgress,
        Action<string>? log,
        out string? extractedPackageRoot)
    {
        extractedPackageRoot = null;
        if (!File.Exists(archivePath))
        {
            log?.Invoke("[错误] 压缩包不存在：" + archivePath);
            return false;
        }

        string baseRoot = string.IsNullOrWhiteSpace(targetRootDir) ? Config.OfficialDir : targetRootDir.Trim();
        string folderStem = Path.GetFileNameWithoutExtension(archivePath);
        if (string.IsNullOrWhiteSpace(folderStem)) folderStem = "SystemPackage";
        string extractDir = Path.Combine(baseRoot, folderStem);
        Directory.CreateDirectory(extractDir);
        log?.Invoke("[解压] 开始自动解压到：" + extractDir);

        if (archivePath.EndsWith(".zip", StringComparison.OrdinalIgnoreCase))
        {
            try
            {
                using ZipArchive zip = ZipFile.OpenRead(archivePath);
                int total = Math.Max(1, zip.Entries.Count);
                int done = 0;
                int lastPct = -1;
                string fullExtractDir = Path.GetFullPath(extractDir) + Path.DirectorySeparatorChar;
                foreach (ZipArchiveEntry entry in zip.Entries)
                {
                    string destPath = Path.GetFullPath(Path.Combine(extractDir, entry.FullName));
                    if (!destPath.StartsWith(fullExtractDir, StringComparison.OrdinalIgnoreCase))
                    {
                        continue;
                    }
                    if (string.IsNullOrEmpty(entry.Name))
                    {
                        Directory.CreateDirectory(destPath);
                    }
                    else
                    {
                        string? parent = Path.GetDirectoryName(destPath);
                        if (!string.IsNullOrEmpty(parent)) Directory.CreateDirectory(parent);
                        entry.ExtractToFile(destPath, overwrite: true);
                    }
                    done++;
                    int pct = Math.Clamp(done * 100 / total, 0, 100);
                    if (pct != lastPct)
                    {
                        lastPct = pct;
                        onProgress?.Invoke(pct);
                    }
                }
            }
            catch (Exception ex)
            {
                log?.Invoke("[错误] ZIP 解压失败：" + ex.Message);
                return false;
            }
        }
        else
        {
            if (!File.Exists(Config.SevenZrPath))
            {
                log?.Invoke("[错误] 找不到解压引擎：" + Config.SevenZrPath);
                return false;
            }

            string effectivePwd = password ?? string.Empty;
            string pwdArg = string.IsNullOrEmpty(effectivePwd) ? string.Empty : $"-p\"{effectivePwd}\" ";
            string args = $"x -y {pwdArg}-bsp1 -o\"{extractDir}\" \"{archivePath}\"";

            int rc = RunStreamingProcess(Config.SevenZrPath, args, Config.ToolsDir, line =>
            {
                Match m = Regex.Match(line, @"\b(\d{1,3})%");
                if (m.Success && int.TryParse(m.Groups[1].Value, out int pct) && pct >= 0 && pct <= 100)
                {
                    onProgress?.Invoke(pct);
                }
                else if (!string.IsNullOrWhiteSpace(line))
                {
                    log?.Invoke("[7zr] " + line);
                }
            });

            if (rc != 0)
            {
                log?.Invoke("[错误] 7zr 解压返回错误码：" + rc);
                return false;
            }
        }

        onProgress?.Invoke(100);
        OfficialPackageInfo pkg = FindOfficialPackage(extractDir, baseRoot);
        if (!pkg.IsValid)
        {
            log?.Invoke("[错误] 解压结束，但未找到完整的 image\\multi_image_qti.mbn 与 tool 工具。");
            return false;
        }

        extractedPackageRoot = pkg.RootPath;
        log?.Invoke($"[解压完成] 已验证系统包完整（{pkg.PackageName}），image 文件数：{pkg.ImageFileCount}");
        return true;
    }

    public static AdbDeviceInfo QueryAdbDevice(bool includeRootChecks)
    {
        AdbDeviceInfo info = new() { State = AdbConnState.None };
        if (!File.Exists(Config.AdbPath))
        {
            info.ErrorMessage = "找不到 adb.exe：" + Config.AdbPath;
            return info;
        }

        RunSimpleAdb("start-server", 5000);
        string devicesOutput = RunSimpleAdb("devices", 5000);

        int okCount = 0;
        int unauthCount = 0;
        int offCount = 0;

        string[] lines = devicesOutput.Split(new[] { '\r', '\n' }, StringSplitOptions.RemoveEmptyEntries);
        foreach (string rawLine in lines)
        {
            string line = rawLine.Trim();
            if (line.StartsWith("List of devices", StringComparison.OrdinalIgnoreCase) || line.StartsWith('*'))
            {
                continue;
            }

            string[] cols = Regex.Split(line, @"\s+");
            if (cols.Length < 2) continue;

            if (string.Equals(cols[1], "device", StringComparison.OrdinalIgnoreCase)) okCount++;
            else if (string.Equals(cols[1], "unauthorized", StringComparison.OrdinalIgnoreCase)) unauthCount++;
            else if (string.Equals(cols[1], "offline", StringComparison.OrdinalIgnoreCase)) offCount++;
        }

        info.DeviceCount = okCount;
        if (okCount == 0)
        {
            info.State = unauthCount > 0
                ? AdbConnState.Unauthorized
                : offCount > 0 ? AdbConnState.Offline : AdbConnState.None;
            return info;
        }

        if (okCount > 1)
        {
            info.State = AdbConnState.Multiple;
            return info;
        }

        info.State = AdbConnState.Ready;
        info.Model = RunSimpleAdb("shell getprop ro.product.model", 5000).Trim();
        info.SystemVersion = RunSimpleAdb("shell getprop ro.config.lgsi.fp.incremental", 5000).Trim();
        info.BootloaderLocked = RunSimpleAdb("shell getprop ro.boot.flash.locked", 5000).Trim();
        info.VerifiedBootState = RunSimpleAdb("shell getprop ro.boot.verifiedbootstate", 5000).Trim();
        info.SlotSuffix = RunSimpleAdb("shell getprop ro.boot.slot_suffix", 5000).Trim();

        if (includeRootChecks)
        {
            info.KernelRelease = RunSimpleAdb("shell uname -r", 5000).Trim();
            string modules = RunSimpleAdb("shell cat /proc/modules", 5000);
            foreach (string modLine in modules.Split(new[] { '\r', '\n' }, StringSplitOptions.RemoveEmptyEntries))
            {
                if (modLine.IndexOf("kernelsu", StringComparison.OrdinalIgnoreCase) >= 0)
                {
                    info.HasKernelSuModule = true;
                    info.KernelSuModuleLine = modLine.Trim();
                    break;
                }
            }
            info.SuIdOutput = RunSimpleAdb("shell su -c id", 5000).Trim();
        }

        return info;
    }

    public static bool InstallKsuApk(Action<string>? log)
        => ResolveAndInstallKsuApk(null, null, null, log).Success;

    public static KsuApkInstallResult ResolveAndInstallKsuApk(
        string? customApkPath,
        Action<string>? onStatus,
        Action<int>? onDownloadProgress,
        Action<string>? log)
    {
        if (!File.Exists(Config.AdbPath))
        {
            return new KsuApkInstallResult
            {
                Success = false,
                Message = "找不到 adb.exe：" + Config.AdbPath
            };
        }

        AdbDeviceInfo adb = QueryAdbDevice(includeRootChecks: false);
        if (adb.State != AdbConnState.Ready)
        {
            string msg = adb.State switch
            {
                AdbConnState.Unauthorized => "检测到未授权 ADB 设备，请在平板弹窗点击【允许 USB 调试】后重试。",
                AdbConnState.Offline => "ADB 状态为 offline，请重新插拔数据线后重试。",
                AdbConnState.Multiple => "检测到多台 ADB 设备，请断开多余设备后重试。",
                _ => "未检测到已授权的 ADB 设备，请开机进桌面并开启 USB 调试后重试。"
            };
            return new KsuApkInstallResult { Success = false, Message = msg };
        }

        string? resolvedApk = null;
        string sourceLabel = string.Empty;

        if (!string.IsNullOrWhiteSpace(customApkPath))
        {
            if (!File.Exists(customApkPath))
            {
                return new KsuApkInstallResult
                {
                    Success = false,
                    Message = $"自定义 KSU 管理器 APK 不存在：{customApkPath}"
                };
            }
            resolvedApk = customApkPath;
            sourceLabel = $"自定义 APK ({Path.GetFileName(customApkPath)})";
            log?.Invoke($"[KSU APK] 使用自定义文件：{customApkPath}");
        }
        else
        {
            onStatus?.Invoke("正在检查 GitHub 官方 KernelSU 最新版...");
            (string tag, string apkName, string downloadUrl) = ResolveLatestKernelSuApkMetadata(log);
            Directory.CreateDirectory(Config.CacheDir);
            string cachedPath = Path.Combine(Config.CacheDir, apkName);

            if (File.Exists(cachedPath) && new FileInfo(cachedPath).Length > 100_000)
            {
                resolvedApk = cachedPath;
                sourceLabel = $"官方 GitHub {tag}（本地缓存）";
                log?.Invoke($"[KSU APK] 命中本地缓存：{cachedPath}");
            }
            else
            {
                onStatus?.Invoke($"正在下载官方 KernelSU {tag} ({apkName})...");
                log?.Invoke($"[KSU APK] 开始下载：{downloadUrl}");
                if (DownloadFileWithProgress(downloadUrl, cachedPath, onDownloadProgress, log))
                {
                    resolvedApk = cachedPath;
                    sourceLabel = $"官方 GitHub {tag}";
                }
                else if (File.Exists(Config.KsuBackupApkPath))
                {
                    resolvedApk = Config.KsuBackupApkPath;
                    sourceLabel = "离线兜底内置 v3.3.1 (KSU管理器_备用.apk)";
                    log?.Invoke($"[KSU APK] 在线下载失败，回退至本地内置：{resolvedApk}");
                }
                else if (File.Exists(Config.KsuApkPath))
                {
                    resolvedApk = Config.KsuApkPath;
                    sourceLabel = "离线兜底内置 (KSU管理器.apk)";
                    log?.Invoke($"[KSU APK] 在线下载失败，回退至本地内置：{resolvedApk}");
                }
                else
                {
                    return new KsuApkInstallResult
                    {
                        Success = false,
                        Message = $"无法从 GitHub 下载 KernelSU ({tag})，且本地未找到兜底 APK，请检查网络或手动选择自定义 APK。"
                    };
                }
            }
        }

        onStatus?.Invoke($"正在通过 ADB 安装 {Path.GetFileName(resolvedApk)} ...");
        log?.Invoke($"[安装] 正在通过 ADB 安装 ({sourceLabel})：{resolvedApk}");
        int rc = RunStreamingProcess(Config.AdbPath, $"install -r \"{resolvedApk}\"", Config.KitDir, line =>
        {
            if (!string.IsNullOrWhiteSpace(line))
            {
                log?.Invoke("[adb] " + line);
            }
        });

        return new KsuApkInstallResult
        {
            Success = rc == 0,
            SourceLabel = sourceLabel,
            ResolvedPath = resolvedApk,
            Message = rc == 0
                ? $"安装成功！来源：{sourceLabel}"
                : $"adb install 返回错误码 {rc}，请展开底部详细日志排查。"
        };
    }

    private static (string tag, string apkName, string downloadUrl) ResolveLatestKernelSuApkMetadata(Action<string>? log)
    {
        try
        {
            using HttpClientHandler noRedirectHandler = new() { AllowAutoRedirect = false };
            using HttpClient noRedirect = new(noRedirectHandler) { Timeout = TimeSpan.FromSeconds(6) };
            noRedirect.DefaultRequestHeaders.UserAgent.ParseAdd($"Y700FlashTool/{Config.Version}");

            using HttpRequestMessage req = new(HttpMethod.Get, Config.KernelSuReleasesLatestPage);
            using HttpResponseMessage resp = noRedirect.Send(req, HttpCompletionOption.ResponseHeadersRead);
            string? tag = null;
            if ((int)resp.StatusCode is >= 300 and < 400 && resp.Headers.Location != null)
            {
                string loc = resp.Headers.Location.IsAbsoluteUri
                    ? resp.Headers.Location.ToString()
                    : new Uri(new Uri("https://github.com"), resp.Headers.Location).ToString();
                int idx = loc.LastIndexOf("/releases/tag/", StringComparison.OrdinalIgnoreCase);
                if (idx >= 0)
                {
                    tag = Uri.UnescapeDataString(loc[(idx + "/releases/tag/".Length)..].TrimEnd('/'));
                }
            }

            if (!string.IsNullOrWhiteSpace(tag))
            {
                using HttpClient web = new() { Timeout = TimeSpan.FromSeconds(8) };
                web.DefaultRequestHeaders.UserAgent.ParseAdd($"Y700FlashTool/{Config.Version}");
                string expandedUrl = $"https://github.com/tiann/KernelSU/releases/expanded_assets/{Uri.EscapeDataString(tag)}";
                string html = web.GetStringAsync(expandedUrl).GetAwaiter().GetResult();
                Match m = Regex.Match(html, @"href=""([^""]*/releases/download/[^""]+\.apk)""", RegexOptions.IgnoreCase);
                if (m.Success)
                {
                    string href = WebUtility.HtmlDecode(m.Groups[1].Value);
                    string fullUrl = href.StartsWith("http", StringComparison.OrdinalIgnoreCase)
                        ? href
                        : "https://github.com" + href;
                    string apkName = Path.GetFileName(new Uri(fullUrl).AbsolutePath);
                    log?.Invoke($"[KSU APK] 解析到官方最新版：{tag} -> {apkName}");
                    return (tag, apkName, fullUrl);
                }
            }

            using HttpClient api = new() { Timeout = TimeSpan.FromSeconds(8) };
            api.DefaultRequestHeaders.UserAgent.ParseAdd($"Y700FlashTool/{Config.Version}");
            api.DefaultRequestHeaders.Accept.ParseAdd("application/vnd.github+json");
            string json = api.GetStringAsync(Config.KernelSuReleasesLatestApi).GetAwaiter().GetResult();
            using JsonDocument doc = JsonDocument.Parse(json);
            string apiTag = doc.RootElement.TryGetProperty("tag_name", out JsonElement tagEl)
                ? (tagEl.GetString() ?? Config.KernelSuFallbackTag)
                : Config.KernelSuFallbackTag;
            if (doc.RootElement.TryGetProperty("assets", out JsonElement assetsEl) && assetsEl.ValueKind == JsonValueKind.Array)
            {
                foreach (JsonElement asset in assetsEl.EnumerateArray())
                {
                    string name = asset.TryGetProperty("name", out JsonElement nEl) ? (nEl.GetString() ?? string.Empty) : string.Empty;
                    string url = asset.TryGetProperty("browser_download_url", out JsonElement uEl) ? (uEl.GetString() ?? string.Empty) : string.Empty;
                    if (name.EndsWith(".apk", StringComparison.OrdinalIgnoreCase) && !string.IsNullOrEmpty(url))
                    {
                        log?.Invoke($"[KSU APK] 通过 API 解析到官方最新版：{apiTag} -> {name}");
                        return (apiTag, name, url);
                    }
                }
            }
        }
        catch (Exception ex)
        {
            log?.Invoke($"[KSU APK] 查询官方最新版失败（将回退 v3.3.1）：{ex.Message}");
        }

        return (Config.KernelSuFallbackTag, Config.KernelSuFallbackApkName, Config.KernelSuFallbackApkUrl);
    }

    private static bool DownloadFileWithProgress(string url, string destPath, Action<int>? onProgress, Action<string>? log)
    {
        string partPath = destPath + ".part";
        try
        {
            using HttpClient client = new() { Timeout = TimeSpan.FromMinutes(3) };
            client.DefaultRequestHeaders.UserAgent.ParseAdd($"Y700FlashTool/{Config.Version}");
            using HttpResponseMessage resp = client.GetAsync(url, HttpCompletionOption.ResponseHeadersRead).GetAwaiter().GetResult();
            resp.EnsureSuccessStatusCode();

            long? total = resp.Content.Headers.ContentLength;
            using Stream input = resp.Content.ReadAsStreamAsync().GetAwaiter().GetResult();
            using (FileStream output = new(partPath, FileMode.Create, FileAccess.Write, FileShare.None, 65536))
            {
                byte[] buf = new byte[65536];
                long readSum = 0;
                int lastPct = -1;
                while (true)
                {
                    int n = input.Read(buf, 0, buf.Length);
                    if (n <= 0) break;
                    output.Write(buf, 0, n);
                    readSum += n;
                    if (total.HasValue && total.Value > 0)
                    {
                        int pct = (int)Math.Clamp(readSum * 100L / total.Value, 0, 100);
                        if (pct != lastPct)
                        {
                            lastPct = pct;
                            onProgress?.Invoke(pct);
                        }
                    }
                }
            }

            if (File.Exists(destPath)) File.Delete(destPath);
            File.Move(partPath, destPath);
            onProgress?.Invoke(100);
            return true;
        }
        catch (Exception ex)
        {
            log?.Invoke($"[KSU APK] 下载失败：{ex.Message}");
            try { if (File.Exists(partPath)) File.Delete(partPath); } catch { }
            return false;
        }
    }

    private static string RunSimpleAdb(string args, int timeoutMs)
    {
        try
        {
            ProcessStartInfo psi = new(Config.AdbPath, args)
            {
                UseShellExecute = false,
                CreateNoWindow = true,
                RedirectStandardOutput = true,
                RedirectStandardError = true,
                StandardOutputEncoding = Encoding.UTF8
            };
            using Process? proc = Process.Start(psi);
            if (proc == null) return string.Empty;

            string output = proc.StandardOutput.ReadToEnd();
            if (!proc.WaitForExit(timeoutMs))
            {
                try { proc.Kill(); } catch { }
            }
            return output ?? string.Empty;
        }
        catch
        {
            return string.Empty;
        }
    }

    public static List<EdlPortInfo> Detect9008Ports()
    {
        List<EdlPortInfo> ports = new();
        HashSet<string> seen = new(StringComparer.OrdinalIgnoreCase);

        try
        {
            using ManagementObjectSearcher searcher = new("SELECT Name FROM Win32_PnPEntity WHERE Name LIKE '%9008%' OR Name LIKE '%QDLoader%'");
            foreach (ManagementBaseObject item in searcher.Get())
            {
                string? name = item["Name"]?.ToString();
                if (string.IsNullOrEmpty(name)) continue;

                Match m = Regex.Match(name, @"\((COM\d+)\)", RegexOptions.IgnoreCase);
                if (m.Success)
                {
                    string portName = m.Groups[1].Value.ToUpperInvariant();
                    if (seen.Add(portName))
                    {
                        ports.Add(new EdlPortInfo
                        {
                            PortName = portName,
                            DeviceName = name
                        });
                    }
                }
            }
        }
        catch
        {
        }

        return ports;
    }

    public static EdlEnterResult RebootToEdlAndWait(
        int timeoutSeconds,
        Action<string>? onStatus,
        Action<string>? log)
    {
        List<EdlPortInfo> existing = Detect9008Ports();
        if (existing.Count > 0)
        {
            return new EdlEnterResult
            {
                Success = true,
                Port = existing[0],
                Message = $"已检测到 9008 端口：{existing[0].PortName}"
            };
        }

        AdbDeviceInfo adb = QueryAdbDevice(includeRootChecks: false);
        if (adb.State != AdbConnState.Ready)
        {
            string msg = adb.State switch
            {
                AdbConnState.Unauthorized => "检测到未授权 ADB 设备，请在平板弹窗点击【允许 USB 调试】后，在电脑点击【一键进入 9008】重试。",
                AdbConnState.Offline => "ADB 设备处于 offline 状态，请重插数据线后在电脑点击【一键进入 9008】重试。",
                AdbConnState.Multiple => "检测到多台 ADB 设备，请拔除其他设备后在电脑点击【一键进入 9008】重试。",
                _ => "未检测到开机态 ADB 设备。若平板已开机，请开启 USB 调试后在电脑点击【一键进入 9008】；否则请关机按住【音量+】插线进 9008。"
            };
            return new EdlEnterResult { Success = false, Message = msg };
        }

        if (!string.Equals(adb.Model, Config.ExpectedModel, StringComparison.OrdinalIgnoreCase))
        {
            return new EdlEnterResult
            {
                Success = false,
                Message = $"机型不匹配（读到：{adb.Model}），仅限 {Config.ExpectedModel}，已拦截进入 9008。"
            };
        }

        onStatus?.Invoke("正在通过电脑发送 adb reboot edl 指令...");
        log?.Invoke("[EDL] 正在通过 ADB 发送 reboot edl 指令...");
        int rc = RunStreamingProcess(Config.AdbPath, "reboot edl", Config.KitDir, line =>
        {
            if (!string.IsNullOrWhiteSpace(line))
            {
                log?.Invoke("[adb] " + line);
            }
        });

        if (rc != 0)
        {
            return new EdlEnterResult
            {
                Success = false,
                Message = $"发送 adb reboot edl 失败（rc={rc}），请在电脑点击【一键进入 9008】重试或检查数据线。"
            };
        }

        Stopwatch sw = Stopwatch.StartNew();
        while (sw.Elapsed.TotalSeconds < timeoutSeconds)
        {
            Thread.Sleep(1000);
            List<EdlPortInfo> ports = Detect9008Ports();
            if (ports.Count > 0)
            {
                log?.Invoke($"[EDL] 已自动识别 9008 端口：{ports[0].PortName} ({ports[0].DeviceName})");
                return new EdlEnterResult
                {
                    Success = true,
                    Port = ports[0],
                    Message = $"已成功进入 9008 模式：{ports[0].PortName}"
                };
            }

            if (sw.Elapsed.TotalSeconds >= 6)
            {
                AdbDeviceInfo check = QueryAdbDevice(includeRootChecks: false);
                if (check.State == AdbConnState.Ready)
                {
                    log?.Invoke("[EDL] 平板重启后回到了系统（未进入 9008）。");
                    return new EdlEnterResult
                    {
                        Success = false,
                        FirmwareRejected = true,
                        Message = "平板重启后回到了系统而非 9008。可先在电脑再点一次【一键进入 9008】重试；若当前固件限制了软件进 9008，请关机按住【音量+】插线进入。"
                    };
                }
            }

            int sec = Math.Max(1, (int)sw.Elapsed.TotalSeconds);
            onStatus?.Invoke($"等待电脑枚举 Qualcomm 9008 端口... ({sec}/{timeoutSeconds}s)");
        }

        log?.Invoke("[EDL] 等待 9008 端口超时。");
        return new EdlEnterResult
        {
            Success = false,
            Message = "等待 9008 端口超时（平板可能已黑屏进 9008 但缺少驱动）。请点击【刷新端口】、【装 9008 驱动 (紫罗兰)】或在电脑点击【一键进入 9008】重试。"
        };
    }

    public static bool Flash088Full(OfficialPackageInfo? pkg, string comPort, Action<int>? onProgress, Action<string>? log)
        => FlashSystemPackage(pkg, comPort, onProgress, log);

    public static bool FlashSystemPackage(OfficialPackageInfo? pkg, string comPort, Action<int>? onProgress, Action<string>? log)
    {
        if (pkg == null || !pkg.IsValid)
        {
            log?.Invoke("[错误] 系统固件包无效或不完整。");
            return false;
        }

        if (!RunSahara(pkg, comPort, log))
        {
            return false;
        }

        onProgress?.Invoke(5);
        log?.Invoke($"[2/2] fh_loader 正在写入系统包「{pkg.PackageName}」（约 5-8 分钟）...");

        string rawArg = string.Join(",", pkg.RawProgramXmls);
        string patchArg = pkg.PatchXmls.Count > 0 ? $" --sendxml={string.Join(",", pkg.PatchXmls)}" : string.Empty;
        string args = $"--port=\\\\.\\{comPort} --search_path=\"{pkg.ImageDir}\" --sendxml={rawArg}{patchArg} --setactivepartition=1 --memoryname=ufs --showpercentagecomplete --zlpawarehost=1 --noprompt --reset";
        bool sawFinished = false;

        int rc = RunStreamingProcess(pkg.FhLoaderPath, args, pkg.RootPath, line =>
        {
            if (line.IndexOf("All Finished Successfully", StringComparison.OrdinalIgnoreCase) >= 0)
            {
                sawFinished = true;
            }

            Match m = Regex.Match(line, @"(\d+(?:\.\d+)?)%");
            if (m.Success && double.TryParse(m.Groups[1].Value, out double rawPct))
            {
                int mapped = Math.Min(99, Math.Max(5, 5 + (int)(rawPct * 0.94)));
                onProgress?.Invoke(mapped);
            }

            if (!string.IsNullOrWhiteSpace(line))
            {
                log?.Invoke("[fh_loader] " + line);
            }
        });

        if (rc != 0 || !sawFinished)
        {
            log?.Invoke($"[失败] fh_loader 刷写未完成成功（rc={rc}）。");
            return false;
        }

        onProgress?.Invoke(100);
        return true;
    }

    public static bool FlashRootOnly(OfficialPackageInfo? pkg, string comPort, Action<int>? onProgress, Action<string>? log)
        => FlashRootOnly(pkg, comPort, null, onProgress, log);

    public static bool FlashRootOnly(
        OfficialPackageInfo? pkg,
        string comPort,
        string? customInitBootImgPath,
        Action<int>? onProgress,
        Action<string>? log)
    {
        if (pkg == null || !pkg.IsValid)
        {
            log?.Invoke("[错误] 未找到系统包中的 Sahara / fh_loader 工具。");
            return false;
        }

        string efispSrc = Path.Combine(Config.RootFilesDir, "efisp_generic_nolog_nosn(1).efi");
        string fallbackXml = Path.Combine(Config.RootFilesDir, "rawprogram4.xml");
        if (!File.Exists(efispSrc) || !File.Exists(fallbackXml))
        {
            log?.Invoke("[错误] 02_root_files 目录缺少 efisp 或 rawprogram4.xml。");
            return false;
        }

        bool useCustomImg = !string.IsNullOrWhiteSpace(customInitBootImgPath);
        string initBootSrc = useCustomImg
            ? customInitBootImgPath!
            : Path.Combine(Config.RootFilesDir, "y7005ksu.img");

        if (!File.Exists(initBootSrc))
        {
            log?.Invoke($"[错误] KSU Root 镜像不存在：{initBootSrc}");
            return false;
        }

        FileInfo imgInfo = new(initBootSrc);
        if (imgInfo.Length <= 0 || imgInfo.Length > Config.MaxInitBootBytes)
        {
            log?.Invoke($"[错误] init_boot 镜像大小异常（{imgInfo.Length} B），必须 > 0 且 <= {Config.MaxInitBootBytes} B (8 MB)。");
            return false;
        }

        if (!RunSahara(pkg, comPort, log))
        {
            return false;
        }

        onProgress?.Invoke(20);
        string sourceDesc = useCustomImg ? $"自定义镜像 ({imgInfo.Name})" : "默认内置 (y7005ksu.img)";
        log?.Invoke($"[2/2] 正在写入 init_boot_a [{sourceDesc}] + efisp (开机免小字)...");

        string tempWorkDir = Path.Combine(Path.GetTempPath(), "Y700FlashTool_Root_" + Guid.NewGuid().ToString("N")[..8]);
        Directory.CreateDirectory(tempWorkDir);
        try
        {
            string targetInitBootName = useCustomImg ? "init_boot_custom.img" : "y7005ksu.img";
            string targetEfispName = "efisp_generic_nolog_nosn(1).efi";
            File.Copy(initBootSrc, Path.Combine(tempWorkDir, targetInitBootName), overwrite: true);
            File.Copy(efispSrc, Path.Combine(tempWorkDir, targetEfispName), overwrite: true);

            string pkgXml4 = Path.Combine(pkg.ImageDir, "rawprogram4.xml");
            string xmlSource = File.Exists(pkgXml4) ? pkgXml4 : fallbackXml;
            if (!BuildMinimalRootRawProgramXml(
                xmlSource,
                fallbackXml,
                Path.Combine(tempWorkDir, "rawprogram4.xml"),
                targetInitBootName,
                targetEfispName,
                imgInfo.Length,
                log))
            {
                return false;
            }

            string args = $"--port=\\\\.\\{comPort} --search_path=\"{tempWorkDir}\" --sendxml=rawprogram4.xml --memoryname=ufs --showpercentagecomplete --zlpawarehost=1 --noprompt --reset";
            bool sawFinished = false;

            int rc = RunStreamingProcess(pkg.FhLoaderPath, args, tempWorkDir, line =>
            {
                if (line.IndexOf("All Finished Successfully", StringComparison.OrdinalIgnoreCase) >= 0)
                {
                    sawFinished = true;
                }

                Match m = Regex.Match(line, @"(\d+(?:\.\d+)?)%");
                if (m.Success && double.TryParse(m.Groups[1].Value, out double rawPct))
                {
                    int mapped = Math.Min(99, Math.Max(20, 20 + (int)(rawPct * 0.79)));
                    onProgress?.Invoke(mapped);
                }

                if (!string.IsNullOrWhiteSpace(line))
                {
                    log?.Invoke("[fh_loader] " + line);
                }
            });

            if (rc != 0 || !sawFinished)
            {
                log?.Invoke($"[失败] fh_loader 写入 root 失败（rc={rc}）。");
                return false;
            }

            onProgress?.Invoke(100);
            return true;
        }
        finally
        {
            try
            {
                if (Directory.Exists(tempWorkDir)) Directory.Delete(tempWorkDir, recursive: true);
            }
            catch
            {
            }
        }
    }

    private static bool BuildMinimalRootRawProgramXml(
        string primaryXmlPath,
        string fallbackXmlPath,
        string outputXmlPath,
        string initBootFileName,
        string efispFileName,
        long initBootBytes,
        Action<string>? log)
    {
        XElement? FindProgramNode(string xmlPath, string label)
        {
            if (!File.Exists(xmlPath)) return null;
            XDocument doc = XDocument.Load(xmlPath);
            return doc.Root?.Elements("program")
                .FirstOrDefault(el => string.Equals((string?)el.Attribute("label"), label, StringComparison.OrdinalIgnoreCase));
        }

        try
        {
            XElement? initNode = FindProgramNode(primaryXmlPath, "init_boot_a") ?? FindProgramNode(fallbackXmlPath, "init_boot_a");
            XElement? efispNode = FindProgramNode(primaryXmlPath, "efisp") ?? FindProgramNode(fallbackXmlPath, "efisp");

            if (initNode == null || efispNode == null)
            {
                log?.Invoke("[错误] rawprogram4.xml 中未找到 init_boot_a 或 efisp 分区定义。");
                return false;
            }

            long sectorSize = long.TryParse((string?)initNode.Attribute("SECTOR_SIZE_IN_BYTES"), out long ss) ? ss : 4096;
            long numSectors = long.TryParse((string?)initNode.Attribute("num_partition_sectors"), out long ns) ? ns : 2048;
            long maxBytes = sectorSize * numSectors;
            if (initBootBytes > maxBytes)
            {
                log?.Invoke($"[错误] 所选镜像（{initBootBytes} B）超过目标 init_boot_a 分区容量（{maxBytes} B）。");
                return false;
            }

            XElement initCopy = new(initNode);
            initCopy.SetAttributeValue("filename", initBootFileName);
            XElement efispCopy = new(efispNode);
            efispCopy.SetAttributeValue("filename", efispFileName);

            XDocument outDoc = new(
                new XDeclaration("1.0", "utf-8", null),
                new XElement("data", initCopy, efispCopy));
            outDoc.Save(outputXmlPath);
            return true;
        }
        catch (Exception ex)
        {
            log?.Invoke("[错误] 解析 rawprogram4.xml 失败：" + ex.Message);
            return false;
        }
    }

    private static bool RunSahara(OfficialPackageInfo pkg, string comPort, Action<string>? log)
    {
        log?.Invoke($"[1/2] Sahara 引导中（{comPort}）...");
        string args = $"-p \\\\.\\{comPort} -s 36:multi_image_qti.mbn -s 37:multi_image.mbn -s 21:xbl_sc.elf -s 60:signed_firmware_soc_view.elf -s 59:sequencer_ram.elf -s 61:tme_config.elf -s 13:prog_firehose_ddr.elf -s 38:xbl_config_devprg.elf -b .\\";

        int rc = RunStreamingProcess(pkg.SaharaPath, args, pkg.ImageDir, line =>
        {
            if (!string.IsNullOrWhiteSpace(line))
            {
                log?.Invoke("[Sahara] " + line);
            }
        });

        if (rc != 0)
        {
            log?.Invoke($"[失败] Sahara 引导失败（rc={rc}），请确认平板处于 9008 模式且端口号正确。");
            return false;
        }
        return true;
    }

    private static int RunStreamingProcess(string exePath, string args, string workDir, Action<string>? onLine)
    {
        ProcessStartInfo psi = new(exePath, args)
        {
            UseShellExecute = false,
            CreateNoWindow = true,
            WorkingDirectory = workDir,
            RedirectStandardOutput = true,
            RedirectStandardError = true
        };

        using Process? proc = Process.Start(psi);
        if (proc == null) return -1;

        object lockObj = new();
        Thread tOut = new(() => ReadStreamChunks(proc.StandardOutput, onLine, lockObj)) { IsBackground = true };
        Thread tErr = new(() => ReadStreamChunks(proc.StandardError, onLine, lockObj)) { IsBackground = true };
        tOut.Start();
        tErr.Start();

        proc.WaitForExit();
        tOut.Join(2000);
        tErr.Join(2000);
        return proc.ExitCode;
    }

    private static void ReadStreamChunks(StreamReader reader, Action<string>? onLine, object lockObj)
    {
        char[] buf = new char[512];
        StringBuilder sb = new();

        while (true)
        {
            int count = reader.Read(buf, 0, buf.Length);
            if (count <= 0) break;

            for (int i = 0; i < count; i++)
            {
                char c = buf[i];
                if (c == '\r' || c == '\n')
                {
                    if (sb.Length == 0) continue;
                    string line = sb.ToString();
                    sb.Length = 0;
                    if (onLine != null)
                    {
                        lock (lockObj)
                        {
                            onLine(line);
                        }
                    }
                }
                else
                {
                    sb.Append(c);
                }
            }
        }

        if (sb.Length > 0 && onLine != null)
        {
            lock (lockObj)
            {
                onLine(sb.ToString());
            }
        }
    }
}
