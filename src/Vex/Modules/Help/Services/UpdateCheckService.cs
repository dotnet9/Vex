using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Net.Http;
using System.Security.Cryptography;
using System.Runtime.InteropServices;
using CodeWF.Toolkit.Logging;
using System.Text.Json;
using System.Threading;
using System.Threading.Tasks;

namespace Vex.Modules.Help.Services;

public sealed record UpdateAssetInfo(string Name, string DownloadUrl, long Size);

public sealed record UpdateCheckResult(bool HasUpdate, string LatestVersion, string? CurrentVersion, UpdateAssetInfo? MatchedAsset, string? Error, bool RateLimited = false);

public sealed record DownloadProgressReport(long ReceivedBytes, long? TotalBytes, double BytesPerSecond);

public sealed class UpdateCheckService
{
    public const string UpdateOwner = "dotnet9";
    public const string UpdateRepository = "Vex";
    public const string UpdateAssetTemplate = "Vex-v{version}-win-x64-setup.exe";

    public static string CurrentAssetTemplate => AssetTemplateFor(RuntimeInformation.RuntimeIdentifier) ?? string.Empty;

    public static string? AssetTemplateFor(string rid) => rid switch
    {
        "win-x64" => UpdateAssetTemplate,
        "linux-x64" or "linux-arm64" => "Vex-v{version}-" + rid + ".deb",
        "osx-x64" or "osx-arm64" => "Vex-{version}-" + rid + ".dmg",
        _ => null
    };

    private readonly string _owner;
    private readonly string _repository;
    private readonly string _assetNameTemplate;
    private static readonly TimeSpan CacheLifetime = TimeSpan.FromMinutes(10);
    private static readonly object SharedGate = new();
    private static Task<UpdateCheckResult>? _sharedCheck;
    private static UpdateCheckResult? _sharedResult;
    private static DateTimeOffset _sharedAt;
    private static string _sharedVersion = string.Empty;

    public UpdateCheckService(string owner, string repository, string assetNameTemplate)
    {
        _owner = owner;
        _repository = repository;
        _assetNameTemplate = assetNameTemplate;
    }

    public static string LatestReleaseUrl => $"https://github.com/{UpdateOwner}/{UpdateRepository}/releases/latest";

    public static string ApiLatestUrl => $"https://api.github.com/repos/{UpdateOwner}/{UpdateRepository}/releases/latest";

    public static string ReleasePageUrl(string version) => $"https://github.com/{UpdateOwner}/{UpdateRepository}/releases/tag/v{version}";

    public static string? ParseLatestTagFromLocation(string? location)
    {
        if (string.IsNullOrWhiteSpace(location)) return null;
        if (!Uri.TryCreate(location, UriKind.Absolute, out var uri) &&
            !Uri.TryCreate("https://github.com" + (location.StartsWith('/') ? location : "/" + location), UriKind.Absolute, out uri)) return null;
        var segments = uri.AbsolutePath.Split('/', StringSplitOptions.RemoveEmptyEntries);
        return segments.Length >= 2 && segments[^2] == "tag" ? segments[^1].TrimStart('v', 'V') : null;
    }

    public Task<UpdateCheckResult?> TryReuseRecentCheckAsync(string currentVersion)
    {
        lock (SharedGate)
        {
            if (_sharedResult is { } result && _sharedVersion == currentVersion
                && DateTimeOffset.UtcNow - _sharedAt < CacheLifetime)
            {
                return Task.FromResult<UpdateCheckResult?>(result);
            }
        }
        return Task.FromResult<UpdateCheckResult?>(null);
    }

    private static HttpClient CreateClient(HttpMessageHandler? transport)
    {
        var client = transport is null ? new HttpClient() : new HttpClient(transport, disposeHandler: false);
        client.DefaultRequestHeaders.UserAgent.ParseAdd("Vex-Update-Check");
        return client;
    }

    private static HttpClient CreateNoRedirectClient(HttpMessageHandler? transport)
    {
        var client = transport is null
            ? new HttpClient(new SocketsHttpHandler { AllowAutoRedirect = false, PooledConnectionLifetime = TimeSpan.FromMinutes(2) })
            : new HttpClient(transport, disposeHandler: false);
        client.DefaultRequestHeaders.UserAgent.ParseAdd("Vex-Update-Check");
        return client;
    }

    private async Task<UpdateCheckResult?> CheckViaLatestRedirectAsync(string currentVersion, HttpMessageHandler? transport)
    {
        try
        {
            using var client = CreateNoRedirectClient(transport);
            using var request = new HttpRequestMessage(HttpMethod.Get, LatestReleaseUrl);
            using var response = await client.SendAsync(request);
            var location = response.StatusCode is System.Net.HttpStatusCode.Found or System.Net.HttpStatusCode.MovedPermanently
                or System.Net.HttpStatusCode.TemporaryRedirect or System.Net.HttpStatusCode.PermanentRedirect
                ? response.Headers.Location?.ToString() : null;
            var latest = ParseLatestTagFromLocation(location);
            if (latest is null || Version.TryParse(latest, out _) is false) return null;
            var hasUpdate = CompareVersions(latest, currentVersion) > 0;
            UpdateAssetInfo? matched = null;
            if (hasUpdate && _assetNameTemplate is { Length: > 0 })
            {
                var name = _assetNameTemplate.Replace("{version}", latest, StringComparison.Ordinal);
                matched = new UpdateAssetInfo(
                    name,
                    $"https://github.com/{UpdateOwner}/{UpdateRepository}/releases/download/v{latest}/{name}",
                    0);
            }
            return new UpdateCheckResult(hasUpdate, latest, currentVersion, matched, null);
        }
        catch (Exception exception) when (exception is HttpRequestException or TaskCanceledException or InvalidOperationException or UriFormatException)
        {
            Logger.Warn($"[Update.Check] redirect endpoint unavailable: {exception.Message}", exception);
            return null;
        }
    }

    public Task<UpdateCheckResult> CheckAsync(string currentVersion, bool force = false, HttpMessageHandler? transport = null)
    {
        if (transport is not null) return CheckUnsharedAsync(currentVersion, transport);
        lock (SharedGate)
        {
            if (!force && _sharedResult is { } cached && _sharedVersion == currentVersion
                && DateTimeOffset.UtcNow - _sharedAt < CacheLifetime)
            {
                return Task.FromResult(cached);
            }
            if (_sharedCheck is { } running && _sharedVersion == currentVersion)
            {
                return running;
            }
            var started = new TaskCompletionSource<UpdateCheckResult>(TaskCreationOptions.RunContinuationsAsynchronously);
            _sharedCheck = started.Task;
            _ = RunSharedCheckAsync(currentVersion, started);
            return started.Task;
        }
    }

    private static async Task RunSharedCheckAsync(string currentVersion, TaskCompletionSource<UpdateCheckResult> completion)
    {
        var result = await new UpdateCheckService(UpdateOwner, UpdateRepository, UpdateAssetTemplate)
            .CheckUnsharedAsync(currentVersion, SharedCheckTransport);
        lock (SharedGate)
        {
            _sharedResult = result.Error is null ? result : null;
            _sharedVersion = currentVersion;
            _sharedAt = DateTimeOffset.UtcNow;
            _sharedCheck = null;
        }
        completion.TrySetResult(result);
    }

    internal static HttpMessageHandler? SharedCheckTransport;

    internal static void ResetSharedCheckCache()
    {
        lock (SharedGate)
        {
            _sharedCheck = null;
            _sharedResult = null;
            _sharedVersion = string.Empty;
            _sharedAt = DateTimeOffset.MinValue;
        }
    }

    private async Task<UpdateCheckResult> CheckUnsharedAsync(string currentVersion, HttpMessageHandler? transport)
    {
        var redirect = await CheckViaLatestRedirectAsync(currentVersion, transport);
        if (redirect is not null) return redirect;
        try
        {
            using var client = CreateClient(transport);
            using var response = await client.GetAsync($"https://api.github.com/repos/{_owner}/{_repository}/releases/latest");
            if (!response.IsSuccessStatusCode)
            {
                return new UpdateCheckResult(false, string.Empty, currentVersion, null, "HTTP " + (int)response.StatusCode,
                    RateLimited: (int)response.StatusCode is 403 or 429);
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
                    if (_assetNameTemplate.Length > 0 && Version.TryParse(cleanLatest, out _)
                        && name == _assetNameTemplate.Replace("{version}", cleanLatest, StringComparison.Ordinal))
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
        catch (Exception exception) when (exception is HttpRequestException or TaskCanceledException or JsonException or KeyNotFoundException or InvalidOperationException)
        {
            Logger.Warn($"[Update.Check] {exception.Message}", exception);
            return new UpdateCheckResult(false, string.Empty, currentVersion, null, exception.Message);
        }
    }

    public static async Task<string> DownloadVerifiedAsync(string url, string destination,
        IProgress<DownloadProgressReport>? progress = null, HttpClient? transport = null, CancellationToken cancellationToken = default)
    {
        using var owned = transport is null ? new HttpClient() : null;
        if (owned is not null) owned.DefaultRequestHeaders.UserAgent.ParseAdd("Vex-Update-Check");
        var client = transport ?? owned!;
        var checksum = await client.GetStringAsync(url + ".sha256", cancellationToken);
        var fields = checksum.Split((char[]?)null, StringSplitOptions.RemoveEmptyEntries);
        var asset = Path.GetFileName(new Uri(url).LocalPath);
        if (fields.Length != 2 || fields[1].TrimStart('*') != asset || fields[0].Length != 64 || !fields[0].All(Uri.IsHexDigit))
            throw new InvalidDataException();
        var expected = fields[0];
        var temporary = destination + "." + Guid.NewGuid().ToString("N") + ".partial";
        try
        {
            await DownloadFileAsync(client, url, temporary, progress, cancellationToken);
            if (!await VerifySha256Async(temporary, expected)) throw new InvalidDataException();
            File.Move(temporary, destination, overwrite: true);
            return expected;
        }
        finally
        {
            if (File.Exists(temporary)) File.Delete(temporary);
        }
    }

    private static async Task DownloadFileAsync(HttpClient client, string url, string destination,
        IProgress<DownloadProgressReport>? progress, CancellationToken cancellationToken)
    {
        using var response = await client.GetAsync(url, HttpCompletionOption.ResponseHeadersRead, cancellationToken);
        response.EnsureSuccessStatusCode();
        var total = response.Content.Headers.ContentLength;
        var stopwatch = Stopwatch.StartNew();
        var received = 0L;
        var lastReportedMilliseconds = 0L;
        var buffer = new byte[81920];
        await using var source = await response.Content.ReadAsStreamAsync();
        await using var target = File.Create(destination);
        int read;
        while ((read = await source.ReadAsync(buffer, cancellationToken)) > 0)
        {
            await target.WriteAsync(buffer.AsMemory(0, read));
            received += read;
            if (progress is not null && stopwatch.ElapsedMilliseconds - lastReportedMilliseconds >= 250)
            {
                lastReportedMilliseconds = stopwatch.ElapsedMilliseconds;
                progress.Report(new DownloadProgressReport(
                    received, total, received / Math.Max(0.001, stopwatch.Elapsed.TotalSeconds)));
            }
        }
        if (received == 0 || total.HasValue && received != total) throw new InvalidDataException();
        progress?.Report(new DownloadProgressReport(
            received, total, received / Math.Max(0.001, stopwatch.Elapsed.TotalSeconds)));
    }

    public static (double Percent, string Speed) FormatProgressParts(DownloadProgressReport report)
    {
        var percent = report.TotalBytes is { } total && total > 0
            ? Math.Clamp((int)(report.ReceivedBytes * 100 / total), 0, 100) : 0;
        var speed = report.BytesPerSecond switch
        {
            >= 1048576 => string.Create(System.Globalization.CultureInfo.InvariantCulture, $"{report.BytesPerSecond / 1048576:0.0} MB/s"),
            >= 1024 => string.Create(System.Globalization.CultureInfo.InvariantCulture, $"{report.BytesPerSecond / 1024:0} KB/s"),
            _ => string.Create(System.Globalization.CultureInfo.InvariantCulture, $"{report.BytesPerSecond:0} B/s"),
        };
        return (percent, speed);
    }

    public static string FormatProgress(DownloadProgressReport report)
    {
        var (percent, speed) = FormatProgressParts(report);
        return percent + "%" + " · " + speed;
    }

    public static async Task<bool> VerifySha256Async(string filePath, string expectedSha256)
    {
        await using var stream = File.OpenRead(filePath);
        var hash = await SHA256.HashDataAsync(stream);
        var actual = Convert.ToHexString(hash).ToLowerInvariant();
        return string.Equals(actual, expectedSha256.ToLowerInvariant(), StringComparison.Ordinal);
    }

    public static bool AssetMatches(string assetNameTemplate, string assetName, string currentVersion)
    {
        var parts = assetNameTemplate.Split("{version}");
        if (parts.Length != 2 || !assetName.StartsWith(parts[0], StringComparison.Ordinal)
            || !assetName.EndsWith(parts[1], StringComparison.Ordinal)
            || assetName.Length <= parts[0].Length + parts[1].Length) return false;
        var version = assetName[parts[0].Length..^parts[1].Length];
        return Version.TryParse(version, out _) && CompareVersions(version, currentVersion) > 0;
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

    public static async Task<bool> LaunchInstallerAndAwaitWindowAsync(string installerPath, int timeoutMs = 20000)
    {
        var logPath = Path.Combine(
            Path.GetDirectoryName(installerPath) ?? ".", Path.GetFileName(installerPath) + ".install.log");
        var lines = new List<string>
        {
            "[install] " + DateTime.Now.ToString("yyyy-MM-dd HH:mm:ss") + " 启动 " + installerPath,
        };
        try
        {
            using var process = new Process
            {
                StartInfo = new ProcessStartInfo
                {
                    FileName = installerPath,
                    UseShellExecute = true,
                },
            };
            process.Start();
            lines.Add("[install] 已启动 pid=" + process.Id);
            var deadline = DateTime.UtcNow.AddMilliseconds(timeoutMs);
            while (DateTime.UtcNow < deadline)
            {
                await Task.Delay(250);
                process.Refresh();
                if (process.HasExited)
                {
                    lines.Add("[install] 安装器进程已退出 exit=" + process.ExitCode);
                    AppendLog(logPath, lines);
                    return false;
                }
                if (process.MainWindowHandle != 0)
                {
                    lines.Add("[install] 主窗口就绪 handle=" + process.MainWindowHandle);
                    AppendLog(logPath, lines);
                    return true;
                }
            }
            lines.Add("[install] 等待窗口超时 " + timeoutMs + "ms");
            AppendLog(logPath, lines);
            return false;
        }
        catch (Exception exception)
        {
            lines.Add("[install] 启动失败 " + exception.Message);
            AppendLog(logPath, lines);
            return false;
        }
    }

    private static void AppendLog(string logPath, List<string> lines)
    {
        try
        {
            var directory = Path.GetDirectoryName(logPath);
            if (!string.IsNullOrEmpty(directory))
            {
                Directory.CreateDirectory(directory);
            }
            File.AppendAllLines(logPath, lines);
        }
        catch (Exception error) when (error is IOException or UnauthorizedAccessException)
        {
            Logger.Warn($"[Update.Log] {error.Message}", error);
        }
    }
}
