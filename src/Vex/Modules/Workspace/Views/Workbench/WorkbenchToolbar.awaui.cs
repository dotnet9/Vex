using System;
using System.Linq;
using AwAUI.Mvvm;
using AwAUI.UI;
using Vex.Modules.Workspace.ViewModels;

namespace Vex.Modules.Workspace.Views.Workbench;

public sealed partial class WorkbenchToolbar
{
    public WorkbenchViewModel Vm { get; set; } = null!;
    public int LanguageVersion { get; set; }

    private sealed record LayoutOption(string Key, string Label, Action Select);
    private LayoutOption[] Layouts = [];
    private readonly State<bool> _layoutsOpen = new(false);
    private ObservableStateAdapter<string>? _layout;

    protected override void OnMount()
    {
        _layout = ObservableStateAdapter.For(Vm, nameof(WorkbenchViewModel.Layout), x => x.Layout);
        Layouts = WorkbenchViewModel.LayoutKeys.Select(CreateOption).ToArray();
        Invalidate();
    }

    protected override void OnUnmount() => _layout?.Dispose();

    private LayoutOption CreateOption(string key) => new(key, LayoutKey(key), () =>
    {
        _layoutsOpen.Value = false;
        Vm.SetLayout(key);
    });

    private void ToggleLayouts() => _layoutsOpen.Value = !_layoutsOpen.Peek();

    private string T(string key) => Vm.T(key);

    private string LayoutLabel() => T(LayoutKey(_layout?.State.Value ?? Vm.Layout));

    private static string LayoutKey(string layout) => layout switch
    {
        "source" => Lang.WorkbenchToolbar.WSSource,
        "read" => Lang.WorkbenchToolbar.WSRead,
        "map" => Lang.WorkbenchToolbar.WSMap,
        "source-render" => Lang.WorkbenchToolbar.WSSourceRender,
        "source-map" => Lang.WorkbenchToolbar.WSSourceMap,
        "instant-map" => Lang.WorkbenchToolbar.WSInstantMap,
        "three" => Lang.WorkbenchToolbar.WSThree,
        _ => Lang.WorkbenchToolbar.WSInstant,
    };

    private static Node Pane(string kind) => new Div { Class = "mini-pane mini-" + kind };

    private static Node Split(string kind, Node first, Node second) => new Div { Class = "mini-split mini-" + kind, Children = [first, second] };

    private static Node Miniature(string layout) => layout switch
    {
        "source-render" => Split("horizontal", Pane("editor"), Pane("render")),
        "source-map" or "instant-map" => Split("horizontal", Pane("editor"), Pane("map")),
        "three" => Split("vertical", Split("horizontal", Pane("editor"), Pane("render")), Pane("map")),
        "read" => Pane("render"),
        "map" => Pane("map"),
        _ => Pane("editor"),
    };
}
