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
    private ObservableStateAdapter<double>? _zoom;
    private readonly State<bool> _statsVisible = new(false);

    private void ResetZoom() => Vm.SetReadingZoom(100);
    private void ToggleStats() => _statsVisible.Value = !_statsVisible.Peek();
    private Vex.Core.Models.MarkdownStatistics? Stats() => Vm.StatisticsFull;
    private State<int>? _words;

    protected override void OnMount()
    {
        Vm.ShowStatistics = () => _statsVisible.Value = true;
        _wordsAdapter = ObservableStateAdapter.For(Vm, nameof(WorkbenchViewModel.WordCount), x => x.WordCount);
        _words = _wordsAdapter.State;
        _zoom = ObservableStateAdapter.For(Vm, nameof(WorkbenchViewModel.ReadingZoom), vm => vm.ReadingZoom);
        Invalidate();
    }

    protected override void OnUnmount()
    {
        Vm.ShowStatistics = null;
        _wordsAdapter?.Dispose();
        _zoom?.Dispose();
        _wordsAdapter = null;
        _words = null;
    }

    private string ModeLabel() => T(Layout switch
    {
        "instant" or "instant-map" => VexL.LayoutInstant,
        "read" => VexL.LayoutRead,
        "map" => VexL.LayoutMap,
        _ => VexL.LayoutSource,
    });

    private string T(string key) => Vm.T(key);
}
