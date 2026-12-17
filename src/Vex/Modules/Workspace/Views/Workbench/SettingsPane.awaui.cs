using System;
using AwAUI.Mvvm;
using AwAUI.UI;
using System.Linq;
using Vex.Modules.Workspace.ViewModels;
using Vex.Services;

namespace Vex.Modules.Workspace.Views.Workbench;

public sealed partial class SettingsPane
{
    public WorkbenchViewModel Vm { get; set; } = null!;

    public Action? Closed { get; set; }

    public Action? GenerateTokenRequested { get; set; }

    public Action? McpToggleRequested { get; set; }

    private State<double>? _fontSize;
    private State<bool>? _autoSave;
    private State<string>? _typographyName;
    private State<string>? _mcpStatus;

    protected override void OnMount()
    {
        _fontSize = ObservableStateAdapter.ToState(Vm, nameof(WorkbenchViewModel.EditorFontSize), x => x.EditorFontSize);
        _autoSave = ObservableStateAdapter.ToState(Vm, nameof(WorkbenchViewModel.AutoSaveEnabled), x => x.AutoSaveEnabled);
        _typographyName = new State<string>(Vm.TypographyKey);
        _mcpStatus = ObservableStateAdapter.ToState(Vm, nameof(WorkbenchViewModel.McpStatusText), x => x.McpStatusText);
        Invalidate();
    }

    protected override void OnUnmount()
    {
        _fontSize = null;
        _autoSave = null;
        _typographyName = null;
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

    private void CycleTypography()
    {
        var keys = Vm.TypographyThemes.Select(t => t.Key).ToList();
        if (keys.Count == 0)
        {
            return;
        }
        var index = keys.IndexOf(Vm.TypographyKey);
        var next = keys[(index + 1) % keys.Count];
        Vm.SetTypography(next);
        _typographyName!.Value = next;
    }

    private void Close()
    {
        Closed?.Invoke();
    }
}
