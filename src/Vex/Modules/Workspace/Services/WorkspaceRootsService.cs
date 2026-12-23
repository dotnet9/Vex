using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;

namespace Vex.Modules.Workspace.Services;

public sealed record WorkspaceRoot(string Path, string Name, IReadOnlyList<FileNode> Tree);

public sealed class WorkspaceRootsService
{
    private static readonly StringComparison PathComparison = OperatingSystem.IsWindows() ? StringComparison.OrdinalIgnoreCase : StringComparison.Ordinal;
    private static readonly StringComparer PathComparer = OperatingSystem.IsWindows() ? StringComparer.OrdinalIgnoreCase : StringComparer.Ordinal;
    private readonly FileTreeService _fileTree;
    private readonly List<WorkspaceRoot> _roots = [];
    private readonly Dictionary<string, string> _sorts = new(OperatingSystem.IsWindows() ? StringComparer.OrdinalIgnoreCase : StringComparer.Ordinal);

    public IReadOnlyDictionary<string, string> Sorts => _sorts;
    public string SortFor(string? root) => root is null ? _fileTree.SortKey : _sorts.GetValueOrDefault(Normalize(root), _fileTree.SortKey);

    public void SetSort(string path, string sort)
    {
        if (!IsMounted(path) || sort is not ("group" or "alpha-asc" or "alpha-desc" or "natural" or "natural-desc" or "modified" or "created")) return;
        path = Normalize(path);
        _sorts[path] = sort;
        ReloadTree(path);
    }

    public void ClearSort(string path)
    {
        if (!IsMounted(path)) return;
        if (_sorts.Remove(Normalize(path))) ReloadTree(path);
    }
    private readonly Dictionary<string, string> _assignments = new(PathComparer);
    private string? _activeRootPath;

    public event Action? RootsChanged;

    public WorkspaceRootsService(FileTreeService fileTree)
    {
        _fileTree = fileTree;
    }

    public IReadOnlyList<WorkspaceRoot> Roots => _roots;

    public Dictionary<string, string> Assignments => new(_assignments, PathComparer);

    public WorkspaceRoot? OwnerOf(string path)
    {
        var fullPath = Path.GetFullPath(path);
        if (_assignments.TryGetValue(fullPath, out var target))
            return _roots.FirstOrDefault(root => string.Equals(root.Path, target, PathComparison));
        return PhysicalRoot(fullPath);
    }

    public WorkspaceRoot? PhysicalRoot(string file) => _roots
        .Where(root => ContainsFile(root.Path, file)).MaxBy(root => root.Path.Length);

    public bool Assign(string file, string target)
    {
        var path = Path.GetFullPath(file);
        var root = PhysicalRoot(path);
        if (root is null || !IsMounted(target) || !DocumentStore.IsMarkdownFile(path) || !File.Exists(path)) return false;
        var destination = Normalize(target);
        if (string.Equals(root.Path, destination, PathComparison))
            _assignments.Remove(path);
        else
            _assignments[path] = destination;
        return true;
    }

    public bool UpdateAssignment(string path, string? renamed)
    {
        if (!_assignments.Remove(Path.GetFullPath(path), out var target)) return false;
        if (renamed is not null) Assign(renamed, target);
        return true;
    }

    public IReadOnlyList<WorkspaceRoot> WorkspaceTrees()
    {
        if (_assignments.Count == 0) return _roots.ToArray();
        var files = new Dictionary<string, FileNode>(PathComparer);
        IReadOnlyList<FileNode> Filter(IReadOnlyList<FileNode> children)
        {
            var result = new List<FileNode>(children.Count);
            foreach (var child in children)
            {
                if (child.IsDirectory)
                    result.Add(new FileNode { Name = child.Name, FullPath = child.FullPath, IsDirectory = true, Children = Filter(child.Children) });
                else if (_assignments.ContainsKey(child.FullPath))
                    files[child.FullPath] = child;
                else result.Add(child);
            }
            return result;
        }
        var roots = _roots.Select(root => root with { Tree = Filter(root.Tree) }).ToArray();
        for (var i = 0; i < roots.Length; i++)
        {
            var root = roots[i];
            var assigned = files.Values.Where(file => string.Equals(_assignments[file.FullPath], root.Path, PathComparison));
            roots[i] = root with { Tree = _fileTree.SortNodes(root.Tree.Concat(assigned), SortFor(root.Path)) };
        }
        return roots;
    }

    public string? ActiveRootPath => _activeRootPath;

    public static IReadOnlyCollection<object> RestoreExpansion(IEnumerable<string> roots,
        IEnumerable<string> previousRoots, IEnumerable<string> expanded)
    {
        var comparer = OperatingSystem.IsWindows() ? StringComparer.OrdinalIgnoreCase : StringComparer.Ordinal;
        var previous = new HashSet<string>(previousRoots, comparer);
        var open = new HashSet<string>(expanded, comparer);
        foreach (var root in roots)
        {
            if (!previous.Contains(root)) open.Add(root);
        }
        return open.Cast<object>().ToArray();
    }

    public static string Normalize(string path) => System.IO.Path.TrimEndingDirectorySeparator(System.IO.Path.GetFullPath(path));

    public static bool ContainsFile(string root, string? path)
    {
        if (path is null) return false;
        var relative = Path.GetRelativePath(Normalize(root), Path.GetFullPath(path));
        return !Path.IsPathRooted(relative) && relative != ".." && !relative.StartsWith(".." + Path.DirectorySeparatorChar, StringComparison.Ordinal);
    }

    public bool IsMounted(string path) =>
        _roots.Any(r => string.Equals(r.Path, Normalize(path), PathComparison));

    public WorkspaceRoot Mount(string path)
    {
        path = Normalize(path);
        if (IsMounted(path))
        {
            return _roots.First(r => string.Equals(r.Path, path, PathComparison));
        }
        var tree = _fileTree.LoadTree(path)
            ?? throw new DirectoryNotFoundException(Vex.Core.Lang.T(Vex.Core.Lang.Workspace.FolderNotFoundFormat, path));
        var name = System.IO.Path.GetFileName(path);
        var root = new WorkspaceRoot(path, name.Length == 0 ? path : name, tree.Children);
        _roots.Add(root);
        _activeRootPath ??= path;
        RootsChanged?.Invoke();
        return root;
    }

    public bool Remove(string path)
    {
        path = Normalize(path);
        var removed = _roots.RemoveAll(r => string.Equals(r.Path, path, PathComparison)) > 0;
        if (removed)
        {
            _sorts.Remove(path);
            foreach (var (file, destination) in _assignments.ToArray())
                if (!IsMounted(destination) || PhysicalRoot(file) is null) _assignments.Remove(file);
            if (_activeRootPath == path || (_activeRootPath is not null && IsMounted(_activeRootPath) is false))
            {
                _activeRootPath = _roots.FirstOrDefault()?.Path;
            }
            RootsChanged?.Invoke();
        }
        return removed;
    }

    public void ReloadTrees()
    {
        for (var i = 0; i < _roots.Count; i++)
        {
            _roots[i] = _roots[i] with { Path = Normalize(_roots[i].Path) };
            var tree = _fileTree.LoadTree(_roots[i].Path, SortFor(_roots[i].Path));
            if (tree is not null)
            {
                _roots[i] = _roots[i] with { Tree = tree.Children };
            }
        }
        RootsChanged?.Invoke();
    }

    public FileNode? ReloadTree(string path)
    {
        var index = _roots.FindIndex(root => string.Equals(root.Path, path, PathComparison));
        if (index < 0) return null;
        var tree = _fileTree.LoadTree(path, SortFor(path));
        if (tree is null) return null;
        _roots[index] = _roots[index] with { Tree = tree.Children };
        RootsChanged?.Invoke();
        return tree;
    }

    public void SetActive(string path)
    {
        path = Normalize(path);
        if (IsMounted(path))
        {
            _activeRootPath = path;
        }
    }

    public WorkspaceRoot? ActiveRoot() =>
        _activeRootPath is null
            ? null
            : _roots.FirstOrDefault(r => string.Equals(r.Path, _activeRootPath, PathComparison));

    public IReadOnlyList<FileSearchResult> SearchAll(string query, bool caseSensitive, int maxHitsPerFile)
    {
        var results = new List<FileSearchResult>();
        foreach (var root in _roots)
        {
            var found = FullTextSearchService.SearchAsync(root.Path, query, caseSensitive, maxHitsPerFile)
                .GetAwaiter().GetResult();
            results.AddRange(found);
        }
        return results;
    }
}
