using System;
using AwAUI.Mvvm;
using AwAUI.UI;
using Vex.Modules.Workspace.ViewModels;

namespace Vex.Modules.Workspace.Views.Workbench;

public sealed partial class StatusBarView
{
    public WorkbenchViewModel Vm { get; set; } = null!;

    private ObservableStateAdapter<string>? _statusAdapter;
    private ObservableStateAdapter<string>? _pathAdapter;
    private ObservableStateAdapter<int>? _wordsAdapter;
    private ObservableStateAdapter<int>? _charsAdapter;
    private State<string>? _status;
    private State<string>? _path;
    private State<int>? _words;
    private State<int>? _chars;

    protected override void OnMount()
    {
        _statusAdapter = ObservableStateAdapter.For(Vm, nameof(WorkbenchViewModel.StatusText), x => x.StatusText);
        _status = _statusAdapter.State;
        _pathAdapter = ObservableStateAdapter.For(Vm, nameof(WorkbenchViewModel.FilePath), x => x.FilePath ?? string.Empty);
        _path = _pathAdapter.State;
        _wordsAdapter = ObservableStateAdapter.For(Vm, nameof(WorkbenchViewModel.WordCount), x => x.WordCount);
        _words = _wordsAdapter.State;
        _charsAdapter = ObservableStateAdapter.For(Vm, nameof(WorkbenchViewModel.CharacterCount), x => x.CharacterCount);
        _chars = _charsAdapter.State;
        Invalidate();
    }

    protected override void OnUnmount()
    {
        _statusAdapter?.Dispose();
        _pathAdapter?.Dispose();
        _wordsAdapter?.Dispose();
        _charsAdapter?.Dispose();
        _statusAdapter = null;
        _pathAdapter = null;
        _wordsAdapter = null;
        _charsAdapter = null;
        _status = null;
        _path = null;
        _words = null;
        _chars = null;
    }

    private string T(string key) => Vm.T(key);
}
