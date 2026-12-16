namespace Vex.Core.Models;

public static class WorkbenchLayoutKeys
{
    public const string Instant = "instant";
    public const string Source = "source";
    public const string Read = "read";
    public const string Map = "map";
    public const string SourceRender = "source-render";
    public const string SourceMap = "source-map";
    public const string InstantMap = "instant-map";
    public const string Three = "three";

        public const string ViewEdit = "edit";
    public const string ViewMindMap = "mindmap";

        public static string ResolveEditMode(string? savedMode) =>
        savedMode == Instant ? Instant : Source;
}

public sealed record WorkbenchLayoutOption(string Id, string Label, string Hint, string Diagram, string? Editor, bool Render, bool Map)
{
    public static readonly IReadOnlyList<WorkbenchLayoutOption> All =
    [
        new(WorkbenchLayoutKeys.Instant, "WSInstant", "WSInstantHint", "editor", WorkbenchLayoutKeys.Instant, false, false),
        new(WorkbenchLayoutKeys.Source, "WSSource", "WSSourceHint", "editor", WorkbenchLayoutKeys.Source, false, false),
        new(WorkbenchLayoutKeys.Read, "WSRead", "WSReadHint", "render", null, true, false),
        new(WorkbenchLayoutKeys.Map, "WSMap", "WSMapHint", "map", null, false, true),
        new(WorkbenchLayoutKeys.SourceRender, "WSSourceRender", "WSCompareHint", "editor,render", WorkbenchLayoutKeys.Source, true, false),
        new(WorkbenchLayoutKeys.SourceMap, "WSSourceMap", "WSStructureHint", "editor,map", WorkbenchLayoutKeys.Source, false, true),
        new(WorkbenchLayoutKeys.InstantMap, "WSInstantMap", "WSInstantMapHint", "editor,map", WorkbenchLayoutKeys.Instant, false, true),
        new(WorkbenchLayoutKeys.Three, "WSThree", "WSThreeHint", "editor,render;map", WorkbenchLayoutKeys.Source, true, true)
    ];
    public string Name => WorkbenchText.Get(Label);
    public string Description => WorkbenchText.Get(Hint);
}

public static class WorkbenchText
{
    public static string Get(string key) => CodeWF.Toolkit.Lang.I18nManager.Instance.GetResource("Vex.VexL." + key) ?? key;
}
