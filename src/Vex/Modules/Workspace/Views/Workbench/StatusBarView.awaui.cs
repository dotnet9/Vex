using System;
using AwAUI.Mvvm;
using AwAUI.UI;
using Vex.Modules.Workspace.ViewModels;

namespace Vex.Modules.Workspace.Views.Workbench;

public sealed partial class StatusBarView
{
    public WorkbenchViewModel Vm { get; set; } = null!;

    private ObservableStateAdapter<string>? _statusAdapter;
    public int LanguageVersion { get; set; }
    public bool ShowCount { get; set; } = true;
    public string Layout { get; set; } = "instant";
    private ObservableStateAdapter<int>? _wordsAdapter;
    private ObservableStateAdapter<double>? _zoom;
    private readonly State<bool> _statsVisible = new(false);

    private void ResetZoom() => Vm.SetReadingZoom(100);
    private void ToggleStats() => _statsVisible.Value = !_statsVisible.Peek();
    private Vex.Core.Models.MarkdownStatistics? Stats() => Vm.StatisticsFull;
    private State<string>? _status;
    private State<int>? _words;

    protected override void OnMount()
    {
        _statusAdapter = ObservableStateAdapter.For(Vm, nameof(WorkbenchViewModel.StatusText), x => x.StatusText);
        _status = _statusAdapter.State;
        _wordsAdapter = ObservableStateAdapter.For(Vm, nameof(WorkbenchViewModel.WordCount), x => x.WordCount);
        _words = _wordsAdapter.State;
        _zoom = ObservableStateAdapter.For(Vm, nameof(WorkbenchViewModel.ReadingZoom), vm => vm.ReadingZoom);
        Invalidate();
    }

    protected override void OnUnmount()
    {
        _statusAdapter?.Dispose();
        _wordsAdapter?.Dispose();
        _zoom?.Dispose();
        _statusAdapter = null;
        _wordsAdapter = null;
        _status = null;
        _words = null;
    }

    private string Message()
    {
        var status = _status?.Value;
        if (!string.IsNullOrEmpty(status) && status != T(VexL.WorkbenchReady))
        {
            return status;
        }
        return Layout switch
        {
            "instant" or "instant-map" => T(VexL.WBInstantHint),
            "read" or "map" or "three" or "source-render" or "source-map" => string.Empty,
            _ => T(VexL.SourcePaneHint),
        };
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
