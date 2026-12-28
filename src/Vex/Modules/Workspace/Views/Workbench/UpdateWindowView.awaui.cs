using System;
using System.Globalization;
using System.Linq;
using System.Reflection;
using System.Threading.Tasks;
using AwAUI.UI;
using Vex.Modules.Help.Services;
using Vex.Modules.Workspace.ViewModels;

namespace Vex.Modules.Workspace.Views.Workbench;

public sealed partial class UpdateWindowView
{
    public WorkbenchViewModel Vm { get; set; } = null!;

    public Action<string>? ToastRequested { get; set; }

    public Action? Closed { get; set; }

    private bool _busy;

    private sealed record UpdateAction(string Key, string Label, bool Primary, Action Run);

    private string T(string key) => Vm.T(key);

    private string CurrentVersion => Assembly.GetExecutingAssembly().GetName().Version is { } v
        ? $"{v.Major}.{v.Minor}.{v.Build}.{v.Revision}"
        : "0.0.0";

    protected override void OnMount()
    {
        Vm.Update.Changed += OnUpdateChanged;
        _ = Vm.Update.EnsureCheckedAsync();
    }

    protected override void OnUnmount() => Vm.Update.Changed -= OnUpdateChanged;

    private void OnUpdateChanged() => Invalidate();

    private UpdatePhase Phase => Vm.Update.Phase;

    private bool IsDownloading => Phase == UpdatePhase.Downloading;

    private void CloseOverlay()
    {
        if (Vm.Update.IsDownloading)
        {
            ToastRequested?.Invoke(T(Lang.UpdateWindowView.UpdateBackgroundToast));
        }
        Closed?.Invoke();
    }

    private string PhaseTitle() => Phase switch
    {
        UpdatePhase.Checking => T(Lang.UpdateWindowView.UpdateCheckingTitle),
        UpdatePhase.Current => T(Lang.UpdateWindowView.UpdateUpToDateTitle),
        UpdatePhase.Available => Vm.T(Lang.UpdateWindowView.UpdateAvailableTitle, Vm.Update.LatestVersion),
        UpdatePhase.Downloading => Vm.T(Lang.UpdateWindowView.UpdateDownloadingTitleFormat, Vm.Update.LatestVersion),
        UpdatePhase.Ready => T(Lang.UpdateWindowView.UpdateDownloadComplete),
        UpdatePhase.Installing => T(Lang.UpdateWindowView.UpdateLaunchingInstaller),
        UpdatePhase.Failed when Vm.Update.Failure == UpdateFailureKind.Check => T(Lang.UpdateWindowView.UpdateCheckFailedTitle),
        UpdatePhase.Failed => T(Lang.AboutPane.UpdateDownloadFailed),
        _ => T(Lang.UpdateWindowView.UpdateCheckingTitle),
    };

    private string PhaseSub() => Phase switch
    {
        UpdatePhase.Checking => T(Lang.UpdateWindowView.UpdateConnecting),
        UpdatePhase.Current => Vm.T(Lang.UpdateWindowView.UpdateCurrentVersion, Vm.Update.LatestVersion),
        UpdatePhase.Available => Vm.T(Lang.UpdateWindowView.UpdateCurrentVersionNote, CurrentVersion),
        UpdatePhase.Downloading => DownloadSub(),
        UpdatePhase.Ready => Vm.T(Lang.UpdateWindowView.UpdateReadyVerifiedFormat, Vm.Update.LatestVersion),
        UpdatePhase.Installing => T(Lang.AboutPane.UpdateInstallingHint),
        UpdatePhase.Failed when Vm.Update.RateLimited => T(Lang.UpdateWindowView.UpdateRateLimitedSub),
        _ => string.Empty,
    };

    private string DownloadSub()
    {
        var update = Vm.Update;
        if (update.TotalMegabytes > 0)
        {
            return update.EstimatedMinutes is { } minutes
                ? Vm.T(Lang.UpdateWindowView.UpdateDownloadSubFormat,
                    update.ReceivedMegabytes.ToString("0.0", CultureInfo.InvariantCulture),
                    update.TotalMegabytes.ToString("0.0", CultureInfo.InvariantCulture),
                    minutes.ToString("0.#", CultureInfo.InvariantCulture))
                : Vm.T(Lang.UpdateWindowView.UpdateDownloadSubBytesFormat,
                    update.ReceivedMegabytes.ToString("0.0", CultureInfo.InvariantCulture),
                    update.TotalMegabytes.ToString("0.0", CultureInfo.InvariantCulture));
        }
        return Vm.T(Lang.AboutPane.UpdateProgressFormat, $"{update.ProgressPercent}%");
    }

    private string ProgressStyle() => FormattableString.Invariant(
        $"transform:scaleX({Math.Clamp(Vm.Update.ProgressPercent, 0, 100) / 100.0:0.###};)");

    private string ProgressText() => $"{Math.Clamp(Vm.Update.ProgressPercent, 0, 100)}%";

    private UpdateAction[] Actions() => Phase switch
    {
        UpdatePhase.Checking or UpdatePhase.Installing => [],
        UpdatePhase.Current =>
        [
            new("check", T(Lang.UpdateWindowView.UpdateCheck), false, RetryCheck),
        ],
        UpdatePhase.Available =>
        [
            new("later", T(Lang.UpdateWindowView.UpdateLater), false, CloseOverlay),
            new("upgrade", T(Lang.UpdateWindowView.UpdateUpgradeNow), true, StartDownload),
        ],
        UpdatePhase.Downloading =>
        [
            new("cancel", T(Lang.WorkbenchView.Cancel), false, CancelDownload),
        ],
        UpdatePhase.Ready =>
        [
            new("later", T(Lang.UpdateWindowView.UpdateLater), false, CloseOverlay),
            new("install", T(Lang.UpdateWindowView.UpdateInstall), true, InstallNow),
        ],
        UpdatePhase.Failed =>
        [
            new("retry", T(Lang.UpdateWindowView.UpdateRetry), true, Retry),
        ],
        _ => [],
    };

    private void RetryCheck() => _ = CheckAsync();

    private async Task CheckAsync()
    {
        if (_busy) return;
        _busy = true;
        try
        {
            await Vm.Update.EnsureCheckedAsync(force: true);
        }
        finally
        {
            _busy = false;
        }
    }

    private void Retry()
    {
        if (Vm.Update.Failure == UpdateFailureKind.Check) RetryCheck();
        else StartDownload();
    }

    private void CancelDownload() => Vm.Update.CancelDownload();

    private void StartDownload() => _ = RunDownloadAsync();

    private async Task RunDownloadAsync()
    {
        if (_busy || Vm.Update.DownloadUrl is null) return;
        var storage = Root?.Host?.Window.StorageProvider;
        if (storage is null) return;
        _busy = true;
        try
        {
            var file = await storage.SaveFileAsync(new AwAUI.Platform.FilePickerOptions
            {
                Title = T(Lang.UpdateWindowView.UpdateDownload),
                SuggestedFileName = Vm.Update.DownloadUrl.Split('/').Last(),
            });
            if (file is null) return;
            await Vm.Update.StartDownloadAsync(file.Path);
        }
        catch (Exception error)
        {
            CodeWF.Toolkit.Logging.Logger.Warn($"[UpdateOverlay] {error}", error);
        }
        finally
        {
            _busy = false;
        }
    }

    private void InstallNow() => _ = RunInstallAsync();

    private async Task RunInstallAsync()
    {
        if (_busy) return;
        _busy = true;
        try
        {
            await Vm.Update.InstallAsync();
        }
        finally
        {
            _busy = false;
        }
    }

    private static string TagKey(string tag) => tag switch
    {
        "新增" => "new",
        "优化" => "opt",
        "修复" => "fix",
        "删除" => "remove",
        _ => string.Empty,
    };

    private string TagText(string tag) => tag switch
    {
        "新增" => T(Lang.ReleaseTags.UpdateTagNew),
        "优化" => T(Lang.ReleaseTags.UpdateTagOpt),
        "修复" => T(Lang.ReleaseTags.UpdateTagFix),
        "删除" => T(Lang.ReleaseTags.UpdateTagRemove),
        _ => tag,
    };
}
