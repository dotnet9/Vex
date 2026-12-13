using Avalonia;
using Avalonia.Controls;
using Avalonia.Media;
using Vex.Core.Services;
using Vex.Modules.Shell.Services;
using Vex.Modules.Shell.ViewModels;

namespace Vex.Modules.Shell.Views;

public sealed class ShellUpdateWindow : Window
{
    private readonly ShellUpdateViewModel _model;
    private readonly IAppLocalizer _localizer;
    private readonly IShellToastPublisher? _toast;

    public ShellUpdateWindow(ShellUpdateViewModel model, IAppLocalizer localizer, IShellToastPublisher? toast)
    {
        _model = model;
        _localizer = localizer;
        _toast = toast;
        Title = localizer.Get(VexL.AboutCheckUpdate);
        Width = 620;
        SizeToContent = SizeToContent.Height;
        MaxHeight = 760;
        CanResize = false;
        ShowInTaskbar = true;
        WindowStartupLocation = WindowStartupLocation.CenterOwner;
        Icon = new WindowIcon(Avalonia.Platform.AssetLoader.Open(new Uri("avares://Vex/Assets/logo.ico")));
        FontFamily = new FontFamily("Segoe UI, Microsoft YaHei UI, PingFang SC, Noto Sans CJK SC");
        this.Bind(BackgroundProperty, this.GetResourceObservable("VexShellBackgroundBrush"));
        Content = new ShellUpdateWindowView { DataContext = model };
        model.RequestClose += OnModelRequestClose;
        Closing += OnWindowClosing;
        Closed += OnWindowClosed;
        PropertyChanged += OnWindowPropertyChanged;
        localizer.CultureChanged += OnCultureChanged;
    }

        internal void AttachOwner(Window? owner)
    {
        if (owner is not null && !ReferenceEquals(owner, this)) Owner = owner;
    }

        private void OnWindowClosing(object? sender, WindowClosingEventArgs args)
    {
        if (!_model.IsDownloading) return;
        args.Cancel = true;
        _model.IsWindowPresented = false;
        Hide();
        _toast?.Publish(_localizer.Get(VexL.UpdateBackgroundToast));
    }

    private void OnModelRequestClose(object? sender, object? args) => Close();

        private void OnWindowPropertyChanged(object? sender, AvaloniaPropertyChangedEventArgs args)
    {
        if (args.Property != WindowStateProperty) return;
        _model.IsWindowPresented = IsVisible && WindowState != WindowState.Minimized;
        if (WindowState == WindowState.Minimized && _model.IsDownloading)
            _toast?.Publish(_localizer.Get(VexL.UpdateMinimizedToast));
    }

    protected override void OnOpened(EventArgs args)
    {
        base.OnOpened(args);
        _model.IsWindowPresented = true;
    }

    private void OnWindowClosed(object? sender, EventArgs args)
    {
        _model.IsWindowPresented = false;
        _model.RequestClose -= OnModelRequestClose;
        _localizer.CultureChanged -= OnCultureChanged;
    }

    private void OnCultureChanged(object? sender, EventArgs args) => Title = _localizer.Get(VexL.AboutCheckUpdate);
}
