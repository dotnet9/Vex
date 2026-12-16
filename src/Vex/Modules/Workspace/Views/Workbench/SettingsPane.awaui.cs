using System;
using AwAUI.Mvvm;
using AwAUI.UI;
using Vex.Modules.Workspace.ViewModels;
using Vex.Services;

namespace Vex.Modules.Workspace.Views.Workbench;

public sealed partial class SettingsPane
{
    public WorkbenchViewModel Vm { get; set; } = null!;

    public Action? Closed { get; set; }

    private State<double>? _fontSize;
    private State<bool>? _autoSave;

    protected override void OnMount()
    {
        _fontSize = ObservableStateAdapter.ToState(Vm, nameof(WorkbenchViewModel.EditorFontSize), x => x.EditorFontSize);
        _autoSave = ObservableStateAdapter.ToState(Vm, nameof(WorkbenchViewModel.AutoSaveEnabled), x => x.AutoSaveEnabled);
    }

    protected override void OnUnmount()
    {
        _fontSize = null;
        _autoSave = null;
    }

    private string T(string key) => Vm.T(key);

    private void AdjustSize(int delta)
    {
        Vm.SetEditorPreferences(Vm.EditorFontSize + delta, Vm.EditorFontFamily);
    }

    private void ToggleAutoSave()
    {
        Vm.SetAutoSave(_autoSave?.Value is false, Vm.AutoSaveDelayMilliseconds);
    }

    private void Close()
    {
        Closed?.Invoke();
    }
}
