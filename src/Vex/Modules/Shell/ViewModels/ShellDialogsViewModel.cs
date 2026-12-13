using ReactiveUI;
using Ursa.Controls;
using Vex.Core.Services;
using Vex.Modules.Shell.Services;
using Vex.Modules.Shell.Views;

namespace Vex.Modules.Shell.ViewModels;


public sealed class ShellDialogsViewModel : ReactiveObject
{
    private readonly IShellStatusPublisher _statusPublisher;
    private readonly IAppLocalizer _localizer;
    private readonly IShellOverlayService _overlay;

    public ShellDialogsViewModel(
        IShellStatusPublisher statusPublisher,
        IAppLocalizer localizer,
        IShellOverlayService overlay)
    {
        _statusPublisher = statusPublisher;
        _localizer = localizer;
        _overlay = overlay;
    }

    public async Task<bool> ShowDeleteConfirmationAsync(string path)
    {
        var confirmationText = path is { Length: > 0 }
            ? _localizer.Format(VexL.DeleteConfirmFileFormat, Path.GetFileName(path))
            : _localizer.Get(VexL.DeleteConfirmCurrentFile);
        var confirmed = await _overlay.ConfirmDeleteAsync(
            confirmationText,
            _localizer.Get(VexL.DeletePermanentWarning),
            path);
        if (!confirmed)
        {
            _statusPublisher.PublishResource(VexL.StatusDeleteCanceled);
        }

        return confirmed;
    }

        public async Task<string?> RenameFileAsync(string path)
    {
        var viewModel = new ShellRenameDialogViewModel(_localizer, path, global::System.IO.Path.GetFileName(path));
        
        var options = new OverlayDialogOptions { IsCloseButtonVisible = false };
        var newName = await OverlayDialog.ShowCustomAsync<string?>(
            new ShellRenameDialogView(),
            viewModel,
            options: options);
        if (string.IsNullOrWhiteSpace(newName))
        {
            _statusPublisher.PublishResource(VexL.StatusRenameCanceled);
            return null;
        }

        return newName;
    }

    public void ShowError(string messageResourceKey, Exception exception, params object?[] messageArgs)
    {
        var message = messageArgs.Length > 0
            ? _localizer.Format(messageResourceKey, messageArgs)
            : _localizer.Get(messageResourceKey);

        ShowError(_localizer.Get(VexL.ErrorTitle), message, ResolveErrorDetail(exception));
    }

    public void ShowError(string title, string message, string detail)
    {
        _statusPublisher.PublishResource(VexL.StatusErrorPanelShown);
        _ = ShowErrorDialogAsync(title, message, detail);
    }

    
    private async Task ShowErrorDialogAsync(string title, string message, string detail)
    {
        try
        {
            await OverlayMessageBox.ShowAsync(
                string.IsNullOrWhiteSpace(detail) ? message : $"{message}\n\n{detail}",
                title,
                icon: MessageBoxIcon.Error,
                button: MessageBoxButton.OK);
        }
        catch (Exception ex)
        {
            CodeWF.Toolkit.Logging.Logger.Warn($"[ShellDialogsViewModel] {ex}", ex);
            
        }
    }

    private string ResolveErrorDetail(Exception exception)
    {
        return string.IsNullOrWhiteSpace(exception.Message)
            ? _localizer.Get(VexL.ErrorDetailFallback)
            : exception.Message;
    }


}
