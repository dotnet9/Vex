using System;
using System.IO;
using System.Linq;
using System.Net.Http;
using System.Security.Cryptography;
using System.Text.Json;
using System.Threading.Tasks;

namespace Vex.Modules.Help.Services;

public sealed record UpdateAssetInfo(string Name, string DownloadUrl, long Size);

public sealed record UpdateCheckResult(bool HasUpdate, string LatestVersion, string? CurrentVersion, UpdateAssetInfo? MatchedAsset, string? Error);

public sealed class UpdateCheckService
{
    private readonly string _owner;
    private readonly string _repository;
    private readonly string _assetNameTemplate;

    public UpdateCheckService(string owner, string repository, string assetNameTemplate)
    {
        _owner = owner;
        _repository = repository;
        _assetNameTemplate = assetNameTemplate;
    }

    public async Task<UpdateCheckResult> CheckAsync(string currentVersion)
    {
        try
        {
            using var client = new HttpClient();
            client.DefaultRequestHeaders.UserAgent.ParseAdd("Vex-Update-Check");
            using var response = await client.GetAsync($"https://api.github.com/repos/{_owner}/{_repository}/releases/latest");
            if (!response.IsSuccessStatusCode)
            {
                return new UpdateCheckResult(false, string.Empty, currentVersion, null, "HTTP " + (int)response.StatusCode);
            }
            await using var stream = await response.Content.ReadAsStreamAsync();
            using var document = await JsonDocument.ParseAsync(stream);
            var latest = document.RootElement.GetProperty("tag_name").GetString() ?? string.Empty;
            var cleanLatest = latest.TrimStart('v', 'V');
            var hasUpdate = CompareVersions(cleanLatest, currentVersion) > 0;
            UpdateAssetInfo? matched = null;
            if (hasUpdate && document.RootElement.TryGetProperty("assets", out var assets))
            {
                foreach (var asset in assets.EnumerateArray())
                {
                    var name = asset.GetProperty("name").GetString() ?? string.Empty;
                    if (AssetMatches(name, currentVersion))
                    {
                        matched = new UpdateAssetInfo(
                            name,
                            asset.GetProperty("browser_download_url").GetString() ?? string.Empty,
                            asset.TryGetProperty("size", out var size) ? size.GetInt64() : 0);
                        break;
                    }
                }
            }
            return new UpdateCheckResult(hasUpdate, cleanLatest, currentVersion, matched, null);
        }
        catch (Exception exception) when (exception is HttpRequestException or TaskCanceledException or JsonException)
        {
            return new UpdateCheckResult(false, string.Empty, currentVersion, null, exception.Message);
        }
    }

    public static async Task<string?> TryFetchSha256Async(string downloadUrl)
    {
        try
        {
            using var client = new HttpClient();
            client.DefaultRequestHeaders.UserAgent.ParseAdd("Vex-Update-Check");
            var shaUrl = downloadUrl + ".sha256";
            var text = await client.GetStringAsync(shaUrl);
            var token = text.Trim().Split(new[] { ' ', '\t', '\n', '\r' }, StringSplitOptions.RemoveEmptyEntries).FirstOrDefault();
            return token is { Length: 64 } ? token.ToLowerInvariant() : null;
        }
        catch (HttpRequestException)
        {
            return null;
        }
        catch (System.Text.RegularExpressions.RegexMatchTimeoutException)
        {
            return null;
        }
    }

    public static async Task<bool> VerifySha256Async(string filePath, string expectedSha256)
    {
        await using var stream = File.OpenRead(filePath);
        var hash = await SHA256.HashDataAsync(stream);
        var actual = Convert.ToHexString(hash).ToLowerInvariant();
        return string.Equals(actual, expectedSha256.ToLowerInvariant(), StringComparison.Ordinal);
    }

    private bool AssetMatches(string assetName, string currentVersion)
    {
        if (assetName.Contains(currentVersion, StringComparison.OrdinalIgnoreCase))
        {
            return false;
        }
        var pattern = _assetNameTemplate
            .Replace("{version}", "*")
            .Replace("{rid}", "*");
        return System.Text.RegularExpressions.Regex.IsMatch(
            assetName,
            "^" + System.Text.RegularExpressions.Regex.Escape(pattern).Replace("\\*", "[^ ]*") + "$",
            System.Text.RegularExpressions.RegexOptions.IgnoreCase);
    }

    public static int CompareVersions(string left, string right)
    {
        var leftParts = left.Split('.').Select(part => int.TryParse(part, out var value) ? value : 0).ToArray();
        var rightParts = right.Split('.').Select(part => int.TryParse(part, out var value) ? value : 0).ToArray();
        for (var i = 0; i < Math.Max(leftParts.Length, rightParts.Length); i++)
        {
            var l = i < leftParts.Length ? leftParts[i] : 0;
            var r = i < rightParts.Length ? rightParts[i] : 0;
            if (l != r)
            {
                return l.CompareTo(r);
            }
        }
        return 0;
    }
}
