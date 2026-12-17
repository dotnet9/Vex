namespace Vex.Modules.Workspace.Services;

public enum EditorSearchTarget
{
    Source,
    Instant,
    Preview
}

public static class EditorSearchRouting
{
    public static EditorSearchTarget Resolve(bool isSourceVisible, bool isInstantEditing, bool hasLiveEditor) =>
        isSourceVisible ? EditorSearchTarget.Source
        : isInstantEditing && hasLiveEditor ? EditorSearchTarget.Instant
        : EditorSearchTarget.Preview;
}
