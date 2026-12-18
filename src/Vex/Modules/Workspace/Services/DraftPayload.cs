namespace Vex.Modules.Workspace.Services;

public sealed class DraftPayload
{
    public string SessionId { get; set; } = string.Empty;
    public string FilePath { get; set; } = string.Empty;
    public string Markdown { get; set; } = string.Empty;
    public long SavedAtTicks { get; set; }
}
