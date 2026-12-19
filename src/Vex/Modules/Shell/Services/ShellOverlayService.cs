using Avalonia.Controls;
using Ursa.Controls;
using Vex.Modules.Shell.ViewModels;
using Vex.Modules.Shell.Views;
using Vex.Modules.Mcp.Services;
using Vex.Core.Services;
using CodeWF.Toolkit.Core.UpdateChecking;
using Avalonia;
using Avalonia.Controls.ApplicationLifetimes;
using System.Diagnostics;
using Microsoft.Extensions.DependencyInjection;

namespace Vex.Modules.Shell.Services;

public sealed class ShellOverlayService(IUpdateService updates, IAppLocalizer localizer, IDocumentWindowLauncher windows, IShellToastPublisher toasts, IServiceProvider provider) : IShellOverlayService, IDisposable
{
    public Task<DocumentReviewChoice> ShowDocumentReviewAsync(ShellDocumentReviewModel model)
    {
        var window = (Application.Current?.ApplicationLifetime as IClassicDesktopStyleApplicationLifetime)?.MainWindow;
        if (window is not null) { model.MaximumWidth = Math.Max(300, window.Bounds.Width - 48); model.MaximumHeight = Math.Max(250, window.Bounds.Height - 100); }
        return OverlayDialog.ShowCustomAsync<DocumentReviewChoice>(new ShellDocumentReviewView(), model, options: CreateOptions());
    }
    public Task<Vex.Modules.Workspace.Services.TableDimensions?> ShowInsertTableAsync() =>
        OverlayDialog.ShowCustomAsync<Vex.Modules.Workspace.Services.TableDimensions>(
            new ShellInsertTableOverlayView(), new ShellInsertTableModel(), options: CreateOptions());

        private static OverlayDialogOptions CreateOptions(bool fullScreen = false) => new()
    {
        FullScreen = fullScreen,
        CanLightDismiss = true,
        CanDragMove = false,
        CanResize = false,
        IsCloseButtonVisible = false
    };

    public async Task<bool> ConfirmDeleteAsync(string confirmationText, string warningText, string deletePath)
    {
        var model = new ShellDeleteConfirmationModel(confirmationText, warningText, deletePath);
        var confirmed = await OverlayDialog.ShowCustomAsync<bool>(
            new ShellDeleteConfirmationOverlayView(),
            model,
            options: CreateOptions());
        return confirmed;
    }

    public Task<bool> ConfirmOpenLinkAsync(string url) =>
        OverlayDialog.ShowCustomAsync<bool>(
            new ShellLinkConfirmationOverlayView(),
            new ShellLinkConfirmationModel(localizer.Get(VexL.LinkConfirmText), url),
            options: CreateOptions());



    public async Task ShowAboutAsync()
    {
        using var model = new ShellAboutViewModel(localizer, OpenUrl);
        await ShowAsync(new ShellAboutOverlayView(), model);
        if (model.WantsUpdates) await ShowUpdatesAsync();
        else if (model.WantsChangelog)
        {
            windows.Open(BundledDocuments.GetPath("更新日志.md"));
        }
    }

    private ShellUpdateViewModel? _updateModel;
    private ShellUpdateWindow? _updateWindow;

        public ShellUpdateViewModel UpdateSession => _updateModel ??= CreateUpdateSession();

        public ShellUpdateWindow? UpdateWindow => _updateWindow;

    private ShellUpdateViewModel CreateUpdateSession()
    {
        var model = new ShellUpdateViewModel(updates, localizer, OpenUrl,
            () => (Application.Current?.ApplicationLifetime as IClassicDesktopStyleApplicationLifetime)?.TryShutdown(), toasts);
        
        model.RestoreWindowRequested += (_, _) => _ = ShowUpdatesAsync();
        model.OpenChangelogRequested += (_, _) =>
        {
            try { windows.Open(BundledDocuments.GetPath("更新日志.md")); }
            catch {  }
        };
        return model;
    }

    public void StartUpdateWatch() => _ = UpdateSession.RunStartupCheckAsync();

    
    
    public Task ShowUpdatesAsync()
    {
        var model = UpdateSession;
        if (_updateWindow is null)
        {
            _updateWindow = new ShellUpdateWindow(model, localizer, toasts);
            _updateWindow.Closed += (_, _) => _updateWindow = null;
        }
        if (_updateWindow.Owner is null)
        {
            var owner = (Application.Current?.ApplicationLifetime as IClassicDesktopStyleApplicationLifetime)?.MainWindow;
            if (owner is not null) _updateWindow.AttachOwner(owner);
        }
        if (_updateWindow.WindowState == WindowState.Minimized) _updateWindow.WindowState = WindowState.Normal;
        _updateWindow.Show();
        _updateWindow.Activate();
        _ = model.EnsureCheckedAsync();
        return Task.CompletedTask;
    }

    private static void OpenUrl(string url) => Process.Start(new ProcessStartInfo(url) { UseShellExecute = true });
    public void Dispose()
    {
        _updateWindow?.Close();
        _updateModel?.Dispose();
    }

    public Task ShowPreferencesAsync(ShellPreferencesViewModel viewModel, string category = "general") =>
        ShowAsync(new ShellPreferencesOverlayView(viewModel, localizer, category), viewModel);

    public Task ShowMcpSettingsAsync(McpSettingsViewModel viewModel) =>
        ShowAsync(new McpSettingsOverlayView(), viewModel);

    public Task ShowTemplateCenterAsync(Vex.Modules.Templates.ViewModels.TemplateViewMode initialMode = Vex.Modules.Templates.ViewModels.TemplateViewMode.Picker, string? initialSourceFile = null)
    {
        
        var model = new Vex.Modules.Templates.ViewModels.TemplateCenterViewModel(
            provider.GetRequiredService<Vex.Modules.Templates.Services.TemplateCatalog>(),
            localizer,
            new Vex.Modules.Templates.Services.MainWindowTemplateTarget(provider.GetRequiredService<MainWindowViewModel>()),
            path => provider.GetRequiredService<ShellDialogsViewModel>().ShowDeleteConfirmationAsync(path),
            toasts, initialMode);
        return ShowAsync(new Vex.Modules.Templates.Views.TemplateCenterOverlayView(), model);
    }

    public Task ShowTemplateSaveAsync(string? sourceFilePath = null) => ShowTemplateCenterAsync(Vex.Modules.Templates.ViewModels.TemplateViewMode.SaveForm, sourceFilePath);

    public Task ShowMcpAuditAsync(IMcpOperationAuditService auditService, string title, string refreshText, string emptyText) =>
        ShowAsync(new McpAuditOverlayView(auditService, title, refreshText, emptyText), null);

    public Task<string?> ShowQuickOpenAsync(ShellQuickOpenViewModel viewModel) =>
        OverlayDialog.ShowCustomAsync<string>(
            new ShellQuickOpenView(),
            viewModel,
            options: CreateOptions());

    public Task<string?> ShowGitRemoteAsync(string? currentUrl) =>
        OverlayDialog.ShowCustomAsync<string>(
            new Vex.Modules.Git.Views.GitRemoteDialogView(),
            new Vex.Modules.Git.ViewModels.GitRemoteDialogViewModel(currentUrl, key => localizer.Get(key)),
            options: CreateOptions());

    public Task<string?> ShowGitPatAsync() =>
        OverlayDialog.ShowCustomAsync<string>(
            new Vex.Modules.Git.Views.GitPatDialogView(),
            new Vex.Modules.Git.ViewModels.GitPatDialogViewModel(),
            options: CreateOptions());

    public Task<Vex.Modules.Git.ViewModels.GitBranchDialogResult?> ShowGitBranchDialogAsync(
        Vex.Modules.Git.ViewModels.GitBranchDialogRequest request) =>
        OverlayDialog.ShowCustomAsync<Vex.Modules.Git.ViewModels.GitBranchDialogResult?>(
            new Vex.Modules.Git.Views.GitBranchDialogView(),
            new Vex.Modules.Git.ViewModels.GitBranchDialogViewModel(request, key => localizer.Get(key)),
            options: CreateOptions());

    public Task<string?> ShowGitMergeDialogAsync(string currentBranch, IReadOnlyList<string> sourceBranches) =>
        OverlayDialog.ShowCustomAsync<string>(
            new Vex.Modules.Git.Views.GitMergeDialogView(),
            new Vex.Modules.Git.ViewModels.GitMergeDialogViewModel(currentBranch, sourceBranches, key => localizer.Get(key)),
            options: CreateOptions());

    public Task<bool> ShowGitBranchDeleteConfirmAsync(string branchName) =>
        OverlayDialog.ShowCustomAsync<bool>(
            new Vex.Modules.Git.Views.GitBranchDeleteConfirmView(),
            new Vex.Modules.Git.ViewModels.GitBranchDeleteConfirmViewModel(branchName, key => localizer.Get(key)),
            options: CreateOptions());

    private static async Task ShowAsync(Control view, object? viewModel)
    {
        await OverlayDialog.ShowCustomAsync<object>(view, viewModel, options: CreateOptions());
    }
}
