using System;
using System.IO;
using System.Linq;
using System.Text;
using System.Threading.Tasks;
using CodeWF.Toolkit.EventBus;
using Vex.Core.Messaging;

namespace Vex.Modules.Workspace.Services;

public sealed class DocumentSnapshot
{
    public string FilePath { get; init; } = string.Empty;
    public string Markdown { get; init; } = string.Empty;
    public Encoding Encoding { get; init; } = new UTF8Encoding(false);
}

public sealed class DocumentStore
{
    private static readonly string[] SupportedExtensions = [".md", ".markdown", ".mdown", ".txt"];

    private readonly DocumentHistory _history = new();

    public DocumentStore()
    {
        _history.Reset(Markdown);
    }

    public string? FilePath { get; private set; }

    public string Markdown { get; private set; } = string.Empty;

    public string SavedBaseline { get; private set; } = string.Empty;

    public Encoding Encoding { get; private set; } = new UTF8Encoding(false);

    public bool IsDirty => !string.Equals(Markdown, SavedBaseline, StringComparison.Ordinal);

    public bool HasPath => !string.IsNullOrEmpty(FilePath);

    public DateTime SavedAtUtc { get; private set; } = DateTime.MinValue;

    public bool HasExternalChanges()
    {
        if (!HasPath || !File.Exists(FilePath!))
        {
            return false;
        }
        try
        {
            var current = File.ReadAllText(FilePath!, Encoding);
            return !string.Equals(current, SavedBaseline, StringComparison.Ordinal);
        }
        catch (IOException)
        {
            return false;
        }
    }

    public bool CanUndo => _history.CanUndo;

    public bool CanRedo => _history.CanRedo;

    public ContentChange? TryUndo()
    {
        var target = _history.TryUndo();
        return target is null ? null : ReplaceTracked(target);
    }

    public ContentChange? TryRedo()
    {
        var target = _history.TryRedo();
        return target is null ? null : ReplaceTracked(target);
    }

    private ContentChange ReplaceTracked(string target)
    {
        var change = DocumentHistory.LocateChange(Markdown, target);
        Markdown = change.Markdown;
        EventBus.Default.Publish(new MarkdownTextChangedCommand(
            Markdown, 1, 1, Markdown.Count(c => c == '\n') + 1));
        return change;
    }

    public static bool IsMarkdownFile(string path)
    {
        var extension = Path.GetExtension(path);
        return Array.IndexOf(SupportedExtensions, extension) >= 0;
    }

    public async Task<DocumentSnapshot> OpenAsync(string path)
    {
        var encoding = await ReadWithEncodingAsync(path);
        var markdown = await File.ReadAllTextAsync(path, encoding);
        return Apply(path, markdown, encoding, resetHistory: true);
    }

    public DocumentSnapshot LoadNew(string markdown = "")
    {
        return Apply(null, markdown, new UTF8Encoding(false), resetHistory: true);
    }

    public async Task SaveAsync(string path, string markdown)
    {
        await WriteAtomicallyAsync(path, markdown, Encoding);
        Apply(path, markdown, Encoding, resetHistory: false);
        EventBus.Default.Publish(new DocumentSavedCommand(path));
    }

    public async Task SaveAsync(string path, string markdown, Encoding encoding)
    {
        await WriteAtomicallyAsync(path, markdown, encoding);
        Apply(path, markdown, encoding, resetHistory: false);
        EventBus.Default.Publish(new DocumentSavedCommand(path));
    }

    public void UpdateContent(string markdown)
    {
        WriteContent(markdown, coalesce: true);
    }

    public void CommitContent(string markdown)
    {
        WriteContent(markdown, coalesce: false);
    }

    private void WriteContent(string markdown, bool coalesce)
    {
        if (string.Equals(Markdown, markdown, StringComparison.Ordinal))
        {
            return;
        }
        _history.Record(markdown, coalesce);
        Markdown = markdown;
        EventBus.Default.Publish(new MarkdownTextChangedCommand(markdown, 1, 1, markdown.Count(c => c == '\n') + 1));
    }

    private DocumentSnapshot Apply(string? path, string markdown, Encoding encoding, bool resetHistory)
    {
        var unchanged = string.Equals(Markdown, markdown, StringComparison.Ordinal);
        FilePath = string.IsNullOrEmpty(path) ? null : path;
        Markdown = markdown;
        SavedBaseline = markdown;
        Encoding = encoding;
        SavedAtUtc = File.Exists(FilePath!) ? File.GetLastWriteTimeUtc(FilePath!) : DateTime.MinValue;
        if (resetHistory)
        {
            _history.Reset(markdown);
        }
        else if (!unchanged)
        {
            _history.Record(markdown, coalesceWithPrevious: false);
        }
        EventBus.Default.Publish(new MarkdownDocumentChangedCommand(markdown, FilePath));
        return new DocumentSnapshot { FilePath = path ?? string.Empty, Markdown = markdown, Encoding = encoding };
    }

    private static async Task<Encoding> ReadWithEncodingAsync(string path)
    {
        await using var stream = File.OpenRead(path);
        using var reader = new StreamReader(stream, new UTF8Encoding(false), detectEncodingFromByteOrderMarks: true);
        await reader.ReadToEndAsync();
        return reader.CurrentEncoding;
    }

    private static async Task WriteAtomicallyAsync(string path, string markdown, Encoding encoding)
    {
        var directory = Path.GetDirectoryName(Path.GetFullPath(path)) ?? ".";
        var temporary = Path.Combine(directory, "." + Path.GetFileName(path) + "." + Guid.NewGuid().ToString("N") + ".tmp");
        try
        {
            await File.WriteAllTextAsync(temporary, markdown, encoding);
            File.Move(temporary, path, overwrite: true);
        }
        finally
        {
            if (File.Exists(temporary))
            {
                File.Delete(temporary);
            }
        }
    }
}
