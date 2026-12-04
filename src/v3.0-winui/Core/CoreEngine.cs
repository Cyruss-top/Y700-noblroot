using System.Diagnostics;
using System.IO;
using System.Management;
using System.Text;
using System.Text.RegularExpressions;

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
                foreach (string dir in Directory.GetDirectories(kitParent.FullName, "*088*"))
                {
                    candidates.Add(dir);
                    candidates.Add(Path.Combine(dir, "TB323_ZUXOS_2.0.12.088_Tool"));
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
            IsValid = false
        };

        if (!Directory.Exists(dir)) return info;

        string imageDir = Path.Combine(dir, "image");
        string saharaPath = Path.Combine(dir, "tool", "QSaharaServer.exe");
        string fhLoaderPath = Path.Combine(dir, "tool", "fh_loader.exe");

        if (!File.Exists(Path.Combine(imageDir, "multi_image_qti.mbn"))) return info;
        if (!File.Exists(saharaPath) || !File.Exists(fhLoaderPath)) return info;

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
        info.IsValid = true;
        return info;
    }

    public static ArchiveInfo? FindArchive7z(string? customFile)
    {
        List<string> candidates = new();
        if (!string.IsNullOrWhiteSpace(customFile))
        {
            candidates.Add(customFile.Trim().Trim('"'));
        }

        candidates.Add(Path.Combine(Config.OfficialDir, Config.ArchiveName));

        try
        {
            DirectoryInfo? kitParent = Directory.GetParent(Config.KitDir);
            if (kitParent != null)
            {
                candidates.Add(Path.Combine(kitParent.FullName, Config.ArchiveName));
            }
        }
        catch
        {
        }

        string userProfile = Environment.GetFolderPath(Environment.SpecialFolder.UserProfile);
        if (!string.IsNullOrEmpty(userProfile))
        {
            candidates.Add(Path.Combine(userProfile, "Downloads", Config.ArchiveName));
            candidates.Add(Path.Combine(userProfile, "Downloads", "Compressed", Config.ArchiveName));
        }

        string desktopDir = Environment.GetFolderPath(Environment.SpecialFolder.DesktopDirectory);
        if (!string.IsNullOrEmpty(desktopDir))
        {
            candidates.Add(Path.Combine(desktopDir, Config.ArchiveName));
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
                ArchiveInfo candidate = new()
                {
                    FilePath = fullPath,
                    SizeBytes = fi.Length,
                    IsComplete = fi.Length == Config.ExpectedArchiveSize && !locked,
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
    {
        if (!File.Exists(Config.NdmPath))
        {
            log?.Invoke("[错误] 找不到 NeatDM.exe：" + Config.NdmPath);
            return false;
        }

        try
        {
            ProcessStartInfo psi = new(Config.NdmPath, Config.DownloadUrlEncoded)
            {
                UseShellExecute = true,
                WorkingDirectory = Path.GetDirectoryName(Config.NdmPath) ?? Config.ToolsDir
            };
            Process.Start(psi);
            log?.Invoke("[NDM] 已启动 NeatDM 并传入官方 088 下载地址。");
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
        Action<int>? onProgress,
        Action<string>? log)
    {
        if (!File.Exists(Config.SevenZrPath))
        {
            log?.Invoke("[错误] 找不到解压引擎：" + Config.SevenZrPath);
            return false;
        }

        if (!File.Exists(archivePath))
        {
            log?.Invoke("[错误] 压缩包不存在：" + archivePath);
            return false;
        }

        string baseRoot = string.IsNullOrWhiteSpace(targetRootDir) ? Config.OfficialDir : targetRootDir.Trim();
        string extractDir = Path.Combine(baseRoot, "TB323_ZUXOS_2.0.12.088_Tool");
        Directory.CreateDirectory(extractDir);

        string args = $"x -y -p\"{Config.ArchivePassword}\" -bsp1 -o\"{extractDir}\" \"{archivePath}\"";
        log?.Invoke("[解压] 开始自动解压到：" + extractDir);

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

        onProgress?.Invoke(100);
        OfficialPackageInfo pkg = FindOfficialPackage(extractDir, baseRoot);
        if (!pkg.IsValid)
        {
            log?.Invoke("[错误] 解压结束，但未找到完整的 image\\multi_image_qti.mbn 与 tool 工具。");
            return false;
        }

        log?.Invoke("[解压完成] 已验证官方包完整，image 文件数：" + pkg.ImageFileCount);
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
    {
        if (!File.Exists(Config.AdbPath) || !File.Exists(Config.KsuApkPath))
        {
            log?.Invoke("[错误] 缺少 adb.exe 或 KSU管理器.apk");
            return false;
        }

        log?.Invoke("[安装] 正在通过 ADB 安装 KSU管理器.apk ...");
        int rc = RunStreamingProcess(Config.AdbPath, $"install -r \"{Config.KsuApkPath}\"", Config.KitDir, line =>
        {
            if (!string.IsNullOrWhiteSpace(line))
            {
                log?.Invoke("[adb] " + line);
            }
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
    {
        if (pkg == null || !pkg.IsValid)
        {
            log?.Invoke("[错误] 官方 088 包无效或不完整。");
            return false;
        }

        if (!RunSahara(pkg, comPort, log))
        {
            return false;
        }

        onProgress?.Invoke(5);
        log?.Invoke("[2/2] fh_loader 正在写入全部分区 + patch + 设置活动分区（约 5-8 分钟）...");

        string args = $"--port=\\\\.\\{comPort} --search_path=\"{pkg.ImageDir}\" --sendxml=rawprogram_save_persist_unsparse0.xml,rawprogram1.xml,rawprogram2.xml,rawprogram3.xml,rawprogram4.xml,rawprogram5.xml --sendxml=patch0.xml,patch1.xml,patch2.xml,patch3.xml,patch4.xml,patch5.xml --setactivepartition=1 --memoryname=ufs --showpercentagecomplete --zlpawarehost=1 --noprompt --reset";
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
    {
        if (pkg == null || !pkg.IsValid)
        {
            log?.Invoke("[错误] 未找到官方 088 包中的 Sahara / fh_loader 工具。");
            return false;
        }

        if (!Config.HasRequiredRootFiles())
        {
            log?.Invoke("[错误] 02_root_files 目录文件不完整。");
            return false;
        }

        if (!RunSahara(pkg, comPort, log))
        {
            return false;
        }

        onProgress?.Invoke(20);
        log?.Invoke("[2/2] 正在写入 init_boot_a (KernelSU) + efisp (开机免小字)...");

        string args = $"--port=\\\\.\\{comPort} --search_path=\"{Config.RootFilesDir}\" --sendxml=rawprogram4.xml --memoryname=ufs --showpercentagecomplete --zlpawarehost=1 --noprompt --reset";
        bool sawFinished = false;

        int rc = RunStreamingProcess(pkg.FhLoaderPath, args, Config.RootFilesDir, line =>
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
