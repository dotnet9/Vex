using System;
using System.Collections.Generic;
using System.IO;
using Vex.Git;

namespace Vex.Modules.Workspace.Services;

public sealed class WorkspaceGitStatusService
{
    private readonly object _gate = new();
    private readonly Dictionary<string, string> _badgeByPath = new(StringComparer.OrdinalIgnoreCase);
    private readonly HashSet<string> _repositoryRoots = new(StringComparer.OrdinalIgnoreCase);

    public int Version { get; private set; }

    public void Refresh(IReadOnlyList<string> workspaceRoots)
    {
        var next = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
        var roots = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        foreach (var workspaceRoot in workspaceRoots)
        {
            if (string.IsNullOrWhiteSpace(workspaceRoot) || Directory.Exists(workspaceRoot) is false)
            {
                continue;
            }
            var repositoryRoot = GitService.FindRepositoryRoot(workspaceRoot);
            if (repositoryRoot is null)
            {
                continue;
            }
            roots.Add(Normalize(repositoryRoot));
            using var service = new GitService(repositoryRoot);
            foreach (var change in service.Changes())
            {
                var absolute = Path.GetFullPath(Path.Combine(repositoryRoot, change.Path.Replace('/', '\\')));
                next[Normalize(absolute)] = LetterFor(change.Kind);
            }
            foreach (var tracked in service.TrackedIndexPaths())
            {
                var absolute = Normalize(Path.GetFullPath(Path.Combine(repositoryRoot, tracked.Replace('/', '\\'))));
                next.TryAdd(absolute, "T");
            }
        }
        lock (_gate)
        {
            _badgeByPath.Clear();
            foreach (var pair in next)
            {
                _badgeByPath[pair.Key] = pair.Value;
            }
            _repositoryRoots.Clear();
            foreach (var root in roots)
            {
                _repositoryRoots.Add(root);
            }
            Version++;
        }
    }

    public string? BadgeFor(string filePath)
    {
        lock (_gate)
        {
            return _badgeByPath.TryGetValue(Normalize(filePath), out var badge) ? badge : null;
        }
    }

    private static string LetterFor(GitChangeKind kind)
    {
        return kind switch
        {
            GitChangeKind.Added => "A",
            GitChangeKind.Deleted => "D",
            GitChangeKind.Renamed => "R",
            GitChangeKind.Untracked => "?",
            GitChangeKind.Conflicted => "!",
            _ => "M",
        };
    }

    private static string Normalize(string path)
    {
        return RepoPaths.Resolve(path).Replace('/', '\\').TrimEnd('\\');
    }
}
