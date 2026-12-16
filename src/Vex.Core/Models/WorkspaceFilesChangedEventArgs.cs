namespace Vex.Core.Models;

public sealed class WorkspaceFilesChangedEventArgs(
    long generation,
    string rootPath,
    IReadOnlyList<string> directoryPaths,
    IReadOnlyList<string> changedPaths,
    bool isRecovery = false,
    Exception? error = null) : EventArgs
{
    public long Generation { get; } = generation;
    public string RootPath { get; } = rootPath;
    public IReadOnlyList<string> DirectoryPaths { get; } = directoryPaths;
    public IReadOnlyList<string> ChangedPaths { get; } = changedPaths;
    public bool IsRecovery { get; } = isRecovery;
    public Exception? Error { get; } = error;
}
