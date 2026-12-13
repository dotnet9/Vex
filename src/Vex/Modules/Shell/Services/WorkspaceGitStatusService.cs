using Avalonia.Threading;
using CodeWF.Toolkit.EventBus;
using Vex.Core.Messaging;
using Vex.Core.Models;
using Vex.Git;

namespace Vex.Modules.Shell.Services;

public sealed class WorkspaceGitStatusService : IDisposable
{
    private readonly object _gate = new();
    private readonly UiMarshal _marshal;
    private GitService? _git;
    private readonly List<GitService> _retired = [];
    private string? _gitRoot;
    private string? _pendingRoot;
    private Func<IReadOnlyList<DocumentFileNode>>? _rootsProvider;
    private bool _dirty;
    private bool _running;
    private bool _disposed;

        public delegate void UiMarshal(Action action);

    public WorkspaceGitStatusService(UiMarshal? uiMarshal = null)
    {
        _marshal = uiMarshal ?? (action => Dispatcher.UIThread.Post(action));
        EventBus.Default.Subscribe(this);
    }

        public void Bind(Func<IReadOnlyList<DocumentFileNode>> rootsProvider)
    {
        lock (_gate)
        {
            _rootsProvider = rootsProvider;
            _dirty = true;
        }

        EnsureWorker();
    }

    [EventHandler]
    public void ApplyDocumentFilesChanged(DocumentFilesChangedCommand command) => SetWorkspace(command.WorkspaceRootPath);

    [EventHandler]
    public void ApplyDocumentSaved(DocumentSavedCommand command) => RequestRefresh();

    [EventHandler]
    public void ApplyWorkspaceGitMutated(WorkspaceGitMutatedCommand command) => RequestRefresh();

        public void SetWorkspace(string? workspaceRoot)
    {
        
        
        
        var repoRoot = GitService.FindRepositoryRoot(workspaceRoot);
        lock (_gate)
        {
            _pendingRoot = workspaceRoot;
            var sameRoot = _gitRoot is not null && repoRoot is not null && SamePath(_gitRoot, repoRoot);
            if (!sameRoot)
            {
                if (_git is not null)
                {
                    _retired.Add(_git);
                }

                _git = null;
                _gitRoot = null;
                if (repoRoot is not null)
                {
                    _git = new GitService(repoRoot);
                    _gitRoot = repoRoot;
                }
            }

            
            _dirty = true;
        }

        EnsureWorker();
    }

    public void RequestRefresh()
    {
        lock (_gate)
        {
            _dirty = true;
        }

        EnsureWorker();
    }

        public async Task RefreshNowAsync()
    {
        lock (_gate)
        {
            _dirty = false;
        }

        if (ComputeLatest() is { } snapshot)
        {
            ApplySnapshot(snapshot.RepoRoot, snapshot.Statuses);
        }

        await Task.CompletedTask;
    }

    public void Dispose()
    {
        lock (_gate)
        {
            _disposed = true;
        }

        EventBus.Default.Unsubscribe(this);
        _git?.Dispose();
        foreach (var service in _retired)
        {
            service.Dispose();
        }

        _retired.Clear();
    }

    private void EnsureWorker()
    {
        lock (_gate)
        {
            if (_running || _disposed)
            {
                return;
            }

            _running = true;
        }

        _ = Task.Run(ProcessLoop);
    }

    private void ProcessLoop()
    {
        while (true)
        {
            lock (_gate)
            {
                if (_disposed || !_dirty)
                {
                    _running = false;
                    return;
                }

                _dirty = false;
            }

            var snapshot = ComputeLatest();
            if (snapshot is null)
            {
                continue;
            }

            _marshal(() => ApplySnapshot(snapshot.Value.RepoRoot, snapshot.Value.Statuses));
        }
    }

        private (string RepoRoot, Dictionary<string, WorkspaceGitStatus> Statuses)? ComputeLatest()
    {
        string? repoRoot;
        GitService? git;
        lock (_gate)
        {
            repoRoot = _gitRoot;
            git = _git;
        }

        if (repoRoot is null || git is null)
        {
            return (string.Empty, new Dictionary<string, WorkspaceGitStatus>(StringComparer.OrdinalIgnoreCase));
        }

        var statuses = new Dictionary<string, WorkspaceGitStatus>(StringComparer.OrdinalIgnoreCase);
        GitService[] retired;
        lock (_gate)
        {
            retired = [.. _retired];
            _retired.Clear();
        }

        try
        {
            var changed = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            foreach (var item in git.Status())
            {
                var relative = item.FilePath.Replace('\\', '/');
                changed.Add(relative);
                if (item.State.HasFlag(LibGit2Sharp.FileStatus.NewInWorkdir))
                {
                    
                    continue;
                }

                var absolute = Path.Combine(repoRoot, relative.Replace('/', Path.DirectorySeparatorChar));
                statuses[absolute] = MapKind(item.State);
            }

            foreach (var tracked in git.TrackedIndexPaths())
            {
                if (changed.Contains(tracked))
                {
                    continue;
                }

                statuses[Path.Combine(repoRoot, tracked.Replace('/', Path.DirectorySeparatorChar))] =
                    WorkspaceGitStatus.TrackedClean;
            }
        }
        catch (Exception exception)
        {
            CodeWF.Toolkit.Logging.Logger.Warn($"[WorkspaceGitStatusService] {exception}", exception);
            DisposeRetired(retired);
            System.Diagnostics.Debug.WriteLine($"Git status refresh failed: {exception.Message}");
            return null;
        }

        
        DisposeRetired(retired);
        return (repoRoot, statuses);
    }

    private void DisposeRetired(GitService[] retired)
    {
        foreach (var service in retired)
        {
            service.Dispose();
        }
    }

    private void ApplySnapshot(string repoRoot, IReadOnlyDictionary<string, WorkspaceGitStatus> statuses)
    {
        string? expected;
        Func<IReadOnlyList<DocumentFileNode>>? provider;
        lock (_gate)
        {
            expected = _pendingRoot;
            provider = _rootsProvider;
        }

        if (provider is null)
        {
            return;
        }

        
        
        
        var effective = SamePath(expected, repoRoot) || IsWorkspaceWithinRepository(expected, repoRoot)
            ? statuses
            : new Dictionary<string, WorkspaceGitStatus>(StringComparer.OrdinalIgnoreCase);
        WorkspaceGitStatusTree.Apply(provider(), effective);
    }

    private static bool IsWorkspaceWithinRepository(string? workspaceRoot, string? repoRoot)
    {
        if (string.IsNullOrWhiteSpace(workspaceRoot) || string.IsNullOrWhiteSpace(repoRoot))
        {
            return false;
        }

        var relative = Path.GetRelativePath(repoRoot, workspaceRoot);
        return relative == "." || (!relative.StartsWith("..", StringComparison.Ordinal)
            && !Path.IsPathRooted(relative));
    }

    private static WorkspaceGitStatus MapKind(LibGit2Sharp.FileStatus state)
    {
        if (state.HasFlag(LibGit2Sharp.FileStatus.Conflicted)) return WorkspaceGitStatus.Conflicted;
        if (state.HasFlag(LibGit2Sharp.FileStatus.NewInWorkdir)) return WorkspaceGitStatus.Untracked;
        if (state.HasFlag(LibGit2Sharp.FileStatus.NewInIndex)) return WorkspaceGitStatus.New;
        if (state.HasFlag(LibGit2Sharp.FileStatus.DeletedFromWorkdir)
            || state.HasFlag(LibGit2Sharp.FileStatus.DeletedFromIndex)) return WorkspaceGitStatus.Deleted;
        if (state.HasFlag(LibGit2Sharp.FileStatus.RenamedInWorkdir)
            || state.HasFlag(LibGit2Sharp.FileStatus.RenamedInIndex)) return WorkspaceGitStatus.Renamed;
        if (state.HasFlag(LibGit2Sharp.FileStatus.ModifiedInWorkdir)
            || state.HasFlag(LibGit2Sharp.FileStatus.ModifiedInIndex)) return WorkspaceGitStatus.Modified;
        return WorkspaceGitStatus.None;
    }

    private static bool SamePath(string? left, string? right) =>
        string.Equals(left, right, OperatingSystem.IsWindows() ? StringComparison.OrdinalIgnoreCase : StringComparison.Ordinal);
}
