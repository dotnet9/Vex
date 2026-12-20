using System;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Threading.Tasks;
using AwAUI.Mvvm;
using AwAUI.Platform;
using AwAUI.UI;
using Vex.Modules.Help.Services;
using Vex.Modules.Workspace.ViewModels;
using Vex.Services;

namespace Vex.Modules.Workspace.Views.Workbench;

public sealed partial class AboutPane
{
    public WorkbenchViewModel Vm { get; set; } = null!;

    public Action? Closed { get; set; }

    private State<string>? _updateStatus;
    private State<string?>? _downloadUrl;
    private State<string>? _progressText;
    private readonly WindowsUpdateInstaller _installer = new();
    private UpdateCheckService? _updateService;
    private string _currentVersion = "0.0.0";

    protected override void OnMount()
    {
        _currentVersion = Assembly.GetExecutingAssembly().GetName().Version is { } v
            ? $"{v.Major}.{v.Minor}.{v.Build}.{v.Revision}"
            : "0.0.0";
        _updateService = new UpdateCheckService(
            UpdateCheckService.UpdateOwner,
            UpdateCheckService.UpdateRepository,
            UpdateCheckService.UpdateAssetTemplate);
        _updateStatus = new State<string>(Vm.UpdateStatusText);
        _downloadUrl = new State<string?>(Vm.UpdateDownloadUrl);
        _progressText = new State<string>(string.Empty);
        Vm.PropertyChanged += OnUpdateChanged;
        Invalidate();
    }

    protected override void OnUnmount() => Vm.PropertyChanged -= OnUpdateChanged;

    private void OnUpdateChanged(object? sender, System.ComponentModel.PropertyChangedEventArgs e)
    {
        if (e.PropertyName == nameof(WorkbenchViewModel.UpdateStatusText))
        {
            _updateStatus!.Value = Vm.UpdateStatusText;
            _downloadUrl!.Value = Vm.UpdateDownloadUrl;
        }
    }

    private string T(string key) => Vm.T(key);

    private void OpenRelease() => OpenUrl($"https://github.com/dotnet9/Vex/releases/tag/v{VersionText()}");

    private void OpenRepository() => OpenUrl("https://github.com/dotnet9/Vex");

    private void OpenFeedback() => OpenUrl("https://github.com/dotnet9/Vex/issues");

    private void OpenUrl(string url)
    {
        try
        {
            System.Diagnostics.Process.Start(new System.Diagnostics.ProcessStartInfo(url) { UseShellExecute = true });
        }
        catch (Exception error)
        {
            CodeWF.Toolkit.Logging.Logger.Warn($"[About] {error}", error);
        }
    }

    private string CompileTimeText()
    {
        var location = Assembly.GetExecutingAssembly().Location;
        return location.Length > 0 ? File.GetLastWriteTime(location).ToString("yyyy-MM-dd HH:mm") : string.Empty;
    }

    private async Task CheckUpdateAsync()
    {
        if (_updateService is null)
        {
            return;
        }
        var result = await _updateService.CheckAsync(_currentVersion);
        if (result.Error is not null)
        {
            Vm.SetUpdateStatus(T(VexL.UpdateError).Replace("{0}", result.Error), null, string.Empty);
        }
        else if (result.HasUpdate is false)
        {
            Vm.SetUpdateStatus(T(VexL.UpdateLatestFormat).Replace("{0}", result.LatestVersion), null, result.LatestVersion);
        }
        else if (result.MatchedAsset is null)
        {
            Vm.SetUpdateStatus(T(VexL.UpdateNoAsset), null, result.LatestVersion);
        }
        else
        {
            Vm.SetUpdateStatus(
                T(VexL.UpdateAvailableFormat).Replace("{0}", result.LatestVersion),
                result.MatchedAsset.DownloadUrl,
                result.LatestVersion);
        }
    }

    private async Task DownloadAsync(string url)
    {
        try
        {
            var storage = Root?.Host?.Window.StorageProvider;
            if (storage is null)
            {
                return;
            }
            var fileName = url.Split('/').Last();
            var file = await storage.SaveFileAsync(new FilePickerOptions
            {
                Title = T(VexL.UpdateDownload),
                SuggestedFileName = fileName,
            });
            if (file is null)
            {
                return;
            }
            var progress = new Progress<DownloadProgressReport>(report =>
            {
                _progressText!.Value = Vm.T(VexL.UpdateProgressFormat, UpdateCheckService.FormatProgress(report));
            });
            _progressText!.Value = Vm.T(VexL.UpdateProgressFormat, "0% · 0 B/s");
            await UpdateCheckService.DownloadFileAsync(url, file.Path, progress);
            _progressText.Value = string.Empty;
            var expected = await UpdateCheckService.TryFetchSha256Async(url);
            if (expected is not null)
            {
                if (await UpdateCheckService.VerifySha256Async(file.Path, expected) is false)
                {
                    File.Delete(file.Path);
                    Vm.SetStatus(T(VexL.UpdateDownloadFailed));
                    return;
                }
            }
            Vm.SetStatus(T(VexL.UpdateDownloaded));
            if (file.Path.EndsWith(".exe", StringComparison.OrdinalIgnoreCase))
            {
                await RunInstallerAsync(file.Path);
            }
        }
        catch (Exception error)
        {
            CodeWF.Toolkit.Logging.Logger.Warn($"[UpdateDownload] {error}", error);
            Vm.SetStatus(T(VexL.UpdateDownloadFailed));
        }
    }

    private async Task RunInstallerAsync(string installerPath)
    {
        Vm.SetStatus(T(VexL.UpdateInstallingHint));
        new Vex.Core.Services.UpdateResumeMarker().Write();
        var result = await _installer.InstallAsync(installerPath);
        if (result.Kind == UpdateInstallKind.Launched)
        {
            Vm.SetStatus(T(VexL.UpdateInstallerReady));
            await Task.Delay(1200);
            Root?.Host?.Window.Close();
        }
        else
        {
            Vm.SetStatus(T(VexL.UpdateInstallerNotReady).Replace("{0}", installerPath));
        }
    }

    private string VersionText()
    {
        var version = Assembly.GetExecutingAssembly().GetName().Version;
        return version is null ? "dev" : $"{version.Major}.{version.Minor}.{version.Build}.{version.Revision}";
    }
}
