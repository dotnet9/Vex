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
    public bool IsDocument { get; init; }
    public DateTimeOffset LastWriteTime { get; init; }
    public DateTimeOffset CreationTime { get; init; }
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

    public static readonly IComparer<string> NaturalComparer =
        Comparer<string>.Create((x, y) => CompareNatural(x, y));

    public string SortKey { get; set; } = "group";

    public FileTreeService(DocumentStore documentStore)
    {
        _documentStore = documentStore;
    }

    public int CountMarkdownFiles(FileNode node)
    {
        if (node.IsDirectory is false)
        {
            return node.IsDocument ? 1 : 0;
        }
        var total = 0;
        foreach (var child in node.Children)
        {
            total += CountMarkdownFiles(child);
        }
        return total;
    }

    public FileNode? LoadTree(string rootPath, string? sort = null)
    {
        if (!Directory.Exists(rootPath))
        {
            return null;
        }
        return BuildDirectory(new DirectoryInfo(rootPath), sort ?? SortKey);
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

    private FileNode BuildDirectory(DirectoryInfo directory, string sort)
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
            if (!DocumentStore.IsMarkdownFile(file.Name) && !DocumentStore.IsAttachmentFile(file.Name))
            {
                continue;
            }
            entries.Add((file.Name, false, file));
        }
        var children = new List<FileNode>();
        foreach (var entry in entries)
        {
            if (entry.IsDirectory)
            {
                children.Add(BuildDirectory((DirectoryInfo)entry.Info, sort));
            }
            else
            {
                children.Add(new FileNode
                {
                    Name = entry.Name,
                    FullPath = entry.Info.FullName,
                    IsDirectory = false,
                    IsDocument = DocumentStore.IsMarkdownFile(entry.Name),
                    LastWriteTime = new DateTimeOffset(entry.Info.LastWriteTimeUtc),
                    CreationTime = new DateTimeOffset(entry.Info.CreationTimeUtc),
                    Children = [],
                });
            }
        }
        return new FileNode
        {
            Name = directory.Name,
            FullPath = directory.FullName,
            IsDirectory = true,
            LastWriteTime = new DateTimeOffset(directory.LastWriteTimeUtc),
            CreationTime = new DateTimeOffset(directory.CreationTimeUtc),
            Children = SortNodes(children, sort),
        };
    }

    public IReadOnlyList<FileNode> SortNodes(IEnumerable<FileNode> entries, string? sort = null)
    {
        return (sort ?? SortKey) switch
        {
            "alpha-asc" => entries.OrderBy(entry => entry.Name, StringComparer.OrdinalIgnoreCase).ToList(),
            "alpha-desc" => entries.OrderByDescending(entry => entry.Name, StringComparer.OrdinalIgnoreCase).ToList(),
            "natural" => entries.OrderBy(entry => entry.Name, NaturalComparer).ToList(),
            "natural-desc" => entries.OrderByDescending(entry => entry.Name, NaturalComparer).ToList(),
            "modified" => entries
                .OrderByDescending(entry => entry.IsDirectory)
                .ThenBy(entry => entry.IsDirectory ? entry.Name : string.Empty, StringComparer.OrdinalIgnoreCase)
                .ThenBy(entry => entry.LastWriteTime)
                .ThenBy(entry => entry.Name, StringComparer.OrdinalIgnoreCase)
                .ToList(),
            "created" => entries
                .OrderByDescending(entry => entry.IsDirectory)
                .ThenBy(entry => entry.IsDirectory ? entry.Name : string.Empty, StringComparer.OrdinalIgnoreCase)
                .ThenBy(entry => entry.CreationTime)
                .ThenBy(entry => entry.Name, StringComparer.OrdinalIgnoreCase)
                .ToList(),
            _ => entries
                .OrderByDescending(entry => entry.IsDirectory)
                .ThenBy(entry => entry.Name, StringComparer.OrdinalIgnoreCase)
                .ToList(),
        };
    }

    public static int CompareNatural(string? x, string? y)
    {
        if (ReferenceEquals(x, y)) return 0;
        if (x is null) return -1;
        if (y is null) return 1;
        var xi = 0;
        var yi = 0;
        while (xi < x.Length && yi < y.Length)
        {
            if (char.IsDigit(x[xi]) && char.IsDigit(y[yi]))
            {
                var xStart = xi;
                var yStart = yi;
                while (xi < x.Length && char.IsDigit(x[xi])) xi++;
                while (yi < y.Length && char.IsDigit(y[yi])) yi++;
                var xValue = x.AsSpan(xStart, xi - xStart).TrimStart('0');
                var yValue = y.AsSpan(yStart, yi - yStart).TrimStart('0');
                if (xValue.Length != yValue.Length)
                {
                    return xValue.Length.CompareTo(yValue.Length);
                }
                var numeric = xValue.SequenceCompareTo(yValue);
                if (numeric != 0)
                {
                    return numeric;
                }
            }
            else
            {
                var xUpper = char.ToUpperInvariant(x[xi]);
                var yUpper = char.ToUpperInvariant(y[yi]);
                if (xUpper != yUpper)
                {
                    return xUpper.CompareTo(yUpper);
                }
                xi++;
                yi++;
            }
        }
        return (x.Length - xi).CompareTo(y.Length - yi);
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
