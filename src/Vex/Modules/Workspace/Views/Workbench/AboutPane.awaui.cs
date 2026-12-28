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
        ThirdPartyItems = ThirdPartySources
            .Select(item => (Name: item.Name.StartsWith("Lang.", StringComparison.Ordinal) ? Vm.T(item.Name) : item.Name, item.License, item.Url))
            .ToArray();
        _currentVersion = Assembly.GetExecutingAssembly().GetName().Version is { } v
            ? $"{v.Major}.{v.Minor}.{v.Build}.{v.Revision}"
            : "0.0.0";
        _updateService = new UpdateCheckService(
            UpdateCheckService.UpdateOwner,
            UpdateCheckService.UpdateRepository,
            UpdateCheckService.CurrentAssetTemplate);
        _updateStatus = new State<string>(Vm.UpdateStatusText);
        if (_updateStatus.Value.Length == 0) _ = CheckUpdateAsync();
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

    private void OpenWebsite() => OpenUrl("https://vex.codewf.com/");

    private void OpenUrl(string url)
    {
        Vex.Core.Shell.ShellOpenService.Open(url);
    }

    private readonly State<bool> _licensesVisible = new(false);

    private static readonly (string Name, string License, string Url)[] ThirdPartySources =
    [
        (Lang.AboutPane.AboutComponentAwAui, string.Empty, "https://www.nuget.org/packages/AwAUI"),
        (Lang.AboutPane.AboutComponentArc, string.Empty, "https://www.nuget.org/packages/AwAUI.Arc.Markdown"),
        ("Mermaider", string.Empty, "https://www.nuget.org/packages/Mermaider"),
        ("CSharpMath", string.Empty, "https://github.com/verybadcat/CSharpMath"),
        ("SkiaSharp", string.Empty, "https://github.com/mono/SkiaSharp"),
        ("LibGit2Sharp", string.Empty, "https://github.com/libgit2/libgit2sharp"),
        ("PdfPig", string.Empty, "https://github.com/UglyToad/PdfPig"),
        ("ReverseMarkdown", string.Empty, "https://github.com/mysticmind/reversemarkdown-net"),
        ("Microsoft.Extensions.DependencyInjection", string.Empty, "https://www.nuget.org/packages/Microsoft.Extensions.DependencyInjection"),
        ("CodeWF.Toolkit（Core / EventBus / Files / Lang / Logging）", string.Empty, "https://www.nuget.org/packages/CodeWF.Toolkit.Core"),
        ("Material Icon Theme", "MIT", "https://github.com/material-extensions/vscode-material-icon-theme"),
        ("Cascadia Code", "OFL", "https://github.com/microsoft/cascadia-code"),
        ("VC-LTL", "MIT", "https://github.com/Chuyu-Team/VC-LTL"),
        ("YY-Thunks", "MIT", "https://github.com/Chuyu-Team/YY-Thunks"),
    ];

    private (string Name, string License, string Url)[] ThirdPartyItems { get; set; } = [];

    private void ShowLicenses() => _licensesVisible.Value = true;

    private void CloseLicenses() => _licensesVisible.Value = false;

    private async Task CheckUpdateAsync()
    {
        if (_updateService is null)
        {
            return;
        }
        var result = await _updateService.CheckAsync(_currentVersion);
        if (result.Error is not null)
        {
            Vm.SetUpdateStatus(T(Lang.AboutPane.UpdateError).Replace("{0}", result.Error), null, string.Empty);
        }
        else if (result.HasUpdate is false)
        {
            Vm.SetUpdateStatus(T(Lang.AboutPane.UpdateLatestFormat).Replace("{0}", result.LatestVersion), null, result.LatestVersion);
        }
        else if (result.MatchedAsset is null)
        {
            Vm.SetUpdateStatus(T(Lang.AboutPane.UpdateNoAsset), null, result.LatestVersion);
        }
        else
        {
            Vm.SetUpdateStatus(
                T(Lang.WorkbenchViewModel.UpdateAvailableFormat).Replace("{0}", result.LatestVersion),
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
                Title = T(Lang.UpdateWindowView.UpdateDownload),
                SuggestedFileName = fileName,
            });
            if (file is null)
            {
                return;
            }
            var progress = new Progress<DownloadProgressReport>(report =>
            {
                _progressText!.Value = Vm.T(Lang.AboutPane.UpdateProgressFormat, UpdateCheckService.FormatProgress(report));
            });
            _progressText!.Value = Vm.T(Lang.AboutPane.UpdateProgressFormat, "0% · 0 B/s");
            var expected = await UpdateCheckService.DownloadVerifiedAsync(url, file.Path, progress);
            Vm.SetStatus(T(Lang.AboutPane.UpdateDownloaded));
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
            Vm.SetStatus(T(Lang.AboutPane.UpdateDownloadFailed));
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
            Vm.SetStatus(T(Lang.AboutPane.UpdateDownloadFailed));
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
            if (process.ExitCode != 0) Vm.SetStatus(T(Lang.AboutPane.UpdateDownloadFailed));
            return false;
        }
        Vm.SetStatus(T(Lang.AboutPane.UpdateInstallingHint));
        var result = await _installer.InstallAsync(installerPath);
        if (!result.ShouldExitApplication)
        {
            Vm.SetStatus(T(Lang.AboutPane.UpdateInstallerNotReady).Replace("{0}", installerPath));
            return false;
        }
        new Vex.Core.Services.UpdateResumeMarker().Write();
        Vm.SetStatus(T(Lang.AboutPane.UpdateInstallerReady));
        return true;
    }

    private string VersionText()
    {
        var version = Assembly.GetExecutingAssembly().GetName().Version;
        return version is null ? "dev" : $"{version.Major}.{version.Minor}.{version.Build}.{version.Revision}";
    }
}
