using Avalonia.Controls;
using Avalonia.Threading;
using CodeWF.Avalonia.Controls.Helpers;
using Microsoft.Extensions.DependencyInjection;
using Vex;
using Vex.Modules.Mcp.Services;
using Vex.Modules.Shell.ViewModels;

namespace Vex.Modules.Shell.Views;

public partial class ShellNavigationRailView : UserControl
{
    private ShellWindowLayoutViewModel? _railLayout;
    public ShellNavigationRailView()
    {
        InitializeComponent();
        
        DataContextChanged += (_, _) =>
        {
            if (_railLayout is not null) _railLayout.PropertyChanged -= RailLayoutChanged;
            _railLayout = (DataContext as MainWindowViewModel)?.Layout;
            if (_railLayout is not null) _railLayout.PropertyChanged += RailLayoutChanged;
            SyncRailTips();
        };
        AttachedToVisualTree += (_, _) => CodeWF.Toolkit.Lang.I18nManager.Instance.CultureChanged += CultureChanged;
        DetachedFromVisualTree += (_, _) => CodeWF.Toolkit.Lang.I18nManager.Instance.CultureChanged -= CultureChanged;
        
        if (App.Services.GetService(typeof(Vex.Modules.Mcp.Services.IMcpServerHost)) is Vex.Modules.Mcp.Services.IMcpServerHost host)
        {
            host.StatusChanged += SyncMcpBadge;
            SyncMcpBadge(host, EventArgs.Empty);
            DetachedFromVisualTree += (_, _) => host.StatusChanged -= SyncMcpBadge;
        }
    }
    private void SyncMcpBadge(object? sender, EventArgs e)
    {
        if (sender is Vex.Modules.Mcp.Services.IMcpServerHost host)
            McpRunningBadge.IsVisible = host.IsRunning;
    }
    private void CultureChanged(object? sender, EventArgs e) => SyncRailTips();
    private void RailLayoutChanged(object? sender, System.ComponentModel.PropertyChangedEventArgs e)
    {
        if (e.PropertyName is nameof(ShellWindowLayoutViewModel.ShowSidebar) or nameof(ShellWindowLayoutViewModel.ShowOutlineSidebar)) SyncRailTips();
    }

    private void SyncRailTips()
    {
        if (_railLayout is null) return;
        
        if (!Dispatcher.UIThread.CheckAccess()) { Dispatcher.UIThread.Post(SyncRailTips); return; }
        
        ToolTipHelper.SetText(RailFilesToggle, DesignSelectionControls.Text(_railLayout.ShowSidebar ? "NavFilesCollapse" : "NavFilesExpand"));
    }

}
