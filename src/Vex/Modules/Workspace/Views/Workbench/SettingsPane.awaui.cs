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

    private ObservableStateAdapter<double>? _fontSizeAdapter;
    private ObservableStateAdapter<bool>? _autoSaveAdapter;
    private ObservableStateAdapter<string>? _mcpStatusAdapter;
    private State<double>? _fontSize;
    private State<bool>? _autoSave;
    private State<string>? _typographyName;
    private State<string>? _mcpStatus;

    protected override void OnMount()
    {
        _fontSizeAdapter = ObservableStateAdapter.For(Vm, nameof(WorkbenchViewModel.EditorFontSize), x => x.EditorFontSize);
        _fontSize = _fontSizeAdapter.State;
        _autoSaveAdapter = ObservableStateAdapter.For(Vm, nameof(WorkbenchViewModel.AutoSaveEnabled), x => x.AutoSaveEnabled);
        _autoSave = _autoSaveAdapter.State;
        _typographyName = new State<string>(Vm.TypographyKey);
        _mcpStatusAdapter = ObservableStateAdapter.For(Vm, nameof(WorkbenchViewModel.McpStatusText), x => x.McpStatusText);
        _mcpStatus = _mcpStatusAdapter.State;
        Invalidate();
    }

    protected override void OnUnmount()
    {
        _fontSizeAdapter?.Dispose();
        _autoSaveAdapter?.Dispose();
        _mcpStatusAdapter?.Dispose();
        _fontSizeAdapter = null;
        _autoSaveAdapter = null;
        _mcpStatusAdapter = null;
        _fontSize = null;
        _autoSave = null;
        _typographyName = null;
        _mcpStatus = null;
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
