using Avalonia.Controls;
using Avalonia.Interactivity;
using Vex.Modules.Shell.ViewModels;

using Microsoft.Extensions.DependencyInjection;

namespace Vex.Modules.Shell.Views;

public partial class ShellOutlineView : UserControl
{
    public ShellOutlineView()
    {
        InitializeComponent();
        
        var viewModel = App.Services.GetRequiredService<ShellOutlineViewModel>();
        DataContext = viewModel;
        AttachedToVisualTree += (_, _) => viewModel.AttachPanel(OutlinePanel);
        DetachedFromVisualTree += (_, _) => viewModel.DetachPanel(OutlinePanel);
    }

    private void RefocusRailToggle(object? sender, RoutedEventArgs e)
    {
        if (TopLevel.GetTopLevel(this) is not MainWindow window) return;
        window.Workspace.Navigation.FindControl<Avalonia.Controls.Primitives.ToggleButton>("RailOutlineToggle")?.Focus();
    }
}
