using System.Diagnostics;
using System.IO;
using System.Net;
using System.Net.Http;
using System.Text.Json;
using System.Text.RegularExpressions;

namespace Y700FlashTool;

internal sealed class UpdateCheckResult
{
    public bool Success { get; set; }
    public string? ErrorMessage { get; set; }
    public bool HasUpdate { get; set; }
    public bool IsForceUpdate { get; set; }
    public string LatestVersion { get; set; } = string.Empty;
    public string ReleaseNotes { get; set; } = string.Empty;
    public string DownloadUrl { get; set; } = string.Empty;
    public string ReleasePageUrl { get; set; } = Config.GitHubUrl + "/releases";
}

internal static class UpdateChecker
{
    private static readonly HttpClient ApiClient = CreateClient(TimeSpan.FromSeconds(8));
    private static readonly HttpClient DownloadClient = CreateClient(TimeSpan.FromMinutes(10));

    private static HttpClient CreateClient(TimeSpan timeout)
    {
        HttpClient client = new() { Timeout = timeout };
        client.DefaultRequestHeaders.UserAgent.ParseAdd($"Y700FlashTool/{Config.Version}");
        client.DefaultRequestHeaders.Accept.ParseAdd("application/vnd.github+json");
        return client;
    }

    public static async Task<UpdateCheckResult> CheckLatestReleaseAsync(CancellationToken ct = default)
    {
        UpdateCheckResult result = new();
        try
        {
            using HttpResponseMessage resp = await ApiClient.GetAsync(Config.GitHubLatestReleaseApi, ct);
            if (resp.StatusCode == HttpStatusCode.NotFound)
            {
                result.Success = true;
                result.HasUpdate = false;
                result.LatestVersion = $"V{Config.Version}";
                return result;
            }

            if (!resp.IsSuccessStatusCode)
            {
                result.ErrorMessage = $"GitHub 返回 HTTP {(int)resp.StatusCode}";
                return result;
            }

            string json = await resp.Content.ReadAsStringAsync(ct);
            using JsonDocument doc = JsonDocument.Parse(json);
            JsonElement root = doc.RootElement;

            string tagName = root.TryGetProperty("tag_name", out JsonElement tagEl)
                ? (tagEl.GetString() ?? string.Empty).Trim()
                : string.Empty;
            string htmlUrl = root.TryGetProperty("html_url", out JsonElement urlEl)
                ? (urlEl.GetString() ?? (Config.GitHubUrl + "/releases"))
                : (Config.GitHubUrl + "/releases");
            string body = root.TryGetProperty("body", out JsonElement bodyEl)
                ? (bodyEl.GetString() ?? string.Empty)
                : string.Empty;

            string? installerUrl = null;
            if (root.TryGetProperty("assets", out JsonElement assetsEl) && assetsEl.ValueKind == JsonValueKind.Array)
            {
                foreach (JsonElement asset in assetsEl.EnumerateArray())
                {
                    string assetName = asset.TryGetProperty("name", out JsonElement nEl) ? (nEl.GetString() ?? string.Empty) : string.Empty;
                    string dlUrl = asset.TryGetProperty("browser_download_url", out JsonElement dlEl) ? (dlEl.GetString() ?? string.Empty) : string.Empty;
                    if (assetName.EndsWith(".exe", StringComparison.OrdinalIgnoreCase) && !string.IsNullOrEmpty(dlUrl))
                    {
                        installerUrl = dlUrl;
                        break;
                    }
                }
            }

            Version? localVer = ParseVersion(Config.Version);
            Version? remoteVer = ParseVersion(tagName);
            bool hasUpdate = localVer != null && remoteVer != null && remoteVer > localVer;

            bool isForce = false;
            if (hasUpdate)
            {
                if (body.IndexOf("[FORCE_UPDATE]", StringComparison.OrdinalIgnoreCase) >= 0 ||
                    body.IndexOf("[强制更新]", StringComparison.OrdinalIgnoreCase) >= 0)
                {
                    isForce = true;
                }
                else
                {
                    Match m = Regex.Match(body, @"min_version\s*[:=]\s*v?(\d+(?:\.\d+){1,3})", RegexOptions.IgnoreCase);
                    if (m.Success)
                    {
                        Version? minVer = ParseVersion(m.Groups[1].Value);
                        if (minVer != null && localVer! < minVer)
                        {
                            isForce = true;
                        }
                    }
                }
            }

            result.Success = true;
            result.HasUpdate = hasUpdate;
            result.IsForceUpdate = isForce;
            result.LatestVersion = string.IsNullOrEmpty(tagName) ? $"V{Config.Version}" : tagName;
            result.ReleaseNotes = body.Trim();
            result.ReleasePageUrl = htmlUrl;
            result.DownloadUrl = installerUrl ?? htmlUrl;
            return result;
        }
        catch (Exception ex)
        {
            result.Success = false;
            result.ErrorMessage = ex.Message;
            return result;
        }
    }

    public static async Task<string?> DownloadInstallerAsync(
        string downloadUrl,
        Action<int>? onProgress,
        CancellationToken ct = default)
    {
        if (string.IsNullOrWhiteSpace(downloadUrl) ||
            !downloadUrl.EndsWith(".exe", StringComparison.OrdinalIgnoreCase))
        {
            return null;
        }

        string tempPath = Path.Combine(Path.GetTempPath(), "Y700FlashTool_Update_Setup.exe");
        using HttpResponseMessage resp = await DownloadClient.GetAsync(downloadUrl, HttpCompletionOption.ResponseHeadersRead, ct);
        resp.EnsureSuccessStatusCode();

        long? totalBytes = resp.Content.Headers.ContentLength;
        await using Stream input = await resp.Content.ReadAsStreamAsync(ct);
        await using FileStream output = new(tempPath, FileMode.Create, FileAccess.Write, FileShare.None, 81920, true);

        byte[] buffer = new byte[81920];
        long readTotal = 0;
        int lastPct = -1;

        while (true)
        {
            int n = await input.ReadAsync(buffer, 0, buffer.Length, ct);
            if (n <= 0) break;
            await output.WriteAsync(buffer, 0, n, ct);
            readTotal += n;

            if (totalBytes.HasValue && totalBytes.Value > 0)
            {
                int pct = (int)Math.Clamp(readTotal * 100L / totalBytes.Value, 0, 100);
                if (pct != lastPct)
                {
                    lastPct = pct;
                    onProgress?.Invoke(pct);
                }
            }
        }

        onProgress?.Invoke(100);
        return tempPath;
    }

    public static void LaunchInstaller(string exePath)
    {
        Process.Start(new ProcessStartInfo(exePath) { UseShellExecute = true });
    }

    public static Version? ParseVersion(string? raw)
    {
        if (string.IsNullOrWhiteSpace(raw)) return null;
        string cleaned = raw.Trim().TrimStart('v', 'V');
        int dashIdx = cleaned.IndexOf('-');
        if (dashIdx > 0) cleaned = cleaned[..dashIdx];
        if (!Version.TryParse(cleaned, out Version? v)) return null;
        return new Version(
            Math.Max(0, v.Major),
            Math.Max(0, v.Minor),
            Math.Max(0, v.Build),
            Math.Max(0, v.Revision));
    }
}
