using Avalonia.Controls;
using Avalonia.Interactivity;

namespace Vex.Modules.Shell.Views;

public partial class ShellLinkConfirmationOverlayView : UserControl
{
    public ShellLinkConfirmationOverlayView()
    {
        InitializeComponent();
    }

    private void Cancel_OnClick(object? sender, RoutedEventArgs e)
    {
        Close(false);
    }

    private void Open_OnClick(object? sender, RoutedEventArgs e)
    {
        Close(true);
    }

    private void Close(bool confirmed)
    {
        if (DataContext is ShellLinkConfirmationModel model)
        {
            model.Complete(confirmed);
        }
    }
}

public sealed class ShellLinkConfirmationModel : Irihi.Avalonia.Shared.Contracts.IDialogContext
{
    public ShellLinkConfirmationModel(string message, string target)
    {
        Message = message;
        Target = target;
    }

    public string Message { get; }

    public string Target { get; }

    public event EventHandler<object?>? RequestClose;

    public void Complete(bool confirmed) => RequestClose?.Invoke(this, confirmed);

    public void Close() => Complete(false);
}
