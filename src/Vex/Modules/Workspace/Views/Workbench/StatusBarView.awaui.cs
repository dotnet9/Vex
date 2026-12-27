using System;
using AwAUI.Mvvm;
using AwAUI.UI;
using Vex.Modules.Workspace.ViewModels;

namespace Vex.Modules.Workspace.Views.Workbench;

public sealed partial class StatusBarView
{
    public WorkbenchViewModel Vm { get; set; } = null!;

    public int LanguageVersion { get; set; }
    public bool ShowCount { get; set; } = true;
    public string Layout { get; set; } = "instant";
    private ObservableStateAdapter<int>? _wordsAdapter;
    private ObservableStateAdapter<int>? _selectionAdapter;
    private ObservableStateAdapter<double>? _zoom;
    private ObservableStateAdapter<double>? _mapZoom;
    private readonly State<bool> _statsVisible = new(false);
    private readonly State<bool> _zoomDragging = new(false);
    private System.Threading.Timer? _zoomBubbleTimer;

    private void ResetZoom() => Vm.SetReadingZoom(100);
    private void ToggleStats() => _statsVisible.Value = !_statsVisible.Peek();
    private Vex.Core.Models.MarkdownStatistics? Stats() => Vm.StatisticsFull;
    private State<int>? _words;

    private void ZoomDragStart()
    {
        _zoomBubbleTimer?.Dispose();
        _zoomBubbleTimer = null;
        _zoomDragging.Value = true;
    }

    private void ZoomDragEnd()
    {
        _zoomBubbleTimer?.Dispose();
        _zoomBubbleTimer = new System.Threading.Timer(_ => Root?.Host?.Dispatcher?.Post(() =>
        {
            _zoomDragging.Value = false;
            Invalidate();
        }), null, 120, System.Threading.Timeout.Infinite);
    }

    private int ZoomPercent() => (int)Math.Round(Vm.ReadingZoom);

    private bool ReadingVisible => Layout is "source-render" or "read";

    private bool MapVisible => Layout is "map" or "three" or "source-map" or "instant-map";

    private void OnMapZoomChanged(double value) => Vm.SetMapZoom(value);

    private int MapZoomPercent() => (int)Math.Round(_mapZoom?.State.Value ?? 100);

    protected override void OnMount()
    {
        Vm.ShowStatistics = () => _statsVisible.Value = true;
        _wordsAdapter = ObservableStateAdapter.For(Vm, nameof(WorkbenchViewModel.WordCount), x => x.WordCount);
        _words = _wordsAdapter.State;
        _zoom = ObservableStateAdapter.For(Vm, nameof(WorkbenchViewModel.ReadingZoom), vm => vm.ReadingZoom);
        _mapZoom = ObservableStateAdapter.For(Vm, nameof(WorkbenchViewModel.MapZoom), vm => vm.MapZoom);
        _selectionAdapter = ObservableStateAdapter.For(Vm, nameof(WorkbenchViewModel.SelectionWordCount), x => x.SelectionWordCount);
        Invalidate();
    }

    protected override void OnUnmount()
    {
        Vm.ShowStatistics = null;
        _zoomBubbleTimer?.Dispose();
        _zoomBubbleTimer = null;
        _wordsAdapter?.Dispose();
        _zoom?.Dispose();
        _mapZoom?.Dispose();
        _selectionAdapter?.Dispose();
        _wordsAdapter = null;
        _zoom = null;
        _mapZoom = null;
        _selectionAdapter = null;
        _words = null;
    }

    private string ModeLabel() => T(Layout switch
    {
        "instant" or "instant-map" => Lang.StatusBarView.LayoutInstant,
        "read" => Lang.StatusBarView.LayoutRead,
        "map" => Lang.StatusBarView.LayoutMap,
        _ => Lang.StatusBarView.LayoutSource,
    });

    private string T(string key) => Vm.T(key);
}
