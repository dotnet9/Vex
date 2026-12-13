using Avalonia;
using Avalonia.Controls;
using Avalonia.VisualTree;
using Irihi.Avalonia.Shared.Contracts;
using Ursa.Controls;

namespace Vex.Modules.Shell.Services;

public static class ShellOverlayHost
{
    public static void Dismiss(Control? control)
    {
        if (control?.DataContext is IDialogContext context)
        {
            context.Close();
            return;
        }

        for (Visual? current = control; current is not null; current = current.GetVisualParent())
        {
            if (current is DialogControlBase dialog)
            {
                dialog.Close();
                return;
            }
        }
    }
}
