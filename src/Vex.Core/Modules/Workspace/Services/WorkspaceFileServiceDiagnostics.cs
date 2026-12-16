namespace Vex.Modules.Workspace.Services;

public sealed record WorkspaceFileServiceDiagnostics(
    long DirectoryEnumerationCount,
    long IndexScanCount,
    long PreviewReadCount,
    int ActiveOperations,
    int MaximumConcurrentOperations);
