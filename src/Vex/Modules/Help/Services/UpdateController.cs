using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Net.Http;
using System.Text.RegularExpressions;
using System.Threading;
using System.Threading.Tasks;
using CodeWF.Toolkit.Logging;

namespace Vex.Modules.Help.Services;

public enum UpdatePhase
{
    Idle,
    Checking,
    Current,
    Available,
    Downloading,
    Ready,
    Installing,
    Failed,
}

public enum UpdateFailureKind
{
    None,
    Check,
    Download,
}

public sealed record UpdateReleaseEntry(string Tag, string Label, string Text);

public sealed record UpdateReleaseSection(string Version, string Date, IReadOnlyList<UpdateReleaseEntry> Entries);

public sealed class UpdateController
{
    private readonly string _currentVersion;
    private readonly string? _assetTemplate;
    private readonly UpdateCheckService _service;
    private readonly SynchronizationContext? _uiContext;
    private CancellationTokenSource? _downloadCts;
    private Task? _downloadTask;
    private Task? _checkTask;
    private int _downloadId;

    public UpdateController(string currentVersion, string assetTemplate)
    {
        _currentVersion = currentVersion;
        _assetTemplate = string.IsNullOrWhiteSpace(assetTemplate) ? null : assetTemplate;
        _service = new UpdateCheckService(
            UpdateCheckService.UpdateOwner,
            UpdateCheckService.UpdateRepository,
            UpdateCheckService.UpdateAssetTemplate);
        _uiContext = SynchronizationContext.Current;
    }

    public string? ChangelogLanguage { get; set; }

    public IReadOnlyDictionary<string, string> ChangelogMarkers { get; set; } = new Dictionary<string, string>();

    public UpdatePhase Phase { get; private set; } = UpdatePhase.Idle;

    public UpdateFailureKind Failure { get; private set; } = UpdateFailureKind.None;

    public bool RateLimited { get; private set; }

    public string LatestVersion { get; private set; } = string.Empty;

    public string? DownloadUrl { get; private set; }

    public string? InstallerPath { get; private set; }

    public string ExpectedSha256 { get; private set; } = string.Empty;

    public int ProgressPercent { get; private set; }

    public double ReceivedMegabytes { get; private set; }

    public double TotalMegabytes { get; private set; }

    public double? EstimatedMinutes { get; private set; }

    public IReadOnlyList<UpdateReleaseSection> NewerReleases { get; private set; } = [];

    public bool IsDownloading => Phase == UpdatePhase.Downloading;

    public bool IsChecking => Phase == UpdatePhase.Checking;

    public bool CanStartDownload => Phase == UpdatePhase.Available && DownloadUrl is not null;

    public event Action? Changed;

    private readonly object _changedGate = new();

    private void RaiseChanged()
    {
        var context = _uiContext;
        if (context is null || SynchronizationContext.Current == context)
        {
            lock (_changedGate)
            {
                Changed?.Invoke();
            }
        }
        else
        {
            context.Post(_ =>
            {
                lock (_changedGate)
                {
                    Changed?.Invoke();
                }
            }, null);
        }
    }

    public async Task EnsureCheckedAsync(bool force = false)
    {
        if (Phase is UpdatePhase.Downloading or UpdatePhase.Ready or UpdatePhase.Installing) return;
        if (Phase == UpdatePhase.Checking && _checkTask is { } running)
        {
            await running;
            return;
        }
        if (!force && await _service.TryReuseRecentCheckAsync(_currentVersion) is { } cached)
        {
            ApplyCheckResult(cached);
            return;
        }
        Phase = UpdatePhase.Checking;
        RaiseChanged();
        _checkTask = RunCheckAsync(force);
        await _checkTask;
    }

    private async Task RunCheckAsync(bool force)
    {
        try
        {
            var result = await _service.CheckAsync(_currentVersion, force);
            ApplyCheckResult(result);
        }
        catch (Exception error)
        {
            CodeWF.Toolkit.Logging.Logger.Warn($"[Update.Controller] {error}", error);
            Phase = UpdatePhase.Failed;
            Failure = UpdateFailureKind.Check;
            RaiseChanged();
        }
    }

    private void ApplyCheckResult(UpdateCheckResult result)
    {
        if (result.Error is not null)
        {
            Phase = UpdatePhase.Failed;
            Failure = UpdateFailureKind.Check;
            RateLimited = result.RateLimited;
            LatestVersion = string.Empty;
            DownloadUrl = null;
            NewerReleases = [];
        }
        else if (result.HasUpdate)
        {
            Phase = UpdatePhase.Available;
            Failure = UpdateFailureKind.None;
            RateLimited = false;
            LatestVersion = result.LatestVersion;
            DownloadUrl = result.MatchedAsset?.DownloadUrl;
            NewerReleases = ParseNewerReleases(
                Vex.Core.Services.UpdateChangelog.LoadInstalled(ChangelogLanguage),
                _currentVersion,
                ChangelogMarkers);
        }
        else
        {
            Phase = UpdatePhase.Current;
            Failure = UpdateFailureKind.None;
            RateLimited = false;
            LatestVersion = result.LatestVersion;
            DownloadUrl = null;
            NewerReleases = [];
        }
        RaiseChanged();
    }

    public async Task<bool> StartDownloadAsync(string destination, IProgress<DownloadProgressReport>? progress = null, HttpClient? transport = null)
    {
        if (DownloadUrl is null) return false;
        _downloadId++;
        var id = _downloadId;
        _downloadCts?.Dispose();
        _downloadCts = new CancellationTokenSource();
        var token = _downloadCts.Token;
        Phase = UpdatePhase.Downloading;
        Failure = UpdateFailureKind.None;
        ProgressPercent = 0;
        ReceivedMegabytes = 0;
        TotalMegabytes = 0;
        EstimatedMinutes = null;
        RaiseChanged();
        var download = RunDownloadAsync(id, DownloadUrl, destination, progress, transport, token);
        _downloadTask = download;
        try
        {
            return await download;
        }
        catch (OperationCanceledException)
        {
            return false;
        }
    }

    public string? UpdatesDirectory { get; set; }

    public Task<bool> StartDefaultDownloadAsync(IProgress<DownloadProgressReport>? progress = null, HttpClient? transport = null)
        => StartDownloadAsync(ResolveSetupDestination(), progress, transport);

    public string ResolveSetupDestination()
    {
        var root = UpdatesDirectory ?? Path.Combine(
            Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "Vex", "updates");
        return ResolveSetupDestination(DownloadUrl, _currentVersion, root);
    }

    public static string ResolveSetupDestination(string? downloadUrl, string currentVersion, string rootDirectory)
    {
        Directory.CreateDirectory(rootDirectory);
        var fileName = downloadUrl?.Split('/').Last() ?? $"Vex-v{currentVersion}-win-x64-setup.exe";
        PruneStaleInstallers(rootDirectory, fileName);
        return Path.Combine(rootDirectory, fileName);
    }

    private static void PruneStaleInstallers(string directory, string keep)
    {
        try
        {
            foreach (var file in Directory.EnumerateFiles(directory))
            {
                var name = Path.GetFileName(file);
                var stale = name.EndsWith(".partial", StringComparison.OrdinalIgnoreCase)
                    || (name.StartsWith("Vex-v", StringComparison.Ordinal)
                        && name.EndsWith("-setup.exe", StringComparison.Ordinal)
                        && !string.Equals(name, keep, StringComparison.OrdinalIgnoreCase));
                if (!stale) continue;
                File.Delete(file);
            }
        }
        catch (Exception error)
        {
            CodeWF.Toolkit.Logging.Logger.Warn($"[Update.Controller] prune: {error.Message}", error);
        }
    }

    private sealed class InlineProgress(Action<DownloadProgressReport> handler) : IProgress<DownloadProgressReport>
    {
        public void Report(DownloadProgressReport value) => handler(value);
    }

    private async Task<bool> RunDownloadAsync(int id, string url, string destination,
        IProgress<DownloadProgressReport>? progress, HttpClient? transport, CancellationToken token)
    {
        try
        {
            var reported = new InlineProgress(report =>
            {
                var total = report.TotalBytes;
                ProgressPercent = total is > 0 ? Math.Clamp((int)(report.ReceivedBytes * 100 / total.Value), 0, 100) : 0;
                ReceivedMegabytes = report.ReceivedBytes / 1048576.0;
                TotalMegabytes = (total ?? 0) / 1048576.0;
                EstimatedMinutes = report.BytesPerSecond > 0 && total is > 0
                    ? Math.Max(1, Math.Round(Math.Max(0, total.Value - report.ReceivedBytes) / report.BytesPerSecond / 60, 1))
                    : null;
                RaiseChanged();
                progress?.Report(report);
            });
            ExpectedSha256 = await UpdateCheckService.DownloadVerifiedAsync(url, destination, reported, transport, token)
                .WaitAsync(token);
            if (id != _downloadId) return false;
            InstallerPath = destination;
            Phase = UpdatePhase.Ready;
            RaiseChanged();
            return true;
        }
        catch (OperationCanceledException)
        {
            if (id == _downloadId)
            {
                Phase = UpdatePhase.Available;
                ProgressPercent = 0;
                EstimatedMinutes = null;
                RaiseChanged();
            }
            return false;
        }
        catch (Exception error)
        {
            CodeWF.Toolkit.Logging.Logger.Warn($"[Update.Controller] {error}", error);
            if (id != _downloadId) return false;
            Phase = UpdatePhase.Failed;
            Failure = UpdateFailureKind.Download;
            EstimatedMinutes = null;
            RaiseChanged();
            return false;
        }
    }

    public void CancelDownload()
    {
        using var cts = _downloadCts;
        _downloadCts = null;
        try { cts?.Cancel(); }
        catch (Exception error)
        {
            CodeWF.Toolkit.Logging.Logger.Warn($"[Update.Controller] cancel: {error.Message}", error);
        }
    }

    public async Task<bool> InstallAsync()
    {
        if (InstallerPath is null) return false;
        Phase = UpdatePhase.Installing;
        RaiseChanged();
        try
        {
            if (!await UpdateCheckService.VerifySha256Async(InstallerPath, ExpectedSha256))
            {
                Phase = UpdatePhase.Failed;
                Failure = UpdateFailureKind.Download;
                RaiseChanged();
                return false;
            }
            if (!OperatingSystem.IsWindows())
            {
                var opener = OperatingSystem.IsMacOS() ? "/usr/bin/open" : "xdg-open";
                using var process = System.Diagnostics.Process.Start(new System.Diagnostics.ProcessStartInfo(opener)
                {
                    UseShellExecute = false,
                    ArgumentList = { Path.GetFullPath(InstallerPath) },
                });
                if (process is null) throw new IOException(InstallerPath);
                await process.WaitForExitAsync();
                return false;
            }
            var result = await new WindowsUpdateInstaller().InstallAsync(InstallerPath);
            if (result.ShouldExitApplication)
            {
                new Vex.Core.Services.UpdateResumeMarker().Write();
                return true;
            }
            Phase = UpdatePhase.Ready;
            RaiseChanged();
            return false;
        }
        catch (Exception error)
        {
            CodeWF.Toolkit.Logging.Logger.Warn($"[Update.Controller] {error}", error);
            Phase = UpdatePhase.Failed;
            Failure = UpdateFailureKind.Download;
            RaiseChanged();
            return false;
        }
    }

    public static IReadOnlyList<UpdateReleaseSection> ParseNewerReleases(string? changelog, string currentVersion, IReadOnlyDictionary<string, string> markers)
    {
        var sections = new List<UpdateReleaseSection>();
        if (string.IsNullOrWhiteSpace(changelog) || string.IsNullOrWhiteSpace(currentVersion)) return sections;
        changelog = changelog.Replace("\r\n", "\n");
        var pattern = new Regex(
            @"\n## V(?<version>\d+(?:\.\d+)+)（(?<date>[^）\n]+)）\n(?<body>[\s\S]*?)(?=\n## V\d+(?:\.\d+)+（|$)",
            RegexOptions.Compiled);
        var entryPattern = new Regex(
            @"^- (?:[^\[]*)\[(?<tag>" + string.Join("|", markers.Keys.Select(Regex.Escape)) + @")\]-(?<text>.*)$",
            RegexOptions.Compiled);
        foreach (Match match in pattern.Matches("\n" + changelog))
        {
            var version = match.Groups["version"].Value;
            if (UpdateCheckService.CompareVersions(version, currentVersion) <= 0) continue;
            var entries = new List<UpdateReleaseEntry>();
            foreach (var raw in match.Groups["body"].Value.Split(["\r\n", "\n"], StringSplitOptions.None))
            {
                var line = raw.Trim();
                if (line.Length == 0) continue;
                var entry = entryPattern.Match(line);
                entries.Add(entry.Success
                    ? new UpdateReleaseEntry(markers[entry.Groups["tag"].Value], entry.Groups["tag"].Value, entry.Groups["text"].Value.Trim())
                    : new UpdateReleaseEntry(string.Empty, string.Empty, line.StartsWith("- ", StringComparison.Ordinal) ? line[2..].Trim() : line));
            }
            sections.Add(new UpdateReleaseSection(version, match.Groups["date"].Value.Trim(), entries));
        }
        return sections.OrderByDescending(section => UpdateCheckService.CompareVersions(section.Version, "0")).ToList();
    }
}
