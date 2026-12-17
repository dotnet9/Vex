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

    public string SortKey { get; set; } = "group";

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
            .Where(path => !IsSkippedPath(Path.GetRelativePath(rootPath, path)) && DocumentStore.IsMarkdownFile(path))
            .OrderBy(path => path, StringComparer.OrdinalIgnoreCase)
            .ToList();
    }

    private FileNode BuildDirectory(DirectoryInfo directory, bool isRoot)
    {
        var entries = new List<(string Name, bool IsDirectory, FileSystemInfo Info)>();
        foreach (var sub in directory.EnumerateDirectories())
        {
            if (SkippedDirectoryNames.Contains(sub.Name, StringComparer.OrdinalIgnoreCase))
            {
                continue;
            }
            if (sub.Attributes.HasFlag(FileAttributes.Hidden) || sub.Attributes.HasFlag(FileAttributes.System))
            {
                continue;
            }
            entries.Add((sub.Name, true, sub));
        }
        foreach (var file in directory.EnumerateFiles())
        {
            if (file.Attributes.HasFlag(FileAttributes.Hidden) || file.Attributes.HasFlag(FileAttributes.System))
            {
                continue;
            }
            if (!DocumentStore.IsMarkdownFile(file.Name))
            {
                continue;
            }
            entries.Add((file.Name, false, file));
        }
        var children = new List<FileNode>();
        foreach (var entry in SortEntries(entries))
        {
            if (entry.IsDirectory)
            {
                children.Add(BuildDirectory((DirectoryInfo)entry.Info, isRoot: false));
            }
            else
            {
                children.Add(new FileNode
                {
                    Name = entry.Name,
                    FullPath = entry.Info.FullName,
                    IsDirectory = false,
                    Children = [],
                });
            }
        }
        return new FileNode
        {
            Name = directory.Name,
            FullPath = directory.FullName,
            IsDirectory = true,
            Children = children,
        };
    }

    private List<(string Name, bool IsDirectory, FileSystemInfo Info)> SortEntries(List<(string Name, bool IsDirectory, FileSystemInfo Info)> entries)
    {
        return SortKey switch
        {
            "alpha-asc" => entries.OrderBy(entry => entry.Name, StringComparer.OrdinalIgnoreCase).ToList(),
            "alpha-desc" => entries.OrderByDescending(entry => entry.Name, StringComparer.OrdinalIgnoreCase).ToList(),
            _ => entries
                .OrderByDescending(entry => entry.IsDirectory)
                .ThenBy(entry => entry.Name, StringComparer.OrdinalIgnoreCase)
                .ToList(),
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
