using System.ComponentModel;
using System.Linq;
using AwAUI.Platform;
using AwAUI.UI;
using Vex.Modules.Workspace.ViewModels;

namespace Vex.Modules.Workspace.Views.Workbench;

public sealed partial class FindBar
{
    public WorkbenchViewModel Vm { get; set; } = null!;
    public int LanguageVersion { get; set; }
    private readonly Ref<Element> _query = new();
    private readonly Ref<Element> _replacement = new();
    private Element? _returnFocus;

    protected override void OnMount()
    {
        Vm.PropertyChanged += OnChanged;
        if (Root is null) return;
        _returnFocus = Root.FocusManager.FocusedElement;
        Root.Input.PreviewPointerDown += OnPointerDown;
        Root.Input.PreviewKeyDown += OnKey;
        FocusQuery();
    }

    protected override void OnUnmount()
    {
        Vm.PropertyChanged -= OnChanged;
        if (Root is null) return;
        Root.Input.PreviewPointerDown -= OnPointerDown;
        Root.Input.PreviewKeyDown -= OnKey;
    }

    private void OnChanged(object? sender, PropertyChangedEventArgs e)
    {
        if (e.PropertyName == nameof(WorkbenchViewModel.FindBarVisible) && Vm.FindBarVisible) FocusQuery();
        if (e.PropertyName == nameof(WorkbenchViewModel.CurrentMatch)) Invalidate();
    }

    private void FocusQuery() => Root?.RequestAfterLayout(() =>
    {
        if (_query.Current is not InputElement input || !Vm.FindBarVisible) return;
        input.Focus();
        input.SelectAll();
    });

    private void OnPointerDown(PointerEvent e)
    {
        for (var target = e.Target; target is not null; target = target.Parent)
        {
            if (!target.Classes.Contains("view-area")) continue;
            Vm.CloseFind();
            return;
        }
    }

    private void OnKey(KeyEvent e)
    {
        if (!Vm.FindBarVisible || DialogScope.Active(Root)) return;
        if (e.Key == "Escape") Close();
        else if (e.Key == "Enter" && e.Target == _query.Current) Vm.StepFind(e.Modifiers.HasFlag(KeyModifiers.Shift));
        else if (e.Key == "Enter" && e.Target == _replacement.Current) ReplaceOne();
        else return;
        e.StopPropagation();
        e.PreventDefault();
    }

    private void Close()
    {
        Vm.CloseFind();
        if (_returnFocus?.Root == Root) _returnFocus?.Focus();
    }

    private void ReplaceOne() => Vm.ReplaceCurrent(Vm.Replacement);
    private void ReplaceAll() => Vm.ReplaceAllMatches(Vm.Replacement);
    private string T(string key) => Vm.T(key);
}
