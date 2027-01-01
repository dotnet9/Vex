using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;

namespace Vex.Modules.Workspace.Services;

public sealed record DocumentHistoryEntry(string FilePath, DateTime SavedAt, long Length, string StorageName);

public sealed record HistoryDiffLine(string Text, string Kind);

public static class DocumentHistoryDiff
{
    public const int MaxLines = 400;

    public static IReadOnlyList<HistoryDiffLine> DiffLines(string current, string version)
    {
        var left = current.Replace("\r\n", "\n").Split('\n');
        var right = version.Replace("\r\n", "\n").Split('\n');
        var prefix = 0;
        while (prefix < left.Length && prefix < right.Length && left[prefix] == right[prefix]) prefix++;
        var tailLeft = left.Length;
        var tailRight = right.Length;
        while (tailLeft > prefix && tailRight > prefix && left[tailLeft - 1] == right[tailRight - 1])
        {
            tailLeft--;
            tailRight--;
        }
        var lines = new List<HistoryDiffLine>();
        for (var index = 0; index < prefix && lines.Count < MaxLines; index++) lines.Add(new HistoryDiffLine(left[index], "ctx"));
        var deletions = tailLeft - prefix;
        var additions = tailRight - prefix;
        for (var index = 0; index < Math.Max(deletions, additions) && lines.Count < MaxLines; index++)
        {
            if (index < deletions) lines.Add(new HistoryDiffLine(left[prefix + index], "del"));
            if (index < additions) lines.Add(new HistoryDiffLine(right[prefix + index], "add"));
        }
        for (var index = tailLeft; index < left.Length && lines.Count < MaxLines; index++) lines.Add(new HistoryDiffLine(left[index], "ctx"));
        return lines;
    }
}

public sealed class DocumentHistoryStore
{
    public const int MaxEntriesPerFile = 50;

    private readonly string _rootDirectory;
    private readonly object _gate = new();

    public DocumentHistoryStore(string rootDirectory)
    {
        _rootDirectory = rootDirectory;
    }

    public void Record(string filePath, string content) => Record(filePath, content, DateTime.Now);

    internal void Record(string filePath, string content, DateTime timestamp)
    {
        if (string.IsNullOrWhiteSpace(filePath)) return;
        try
        {
            var directory = EntryDirectory(filePath);
            Directory.CreateDirectory(directory);
            var name = timestamp.ToString("yyyyMMdd-HHmmss-fff", System.Globalization.CultureInfo.InvariantCulture) + ".md";
            var target = Path.Combine(directory, name);
            if (File.Exists(target)) return;
            File.WriteAllText(target, content, new System.Text.UTF8Encoding(false));
            Prune(directory);
        }
        catch (Exception error) when (error is IOException or UnauthorizedAccessException)
        {
            CodeWF.Toolkit.Logging.Logger.Warn($"[DocumentHistory] {error.Message}", error);
        }
    }

    public IReadOnlyList<DocumentHistoryEntry> List(string filePath)
    {
        try
        {
            var directory = EntryDirectory(filePath);
            if (!Directory.Exists(directory)) return [];
            return Directory.EnumerateFiles(directory, "*.md")
                .Select(ToEntry)
                .OfType<DocumentHistoryEntry>()
                .OrderByDescending(entry => entry.SavedAt)
                .ToArray();
        }
        catch (Exception error) when (error is IOException or UnauthorizedAccessException)
        {
            CodeWF.Toolkit.Logging.Logger.Warn($"[DocumentHistory] {error.Message}", error);
            return [];
        }
    }

    public string? Read(string filePath, DocumentHistoryEntry entry)
    {
        try
        {
            var path = Path.Combine(EntryDirectory(filePath), entry.StorageName);
            return File.ReadAllText(path);
        }
        catch (Exception error) when (error is IOException or UnauthorizedAccessException)
        {
            CodeWF.Toolkit.Logging.Logger.Warn($"[DocumentHistory] {error.Message}", error);
            return null;
        }
    }

    public void Clear(string filePath)
    {
        try
        {
            var directory = EntryDirectory(filePath);
            if (!Directory.Exists(directory)) return;
            Directory.Delete(directory, recursive: true);
        }
        catch (Exception error) when (error is IOException or UnauthorizedAccessException)
        {
            CodeWF.Toolkit.Logging.Logger.Warn($"[DocumentHistory] {error.Message}", error);
        }
    }

    private void Prune(string directory)
    {
        var files = Directory.EnumerateFiles(directory, "*.md")
            .Select(path => (Path: path, Info: new FileInfo(path)))
            .OrderBy(info => info.Info.LastWriteTimeUtc)
            .ToArray();
        for (var index = 0; index < files.Length - MaxEntriesPerFile; index++)
        {
            try
            {
                File.Delete(files[index].Path);
            }
            catch (Exception error) when (error is IOException or UnauthorizedAccessException)
            {
                CodeWF.Toolkit.Logging.Logger.Warn($"[DocumentHistory] {error.Message}", error);
                break;
            }
        }
    }

    private static DocumentHistoryEntry? ToEntry(string path)
    {
        try
        {
            var info = new FileInfo(path);
            var savedAt = ParseTimestamp(Path.GetFileNameWithoutExtension(path));
            if (savedAt is null) return null;
            return new DocumentHistoryEntry(string.Empty, savedAt.Value, info.Length, Path.GetFileName(path));
        }
        catch (Exception error) when (error is IOException or UnauthorizedAccessException)
        {
            CodeWF.Toolkit.Logging.Logger.Warn($"[DocumentHistory] {Path.GetFileName(path)}: {error.Message}", error);
            return null;
        }
    }

    internal static DateTime? ParseTimestamp(string name)
    {
        if (!DateTime.TryParseExact(name, "yyyyMMdd-HHmmss-fff", System.Globalization.CultureInfo.InvariantCulture,
            System.Globalization.DateTimeStyles.None, out var value)) return null;
        return value;
    }

    internal string EntryDirectory(string filePath)
    {
        var identity = Path.GetFullPath(filePath);
        if (OperatingSystem.IsWindows()) identity = identity.ToUpperInvariant();
        var hash = Convert.ToHexString(System.Security.Cryptography.SHA256.HashData(System.Text.Encoding.UTF8.GetBytes(identity)));
        return Path.Combine(_rootDirectory, hash);
    }
}
