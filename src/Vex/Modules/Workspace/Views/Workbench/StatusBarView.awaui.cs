using System;
using AwAUI.Mvvm;
using AwAUI.UI;
using Vex.Modules.Workspace.ViewModels;

namespace Vex.Modules.Workspace.Views.Workbench;

public sealed partial class StatusBarView
{
    public WorkbenchViewModel Vm { get; set; } = null!;

    private State<string>? _status;
    private State<string>? _path;
    private State<int>? _words;
    private State<int>? _chars;

    protected override void OnMount()
    {
        _status = ObservableStateAdapter.ToState(Vm, nameof(WorkbenchViewModel.StatusText), x => x.StatusText);
        _path = ObservableStateAdapter.ToState(Vm, nameof(WorkbenchViewModel.FilePath), x => x.FilePath ?? string.Empty);
        _words = ObservableStateAdapter.ToState(Vm, nameof(WorkbenchViewModel.WordCount), x => x.WordCount);
        _chars = ObservableStateAdapter.ToState(Vm, nameof(WorkbenchViewModel.CharacterCount), x => x.CharacterCount);
        Invalidate();
    }

    protected override void OnUnmount()
    {
        _status = null;
        _path = null;
        _words = null;
        _chars = null;
    }

    private string T(string key) => Vm.T(key);
}
