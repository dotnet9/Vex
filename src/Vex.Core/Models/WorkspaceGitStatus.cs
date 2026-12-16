namespace Vex.Core.Models;

public enum WorkspaceGitStatus
{
    None,
    TrackedClean,
    New,
    Untracked,
    Modified,
    Renamed,
    Deleted,
    Conflicted,
}

public static class WorkspaceGitStatusTree
{
        public static int Priority(WorkspaceGitStatus status) => status switch
    {
        WorkspaceGitStatus.Conflicted => 6,
        WorkspaceGitStatus.Deleted => 5,
        WorkspaceGitStatus.Modified => 4,
        WorkspaceGitStatus.Renamed => 3,
        WorkspaceGitStatus.New => 2,
        WorkspaceGitStatus.TrackedClean => 1,
        WorkspaceGitStatus.Untracked => 0,
        _ => 0,
    };

        public static bool IsChange(WorkspaceGitStatus status) =>
        status is WorkspaceGitStatus.Conflicted or WorkspaceGitStatus.Deleted
            or WorkspaceGitStatus.Modified or WorkspaceGitStatus.Renamed or WorkspaceGitStatus.New;

        public static int Apply(IReadOnlyList<DocumentFileNode> roots, IReadOnlyDictionary<string, WorkspaceGitStatus> statuses)
    {
        ArgumentNullException.ThrowIfNull(roots);
        ArgumentNullException.ThrowIfNull(statuses);

        var changed = 0;
        foreach (var root in roots)
        {
            changed += ApplyNode(root, statuses);
        }

        return changed;
    }

    private static int ApplyNode(DocumentFileNode node, IReadOnlyDictionary<string, WorkspaceGitStatus> statuses)
    {
        var changed = 0;
        if (node.IsFolder)
        {
            foreach (var child in node.Children)
            {
                changed += ApplyNode(child, statuses);
            }

            var aggregate = AggregateChildren(node.Children);
            if (node.GitStatus != aggregate)
            {
                node.GitStatus = aggregate;
                changed++;
            }

            return changed;
        }

        var status = statuses.TryGetValue(node.Path, out var value) ? value : WorkspaceGitStatus.None;
        if (node.GitStatus != status)
        {
            node.GitStatus = status;
            changed++;
        }

        return changed;
    }

    private static WorkspaceGitStatus AggregateChildren(IEnumerable<DocumentFileNode> children)
    {
        WorkspaceGitStatus best = WorkspaceGitStatus.None;
        foreach (var child in children)
        {
            
            
            if (!IsChange(child.GitStatus))
            {
                continue;
            }

            if (Priority(child.GitStatus) > Priority(best))
            {
                best = child.GitStatus;
            }
        }

        return best;
    }
}
