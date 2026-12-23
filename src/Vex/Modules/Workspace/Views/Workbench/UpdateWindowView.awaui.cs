using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Threading.Tasks;
using AwAUI;
using AwAUI.Platform;
using AwAUI.UI;
using Vex.Modules.Help.Services;
using Vex.Modules.Workspace.ViewModels;

namespace Vex.Modules.Workspace.Views.Workbench;

public sealed partial class UpdateWindowView
{
    private enum Phase
    {
        Idle,
        Checking,
        Current,
        Available,
        Downloading,
        Ready,
        Failed,
    }

    public WorkbenchViewModel Vm { get; set; } = null!;

    private readonly State<Phase> _phase = new(Phase.Idle);
    private readonly State<string> _progressText = new(string.Empty);
    private readonly State<double> _progressPercent = new(0);
    private readonly State<string> _latestVersion = new(string.Empty);
    private string? _downloadUrl;
    private string? _installerPath;
    private string _expectedSha = string.Empty;
    private bool _busy;
    private UpdateCheckService? _service;
    private readonly WindowsUpdateInstaller _installer = new();
    private (string Key, string TagText, string Title, IReadOnlyList<Vex.Core.Services.UpdateChangelogEntry> Entries)[] _groups = [];

    protected override void OnMount()
    {
        _service = new UpdateCheckService(
            UpdateCheckService.UpdateOwner,
            UpdateCheckService.UpdateRepository,
            UpdateCheckService.CurrentAssetTemplate);
        RebuildChangelog();
        _ = RunCheckAsync();
    }

    private string T(string key) => Vm.T(key);

    private void MinimizeWindow() => Vm.MinimizeUpdateWindow();

    private string CurrentVersion => Assembly.GetExecutingAssembly().GetName().Version is { } v
        ? $"{v.Major}.{v.Minor}.{v.Build}.{v.Revision}"
        : "0.0.0";

    private void RebuildChangelog()
    {
        var section = Vex.Core.Services.UpdateChangelog.Parse(
            Vex.Core.Services.UpdateChangelog.LoadInstalled(), _latestVersion.Value.Length > 0 ? _latestVersion.Value : Vm.UpdateVersionText);
        if (section is null)
        {
            _groups = [];
            return;
        }
        (string, string)[] titles =
        [
            ("new", T(Lang.TitleBar.UpdateGroupNew)),
            ("opt", T(Lang.TitleBar.UpdateGroupOpt)),
            ("fix", T(Lang.TitleBar.UpdateGroupFix)),
            ("rm", T(Lang.TitleBar.UpdateGroupRm)),
        ];
        var list = new List<(string, string, string, IReadOnlyList<Vex.Core.Services.UpdateChangelogEntry>)>();
        foreach (var (key, title) in titles)
        {
            var entries = new List<Vex.Core.Services.UpdateChangelogEntry>();
            foreach (var entry in section.Entries)
            {
                if (entry.Group == key) entries.Add(entry);
            }
            if (entries.Count > 0) list.Add((key, title, title, entries));
        }
        _groups = list.ToArray();
    }

    private string PhaseTitle() => _phase.Value switch
    {
        Phase.Checking => T(Lang.UpdateWindowView.UpdateCheck),
        Phase.Current => T(Lang.AboutPane.UpdateLatestFormat).Replace("{0}", _latestVersion.Value),
        Phase.Available => T(Lang.WorkbenchViewModel.UpdateAvailableFormat).Replace("{0}", _latestVersion.Value),
        Phase.Downloading => T(Lang.UpdateWindowView.UpdateDownloading),
        Phase.Ready => T(Lang.UpdateWindowView.UpdateReady),
        Phase.Failed => T(Lang.AboutPane.UpdateDownloadFailed),
        _ => T(Lang.UpdateWindowView.UpdateCheck),
    };

    private string PhaseDetail()
    {
        var detail = _phase.Value switch
        {
            Phase.Current => T(Lang.UpdateWindowView.UpdateUpToDateDetail),
            Phase.Available => T(Lang.UpdateWindowView.UpdateAvailableDetail),
            Phase.Downloading => T(Lang.UpdateWindowView.UpdateDownloadingDetail),
            Phase.Ready => T(Lang.UpdateWindowView.UpdateReadyDetail),
            Phase.Failed => T(Lang.UpdateWindowView.UpdateFailedDetail),
            _ => T(Lang.UpdateWindowView.UpdateCheckingDetail),
        };
        return FormattableString.Invariant($"{detail} · v{CurrentVersion}");
    }

    private string ProgressStyle() => FormattableString.Invariant($"width:{Math.Clamp(_progressPercent.Value, 0, 100):F0}%;");

    private string PrimaryLabel() => _phase.Value switch
    {
        Phase.Available => T(Lang.UpdateWindowView.UpdateDownload),
        Phase.Ready => T(Lang.UpdateWindowView.UpdateInstall),
        Phase.Failed => T(Lang.UpdateWindowView.UpdateRetry),
        _ => T(Lang.UpdateWindowView.UpdateCheck),
    };

    private void RunPrimary()
    {
        if (_busy) return;
        switch (_phase.Value)
        {
            case Phase.Available when _downloadUrl is not null:
                _ = RunDownloadAsync(_downloadUrl);
                break;
            case Phase.Ready when _installerPath is not null:
                _ = RunInstallAsync(_installerPath, _expectedSha);
                break;
            default:
                _ = RunCheckAsync();
                break;
        }
    }

    private void OpenRelease() =>
        Vex.Core.Shell.ShellOpenService.Open(
            _latestVersion.Value.Length > 0
                ? $"https://github.com/dotnet9/Vex/releases/tag/v{_latestVersion.Value}"
                : "https://github.com/dotnet9/Vex/releases");

    private async Task RunCheckAsync()
    {
        if (_service is null || _busy) return;
        _busy = true;
        _phase.Value = Phase.Checking;
        try
        {
            var result = await _service.CheckAsync(CurrentVersion);
            if (result.Error is not null)
            {
                _latestVersion.Value = string.Empty;
                _phase.Value = Phase.Failed;
            }
            else if (result.HasUpdate && result.MatchedAsset is not null)
            {
                _latestVersion.Value = result.LatestVersion;
                _downloadUrl = result.MatchedAsset.DownloadUrl;
                RebuildChangelog();
                _phase.Value = Phase.Available;
            }
            else
            {
                _latestVersion.Value = result.LatestVersion;
                _phase.Value = Phase.Current;
            }
        }
        catch (Exception error)
        {
            CodeWF.Toolkit.Logging.Logger.Warn($"[UpdateWindow] {error}", error);
            _phase.Value = Phase.Failed;
        }
        finally
        {
            _busy = false;
        }
    }

    private async Task RunDownloadAsync(string url)
    {
        var storage = Root?.Host?.Window.StorageProvider;
        if (storage is null)
        {
            _phase.Value = Phase.Failed;
            return;
        }
        _busy = true;
        try
        {
            var fileName = url.Split('/').Last();
            var file = await storage.SaveFileAsync(new FilePickerOptions
            {
                Title = T(Lang.UpdateWindowView.UpdateDownload),
                SuggestedFileName = fileName,
            });
            if (file is null)
            {
                return;
            }
            _phase.Value = Phase.Downloading;
            var ticks = 0;
            var progress = new Progress<DownloadProgressReport>(report =>
            {
                ticks++;
                var (percent, speed) = UpdateCheckService.FormatProgressParts(report);
                _progressPercent.Value = percent;
                _progressText.Value = Vm.T(Lang.AboutPane.UpdateProgressFormat, $"{percent:F0}% · {speed}");
                Vm.SetUpdateDownloadProgress(_progressText.Peek());
                if (ticks % 4 == 0) Vm.SetUpdateStatus(Vm.T(Lang.UpdateWindowView.UpdatePillDownloadingFormat, _latestVersion.Value) + " " + percent + "%", _downloadUrl, _latestVersion.Value);
            });
            _progressText.Value = Vm.T(Lang.AboutPane.UpdateProgressFormat, "0% · 0 B/s");
            _expectedSha = await UpdateCheckService.DownloadVerifiedAsync(url, file.Path, progress);
            _installerPath = file.Path;
            _phase.Value = Phase.Ready;
        }
        catch (Exception error)
        {
            CodeWF.Toolkit.Logging.Logger.Warn($"[UpdateWindow] {error}", error);
            _phase.Value = Phase.Failed;
        }
        finally
        {
            _busy = false;
        }
    }

    private async Task RunInstallAsync(string installerPath, string expected)
    {
        _busy = true;
        try
        {
            if (!await UpdateCheckService.VerifySha256Async(installerPath, expected))
            {
                _phase.Value = Phase.Failed;
                return;
            }
            if (!OperatingSystem.IsWindows())
            {
                var opener = OperatingSystem.IsMacOS() ? "/usr/bin/open" : "xdg-open";
                using var process = System.Diagnostics.Process.Start(new System.Diagnostics.ProcessStartInfo(opener)
                {
                    UseShellExecute = false,
                    ArgumentList = { Path.GetFullPath(installerPath) },
                });
                if (process is null) throw new IOException(installerPath);
                await process.WaitForExitAsync();
                return;
            }
            var result = await _installer.InstallAsync(installerPath);
            if (result.ShouldExitApplication)
            {
                new Vex.Core.Services.UpdateResumeMarker().Write();
                Vm.SetStatus(T(Lang.AboutPane.UpdateInstallerReady));
            }
            else
            {
                Vm.SetStatus(T(Lang.AboutPane.UpdateInstallerNotReady).Replace("{0}", installerPath));
            }
        }
        catch (Exception error)
        {
            CodeWF.Toolkit.Logging.Logger.Warn($"[UpdateWindow] {error}", error);
            _phase.Value = Phase.Failed;
        }
        finally
        {
            _busy = false;
        }
    }
}
