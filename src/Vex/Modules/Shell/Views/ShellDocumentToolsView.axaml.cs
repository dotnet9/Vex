using Avalonia.Controls;

using Microsoft.Extensions.DependencyInjection;
using Vex.Core.Services;
using Vex.Modules.Shell.ViewModels;
using Vex.Modules.Workspace.ViewModels;

namespace Vex.Modules.Shell.Views;

public partial class ShellDocumentToolsView : UserControl
{
    private readonly IAppLocalizer _localizer = App.Services.GetRequiredService<IAppLocalizer>();

    public ShellDocumentToolsView()
    {
        InitializeComponent();
        
        DataContext = App.Services.GetRequiredService<ShellDocumentToolsViewModel>();
        
        Loaded += (_, _) => SyncLayoutChip();
        if (DataContext is ShellDocumentToolsViewModel tools && tools.Workbench is not null)
            tools.Workbench.PropertyChanged += (_, _) => Avalonia.Threading.Dispatcher.UIThread.Post(SyncLayoutChip);
        _localizer.CultureChanged += (_, _) => Avalonia.Threading.Dispatcher.UIThread.Post(SyncLayoutChip);
        
        if (App.Services.GetRequiredService<MarkdownPreviewViewModel>() is { } preview)
        {
            ReadingZoomDock.DataContext = preview;
            ReadingZoomDock.ResetRequested += (_, _) => preview.ResetReadingZoom();
        }
        MapZoomDock.ResetRequested += (_, _) =>
            (TopLevel.GetTopLevel(this) as MainWindow)?.Workspace.FindControl<Vex.Modules.Workspace.Views.MarkdownMindMapHost>("MindMapGuideTarget")?.FitMap();
        
        MapZoomDock.CenterRequested += (_, _) =>
            (TopLevel.GetTopLevel(this) as MainWindow)?.Workspace.FindControl<Vex.Modules.Workspace.Views.MarkdownMindMapHost>("MindMapGuideTarget")?.CenterMap();
    }

    private void SyncLayoutChip()
    {
        if (LayoutChipText is null || DataContext is not ShellDocumentToolsViewModel tools) return;
        var workbench = tools.Workbench;
        if (workbench is null) return;
        LayoutChipText.Text = workbench.IsMapVisible && workbench.IsMindMap ? _localizer.Get(VexL.StatusViewMap)
            : workbench.IsReading ? _localizer.Get(VexL.StatusViewRead)
            : workbench.IsSourceEditing ? _localizer.Get(VexL.StatusViewSource)
            : _localizer.Get(VexL.StatusViewInstant);
    }
}
