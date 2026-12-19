namespace Y700FlashTool;

internal sealed class DeviceProfile
{
    public string ModelId { get; init; } = string.Empty;
    public string DisplayName { get; init; } = string.Empty;
    public string ShortName { get; init; } = string.Empty;
    public string DefaultKmi { get; init; } = string.Empty;
    public bool HasRecommendedPackage { get; init; }
    public string RecommendedVersion { get; init; } = string.Empty;
    public string DownloadUrlRaw { get; init; } = string.Empty;
    public string DownloadUrlEncoded { get; init; } = string.Empty;
    public string ArchiveName { get; init; } = string.Empty;
    public long ExpectedArchiveSize { get; init; }
    public string? DefaultKsuImgName { get; init; }
    public string FallbackSaharaArgs { get; init; } = string.Empty;
    public string[] PackageKeywords { get; init; } = Array.Empty<string>();

    public override string ToString() => DisplayName;
}

internal sealed class OfficialPackageInfo
{
    public string RootPath { get; set; } = string.Empty;
    public string PackageName { get; set; } = string.Empty;
    public string ImageDir { get; set; } = string.Empty;
    public string SaharaPath { get; set; } = string.Empty;
    public string FhLoaderPath { get; set; } = string.Empty;
    public int ImageFileCount { get; set; }
    public bool IsRecommended088 { get; set; }
    public string DetectedModel { get; set; } = string.Empty;
    public string SaharaArgs { get; set; } = string.Empty;
    public string SaharaSource { get; set; } = string.Empty;
    public string? InitBootImgPath { get; set; }
    public string? BootImgPath { get; set; }
    public string? DetectedKmi { get; set; }
    public List<string> RawProgramXmls { get; set; } = new();
    public List<string> PatchXmls { get; set; } = new();
    public bool IsValid { get; set; }
}

internal sealed class AutoPatchResult
{
    public bool Success { get; set; }
    public string? PatchedImgPath { get; set; }
    public string Kmi { get; set; } = string.Empty;
    public string KernelSuTag { get; set; } = string.Empty;
    public string SourceInitBootPath { get; set; } = string.Empty;
    public string Message { get; set; } = string.Empty;
}

internal sealed class ArchiveInfo
{
    public string FilePath { get; set; } = string.Empty;
    public string FileName { get; set; } = string.Empty;
    public long SizeBytes { get; set; }
    public bool IsRecommended088 { get; set; }
    public bool IsComplete { get; set; }
    public bool IsLocked { get; set; }
}

internal sealed class KsuApkInstallResult
{
    public bool Success { get; set; }
    public string SourceLabel { get; set; } = string.Empty;
    public string ResolvedPath { get; set; } = string.Empty;
    public string Message { get; set; } = string.Empty;
}

internal sealed class KsuModuleInstallResult
{
    public bool Success { get; set; }
    public bool InstalledDirectly { get; set; }
    public bool PushedToDownload { get; set; }
    public string Message { get; set; } = string.Empty;
}

internal enum AdbConnState
{
    None,
    Unauthorized,
    Offline,
    Multiple,
    Ready
}

internal sealed class AdbDeviceInfo
{
    public AdbConnState State { get; set; }
    public int DeviceCount { get; set; }
    public string Model { get; set; } = string.Empty;
    public string SystemVersion { get; set; } = string.Empty;
    public string BootloaderLocked { get; set; } = string.Empty;
    public string VerifiedBootState { get; set; } = string.Empty;
    public string SlotSuffix { get; set; } = string.Empty;
    public string KernelRelease { get; set; } = string.Empty;
    public bool HasKernelSuModule { get; set; }
    public string KernelSuModuleLine { get; set; } = string.Empty;
    public string SuIdOutput { get; set; } = string.Empty;
    public string ErrorMessage { get; set; } = string.Empty;
}

internal sealed class EdlPortInfo
{
    public string PortName { get; set; } = string.Empty;
    public string DeviceName { get; set; } = string.Empty;

    public override string ToString()
    {
        return string.IsNullOrEmpty(DeviceName)
            ? PortName
            : $"{PortName}  ({DeviceName})";
    }
}

internal sealed class EdlEnterResult
{
    public bool Success { get; set; }
    public EdlPortInfo? Port { get; set; }
    public string Message { get; set; } = string.Empty;
    public bool FirmwareRejected { get; set; }
}

internal sealed class AppSettings
{
    public string? CustomOfficialDir { get; set; }
    public string? CustomArchivePath { get; set; }
    public string? ExtractRootDir { get; set; }
    public string? CustomDownloadUrl { get; set; }
    public string? CustomArchivePassword { get; set; }
    public string? CustomKsuImgPath { get; set; }
    public string? CustomKsuApkPath { get; set; }
    public bool EnvSetupCompleted { get; set; }
    public bool UseChinaMirror { get; set; } = true;
    public string SelectedModel { get; set; } = "TB323FU";
    public string PreferredKmi { get; set; } = "AUTO";
    public string ThemePreference { get; set; } = "System";
}
