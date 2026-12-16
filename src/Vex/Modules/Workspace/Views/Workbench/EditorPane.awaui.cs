using System;
using AwAUI.Mvvm;
using AwAUI.UI;
using CodeWF.Toolkit.EventBus;
using Vex.Core.Messaging;
using System;
using Vex.Modules.Workspace.ViewModels;

namespace Vex.Modules.Workspace.Views.Workbench;

public sealed partial class EditorPane
{
    public WorkbenchViewModel Vm { get; set; } = null!;

    private ObservableStateAdapter<string>? _draft;
    private State<int>? _prefsVersion;

    protected override void OnMount()
    {
        EventBus.Default.Subscribe(this);
        _prefsVersion = ObservableStateAdapter.ToState(Vm, nameof(WorkbenchViewModel.EditorPrefsVersion), x => x.EditorPrefsVersion);
        _draft = ObservableStateAdapter.For(Vm,
            nameof(WorkbenchViewModel.Markdown),
            x => x.Markdown,
            (x, value) => x.Markdown = value);
    }

    protected override void OnUnmount()
    {
        _draft?.Dispose();
        _draft = null;
    }

    private string T(string key) => Vm.T(key);

    private string EditorStyle()
    {
        _ = _prefsVersion?.Value;
        return "font-size:" + Vm.EditorFontSize.ToString(System.Globalization.CultureInfo.InvariantCulture)
            + "px; font-family:" + Vm.EditorFontFamily + ";";
    }

    public void SelectMatch(int start, int length)
    {
        if (Root is null)
        {
            return;
        }
        var input = FindInputElement(Root.RootElement);
        if (input is AwAUI.UI.InputElement element)
        {
            element.SetSelectionRange(start, start + length);
            element.Focus();
        }
    }

    private static AwAUI.UI.Element? FindInputElement(AwAUI.UI.Element element)
    {
        foreach (var kv in element.Attributes)
        {
            if (kv.Key == "part" && kv.Value == "input")
            {
                return element;
            }
        }
        foreach (var child in element.Children)
        {
            var found = FindInputElement(child);
            if (found is not null)
            {
                return found;
            }
        }
        return null;
    }

    private void OnDraftInput(string value)
    {
        if (!string.Equals(_draft!.Value, value, StringComparison.Ordinal))
        {
            _draft!.State.Value = value;
        }
    }
}
