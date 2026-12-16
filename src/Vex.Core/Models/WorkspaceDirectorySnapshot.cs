namespace Vex.Core.Models;

public sealed record WorkspaceDirectorySnapshot(
    string RootPath,
    long Generation,
    string Path,
    long Revision,
    IReadOnlyList<WorkspaceDirectoryEntry> Entries);
