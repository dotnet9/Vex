using System;
using System.ComponentModel;
using System.Linq;
using AwAUI.Mvvm;
using AwAUI.UI;
using CodeWF.Toolkit.EventBus;
using Vex.Core.Messaging;
using CodeWF.Toolkit.EventBus;
using Vex.Modules.Workspace.ViewModels;

namespace Vex.Modules.Workspace.Views.Workbench;

public sealed partial class EditorPane
{
    public WorkbenchViewModel Vm { get; set; } = null!;

    private ObservableStateAdapter<string>? _draft;
    private ObservableStateAdapter<int>? _prefsAdapter;
    private ObservableStateAdapter<int>? _typewriterAdapter;
    private State<int>? _prefsVersion;
    private State<int>? _typewriterVersion;
    private float _viewportHeight = 640f;

    protected override void OnMount()
    {
        EventBus.Default.Subscribe(this);
        _prefsAdapter = ObservableStateAdapter.For(Vm, nameof(WorkbenchViewModel.EditorPrefsVersion), x => x.EditorPrefsVersion);
        _prefsVersion = _prefsAdapter.State;
        _typewriterAdapter = ObservableStateAdapter.For(Vm, nameof(WorkbenchViewModel.FocusVersion), x => x.FocusVersion);
        _typewriterVersion = _typewriterAdapter.State;
        Vm.PropertyChanged += OnVmPropertyChanged;
        Root?.RequestAfterLayout(MeasureViewport);
        _draft = ObservableStateAdapter.For(Vm,
            nameof(WorkbenchViewModel.Markdown),
            x => x.Markdown,
            (x, value) => x.Markdown = value);
        Invalidate();
    }

    protected override void OnUnmount()
    {
        Vm.PropertyChanged -= OnVmPropertyChanged;
        _draft?.Dispose();
        _draft = null;
        _prefsAdapter?.Dispose();
        _prefsAdapter = null;
        _typewriterAdapter?.Dispose();
        _typewriterAdapter = null;
    }

    private void OnVmPropertyChanged(object? sender, PropertyChangedEventArgs e)
    {
        if (e.PropertyName == nameof(WorkbenchViewModel.FocusVersion))
        {
            Root?.RequestAfterLayout(MeasureViewport);
            Invalidate();
        }
    }

    private void MeasureViewport()
    {
        if (Root is null)
        {
            return;
        }
        var pane = FindPane(Root.RootElement);
        if (pane is not null && pane.BoundingRect.Height > 0)
        {
            _viewportHeight = pane.BoundingRect.Height;
            Invalidate();
        }
    }

    private static Element? FindPane(Element element)
    {
        if (element.Classes.Contains("editor-pane"))
        {
            return element;
        }
        foreach (var child in element.Children)
        {
            var found = FindPane(child);
            if (found is not null)
            {
                return found;
            }
        }
        return null;
    }

    private string PaneClass() => Vm.IsTypewriterMode ? "editor-pane typewriter" : "editor-pane";

    private string EditorStyle()
    {
        _ = _prefsVersion?.Value;
        var baseStyle = "font-size:" + Vm.EditorFontSize.ToString(System.Globalization.CultureInfo.InvariantCulture)
            + "px; font-family:" + Vm.EditorFontFamily + ";";
        if (Vm.IsTypewriterMode is false)
        {
            return baseStyle;
        }
        _ = _typewriterVersion?.Value;
        var space = MathF.Max(160f, _viewportHeight / 2f);
        return baseStyle + " padding-top:" + space.ToString(System.Globalization.CultureInfo.InvariantCulture)
            + "px; padding-bottom:" + space.ToString(System.Globalization.CultureInfo.InvariantCulture) + "px;";
    }

    private string T(string key) => Vm.T(key);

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
