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
                foreach (string pattern in new[] { "*088*", "*TB323*", "*TB322*", "*Y700*", "*ZUXOS*", "*ZUI*" })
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
        if (!Directory.Exists(imageDir) && !string.IsNullOrEmpty(FindFirehoseProgrammer(dir)))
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

        string? firehoseProg = FindFirehoseProgrammer(imageDir);
        if (string.IsNullOrEmpty(firehoseProg)) return info;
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
        for (int i = 1; i <= 7; i++)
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
        for (int i = 0; i <= 7; i++)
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

        string detectedModel = DetectPackageModel(dir, imageDir);
        (string saharaArgs, string saharaSource) = ParseSaharaArgsFromPackage(dir, imageDir, detectedModel);
        string? initBootImg = FindImageFile(imageDir, "init_boot.img", "init_boot_a.img");
        string? bootImg = FindImageFile(imageDir, "boot.img", "boot_a.img");
        string? detectedKmi = TryDetectKmiFromBootImage(bootImg);

        info.ImageDir = imageDir;
        info.SaharaPath = saharaPath;
        info.FhLoaderPath = fhLoaderPath;
        info.ImageFileCount = imageFileCount;
        info.RawProgramXmls = rawPrograms;
        info.PatchXmls = patches;
        info.DetectedModel = detectedModel;
        info.SaharaArgs = saharaArgs;
        info.SaharaSource = saharaSource;
        info.InitBootImgPath = initBootImg;
        info.BootImgPath = bootImg;
        info.DetectedKmi = detectedKmi;
        info.IsRecommended088 = string.Equals(detectedModel, "TB323FU", StringComparison.OrdinalIgnoreCase)
            && (dir.IndexOf("2.0.12.088", StringComparison.OrdinalIgnoreCase) >= 0
                || dir.IndexOf("088", StringComparison.OrdinalIgnoreCase) >= 0);
        info.IsValid = true;
        return info;
    }

    private static string? FindImageFile(string imageDir, params string[] names)
    {
        foreach (string name in names)
        {
            string p = Path.Combine(imageDir, name);
            if (File.Exists(p)) return p;
        }
        return null;
    }

    private static string? FindFirehoseProgrammer(string imageDir)
    {
        if (!Directory.Exists(imageDir)) return null;
        string preferred = Path.Combine(imageDir, "prog_firehose_ddr.elf");
        if (File.Exists(preferred)) return preferred;

        try
        {
            foreach (string pattern in new[] { "prog_*firehose*.elf", "xbl_s_devprg*.melf", "xbl_s_devprg*.elf", "*firehose*.elf", "*devprg*.melf", "*devprg*.elf" })
            {
                string? found = Directory.GetFiles(imageDir, pattern).OrderBy(p => p, StringComparer.OrdinalIgnoreCase).FirstOrDefault();
                if (!string.IsNullOrEmpty(found)) return found;
            }
        }
        catch
        {
        }
        return null;
    }

    private static string DetectPackageModel(string rootDir, string imageDir)
    {
        static string MatchHint(string text)
        {
            if (string.IsNullOrEmpty(text)) return string.Empty;
            if (text.IndexOf("TB322FC", StringComparison.OrdinalIgnoreCase) >= 0
                || text.IndexOf("TB322_", StringComparison.OrdinalIgnoreCase) >= 0
                || text.IndexOf("TB322-", StringComparison.OrdinalIgnoreCase) >= 0
                || Regex.IsMatch(text, @"\bTB322\b", RegexOptions.IgnoreCase))
            {
                return "TB322FC";
            }
            if (text.IndexOf("TB323FU", StringComparison.OrdinalIgnoreCase) >= 0
                || text.IndexOf("TB323_", StringComparison.OrdinalIgnoreCase) >= 0
                || text.IndexOf("TB323-", StringComparison.OrdinalIgnoreCase) >= 0
                || Regex.IsMatch(text, @"\bTB323\b", RegexOptions.IgnoreCase)
                || text.IndexOf("baldur", StringComparison.OrdinalIgnoreCase) >= 0)
            {
                return "TB323FU";
            }
            return string.Empty;
        }

        string m = MatchHint(rootDir);
        if (!string.IsNullOrEmpty(m)) return m;

        string? parent = Directory.GetParent(rootDir)?.Name;
        if (!string.IsNullOrEmpty(parent))
        {
            m = MatchHint(parent);
            if (!string.IsNullOrEmpty(m)) return m;
        }

        try
        {
            foreach (string scriptDir in new[] { rootDir, Path.Combine(rootDir, "tool") })
            {
                if (!Directory.Exists(scriptDir)) continue;
                foreach (string script in Directory.GetFiles(scriptDir, "*.bat").Concat(Directory.GetFiles(scriptDir, "*.cmd")))
                {
                    FileInfo fi = new(script);
                    if (fi.Length > 512_000) continue;
                    string content = File.ReadAllText(script);
                    m = MatchHint(content);
                    if (!string.IsNullOrEmpty(m)) return m;
                }
            }
        }
        catch
        {
        }

        return string.Empty;
    }

    private static (string Args, string Source) ParseSaharaArgsFromPackage(string rootDir, string imageDir, string detectedModel)
    {
        List<string> scriptDirs = new() { rootDir, Path.Combine(rootDir, "tool") };
        foreach (string sDir in scriptDirs)
        {
            if (!Directory.Exists(sDir)) continue;
            IEnumerable<string> scripts;
            try
            {
                scripts = Directory.GetFiles(sDir, "*.bat")
                    .Concat(Directory.GetFiles(sDir, "*.cmd"))
                    .OrderBy(p => p, StringComparer.OrdinalIgnoreCase);
            }
            catch
            {
                continue;
            }

            foreach (string script in scripts)
            {
                try
                {
                    if (new FileInfo(script).Length > 512_000) continue;
                    string raw = File.ReadAllText(script);
                    string normalized = Regex.Replace(raw, @"\^\r?\n", " ");
                    foreach (string line in normalized.Split(new[] { '\r', '\n' }, StringSplitOptions.RemoveEmptyEntries))
                    {
                        if (line.IndexOf("QSaharaServer", StringComparison.OrdinalIgnoreCase) < 0) continue;
                        MatchCollection pairs = Regex.Matches(line, @"-s\s+(\d+):([^\s""]+)", RegexOptions.IgnoreCase);
                        if (pairs.Count == 0) continue;

                        List<string> built = new();
                        bool allExist = true;
                        foreach (Match p in pairs)
                        {
                            string slot = p.Groups[1].Value;
                            string rawFile = p.Groups[2].Value.Trim().Trim('"');
                            string fileName = Path.GetFileName(rawFile.Replace('/', '\\'));
                            if (string.IsNullOrEmpty(fileName) || !File.Exists(Path.Combine(imageDir, fileName)))
                            {
                                allExist = false;
                                break;
                            }
                            built.Add($"-s {slot}:{fileName}");
                        }

                        if (allExist && built.Count > 0)
                        {
                            return (string.Join(" ", built), $"官包脚本 ({Path.GetFileName(script)})");
                        }
                    }
                }
                catch
                {
                }
            }
        }

        string[] gen5Required =
        {
            "multi_image_qti.mbn", "multi_image.mbn", "xbl_sc.elf", "signed_firmware_soc_view.elf",
            "sequencer_ram.elf", "tme_config.elf", "prog_firehose_ddr.elf", "xbl_config_devprg.elf"
        };
        if (!string.Equals(detectedModel, "TB322FC", StringComparison.OrdinalIgnoreCase)
            && gen5Required.All(f => File.Exists(Path.Combine(imageDir, f))))
        {
            return (Config.GetProfile("TB323FU").FallbackSaharaArgs, "五代预设 8 镜像序列");
        }

        string? prog = FindFirehoseProgrammer(imageDir);
        if (!string.IsNullOrEmpty(prog))
        {
            string progName = Path.GetFileName(prog);
            return ($"-s 13:{progName}", $"自动推断单编程器 ({progName})");
        }

        return (string.Empty, "未识别 Sahara 序列");
    }

    public static string? ParseKmiFromKernelString(string? kernelString)
    {
        if (string.IsNullOrWhiteSpace(kernelString)) return null;
        Match m = Regex.Match(kernelString, @"(\d+\.\d+)(?:\.\d+)?[^\r\n\0\s]*(android\d+)", RegexOptions.IgnoreCase);
        if (!m.Success) return null;
        return $"{m.Groups[2].Value.ToLowerInvariant()}-{m.Groups[1].Value}";
    }

    public static string? TryDetectKmiFromBootImage(string? bootImgPath)
    {
        if (string.IsNullOrWhiteSpace(bootImgPath) || !File.Exists(bootImgPath)) return null;

        try
        {
            FileInfo fi = new(bootImgPath);
            if (fi.Length <= 0 || fi.Length > 134_217_728) return null;

            byte[] data = File.ReadAllBytes(bootImgPath);
            string? direct = ScanBytesForKmi(data, data.Length);
            if (!string.IsNullOrEmpty(direct)) return direct;

            // 尝试定位 gzip 压缩内核魔数 (1F 8B 08) 并解压前 512 KB 匹配内核版本串
            int scanLimit = Math.Min(data.Length - 10, 48 * 1024 * 1024);
            for (int i = 0; i < scanLimit; i++)
            {
                if (data[i] == 0x1F && data[i + 1] == 0x8B && data[i + 2] == 0x08)
                {
                    try
                    {
                        using MemoryStream ms = new(data, i, data.Length - i, writable: false);
                        using GZipStream gz = new(ms, CompressionMode.Decompress);
                        byte[] buf = new byte[512 * 1024];
                        int totalRead = 0;
                        while (totalRead < buf.Length)
                        {
                            int n = gz.Read(buf, totalRead, buf.Length - totalRead);
                            if (n <= 0) break;
                            totalRead += n;
                        }
                        if (totalRead > 64)
                        {
                            string? fromGz = ScanBytesForKmi(buf, totalRead);
                            if (!string.IsNullOrEmpty(fromGz)) return fromGz;
                        }
                    }
                    catch
                    {
                    }
                }
            }
        }
        catch
        {
        }

        return null;
    }

    private static string? ScanBytesForKmi(byte[] buf, int len)
    {
        byte[] marker = Encoding.ASCII.GetBytes("Linux version ");
        for (int i = 0; i <= len - marker.Length; i++)
        {
            if (buf[i] != marker[0]) continue;
            bool match = true;
            for (int j = 1; j < marker.Length; j++)
            {
                if (buf[i + j] != marker[j])
                {
                    match = false;
                    break;
                }
            }
            if (!match) continue;

            int snippetLen = Math.Min(192, len - i);
            string snippet = Encoding.ASCII.GetString(buf, i, snippetLen);
            string? kmi = ParseKmiFromKernelString(snippet);
            if (!string.IsNullOrEmpty(kmi)) return kmi;
        }
        return null;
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
                foreach (string pat in new[] { "TB323*.7z", "TB322*.7z", "*ZUXOS*.7z", "*ZUI*.7z", "*Y700*.7z", "TB323*.zip", "TB322*.zip", "*ZUXOS*.zip", "*ZUI*.zip", "*Y700*.zip" })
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

            string sevenZrWorkDir = Path.GetDirectoryName(Config.SevenZrPath) ?? Config.KitDir;
            int rc = RunStreamingProcess(Config.SevenZrPath, args, sevenZrWorkDir, line =>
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
            log?.Invoke("[错误] 解压结束，但未找到完整的 image\\firehose 编程器与 tool 工具。");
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
        => ResolveAndInstallKsuApk(null, true, null, null, log).Success;

    public static KsuApkInstallResult ResolveAndInstallKsuApk(
        string? customApkPath,
        bool useChinaMirror,
        Action<string>? onStatus,
        Action<int>? onDownloadProgress,
        Action<string>? log)
    {
        if (!File.Exists(Config.AdbPath))
        {
            return new KsuApkInstallResult
            {
                Success = false,
                Message = "未安装 ADB 运行环境，请点击右上角【环境管理】下载安装 ADB 后重试。"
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
            (string tag, string apkName, string downloadUrl) = EnvironmentManager.ResolveLatestKernelSuAssetSync(useChinaMirror, log);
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
                List<string> candidates = Config.BuildGitHubDownloadCandidates(downloadUrl, useChinaMirror);
                (bool dlOk, _) = EnvironmentManager.DownloadWithFallbackAsync(
                    candidates,
                    cachedPath,
                    requirePeHeader: false,
                    minBytes: 1_000_000,
                    (pct, _, _) => onDownloadProgress?.Invoke(pct),
                    log,
                    CancellationToken.None).GetAwaiter().GetResult();

                if (dlOk)
                {
                    resolvedApk = cachedPath;
                    sourceLabel = $"官方 GitHub {tag}";
                }
                else
                {
                    string? anyCached = Config.GetLatestCachedKsuApkPath();
                    if (!string.IsNullOrEmpty(anyCached))
                    {
                        resolvedApk = anyCached;
                        sourceLabel = $"本地缓存 ({Path.GetFileName(anyCached)})";
                        log?.Invoke($"[KSU APK] 在线下载失败，回退至已缓存版本：{resolvedApk}");
                    }
                    else if (File.Exists(Config.KsuBackupApkPath))
                    {
                        resolvedApk = Config.KsuBackupApkPath;
                        sourceLabel = "本地兜底内置 v3.3.1 (KSU管理器_备用.apk)";
                        log?.Invoke($"[KSU APK] 在线下载失败，回退至本地内置：{resolvedApk}");
                    }
                    else if (File.Exists(Config.KsuApkPath))
                    {
                        resolvedApk = Config.KsuApkPath;
                        sourceLabel = "本地兜底内置 (KSU管理器.apk)";
                        log?.Invoke($"[KSU APK] 在线下载失败，回退至本地内置：{resolvedApk}");
                    }
                    else
                    {
                        return new KsuApkInstallResult
                        {
                            Success = false,
                            Message = $"无法从 GitHub 下载 KernelSU ({tag})，且本地未缓存 APK。可点击右上角【环境管理】切换下载线路，或手动选择自定义 APK。"
                        };
                    }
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

    public static KsuModuleInstallResult InstallKsuModule(
        string moduleZipPath,
        string friendlyRemoteName,
        bool pushOnly,
        Action<string>? onStatus,
        Action<string>? log)
    {
        if (!File.Exists(Config.AdbPath))
        {
            return new KsuModuleInstallResult
            {
                Success = false,
                Message = "未安装 ADB 运行环境，请先点击右上角【环境管理】下载安装 ADB。"
            };
        }

        if (string.IsNullOrWhiteSpace(moduleZipPath) || !File.Exists(moduleZipPath))
        {
            return new KsuModuleInstallResult
            {
                Success = false,
                Message = $"未找到模块安装包：{moduleZipPath}"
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
                _ => "未检测到已授权的 ADB 设备，请确保平板已开机并开启 USB 调试。"
            };
            return new KsuModuleInstallResult { Success = false, Message = msg };
        }

        string safeRemoteName = string.IsNullOrWhiteSpace(friendlyRemoteName)
            ? Path.GetFileName(moduleZipPath)
            : friendlyRemoteName.Trim();
        string downloadRemotePath = $"/sdcard/Download/{safeRemoteName}";

        KsuModuleInstallResult PushToDownload(string prefixNote)
        {
            onStatus?.Invoke($"正在推送模块到平板 Download/{safeRemoteName} ...");
            log?.Invoke($"[模块] 正在推送到平板：{downloadRemotePath}");
            int pushRc = RunStreamingProcess(Config.AdbPath, $"push \"{moduleZipPath}\" \"{downloadRemotePath}\"", Config.KitDir, line =>
            {
                if (!string.IsNullOrWhiteSpace(line)) log?.Invoke("[adb] " + line);
            });

            if (pushRc == 0)
            {
                return new KsuModuleInstallResult
                {
                    Success = true,
                    PushedToDownload = true,
                    Message = $"{prefixNote}已将模块推送至平板 Download/{safeRemoteName}。请打开 KernelSU 管理器 → 模块 → 安装，选中该 zip 刷入并重启即可。"
                };
            }

            return new KsuModuleInstallResult
            {
                Success = false,
                Message = $"推送模块到平板失败（rc={pushRc}），请展开底部日志排查。"
            };
        }

        if (pushOnly)
        {
            return PushToDownload(string.Empty);
        }

        onStatus?.Invoke("正在检查 ADB Shell Root 权限...");
        string suId = RunSimpleAdb("shell su -c id", 5000).Trim();
        if (!suId.Contains("uid=0", StringComparison.OrdinalIgnoreCase))
        {
            log?.Invoke("[模块] ADB Shell 未获得 Root 授权，自动降级为推送至 /sdcard/Download/。");
            return PushToDownload("当前 ADB Shell 未获得 Root 授权（可在 KSU 管理器 → 超级用户中给 Shell 授权后再点一键直装），");
        }

        const string tmpRemote = "/data/local/tmp/pineapple_mod.zip";
        onStatus?.Invoke("正在上传模块到临时目录...");
        log?.Invoke($"[模块] 检测到 Root Shell ({suId})，上传模块至 {tmpRemote} ...");
        int tmpPushRc = RunStreamingProcess(Config.AdbPath, $"push \"{moduleZipPath}\" \"{tmpRemote}\"", Config.KitDir, line =>
        {
            if (!string.IsNullOrWhiteSpace(line)) log?.Invoke("[adb] " + line);
        });

        if (tmpPushRc != 0)
        {
            return PushToDownload("上传临时目录失败，");
        }

        try
        {
            onStatus?.Invoke("正在通过 ksud 直接刷入 KernelSU 模块...");
            log?.Invoke($"[模块] 执行 ksud module install {tmpRemote} ...");
            StringBuilder installOut = new();
            int installRc = RunStreamingProcess(
                Config.AdbPath,
                $"shell su -c \"/data/adb/ksud module install {tmpRemote}\"",
                Config.KitDir,
                line =>
                {
                    if (!string.IsNullOrWhiteSpace(line))
                    {
                        installOut.AppendLine(line);
                        log?.Invoke("[ksud] " + line);
                    }
                });

            string outText = installOut.ToString();
            bool hasFatal = outText.IndexOf("Error", StringComparison.OrdinalIgnoreCase) >= 0
                || outText.IndexOf("not found", StringComparison.OrdinalIgnoreCase) >= 0;

            if (installRc == 0 && !hasFatal)
            {
                return new KsuModuleInstallResult
                {
                    Success = true,
                    InstalledDirectly = true,
                    Message = "模块已通过 KernelSU 直接安装成功！重启平板后在 KernelSU 管理器 → 模块页点击【打开】即可使用。"
                };
            }

            log?.Invoke($"[模块] ksud 直装未成功（rc={installRc}），回退推送至 Download 目录。");
            return PushToDownload($"ksud 直装未成功（rc={installRc}），");
        }
        finally
        {
            RunSimpleAdb($"shell rm -f {tmpRemote}", 5000);
        }
    }

    public static bool RebootDevice(Action<string>? log)
    {
        log?.Invoke("[ADB] 正在发送 adb reboot 重启平板...");
        int rc = RunStreamingProcess(Config.AdbPath, "reboot", Config.KitDir, line =>
        {
            if (!string.IsNullOrWhiteSpace(line)) log?.Invoke("[adb] " + line);
        });
        return rc == 0;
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
        Action<string>? log,
        string? expectedModel = null)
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

        if (!Config.IsSupportedModel(adb.Model))
        {
            return new EdlEnterResult
            {
                Success = false,
                Message = $"机型不受支持（读到：{adb.Model}），仅限 Y700 四代 (TB322FC) 与五代 (TB323FU)，已拦截进入 9008。"
            };
        }

        if (!string.IsNullOrWhiteSpace(expectedModel)
            && !string.Equals(adb.Model, expectedModel, StringComparison.OrdinalIgnoreCase))
        {
            return new EdlEnterResult
            {
                Success = false,
                Message = $"当前选择机型为 {expectedModel}，但设备实测为 {adb.Model}，已拦截进入 9008。"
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
        => FlashRootOnly(pkg, Config.ExpectedModel, comPort, null, null, onProgress, log);

    public static bool FlashRootOnly(
        OfficialPackageInfo? pkg,
        string targetModel,
        string comPort,
        string? customInitBootImgPath,
        string? slotSuffix,
        Action<int>? onProgress,
        Action<string>? log)
    {
        if (pkg == null || !pkg.IsValid)
        {
            log?.Invoke("[错误] 未找到系统包中的 Sahara / fh_loader 工具。");
            return false;
        }

        if (!string.IsNullOrEmpty(pkg.DetectedModel)
            && !string.Equals(pkg.DetectedModel, targetModel, StringComparison.OrdinalIgnoreCase))
        {
            log?.Invoke($"[拦截] 系统包识别机型 ({pkg.DetectedModel}) 与目标机型 ({targetModel}) 不一致，禁止写入！");
            return false;
        }

        string? efispSrc = Config.ResolveEfispPath(targetModel);
        if (string.IsNullOrEmpty(efispSrc) || !File.Exists(efispSrc))
        {
            log?.Invoke($"[错误] 02_root_files 目录缺少 {targetModel} 可用的 efisp 镜像。");
            return false;
        }

        bool useCustomImg = !string.IsNullOrWhiteSpace(customInitBootImgPath);
        string? initBootSrc = useCustomImg
            ? customInitBootImgPath
            : Config.ResolveDefaultKsuImgPath(targetModel);

        if (string.IsNullOrEmpty(initBootSrc) || !File.Exists(initBootSrc))
        {
            log?.Invoke($"[错误] 当前机型 ({targetModel}) 无内置 KSU 镜像，请先点击【从当前系统包自动提取并修补】或选择自定义 .img。");
            return false;
        }

        FileInfo imgInfo = new(initBootSrc);
        if (imgInfo.Length <= 0 || imgInfo.Length > 64L * 1024 * 1024)
        {
            log?.Invoke($"[错误] init_boot 镜像大小异常（{imgInfo.Length} B）。");
            return false;
        }

        string targetInitLabel = string.Equals(slotSuffix, "_b", StringComparison.OrdinalIgnoreCase)
            ? "init_boot_b"
            : "init_boot_a";

        string tempWorkDir = Path.Combine(Path.GetTempPath(), "Y700FlashTool_Root_" + Guid.NewGuid().ToString("N")[..8]);
        Directory.CreateDirectory(tempWorkDir);
        try
        {
            string targetInitBootName = useCustomImg ? "init_boot_custom.img" : imgInfo.Name;
            string targetEfispName = Path.GetFileName(efispSrc);
            File.Copy(initBootSrc, Path.Combine(tempWorkDir, targetInitBootName), overwrite: true);
            File.Copy(efispSrc, Path.Combine(tempWorkDir, targetEfispName), overwrite: true);

            string? fallbackXml = string.Equals(targetInitLabel, "init_boot_a", StringComparison.OrdinalIgnoreCase)
                ? Config.ResolveModelRawProgramXmlFallback(targetModel)
                : null;

            if (!BuildMinimalRootRawProgramXml(
                pkg,
                targetModel,
                targetInitLabel,
                fallbackXml,
                Path.Combine(tempWorkDir, "rawprogram_root.xml"),
                targetInitBootName,
                targetEfispName,
                imgInfo.Length,
                log))
            {
                return false;
            }

            if (!RunSahara(pkg, comPort, log))
            {
                return false;
            }

            onProgress?.Invoke(20);
            string sourceDesc = useCustomImg ? $"修补/自定义镜像 ({imgInfo.Name})" : $"内置镜像 ({imgInfo.Name})";
            log?.Invoke($"[2/2] 正在写入 {targetInitLabel} [{sourceDesc}] + efisp ({targetEfispName})...");

            string args = $"--port=\\\\.\\{comPort} --search_path=\"{tempWorkDir}\" --sendxml=rawprogram_root.xml --memoryname=ufs --showpercentagecomplete --zlpawarehost=1 --noprompt --reset";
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

    public static bool FlashStockInitBootOnly(
        OfficialPackageInfo? pkg,
        string targetModel,
        string comPort,
        string? slotSuffix,
        Action<int>? onProgress,
        Action<string>? log)
    {
        if (pkg == null || !pkg.IsValid)
        {
            log?.Invoke("[错误] 未找到有效的系统固件包。");
            return false;
        }

        if (!string.IsNullOrEmpty(pkg.DetectedModel)
            && !string.Equals(pkg.DetectedModel, targetModel, StringComparison.OrdinalIgnoreCase))
        {
            log?.Invoke($"[拦截] 系统包识别机型 ({pkg.DetectedModel}) 与目标机型 ({targetModel}) 不一致，禁止刷回！");
            return false;
        }

        if (string.IsNullOrEmpty(pkg.InitBootImgPath) || !File.Exists(pkg.InitBootImgPath))
        {
            log?.Invoke("[错误] 当前系统包 image 目录中未找到原厂 init_boot.img。");
            return false;
        }

        FileInfo imgInfo = new(pkg.InitBootImgPath);
        string targetInitLabel = string.Equals(slotSuffix, "_b", StringComparison.OrdinalIgnoreCase)
            ? "init_boot_b"
            : "init_boot_a";

        string tempWorkDir = Path.Combine(Path.GetTempPath(), "Y700FlashTool_Stock_" + Guid.NewGuid().ToString("N")[..8]);
        Directory.CreateDirectory(tempWorkDir);
        try
        {
            string stockName = "init_boot_stock.img";
            File.Copy(pkg.InitBootImgPath, Path.Combine(tempWorkDir, stockName), overwrite: true);

            string? fallbackXml = string.Equals(targetInitLabel, "init_boot_a", StringComparison.OrdinalIgnoreCase)
                ? Config.ResolveModelRawProgramXmlFallback(targetModel)
                : null;

            if (!BuildMinimalRootRawProgramXml(
                pkg,
                targetModel,
                targetInitLabel,
                fallbackXml,
                Path.Combine(tempWorkDir, "rawprogram_stock.xml"),
                stockName,
                null,
                imgInfo.Length,
                log))
            {
                return false;
            }

            if (!RunSahara(pkg, comPort, log))
            {
                return false;
            }

            onProgress?.Invoke(25);
            log?.Invoke($"[2/2] 正在刷回官包原厂 {targetInitLabel}（{imgInfo.Name}）...");
            string args = $"--port=\\\\.\\{comPort} --search_path=\"{tempWorkDir}\" --sendxml=rawprogram_stock.xml --memoryname=ufs --showpercentagecomplete --zlpawarehost=1 --noprompt --reset";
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
                    onProgress?.Invoke(Math.Min(99, Math.Max(25, 25 + (int)(rawPct * 0.74))));
                }
                if (!string.IsNullOrWhiteSpace(line))
                {
                    log?.Invoke("[fh_loader] " + line);
                }
            });

            if (rc != 0 || !sawFinished)
            {
                log?.Invoke($"[失败] 刷回原厂 {targetInitLabel} 失败（rc={rc}）。");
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

    public static async Task<AutoPatchResult> AutoPatchInitBootAsync(
        OfficialPackageInfo? pkg,
        string targetModel,
        string? preferredKmi,
        string? adbKernelRelease,
        bool useChinaMirror,
        Action<int>? onProgress,
        Action<string>? onStatus,
        Action<string>? log,
        CancellationToken ct = default)
    {
        if (pkg == null || !pkg.IsValid)
        {
            return new AutoPatchResult { Success = false, Message = "请先在第 1 步准备好官方 9008 系统包。" };
        }

        if (!string.IsNullOrEmpty(pkg.DetectedModel)
            && !string.Equals(pkg.DetectedModel, targetModel, StringComparison.OrdinalIgnoreCase))
        {
            return new AutoPatchResult
            {
                Success = false,
                Message = $"当前选择机型为 {targetModel}，但导入的系统包识别为 {pkg.DetectedModel}，已拦截跨机型修补。"
            };
        }

        if (string.IsNullOrEmpty(pkg.InitBootImgPath) || !File.Exists(pkg.InitBootImgPath))
        {
            return new AutoPatchResult
            {
                Success = false,
                Message = $"系统包目录 {pkg.ImageDir} 中未找到 init_boot.img / init_boot_a.img。"
            };
        }

        string? resolvedKmi = null;
        string kmiOrigin = string.Empty;

        if (!string.IsNullOrWhiteSpace(preferredKmi)
            && !string.Equals(preferredKmi, "AUTO", StringComparison.OrdinalIgnoreCase))
        {
            resolvedKmi = preferredKmi.Trim();
            kmiOrigin = "手动选择";
        }
        else if (!string.IsNullOrWhiteSpace(adbKernelRelease))
        {
            resolvedKmi = ParseKmiFromKernelString(adbKernelRelease);
            if (!string.IsNullOrEmpty(resolvedKmi)) kmiOrigin = "ADB 设备内核";
        }

        if (string.IsNullOrEmpty(resolvedKmi) && !string.IsNullOrEmpty(pkg.DetectedKmi))
        {
            resolvedKmi = pkg.DetectedKmi;
            kmiOrigin = "官包 boot.img 解析";
        }

        if (string.IsNullOrEmpty(resolvedKmi) && !string.IsNullOrEmpty(pkg.BootImgPath))
        {
            onStatus?.Invoke("正在从官包 boot.img 自动分析内核 KMI 版本...");
            resolvedKmi = TryDetectKmiFromBootImage(pkg.BootImgPath);
            if (!string.IsNullOrEmpty(resolvedKmi))
            {
                pkg.DetectedKmi = resolvedKmi;
                kmiOrigin = "官包 boot.img 解析";
            }
        }

        if (string.IsNullOrEmpty(resolvedKmi))
        {
            resolvedKmi = Config.GetProfile(targetModel).DefaultKmi;
            kmiOrigin = $"{targetModel} 默认基线";
        }

        log?.Invoke($"[自动修补] 目标机型={targetModel}, 源镜像={pkg.InitBootImgPath}, KMI={resolvedKmi}（来源：{kmiOrigin}）");
        onProgress?.Invoke(10);

        onStatus?.Invoke("正在检查/准备 ksud.exe 与 ksuinit-aarch64 ...");
        (bool ksudOk, string ksudMsg) = await EnvironmentManager.EnsureKsudToolchainAsync(
            useChinaMirror,
            (pct, _, _) => onProgress?.Invoke(10 + (int)(pct * 0.25)),
            onStatus,
            log,
            ct);
        if (!ksudOk)
        {
            return new AutoPatchResult { Success = false, Message = ksudMsg };
        }

        onProgress?.Invoke(35);
        onStatus?.Invoke($"正在检查/下载 {resolvedKmi} 最新 LKM 内核模块...");
        (bool lkmOk, string lkmPath, string lkmTag, string lkmMsg) = await EnvironmentManager.EnsureLkmModuleAsync(
            resolvedKmi,
            useChinaMirror,
            (pct, _, _) => onProgress?.Invoke(35 + (int)(pct * 0.35)),
            onStatus,
            log,
            ct);
        if (!lkmOk)
        {
            return new AutoPatchResult { Success = false, Message = lkmMsg };
        }

        Directory.CreateDirectory(Config.PatchedCacheDir);
        string safePkgName = Regex.Replace(pkg.PackageName, @"[^\w\.-]+", "_").Trim('_');
        if (string.IsNullOrEmpty(safePkgName)) safePkgName = "stock";
        if (safePkgName.Length > 40) safePkgName = safePkgName[..40];
        string safeTag = Regex.Replace(string.IsNullOrWhiteSpace(lkmTag) ? "latest" : lkmTag, @"[^\w\.-]+", "_").Trim('_');
        string outFileName = $"{targetModel}_{safePkgName}_{resolvedKmi}_{safeTag}_ksu.img";
        string outFilePath = Path.Combine(Config.PatchedCacheDir, outFileName);

        if (File.Exists(outFilePath) && new FileInfo(outFilePath).Length > 100_000)
        {
            FileInfo cachedInfo = new(outFilePath);
            onProgress?.Invoke(100);
            log?.Invoke($"[自动修补] 命中最新版本缓存：{outFilePath}（{cachedInfo.Length / 1024} KB, KernelSU={lkmTag}, KMI={resolvedKmi}）");
            return new AutoPatchResult
            {
                Success = true,
                PatchedImgPath = outFilePath,
                Kmi = resolvedKmi,
                KernelSuTag = lkmTag,
                SourceInitBootPath = pkg.InitBootImgPath,
                Message = $"已就绪最新版 KernelSU {lkmTag}！KMI={resolvedKmi}（{kmiOrigin}），大小 {cachedInfo.Length / 1024} KB。"
            };
        }

        onProgress?.Invoke(75);
        onStatus?.Invoke($"正在调用 ksud 修补 init_boot ({resolvedKmi}, {lkmTag})...");
        try { if (File.Exists(outFilePath)) File.Delete(outFilePath); } catch { }

        string ksudArgs = $"boot-patch --boot \"{pkg.InitBootImgPath}\" --module \"{lkmPath}\" --init \"{Config.UserKsuInitPath}\" --kmi {resolvedKmi} --out \"{Config.PatchedCacheDir}\" --out-name \"{outFileName}\"";
        int rc = await Task.Run(() => RunStreamingProcess(Config.UserKsudPath, ksudArgs, Config.PatchedCacheDir, line =>
        {
            if (!string.IsNullOrWhiteSpace(line))
            {
                log?.Invoke("[ksud] " + line);
            }
        }), ct);

        if (rc != 0 || !File.Exists(outFilePath))
        {
            return new AutoPatchResult
            {
                Success = false,
                Kmi = resolvedKmi,
                KernelSuTag = lkmTag,
                SourceInitBootPath = pkg.InitBootImgPath,
                Message = $"ksud 修补失败（rc={rc}），请展开底部详细日志查看输出。"
            };
        }

        FileInfo patchedInfo = new(outFilePath);
        if (patchedInfo.Length <= 0)
        {
            return new AutoPatchResult
            {
                Success = false,
                Kmi = resolvedKmi,
                KernelSuTag = lkmTag,
                SourceInitBootPath = pkg.InitBootImgPath,
                Message = "ksud 输出镜像为空文件。"
            };
        }

        onProgress?.Invoke(100);
        log?.Invoke($"[自动修补成功] 输出：{outFilePath}（{patchedInfo.Length / 1024} KB, KernelSU={lkmTag}, KMI={resolvedKmi}）");
        return new AutoPatchResult
        {
            Success = true,
            PatchedImgPath = outFilePath,
            Kmi = resolvedKmi,
            KernelSuTag = lkmTag,
            SourceInitBootPath = pkg.InitBootImgPath,
            Message = $"自动修补成功！KernelSU {lkmTag} · KMI={resolvedKmi}（{kmiOrigin}），大小 {patchedInfo.Length / 1024} KB。"
        };
    }

    private static bool BuildMinimalRootRawProgramXml(
        OfficialPackageInfo pkg,
        string targetModel,
        string targetInitLabel,
        string? fallbackXmlPath,
        string outputXmlPath,
        string initBootFileName,
        string? efispFileName,
        long initBootBytes,
        Action<string>? log)
    {
        XElement? FindProgramNodeInXml(string xmlPath, string label)
        {
            if (!File.Exists(xmlPath)) return null;
            XDocument doc = XDocument.Load(xmlPath);
            return doc.Root?.Elements("program")
                .FirstOrDefault(el => string.Equals((string?)el.Attribute("label"), label, StringComparison.OrdinalIgnoreCase));
        }

        XElement? FindProgramNodeAcrossPackage(string label, out string sourceFile)
        {
            List<string> xmlCandidates = new();
            foreach (string raw in pkg.RawProgramXmls)
            {
                string full = Path.Combine(pkg.ImageDir, raw);
                if (!xmlCandidates.Contains(full, StringComparer.OrdinalIgnoreCase))
                {
                    xmlCandidates.Add(full);
                }
            }
            try
            {
                foreach (string full in Directory.GetFiles(pkg.ImageDir, "rawprogram*.xml").OrderBy(p => p, StringComparer.OrdinalIgnoreCase))
                {
                    if (!xmlCandidates.Contains(full, StringComparer.OrdinalIgnoreCase))
                    {
                        xmlCandidates.Add(full);
                    }
                }
            }
            catch
            {
            }

            foreach (string xml in xmlCandidates)
            {
                XElement? found = FindProgramNodeInXml(xml, label);
                if (found != null)
                {
                    sourceFile = Path.GetFileName(xml);
                    return found;
                }
            }

            if (!string.IsNullOrEmpty(fallbackXmlPath) && File.Exists(fallbackXmlPath))
            {
                XElement? found = FindProgramNodeInXml(fallbackXmlPath, label);
                if (found != null)
                {
                    sourceFile = "内置兜底(" + Path.GetFileName(fallbackXmlPath) + ")";
                    return found;
                }
            }

            sourceFile = string.Empty;
            return null;
        }

        try
        {
            XElement? initNode = FindProgramNodeAcrossPackage(targetInitLabel, out string initXmlSrc);
            if (initNode == null)
            {
                log?.Invoke($"[错误] 在 {targetModel} 固件包的所有 rawprogram*.xml 中均未找到 {targetInitLabel} 分区定义（已禁止跨机型扇区回退）。");
                return false;
            }

            XElement? efispNode = null;
            string efispXmlSrc = string.Empty;
            if (!string.IsNullOrWhiteSpace(efispFileName))
            {
                efispNode = FindProgramNodeAcrossPackage("efisp", out efispXmlSrc);
                if (efispNode == null)
                {
                    log?.Invoke($"[错误] 在 {targetModel} 固件包的所有 rawprogram*.xml 中均未找到 efisp 分区定义。");
                    return false;
                }
            }

            long sectorSize = long.TryParse((string?)initNode.Attribute("SECTOR_SIZE_IN_BYTES"), out long ss) ? ss : 4096;
            long numSectors = long.TryParse((string?)initNode.Attribute("num_partition_sectors"), out long ns) ? ns : 2048;
            long maxBytes = sectorSize * numSectors;
            if (initBootBytes > maxBytes)
            {
                log?.Invoke($"[错误] 所选镜像（{initBootBytes} B）超过目标 {targetInitLabel} 分区容量（{maxBytes} B）。");
                return false;
            }

            XElement initCopy = new(initNode);
            initCopy.SetAttributeValue("filename", initBootFileName);
            initCopy.SetAttributeValue("file_sector_offset", "0");
            initCopy.SetAttributeValue("sparse", "false");
            log?.Invoke($"[分区映射] {targetInitLabel}: LUN={initCopy.Attribute("physical_partition_number")?.Value}, start_sector={initCopy.Attribute("start_sector")?.Value}, sectors={numSectors}, 来源={initXmlSrc}");

            List<XElement> nodes = new() { initCopy };
            if (efispNode != null && !string.IsNullOrWhiteSpace(efispFileName))
            {
                XElement efispCopy = new(efispNode);
                efispCopy.SetAttributeValue("filename", efispFileName);
                efispCopy.SetAttributeValue("file_sector_offset", "0");
                efispCopy.SetAttributeValue("sparse", "false");
                log?.Invoke($"[分区映射] efisp: LUN={efispCopy.Attribute("physical_partition_number")?.Value}, start_sector={efispCopy.Attribute("start_sector")?.Value}, sectors={efispCopy.Attribute("num_partition_sectors")?.Value}, 来源={efispXmlSrc}");
                nodes.Add(efispCopy);
            }

            XDocument outDoc = new(
                new XDeclaration("1.0", "utf-8", null),
                new XElement("data", nodes));
            outDoc.Save(outputXmlPath);
            return true;
        }
        catch (Exception ex)
        {
            log?.Invoke("[错误] 解析 rawprogram XML 失败：" + ex.Message);
            return false;
        }
    }

    private static bool RunSahara(OfficialPackageInfo pkg, string comPort, Action<string>? log)
    {
        if (string.IsNullOrWhiteSpace(pkg.SaharaArgs))
        {
            log?.Invoke("[失败] 当前系统包未解析出有效的 QSaharaServer 引导参数，请确认官包完整性。");
            return false;
        }

        log?.Invoke($"[1/2] Sahara 引导中（{comPort} · 来源：{pkg.SaharaSource}）...");
        string args = $"-p \\\\.\\{comPort} {pkg.SaharaArgs} -b .\\";

        int rc = RunStreamingProcess(pkg.SaharaPath, args, pkg.ImageDir, line =>
        {
            if (!string.IsNullOrWhiteSpace(line))
            {
                log?.Invoke("[Sahara] " + line);
            }
        });

        if (rc != 0)
        {
            log?.Invoke($"[失败] Sahara 引导失败（rc={rc}），请确认平板处于 9008 模式、端口号正确且系统包与当前机型匹配。");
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
