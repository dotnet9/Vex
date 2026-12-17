using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;

namespace Vex.Modules.Workspace.Services;

public sealed class FileNode
{
    public string Name { get; init; } = string.Empty;
    public string FullPath { get; init; } = string.Empty;
    public bool IsDirectory { get; init; }
    public IReadOnlyList<FileNode> Children { get; init; } = [];
}

public sealed class FileTreeService
{
    private static readonly string[] SkippedDirectoryNames =
    [
        ".git", ".github", ".vs", ".vscode", ".idea", "bin", "obj", "node_modules",
        "packages", "temp_files", "temp_nugets", ".claude", ".zcode",
    ];

    private readonly DocumentStore _documentStore;

    public FileTreeService(DocumentStore documentStore)
    {
        _documentStore = documentStore;
    }

    public int CountMarkdownFiles(FileNode node)
    {
        if (node.IsDirectory is false)
        {
            return 1;
        }
        var total = 0;
        foreach (var child in node.Children)
        {
            total += CountMarkdownFiles(child);
        }
        return total;
    }

    public FileNode? LoadTree(string rootPath)
    {
        if (!Directory.Exists(rootPath))
        {
            return null;
        }
        return BuildDirectory(new DirectoryInfo(rootPath), isRoot: true);
    }

    public IReadOnlyList<string> ListMarkdownFiles(string rootPath)
    {
        if (!Directory.Exists(rootPath))
        {
            return [];
        }
        return Directory.EnumerateFiles(rootPath, "*", SearchOption.AllDirectories)
            .Where(path => !IsSkippedPath(path) && DocumentStore.IsMarkdownFile(path))
            .OrderBy(path => path, StringComparer.OrdinalIgnoreCase)
            .ToList();
    }

    private FileNode BuildDirectory(DirectoryInfo directory, bool isRoot)
    {
        var children = new List<FileNode>();
        foreach (var sub in directory.EnumerateDirectories().OrderBy(d => d.Name, StringComparer.OrdinalIgnoreCase))
        {
            if (SkippedDirectoryNames.Contains(sub.Name, StringComparer.OrdinalIgnoreCase))
            {
                continue;
            }
            if (sub.Attributes.HasFlag(FileAttributes.Hidden) || sub.Attributes.HasFlag(FileAttributes.System))
            {
                continue;
            }
            children.Add(BuildDirectory(sub, isRoot: false));
        }
        foreach (var file in directory.EnumerateFiles().OrderBy(f => f.Name, StringComparer.OrdinalIgnoreCase))
        {
            if (file.Attributes.HasFlag(FileAttributes.Hidden) || file.Attributes.HasFlag(FileAttributes.System))
            {
                continue;
            }
            if (!DocumentStore.IsMarkdownFile(file.Name))
            {
                continue;
            }
            children.Add(new FileNode
            {
                Name = file.Name,
                FullPath = file.FullName,
                IsDirectory = false,
                Children = [],
            });
        }
        return new FileNode
        {
            Name = isRoot ? directory.FullName : directory.Name,
            FullPath = directory.FullName,
            IsDirectory = true,
            Children = children,
        };
    }

    private static bool IsSkippedPath(string path)
    {
        var relative = path;
        foreach (var segment in relative.Split(Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar))
        {
            if (SkippedDirectoryNames.Contains(segment, StringComparer.OrdinalIgnoreCase))
            {
                return true;
            }
        }
        return false;
    }
}
