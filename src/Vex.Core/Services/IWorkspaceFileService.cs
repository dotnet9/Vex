using Vex.Core.Models;

namespace Vex.Core.Services;

public interface IWorkspaceFileService : IDisposable
{
        string? RootPath { get; }

        IReadOnlyList<string> RootPaths { get; }

    long Generation { get; }

    event EventHandler<WorkspaceFilesChangedEventArgs>? Changed;

        void Open(string rootPath);

        void AddRoot(string rootPath);

        void RemoveRoot(string rootPath);

    void Close();

    void Refresh();

    Task<WorkspaceDirectorySnapshot> GetDirectoryAsync(string path, bool refresh = false, CancellationToken cancellationToken = default);

    Task<IReadOnlyList<DocumentFile>> GetFilesAsync(CancellationToken cancellationToken = default);

    Task<string> GetPreviewAsync(string path, CancellationToken cancellationToken = default);

    bool IsCurrent(WorkspaceDirectorySnapshot snapshot);
}
