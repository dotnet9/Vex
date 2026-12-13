using Ursa.Controls;
using Vex.Modules.Shell.ViewModels;
using Vex.Modules.Shell.Views;

namespace Vex.Modules.Shell.Services;

public sealed class ShellUnsavedChangesGuard : IShellUnsavedChangesGuard
{
    private readonly ShellDialogsViewModel _dialogs;
    private readonly IShellDocumentWorkflowText _text;
    private readonly IShellStatusPublisher _statusPublisher;

    public ShellUnsavedChangesGuard(
        ShellDialogsViewModel dialogs,
        IShellDocumentWorkflowText text,
        IShellStatusPublisher statusPublisher)
    {
        _dialogs = dialogs;
        _text = text;
        _statusPublisher = statusPublisher;
    }

    public async Task RunAsync(
        bool isModified,
        string? currentFilePath,
        Func<Task> continuation,
        Action? cancellation = null,
        Func<Task>? saveAsync = null,
        Func<bool>? isStillModified = null,
        ShellUnsavedFlow flow = ShellUnsavedFlow.Switch)
    {
        if (!isModified)
        {
            await continuation();
            return;
        }

        
        
        var decision = await ShowUnsavedDialogAsync(flow);
        switch (decision)
        {
            case ShellUnsavedDecision.Save:
                if (saveAsync is not null)
                {
                    await saveAsync();
                    if (isStillModified?.Invoke() == true)
                    {
                        _text.PublishSaveCanceledActionIncomplete();
                        return;
                    }
                }

                await continuation();
                break;
            case ShellUnsavedDecision.Discard:
                await continuation();
                break;
            default:
                cancellation?.Invoke();
                _statusPublisher.PublishResource(VexL.StatusActionCanceledUnsavedKept);
                break;
        }
    }

    private static Task<ShellUnsavedDecision> ShowUnsavedDialogAsync(ShellUnsavedFlow flow)
    {
        var viewModel = new ShellUnsavedDialogViewModel(flow);
        return OverlayDialog.ShowCustomAsync<ShellUnsavedDecision>(
            new ShellUnsavedDialogView(),
            viewModel,
            options: new Ursa.Controls.OverlayDialogOptions { CanDragMove = false, IsCloseButtonVisible = false });
    }
}
