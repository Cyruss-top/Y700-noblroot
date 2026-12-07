using System.IO;
using System.Text.Json;

namespace Y700FlashTool;

internal static class Config
{
    // === 品牌与版本配置（如需二次修改，直接调整以下常量） ===
    public const string AppTitle = "Y700 五代免解BL 一键刷机工具";
    public const string Version = "1.0.1";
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
    public const long MaxInitBootBytes = 8L * 1024 * 1024;

    // === 目标机型基线 ===
    public const string ExpectedModel = "TB323FU";
    public const string ExpectedVersion = "ZUXOS_2.0.12.088_260610_PRC";
    public const string ExpectedKernel = "6.12.30-android16-5-g1750f757fabe-ab13938768-4k";

    private static readonly Lazy<string> _kitDir = new(ResolveKitDir);

    public static string KitDir => _kitDir.Value;

    public static string RootFilesDir => Path.Combine(KitDir, "02_root_files");
    public static string OfficialDir => Path.Combine(KitDir, "03_088_official");
    public static string ToolsDir => Path.Combine(KitDir, "04_tools");
    public static string AdbPath => Path.Combine(ToolsDir, "adb", "adb.exe");
    public static string NdmPath => Path.Combine(ToolsDir, "ndm", "NeatDM.exe");
    public static string SevenZrPath => Path.Combine(ToolsDir, "7zr.exe");
    public static string KsuApkPath => Path.Combine(ToolsDir, "apks", "KSU管理器.apk");
    public static string KsuBackupApkPath => Path.Combine(ToolsDir, "apks", "KSU管理器_备用.apk");
    public static string VioletToolPath => Path.Combine(ToolsDir, "紫罗兰工具箱V3.2.exe");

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
        return File.Exists(Path.Combine(dir, "02_root_files", "y7005ksu.img"));
    }

    public static bool HasRequiredRootFiles()
    {
        return File.Exists(Path.Combine(RootFilesDir, "y7005ksu.img"))
            && File.Exists(Path.Combine(RootFilesDir, "efisp_generic_nolog_nosn(1).efi"))
            && File.Exists(Path.Combine(RootFilesDir, "rawprogram4.xml"));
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
