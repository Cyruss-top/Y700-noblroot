using System.IO;
using System.Text.Json;

namespace Y700FlashTool;

internal static class Config
{
    // === 品牌与版本配置（如需二次修改，直接调整以下常量） ===
    public const string AppTitle = "菠萝工具箱";
    public const string Version = "1.0.5";
    public const string Author = "菠萝味的鱼Z";
    public const string Slogan = "真正的一键自动化刷机Root工具";
    public const string Copyright = "Copyright (C) 2026 菠萝味的鱼Z  All Rights Reserved";
    public const string GitHubUrl = "https://github.com/Cyruss-top/Y700-noblroot";
    public const string GitHubLatestReleasePage = "https://github.com/Cyruss-top/Y700-noblroot/releases/latest";
    public const string GitHubLatestReleaseApi = "https://api.github.com/repos/Cyruss-top/Y700-noblroot/releases/latest";

    // === 088 官方包下载与校验配置 ===
    public const string DownloadUrlRaw = "https://zsk-cdn.lenovows.com/知识库/Flash_tool_image/TB323_ZUXOS_2.0.12.088_Tool.7z";
    public const string DownloadUrlEncoded = "https://zsk-cdn.lenovows.com/%E7%9F%A5%E8%AF%86%E5%BA%93/Flash_tool_image/TB323_ZUXOS_2.0.12.088_Tool.7z";
    public const string ArchiveName = "TB323_ZUXOS_2.0.12.088_Tool.7z";
    public const string ArchivePassword = "FC(fv:SknR";
    public const long ExpectedArchiveSize = 10048999680L;

    // === KernelSU 官方 Release 配置（未自定义时默认下载最新版，兜底 v3.3.1） ===
    public const string KernelSuReleasesLatestPage = "https://github.com/tiann/KernelSU/releases/latest";
    public const string KernelSuReleasesLatestApi = "https://api.github.com/repos/tiann/KernelSU/releases/latest";
    public const string KernelSuFallbackTag = "v3.3.1";
    public const string KernelSuFallbackApkName = "KernelSU_v3.3.1_32680-release.apk";
    public const string KernelSuFallbackApkUrl = "https://github.com/tiann/KernelSU/releases/download/v3.3.1/KernelSU_v3.3.1_32680-release.apk";
    public const string KernelSuFallbackKsudUrl = "https://github.com/tiann/KernelSU/releases/download/v3.3.1/ksud-x86_64-pc-windows-gnu.exe";
    public const string KernelSuFallbackKsuInitUrl = "https://github.com/tiann/KernelSU/releases/download/v3.3.1/ksuinit-aarch64";
    public const long MaxInitBootBytes = 8L * 1024 * 1024;

    public static readonly string[] SupportedKmiOptions =
    {
        "AUTO",
        "android16-6.12",
        "android15-6.6",
        "android14-6.1",
        "android14-5.15",
        "android17-6.18"
    };

    // === 运行环境组件下载配置（V1.0.2 极简纯净版按需下载） ===
    public const string AdbPlatformToolsUrl = "https://dl.google.com/android/repository/platform-tools-latest-windows.zip";
    public const string SevenZrDirectUrl = "https://www.7-zip.org/a/7zr.exe";
    public const string NdmDirectUrl = "https://lz.qaiu.top/d/fj/rdgPrdUl";
    public const string VioletReleasesLatestPage = "https://github.com/Smart-Paocai/VioletToolBox/releases/latest";
    public const string VioletReleasesLatestApi = "https://api.github.com/repos/Smart-Paocai/VioletToolBox/releases/latest";
    public const string VioletFallbackTag = "v3.7.0";
    public const string VioletFallbackExeUrl = "https://github.com/Smart-Paocai/VioletToolBox/releases/download/v3.7.0/V3.7_Release.exe";

    public static readonly string[] GitHubMirrors =
    {
        "https://gh-proxy.com/",
        "https://gh-proxy.org/",
        "https://hk.gh-proxy.com/"
    };

    // === 目标机型基线 ===
    public const string ExpectedModel = "TB323FU";
    public const string ExpectedVersion = "ZUXOS_2.0.12.088_260610_PRC";
    public const string ExpectedKernel = "6.12.30-android16-5-g1750f757fabe-ab13938768-4k";

    public static readonly IReadOnlyDictionary<string, DeviceProfile> DeviceProfiles =
        new Dictionary<string, DeviceProfile>(StringComparer.OrdinalIgnoreCase)
        {
            ["TB323FU"] = new DeviceProfile
            {
                ModelId = "TB323FU",
                DisplayName = "联想拯救者 Y700 五代 (TB323FU)",
                ShortName = "Y700 五代 (TB323FU)",
                DefaultKmi = "android16-6.12",
                HasRecommendedPackage = true,
                RecommendedVersion = "2.0.12.088",
                DownloadUrlRaw = DownloadUrlRaw,
                DownloadUrlEncoded = DownloadUrlEncoded,
                ArchiveName = ArchiveName,
                ExpectedArchiveSize = ExpectedArchiveSize,
                DefaultKsuImgName = "y7005ksu.img",
                FallbackSaharaArgs = "-s 36:multi_image_qti.mbn -s 37:multi_image.mbn -s 21:xbl_sc.elf -s 60:signed_firmware_soc_view.elf -s 59:sequencer_ram.elf -s 61:tme_config.elf -s 13:prog_firehose_ddr.elf -s 38:xbl_config_devprg.elf",
                PackageKeywords = new[] { "TB323", "baldur", "yili", "ZUXOS_2.0" }
            },
            ["TB322FC"] = new DeviceProfile
            {
                ModelId = "TB322FC",
                DisplayName = "联想拯救者 Y700 四代 (TB322FC)",
                ShortName = "Y700 四代 (TB322FC)",
                DefaultKmi = "android15-6.6",
                HasRecommendedPackage = false,
                RecommendedVersion = string.Empty,
                DownloadUrlRaw = string.Empty,
                DownloadUrlEncoded = string.Empty,
                ArchiveName = string.Empty,
                ExpectedArchiveSize = 0,
                DefaultKsuImgName = null,
                FallbackSaharaArgs = string.Empty,
                PackageKeywords = new[] { "TB322" }
            }
        };

    public static readonly DeviceProfile[] SupportedProfiles =
    {
        DeviceProfiles["TB323FU"],
        DeviceProfiles["TB322FC"]
    };

    public static DeviceProfile GetProfile(string? model)
    {
        if (!string.IsNullOrWhiteSpace(model) && DeviceProfiles.TryGetValue(model.Trim(), out DeviceProfile? profile))
        {
            return profile;
        }
        return DeviceProfiles["TB323FU"];
    }

    public static bool IsSupportedModel(string? model)
    {
        return !string.IsNullOrWhiteSpace(model) && DeviceProfiles.ContainsKey(model.Trim());
    }

    public static string GetKernelSuFallbackLkmUrl(string kmi)
    {
        return $"https://github.com/tiann/KernelSU/releases/download/{KernelSuFallbackTag}/lkm-aarch64-{kmi}_kernelsu.ko";
    }

    private static readonly Lazy<string> _kitDir = new(ResolveKitDir);

    public static string KitDir => _kitDir.Value;

    public static string RootFilesDir => Path.Combine(KitDir, "02_root_files");
    public static string OfficialDir => Path.Combine(KitDir, "03_088_official");
    public static string ToolsDir => Path.Combine(KitDir, "04_tools");
    public static string ModulesDir => Path.Combine(KitDir, "05_modules");
    public const string BatchUninstallerModuleFileName = "pineapple_y700_batch_uninstaller.zip";
    public const string BatchUninstallerModuleFriendlyName = "菠萝Y700批量卸载_v1.0.1.zip";

    public static string BatchUninstallerModulePath
    {
        get
        {
            string bundled = Path.Combine(ModulesDir, BatchUninstallerModuleFileName);
            if (File.Exists(bundled)) return bundled;

            string distChinese = Path.Combine(KitDir, "dist", "菠萝Y700批量卸载_KSU模块_v1.0.1.zip");
            if (File.Exists(distChinese)) return distChinese;

            return bundled;
        }
    }
    public static string UserToolsDir => Path.Combine(
        Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
        "Y700FlashTool",
        "tools");

    public static string UserAdbDir => Path.Combine(UserToolsDir, "adb");
    public static string UserAdbPath => Path.Combine(UserAdbDir, "adb.exe");
    public static string UserNdmPath => Path.Combine(UserToolsDir, "ndm", "NeatDM.exe");
    public static string UserSevenZrPath => Path.Combine(UserToolsDir, "7zr.exe");
    public static string UserVioletToolPath => Path.Combine(UserToolsDir, "VioletToolBox.exe");
    public static string UserKsudDir => Path.Combine(UserToolsDir, "ksud");
    public static string UserKsudPath => Path.Combine(UserKsudDir, "ksud.exe");
    public static string UserKsuInitPath => Path.Combine(UserKsudDir, "ksuinit-aarch64");
    public static string PatchedCacheDir => Path.Combine(CacheDir, "patched_boot");

    public static string LegacyAdbPath => Path.Combine(ToolsDir, "adb", "adb.exe");
    public static string LegacyNdmPath => Path.Combine(ToolsDir, "ndm", "NeatDM.exe");
    public static string LegacySevenZrPath => Path.Combine(ToolsDir, "7zr.exe");
    public static string LegacyVioletToolPath => Path.Combine(ToolsDir, "紫罗兰工具箱V3.2.exe");

    public static string AdbPath => File.Exists(UserAdbPath) ? UserAdbPath : LegacyAdbPath;
    public static string NdmPath => File.Exists(UserNdmPath) ? UserNdmPath : LegacyNdmPath;
    public static string SevenZrPath => File.Exists(UserSevenZrPath) ? UserSevenZrPath : LegacySevenZrPath;
    public static string KsuApkPath => Path.Combine(ToolsDir, "apks", "KSU管理器.apk");
    public static string KsuBackupApkPath => Path.Combine(ToolsDir, "apks", "KSU管理器_备用.apk");
    public static string VioletToolPath => File.Exists(UserVioletToolPath) ? UserVioletToolPath : LegacyVioletToolPath;

    public static string? GetLatestCachedKsuApkPath()
    {
        try
        {
            if (!Directory.Exists(CacheDir)) return null;
            FileInfo? fi = new DirectoryInfo(CacheDir)
                .GetFiles("*.apk")
                .Where(f => f.Length > 100_000)
                .OrderByDescending(f => f.LastWriteTimeUtc)
                .FirstOrDefault();
            return fi?.FullName;
        }
        catch
        {
            return null;
        }
    }

    public static List<string> BuildGitHubDownloadCandidates(string originalUrl, bool useChinaMirror)
    {
        List<string> list = new();
        if (useChinaMirror)
        {
            foreach (string mirror in GitHubMirrors)
            {
                list.Add(mirror + originalUrl);
            }
            list.Add(originalUrl);
        }
        else
        {
            list.Add(originalUrl);
        }
        return list;
    }

    public static string CacheDir => Path.Combine(
        Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
        "Y700FlashTool",
        "cache");

    public static string SettingsFilePath => Path.Combine(
        Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
        "Y700FlashTool",
        "settings.json");

    private static string ResolveKitDir()
    {
        string? envKit = Environment.GetEnvironmentVariable("Y700_KIT");
        if (!string.IsNullOrWhiteSpace(envKit) && Directory.Exists(envKit))
        {
            return envKit.TrimEnd('\\', '/');
        }

        string baseDir = AppContext.BaseDirectory.TrimEnd('\\', '/');
        if (HasKitMarker(baseDir))
        {
            return baseDir;
        }

        // 开发调试时 exe 位于 src\v3.0-winui\bin\...，向上回溯查找工具包根目录
        DirectoryInfo? current = new DirectoryInfo(baseDir);
        for (int i = 0; i < 6 && current?.Parent != null; i++)
        {
            current = current.Parent;
            if (HasKitMarker(current.FullName))
            {
                return current.FullName.TrimEnd('\\', '/');
            }
        }

        return baseDir;
    }

    private static bool HasKitMarker(string dir)
    {
        string rootFiles = Path.Combine(dir, "02_root_files");
        return File.Exists(Path.Combine(rootFiles, "efisp_generic_nolog_nosn(1).efi"))
            || File.Exists(Path.Combine(rootFiles, "y7005ksu.img"));
    }

    public static string? ResolveEfispPath(string? model)
    {
        if (!string.IsNullOrWhiteSpace(model))
        {
            string modelDir = Path.Combine(RootFilesDir, model.Trim());
            if (Directory.Exists(modelDir))
            {
                try
                {
                    string? modelEfi = Directory.GetFiles(modelDir, "*.efi")
                        .OrderBy(p => p, StringComparer.OrdinalIgnoreCase)
                        .FirstOrDefault();
                    if (!string.IsNullOrEmpty(modelEfi))
                    {
                        return modelEfi;
                    }
                }
                catch
                {
                }
            }
        }

        string genericEfi = Path.Combine(RootFilesDir, "efisp_generic_nolog_nosn(1).efi");
        if (File.Exists(genericEfi))
        {
            return genericEfi;
        }

        try
        {
            if (Directory.Exists(RootFilesDir))
            {
                return Directory.GetFiles(RootFilesDir, "*.efi")
                    .OrderBy(p => p, StringComparer.OrdinalIgnoreCase)
                    .FirstOrDefault();
            }
        }
        catch
        {
        }

        return null;
    }

    public static string? ResolveDefaultKsuImgPath(string? model)
    {
        DeviceProfile profile = GetProfile(model);
        if (string.IsNullOrWhiteSpace(profile.DefaultKsuImgName))
        {
            return null;
        }

        string modelSpecific = Path.Combine(RootFilesDir, profile.ModelId, profile.DefaultKsuImgName);
        if (File.Exists(modelSpecific))
        {
            return modelSpecific;
        }

        string rootLevel = Path.Combine(RootFilesDir, profile.DefaultKsuImgName);
        return File.Exists(rootLevel) ? rootLevel : null;
    }

    public static string? ResolveModelRawProgramXmlFallback(string? model)
    {
        DeviceProfile profile = GetProfile(model);
        if (!string.Equals(profile.ModelId, "TB323FU", StringComparison.OrdinalIgnoreCase))
        {
            return null;
        }

        string path = Path.Combine(RootFilesDir, "rawprogram4.xml");
        return File.Exists(path) ? path : null;
    }

    public static bool HasRequiredRootFiles(string? model = null)
    {
        string? efisp = ResolveEfispPath(model);
        return !string.IsNullOrEmpty(efisp) && File.Exists(efisp);
    }

    public static AppSettings LoadSettings()
    {
        try
        {
            if (File.Exists(SettingsFilePath))
            {
                string json = File.ReadAllText(SettingsFilePath);
                AppSettings? loaded = JsonSerializer.Deserialize<AppSettings>(json);
                if (loaded != null)
                {
                    return loaded;
                }
            }
        }
        catch
        {
        }
        return new AppSettings();
    }

    public static void SaveSettings(AppSettings settings)
    {
        try
        {
            string? dir = Path.GetDirectoryName(SettingsFilePath);
            if (!string.IsNullOrEmpty(dir))
            {
                Directory.CreateDirectory(dir);
            }
            string json = JsonSerializer.Serialize(settings, new JsonSerializerOptions { WriteIndented = true });
            File.WriteAllText(SettingsFilePath, json);
        }
        catch
        {
        }
    }
}
