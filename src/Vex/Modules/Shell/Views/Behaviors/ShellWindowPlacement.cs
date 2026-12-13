using Avalonia;
using Avalonia.Controls;
using Avalonia.Threading;
using Vex.Modules.Shell.ViewModels;

namespace Vex.Modules.Shell.Views.Behaviors;

public static class ShellWindowPlacement
{
    public static readonly AttachedProperty<ShellWindowLayoutViewModel?> LayoutProperty =
        AvaloniaProperty.RegisterAttached<Window, ShellWindowLayoutViewModel?>("Layout", typeof(ShellWindowPlacement));

    static ShellWindowPlacement() => LayoutProperty.Changed.AddClassHandler<Window, ShellWindowLayoutViewModel?>((window, args) =>
    {
        window.SizeChanged -= OnSizeChanged;
        window.PositionChanged -= OnPositionChanged;
        window.Closed -= OnClosed;
        if (args.NewValue.Value is not { } layout) return;
        var screen = window.Screens.ScreenFromWindow(window) ?? window.Screens.Primary;
        var workArea = screen is null ? new Size(1280, 820)
            : new Size(screen.WorkingArea.Width / screen.Scaling, screen.WorkingArea.Height / screen.Scaling);
        var size = layout.RestoreWindowPlacement(workArea, new Size(window.MinWidth, window.MinHeight));
        window.Width = size.Width;
        window.Height = size.Height;
        
        layout.RestoreWindowPosition(window);
        window.SizeChanged += OnSizeChanged;
        window.PositionChanged += OnPositionChanged;
        window.Closed += OnClosed;
    });

    public static ShellWindowLayoutViewModel? GetLayout(Window window) => window.GetValue(LayoutProperty);
    public static void SetLayout(Window window, ShellWindowLayoutViewModel? value) => window.SetValue(LayoutProperty, value);

    private static void OnSizeChanged(object? sender, SizeChangedEventArgs args)
    {
        var window = (Window)sender!;
        
        Dispatcher.UIThread.Post(() =>
        {
            if (window.IsVisible && window.WindowState == WindowState.Normal)
                GetLayout(window)?.TrackNormalWindowSize(window.Bounds.Size);
        }, DispatcherPriority.Background);
    }

    private static void OnPositionChanged(object? sender, EventArgs args)
    {
        var window = (Window)sender!;
        Dispatcher.UIThread.Post(() =>
        {
            if (window.IsVisible && window.WindowState == WindowState.Normal)
                GetLayout(window)?.TrackNormalWindowPosition(window.Position);
        }, DispatcherPriority.Background);
    }

    private static void OnClosed(object? sender, EventArgs args)
    {
        var window = (Window)sender!;
        if (window.WindowState == WindowState.Normal)
        {
            GetLayout(window)?.TrackNormalWindowSize(window.Bounds.Size);
            GetLayout(window)?.TrackNormalWindowPosition(window.Position);
        }
        GetLayout(window)?.SaveWindowPlacement();
        window.SizeChanged -= OnSizeChanged;
        window.PositionChanged -= OnPositionChanged;
        window.Closed -= OnClosed;
    }
}
