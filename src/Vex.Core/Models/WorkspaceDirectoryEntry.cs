namespace Vex.Core.Models;

public sealed record WorkspaceDirectoryEntry(string Path, string Name, bool IsDirectory, DocumentFile? DocumentFile);
