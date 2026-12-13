using Avalonia.Controls;
using Avalonia.Controls.Primitives;
using Avalonia.Interactivity;
using Avalonia.VisualTree;
using CodeWF.Toolkit.Lang;
using Vex.Modules.Shell.ViewModels;

using Microsoft.Extensions.DependencyInjection;
namespace Vex.Modules.Shell.Views;

public partial class ShellTitleMenuView : UserControl
{
    public ShellTitleMenuView()
    {
        InitializeComponent();
        
        DataContext = App.Services.GetRequiredService<ShellTitleMenuViewModel>();
        foreach (var item in ((Menu)Content!).Items.OfType<MenuItem>()) Configure(item, true);
        AttachedToVisualTree += (_, _) => I18nManager.Instance.CultureChanged += CultureChanged;
        DetachedFromVisualTree += (_, _) => I18nManager.Instance.CultureChanged -= CultureChanged;
    }

    private void Configure(MenuItem item, bool topLevel = false)
    {
        if (!topLevel) item.Classes.Add("wrap-entry");
        item.SubmenuOpened += (_, _) =>
            {
                var popup = item.GetVisualDescendants().OfType<Popup>().FirstOrDefault();
                if (popup?.Child is not { } panel) return;
                
                var host = TopLevel.GetTopLevel(this);
                panel.MaxWidth = host?.Screens?.ScreenFromVisual(this) is { } screen
                    ? Math.Max(120, screen.WorkingArea.Width / screen.Scaling - 16)
                    : Math.Max(120, (host?.ClientSize.Width ?? 1280) - 16);
                panel.MaxHeight = Math.Max(120, (TopLevel.GetTopLevel(this)?.ClientSize.Height ?? 820) - 56);
            };
        foreach (var child in item.Items.OfType<MenuItem>()) Configure(child);
    }

    private void CultureChanged(object? sender, EventArgs e)
    {
        
    }

    public event EventHandler? BeginGuideRequested;

    public MenuItem FileMenuTarget => FileMenuItem;

    private void BeginGuideMenuItem_OnClick(object? sender, RoutedEventArgs e)
    {
        BeginGuideRequested?.Invoke(this, EventArgs.Empty);
    }
}
