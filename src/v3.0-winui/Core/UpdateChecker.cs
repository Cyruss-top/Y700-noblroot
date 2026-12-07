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
    private static readonly HttpClient ApiClient = CreateClient(TimeSpan.FromSeconds(8), allowAutoRedirect: true);
    private static readonly HttpClient NoRedirectClient = CreateClient(TimeSpan.FromSeconds(8), allowAutoRedirect: false);
    private static readonly HttpClient DownloadClient = CreateClient(TimeSpan.FromMinutes(10), allowAutoRedirect: true);

    private static HttpClient CreateClient(TimeSpan timeout, bool allowAutoRedirect)
    {
        HttpClientHandler handler = new() { AllowAutoRedirect = allowAutoRedirect };
        HttpClient client = new(handler) { Timeout = timeout };
        client.DefaultRequestHeaders.UserAgent.ParseAdd($"Y700FlashTool/{Config.Version}");
        return client;
    }

    public static async Task<UpdateCheckResult> CheckLatestReleaseAsync(CancellationToken ct = default)
    {
        try
        {
            // 阶段 1：优先走 github.com/releases/latest 302 重定向（无 GitHub API 60次/小时 限流）
            string? tagName = await TryGetLatestTagViaRedirectAsync(ct);
            if (!string.IsNullOrEmpty(tagName))
            {
                Version? localVer = ParseVersion(Config.Version);
                Version? remoteVer = ParseVersion(tagName);
                bool hasUpdate = localVer != null && remoteVer != null && remoteVer > localVer;
                string tagUrl = $"{Config.GitHubUrl}/releases/tag/{Uri.EscapeDataString(tagName)}";

                if (!hasUpdate)
                {
                    return new UpdateCheckResult
                    {
                        Success = true,
                        HasUpdate = false,
                        LatestVersion = tagName,
                        ReleasePageUrl = tagUrl,
                        DownloadUrl = tagUrl
                    };
                }

                // 阶段 2：确认有新版本后，优先查 API 获取发布说明与安装包直链；若 API 遇 403 则自动降级解析网页
                UpdateCheckResult? apiDetail = await TryFetchApiReleaseAsync(
                    $"https://api.github.com/repos/Cyruss-top/Y700-noblroot/releases/tags/{Uri.EscapeDataString(tagName)}",
                    ct);
                if (apiDetail != null && apiDetail.Success)
                {
                    return apiDetail;
                }

                return await BuildWebFallbackResultAsync(tagName, tagUrl, localVer!, ct);
            }

            // 若重定向未拿到 tag，再尝试一次 REST API /releases/latest 兜底
            UpdateCheckResult? fallback = await TryFetchApiReleaseAsync(Config.GitHubLatestReleaseApi, ct);
            if (fallback != null)
            {
                return fallback;
            }

            return new UpdateCheckResult
            {
                Success = false,
                ErrorMessage = "无法解析最新版本信息"
            };
        }
        catch (Exception ex)
        {
            return new UpdateCheckResult
            {
                Success = false,
                ErrorMessage = ex.Message
            };
        }
    }

    private static async Task<string?> TryGetLatestTagViaRedirectAsync(CancellationToken ct)
    {
        try
        {
            using HttpRequestMessage req = new(HttpMethod.Get, Config.GitHubLatestReleasePage);
            using HttpResponseMessage resp = await NoRedirectClient.SendAsync(req, HttpCompletionOption.ResponseHeadersRead, ct);

            if ((int)resp.StatusCode is >= 300 and < 400 && resp.Headers.Location != null)
            {
                string loc = resp.Headers.Location.IsAbsoluteUri
                    ? resp.Headers.Location.ToString()
                    : new Uri(new Uri(Config.GitHubUrl), resp.Headers.Location).ToString();

                int idx = loc.LastIndexOf("/releases/tag/", StringComparison.OrdinalIgnoreCase);
                if (idx >= 0)
                {
                    string rawTag = loc[(idx + "/releases/tag/".Length)..].TrimEnd('/');
                    int q = rawTag.IndexOf('?');
                    if (q >= 0) rawTag = rawTag[..q];
                    return Uri.UnescapeDataString(rawTag);
                }
            }
        }
        catch
        {
        }
        return null;
    }

    private static async Task<UpdateCheckResult?> TryFetchApiReleaseAsync(string apiUrl, CancellationToken ct)
    {
        try
        {
            using HttpRequestMessage req = new(HttpMethod.Get, apiUrl);
            req.Headers.Accept.ParseAdd("application/vnd.github+json");
            using HttpResponseMessage resp = await ApiClient.SendAsync(req, ct);

            if (resp.StatusCode == HttpStatusCode.NotFound)
            {
                return new UpdateCheckResult
                {
                    Success = true,
                    HasUpdate = false,
                    LatestVersion = $"V{Config.Version}"
                };
            }

            if (!resp.IsSuccessStatusCode)
            {
                return new UpdateCheckResult
                {
                    Success = false,
                    ErrorMessage = $"GitHub 返回 HTTP {(int)resp.StatusCode}"
                };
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
            bool isForce = hasUpdate && EvaluateForceUpdate(body, localVer!);

            return new UpdateCheckResult
            {
                Success = true,
                HasUpdate = hasUpdate,
                IsForceUpdate = isForce,
                LatestVersion = string.IsNullOrEmpty(tagName) ? $"V{Config.Version}" : tagName,
                ReleaseNotes = body.Trim(),
                ReleasePageUrl = htmlUrl,
                DownloadUrl = installerUrl ?? htmlUrl
            };
        }
        catch (Exception ex)
        {
            return new UpdateCheckResult
            {
                Success = false,
                ErrorMessage = ex.Message
            };
        }
    }

    private static async Task<UpdateCheckResult> BuildWebFallbackResultAsync(
        string tagName,
        string tagUrl,
        Version localVer,
        CancellationToken ct)
    {
        bool isForce = false;
        string notes = "检测到新版本发布，请点击下方按钮下载并安装。";
        string downloadUrl = tagUrl;

        try
        {
            string tagHtml = await ApiClient.GetStringAsync(tagUrl, ct);
            isForce = EvaluateForceUpdate(tagHtml, localVer);

            Match bodyMatch = Regex.Match(
                tagHtml,
                @"<div[^>]*class=""[^""]*markdown-body[^""]*""[^>]*>(.*?)</div>",
                RegexOptions.Singleline | RegexOptions.IgnoreCase);
            if (bodyMatch.Success)
            {
                string html = bodyMatch.Groups[1].Value;
                html = Regex.Replace(html, @"<h[1-4][^>]*>(.*?)</h[1-4]>", "\n### $1\n", RegexOptions.Singleline | RegexOptions.IgnoreCase);
                html = Regex.Replace(html, @"<li[^>]*>(.*?)</li>", "\n- $1", RegexOptions.Singleline | RegexOptions.IgnoreCase);
                html = Regex.Replace(html, @"<(?:strong|b)[^>]*>(.*?)</(?:strong|b)>", "**$1**", RegexOptions.Singleline | RegexOptions.IgnoreCase);
                html = Regex.Replace(html, @"<code[^>]*>(.*?)</code>", "`$1`", RegexOptions.Singleline | RegexOptions.IgnoreCase);
                html = Regex.Replace(html, @"<br\s*/?>|</p>|</tr>", "\n", RegexOptions.IgnoreCase);
                string stripped = Regex.Replace(html, "<[^>]+>", " ");
                stripped = WebUtility.HtmlDecode(stripped);
                stripped = Regex.Replace(stripped, @"[ \t]+\r?\n", "\n");
                stripped = Regex.Replace(stripped, @"\n{3,}", "\n\n");
                stripped = Regex.Replace(stripped, @"[ \t]{2,}", " ").Trim();
                if (!string.IsNullOrWhiteSpace(stripped))
                {
                    notes = stripped;
                }
            }
        }
        catch
        {
        }

        try
        {
            string assetsUrl = $"{Config.GitHubUrl}/releases/expanded_assets/{Uri.EscapeDataString(tagName)}";
            string assetsHtml = await ApiClient.GetStringAsync(assetsUrl, ct);
            Match exeMatch = Regex.Match(
                assetsHtml,
                @"href=""([^""]*/releases/download/[^""]+\.exe)""",
                RegexOptions.IgnoreCase);
            if (exeMatch.Success)
            {
                string href = WebUtility.HtmlDecode(exeMatch.Groups[1].Value);
                downloadUrl = href.StartsWith("http", StringComparison.OrdinalIgnoreCase)
                    ? href
                    : "https://github.com" + href;
            }
        }
        catch
        {
        }

        return new UpdateCheckResult
        {
            Success = true,
            HasUpdate = true,
            IsForceUpdate = isForce,
            LatestVersion = tagName,
            ReleaseNotes = notes,
            ReleasePageUrl = tagUrl,
            DownloadUrl = downloadUrl
        };
    }

    private static bool EvaluateForceUpdate(string content, Version localVer)
    {
        if (string.IsNullOrEmpty(content)) return false;

        if (content.IndexOf("[FORCE_UPDATE]", StringComparison.OrdinalIgnoreCase) >= 0 ||
            content.IndexOf("[强制更新]", StringComparison.OrdinalIgnoreCase) >= 0)
        {
            return true;
        }

        Match m = Regex.Match(content, @"min_version\s*[:=]\s*v?(\d+(?:\.\d+){1,3})", RegexOptions.IgnoreCase);
        if (m.Success)
        {
            Version? minVer = ParseVersion(m.Groups[1].Value);
            if (minVer != null && localVer < minVer)
            {
                return true;
            }
        }

        return false;
    }

    public static Task<string?> DownloadInstallerAsync(
        string downloadUrl,
        Action<int>? onProgress,
        CancellationToken ct = default)
        => DownloadInstallerAsync(
            downloadUrl,
            (pct, _, _) => onProgress?.Invoke(pct),
            ct);

    public static async Task<string?> DownloadInstallerAsync(
        string downloadUrl,
        Action<int, long, long?>? onProgress,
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
                if (pct != lastPct || readTotal - lastReportedBytes >= 262_144)
                {
                    lastPct = pct;
                    lastReportedBytes = readTotal;
                    onProgress?.Invoke(pct, readTotal, totalBytes);
                }
            }
            else if (readTotal - lastReportedBytes >= 262_144)
            {
                lastReportedBytes = readTotal;
                onProgress?.Invoke(0, readTotal, null);
            }
        }

        onProgress?.Invoke(100, readTotal, totalBytes ?? readTotal);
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
