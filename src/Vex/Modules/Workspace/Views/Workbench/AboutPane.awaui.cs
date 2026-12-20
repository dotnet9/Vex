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
    public Func<Func<Task<bool>>, Task>? InstallRequested { get; set; }
    private bool _downloading;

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
            UpdateCheckService.CurrentAssetTemplate);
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
        if (_downloading) return;
        _downloading = true;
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
            var expected = await UpdateCheckService.DownloadVerifiedAsync(url, file.Path, progress);
            Vm.SetStatus(T(VexL.UpdateDownloaded));
            var extension = Path.GetExtension(UpdateCheckService.CurrentAssetTemplate);
            if (extension.Length > 0 && Path.GetExtension(file.Path).Equals(extension, StringComparison.OrdinalIgnoreCase)
                && Root is not null && InstallRequested is { } request)
            {
                await request(() => RunInstallerAsync(file.Path, expected));
            }
        }
        catch (Exception error)
        {
            CodeWF.Toolkit.Logging.Logger.Warn($"[UpdateDownload] {error}", error);
            Vm.SetStatus(T(VexL.UpdateDownloadFailed));
        }
        finally
        {
            _downloading = false;
            _progressText!.Value = string.Empty;
        }
    }

    private async Task<bool> RunInstallerAsync(string installerPath, string expected)
    {
        if (!await UpdateCheckService.VerifySha256Async(installerPath, expected))
        {
            Vm.SetStatus(T(VexL.UpdateDownloadFailed));
            return false;
        }
        if (!OperatingSystem.IsWindows())
        {
            var opener = OperatingSystem.IsMacOS() ? "/usr/bin/open" : "xdg-open";
            using var process = System.Diagnostics.Process.Start(new System.Diagnostics.ProcessStartInfo(opener)
            {
                UseShellExecute = false,
                ArgumentList = { Path.GetFullPath(installerPath) }
            });
            if (process is null) throw new IOException(installerPath);
            await process.WaitForExitAsync();
            if (process.ExitCode != 0) Vm.SetStatus(T(VexL.UpdateDownloadFailed));
            return false;
        }
        Vm.SetStatus(T(VexL.UpdateInstallingHint));
        var result = await _installer.InstallAsync(installerPath);
        if (!result.ShouldExitApplication)
        {
            Vm.SetStatus(T(VexL.UpdateInstallerNotReady).Replace("{0}", installerPath));
            return false;
        }
        new Vex.Core.Services.UpdateResumeMarker().Write();
        Vm.SetStatus(T(VexL.UpdateInstallerReady));
        return true;
    }

    private string VersionText()
    {
        var version = Assembly.GetExecutingAssembly().GetName().Version;
        return version is null ? "dev" : $"{version.Major}.{version.Minor}.{version.Build}.{version.Revision}";
    }
}
