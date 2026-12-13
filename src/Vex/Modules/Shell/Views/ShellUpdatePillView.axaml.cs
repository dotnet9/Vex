using Avalonia.Controls;
using Avalonia.Interactivity;
using Vex.Modules.Shell.ViewModels;

namespace Vex.Modules.Shell.Views;

public partial class ShellUpdatePillView : UserControl
{
    public ShellUpdatePillView()
    {
        InitializeComponent();
        
        
        ChangelogPop.OverlayInputPassThroughElement = PillButton;
    }

    private void Pill_OnClick(object? sender, RoutedEventArgs args)
    {
        if (DataContext is not ShellUpdateViewModel model) return;
        
        if (model.IsDownloading || model.PillReady || model.State is UpdateState.Failed or UpdateState.Canceled)
        {
            ChangelogPop.IsOpen = false;
            model.RestoreWindow();
            return;
        }
        ChangelogPop.IsOpen = !ChangelogPop.IsOpen;
    }

    private void FullLog_OnClick(object? sender, RoutedEventArgs args)
    {
        ChangelogPop.IsOpen = false;
        (DataContext as ShellUpdateViewModel)?.OpenFullChangelog();
    }

    private void Go_OnClick(object? sender, RoutedEventArgs args)
    {
        ChangelogPop.IsOpen = false;
        _ = (DataContext as ShellUpdateViewModel)?.StartDownloadFromBubbleAsync();
    }
}
