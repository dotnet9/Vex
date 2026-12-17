using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;

namespace Vex.Modules.Workspace.Services;

public sealed record WorkspaceRoot(string Path, string Name, IReadOnlyList<FileNode> Tree);

public sealed class WorkspaceRootsService
{
    private readonly FileTreeService _fileTree;
    private readonly List<WorkspaceRoot> _roots = [];
    private string? _activeRootPath;

    public event Action? RootsChanged;

    public WorkspaceRootsService(FileTreeService fileTree)
    {
        _fileTree = fileTree;
    }

    public IReadOnlyList<WorkspaceRoot> Roots => _roots;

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
        _roots.Any(r => string.Equals(r.Path, Normalize(path), StringComparison.OrdinalIgnoreCase));

    public WorkspaceRoot Mount(string path)
    {
        path = Normalize(path);
        if (IsMounted(path))
        {
            return _roots.First(r => string.Equals(r.Path, path, StringComparison.OrdinalIgnoreCase));
        }
        var tree = _fileTree.LoadTree(path)
            ?? throw new DirectoryNotFoundException("文件夹不存在：" + path);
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
        var removed = _roots.RemoveAll(r => string.Equals(r.Path, path, StringComparison.OrdinalIgnoreCase)) > 0;
        if (removed)
        {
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
            var tree = _fileTree.LoadTree(_roots[i].Path);
            if (tree is not null)
            {
                _roots[i] = _roots[i] with { Tree = tree.Children };
            }
        }
        RootsChanged?.Invoke();
    }

    public FileNode? ReloadTree(string path)
    {
        var index = _roots.FindIndex(root => string.Equals(root.Path, path, StringComparison.OrdinalIgnoreCase));
        if (index < 0) return null;
        var tree = _fileTree.LoadTree(path);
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
            : _roots.FirstOrDefault(r => string.Equals(r.Path, _activeRootPath, StringComparison.OrdinalIgnoreCase));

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
