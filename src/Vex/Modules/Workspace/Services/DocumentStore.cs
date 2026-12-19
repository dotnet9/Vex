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

public sealed class DocumentConflictException(string path) : IOException(path);

public sealed class DocumentStore
{
    private static readonly string[] SupportedExtensions = [".md", ".markdown", ".mdown", ".txt"];

    private readonly DocumentHistory _history = new();
    private readonly System.Threading.SemaphoreSlim _writes = new(1, 1);
    private int _documentId;

    public DocumentStore()
    {
        _history.Reset(Markdown);
    }

    public string? FilePath { get; private set; }

    public string Markdown { get; private set; } = string.Empty;

    public string SavedBaseline { get; private set; } = string.Empty;

    public Encoding Encoding { get; private set; } = new UTF8Encoding(false);

    public string NewlineMode { get; set; } = "system";

    public bool IsDirty => !string.Equals(Markdown, SavedBaseline, StringComparison.Ordinal);

    public bool HasPath => !string.IsNullOrEmpty(FilePath);

    public DateTime SavedAtUtc { get; private set; } = DateTime.MinValue;

    public string? ExternalVersion()
    {
        if (!HasPath) return null;
        try
        {
            return File.ReadAllText(FilePath!, Encoding);
        }
        catch (Exception error) when (error is IOException or UnauthorizedAccessException)
        {
            CodeWF.Toolkit.Logging.Logger.Warn($"[Document.Review] {error.Message}", error);
            return null;
        }
    }

    public bool HasExternalChanges()
    {
        if (!HasPath)
        {
            return false;
        }
        try
        {
            if (!File.Exists(FilePath)) return true;
            var current = File.ReadAllText(FilePath!, Encoding);
            return !string.Equals(current, ConvertNewline(SavedBaseline), StringComparison.Ordinal);
        }
        catch (Exception error) when (error is IOException or UnauthorizedAccessException)
        {
            CodeWF.Toolkit.Logging.Logger.Warn($"[DocumentStore] {error}", error);
            return true;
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
        return SupportedExtensions.Contains(extension, StringComparer.OrdinalIgnoreCase);
    }

    public async Task<DocumentSnapshot> OpenAsync(string path, bool reload = false, string? reviewed = null)
    {
        var document = _documentId;
        var before = Markdown;
        await using var stream = File.OpenRead(path);
        using var reader = new StreamReader(stream, reload ? Encoding : new UTF8Encoding(false), detectEncodingFromByteOrderMarks: true);
        var markdown = await reader.ReadToEndAsync();
        if (document != _documentId || Markdown != before) throw new IOException(path);
        if (reload && (!IsCurrent(path) || reviewed is not null && reviewed != markdown)) throw new DocumentConflictException(path);
        return Apply(path, markdown, reader.CurrentEncoding, resetHistory: !reload);
    }

    public bool IsCurrent(string path) => FilePath is not null && string.Equals(Path.GetFullPath(FilePath),
        Path.GetFullPath(path), OperatingSystem.IsWindows() ? StringComparison.OrdinalIgnoreCase : StringComparison.Ordinal);

    public void UseEncoding(Encoding encoding)
    {
        Encoding = encoding;
    }

    public void Relocate(string path)
    {
        _documentId++;
        FilePath = path;
        SavedAtUtc = File.GetLastWriteTimeUtc(path);
        EventBus.Default.Publish(new MarkdownDocumentChangedCommand(Markdown, path));
    }

    public DocumentSnapshot LoadNew(string markdown = "")
    {
        return Apply(null, markdown, new UTF8Encoding(false), resetHistory: true);
    }

    public Task SaveAsync(string path, string markdown) => SaveAsync(path, markdown, Encoding);

    public async Task SaveAsync(string path, string markdown, Encoding encoding)
    {
        var document = _documentId;
        var before = Markdown;
        await _writes.WaitAsync();
        try
        {
            if (document != _documentId) return;
            await WriteAtomicallyAsync(path, markdown, encoding, document);
            if (document != _documentId) return;
            if (before == Markdown)
            {
                Apply(path, markdown, encoding, resetHistory: false);
            }
            else
            {
                FilePath = path;
                SavedBaseline = markdown;
                Encoding = encoding;
                SavedAtUtc = File.GetLastWriteTimeUtc(path);
                EventBus.Default.Publish(new MarkdownDocumentChangedCommand(Markdown, path));
            }
            EventBus.Default.Publish(new DocumentSavedCommand(path));
        }
        finally
        {
            _writes.Release();
        }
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
            _documentId++;
            _history.Reset(markdown);
        }
        else if (!unchanged)
        {
            _history.Record(markdown, coalesceWithPrevious: false);
        }
        EventBus.Default.Publish(new MarkdownDocumentChangedCommand(markdown, FilePath));
        return new DocumentSnapshot { FilePath = path ?? string.Empty, Markdown = markdown, Encoding = encoding };
    }

    private string ConvertNewline(string markdown) => NewlineMode switch
{
        "lf" => markdown.Replace("\r\n", "\n"),
        "crlf" => markdown.Replace("\r\n", "\n").Replace("\n", "\r\n"),
        _ => markdown,
    };

    private async Task WriteAtomicallyAsync(string path, string markdown, Encoding encoding, int document)
    {
        var directory = Path.GetDirectoryName(Path.GetFullPath(path)) ?? ".";
        var temporary = Path.Combine(directory, "." + Path.GetFileName(path) + "." + Guid.NewGuid().ToString("N") + ".tmp");
        try
        {
            await File.WriteAllTextAsync(temporary, ConvertNewline(markdown), encoding);
            if (document != _documentId) return;
            if (IsCurrent(path) && HasExternalChanges()) throw new DocumentConflictException(path);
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
