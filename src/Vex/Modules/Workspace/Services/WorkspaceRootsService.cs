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

    public bool IsMounted(string path) =>
        _roots.Any(r => string.Equals(r.Path, path, StringComparison.OrdinalIgnoreCase));

    public WorkspaceRoot Mount(string path)
    {
        if (IsMounted(path))
        {
            return _roots.First(r => string.Equals(r.Path, path, StringComparison.OrdinalIgnoreCase));
        }
        var tree = _fileTree.LoadTree(path)
            ?? throw new DirectoryNotFoundException("文件夹不存在：" + path);
        var root = new WorkspaceRoot(path, System.IO.Path.GetFileName(path), tree.Children);
        _roots.Add(root);
        _activeRootPath ??= path;
        RootsChanged?.Invoke();
        return root;
    }

    public bool Remove(string path)
    {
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
            var tree = _fileTree.LoadTree(_roots[i].Path);
            if (tree is not null)
            {
                _roots[i] = _roots[i] with { Tree = tree.Children };
            }
        }
        RootsChanged?.Invoke();
    }

    public void SetActive(string path)
    {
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
