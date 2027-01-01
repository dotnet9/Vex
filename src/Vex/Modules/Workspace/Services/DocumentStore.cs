using System;
using System.IO;
using System.Linq;
using System.Security.Cryptography;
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

    private static readonly string[] PlainTextExtensions =
    [
        ".bat", ".c", ".cc", ".conf", ".cpp", ".cs", ".csproj", ".css", ".csv", ".go", ".h", ".hpp", ".ini",
        ".java", ".js", ".json", ".jsx", ".kt", ".log", ".php", ".props", ".ps1", ".py", ".rb", ".rs", ".sh",
        ".sql", ".svg", ".swift", ".targets", ".toml", ".ts", ".tsx", ".vue", ".xml", ".yaml", ".yml",
    ];

    private static readonly string[] PlainTextFileNames = [".gitattributes", ".dockerfile", ".editorconfig", ".gitignore"];

    private readonly DocumentHistory _history = new();
    private static readonly object CommitLock = new();
    private readonly System.Threading.SemaphoreSlim _writes = new(1, 1);
    private int _documentId;
    private DiskState? _diskBaseline;
    public DocumentHistory History => _history;
    public Guid SourceId { get; } = Guid.NewGuid();
    internal int DocumentId => _documentId;
    internal bool Saving => _writes.CurrentCount == 0;

    internal sealed record DiskState(byte[] Digest, bool Lossy);
    internal sealed record Session(string? Path, string Markdown, string Baseline, DiskState? DiskBaseline, Encoding Encoding,
        string NewlineMode, DateTime SavedAt, DocumentHistory.Snapshot History);

    internal Session CaptureSession() => new(FilePath, Markdown, SavedBaseline, _diskBaseline, Encoding, NewlineMode,
        SavedAtUtc, _history.Capture(Markdown));

    internal void RestoreSession(Session session)
    {
        _documentId++;
        FilePath = session.Path;
        Markdown = session.Markdown;
        SavedBaseline = session.Baseline;
        _diskBaseline = session.DiskBaseline;
        Encoding = session.Encoding;
        NewlineMode = session.NewlineMode;
        SavedAtUtc = session.SavedAt;
        _history.Restore(session.History);
        NotifyDocument();
    }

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
            if (_diskBaseline is null || !File.Exists(FilePath)) return true;
            using var current = File.OpenRead(FilePath!);
            return !SHA256.HashData(current).AsSpan().SequenceEqual(_diskBaseline.Digest);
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
            Markdown, 1, 1, Markdown.Count(c => c == '\n') + 1) { DocumentSource = SourceId });
        return change;
    }

    public static bool IsMarkdownFile(string path)
    {
        var extension = Path.GetExtension(path);
        return SupportedExtensions.Contains(extension, StringComparer.OrdinalIgnoreCase);
    }

    public static bool IsPlainTextFile(string path)
    {
        var name = Path.GetFileName(path);
        if (name.StartsWith('.'))
        {
            return PlainTextFileNames.Contains(name, StringComparer.OrdinalIgnoreCase);
        }
        var extension = Path.GetExtension(path);
        return extension.Length > 0 && PlainTextExtensions.Contains(extension, StringComparer.OrdinalIgnoreCase);
    }

    public static bool IsAttachmentFile(string path)
    {
        var extension = Path.GetExtension(path).ToLowerInvariant();
        return extension is ".html" or ".htm" or ".docx" or ".pdf";
    }

    public async Task<DocumentSnapshot> OpenAsync(string path, bool reload = false, string? reviewed = null,
        Encoding? selectedEncoding = null, IProgress<double>? progress = null)
    {
        var document = _documentId;
        var before = Markdown;
        var bytes = await ReadWithProgressAsync(path, progress);
        var fallback = reload && Encoding.CodePage is not (65001 or 1200 or 1201 or 12000 or 12001)
            ? Encoding : new UTF8Encoding(false);
        var requested = selectedEncoding ?? fallback;
        using var reader = new StreamReader(new MemoryStream(bytes, writable: false), requested,
            detectEncodingFromByteOrderMarks: selectedEncoding is null || requested.CodePage == 65001);
        var markdown = reader.ReadToEnd();
        var decoded = reader.CurrentEncoding;
        var lossy = false;
        if (markdown.Contains('\uFFFD') || selectedEncoding is not null)
        {
            var strict = (Encoding)decoded.Clone();
            strict.DecoderFallback = DecoderFallback.ExceptionFallback;
            try
            {
                strict.GetCharCount(bytes);
            }
            catch (DecoderFallbackException error) when (selectedEncoding is null)
            {
                if (TryDecodeGb18030(bytes, out var gbText))
                {
                    CodeWF.Toolkit.Logging.Logger.Warn(
                        $"[Document.Encoding] {Path.GetFileName(path)} is not valid utf-8, decoded as gb18030");
                    markdown = gbText;
                    decoded = Encoding.GetEncoding("GB18030");
                }
                else
                {
                    CodeWF.Toolkit.Logging.Logger.Warn($"[Document.Encoding] {error.Message}", error);
                    lossy = true;
                }
            }
        }
        if (document != _documentId || Markdown != before) throw new IOException(path);
        if (reload && (!IsCurrent(path) || reviewed is not null && reviewed != markdown)) throw new DocumentConflictException(path);
        return Apply(path, markdown, selectedEncoding ?? decoded, resetHistory: !reload, new DiskState(SHA256.HashData(bytes), lossy));
    }

    private static async Task<byte[]> ReadWithProgressAsync(string path, IProgress<double>? progress)
    {
        if (progress is null) return await File.ReadAllBytesAsync(path);
        await using var stream = new FileStream(path, new FileStreamOptions
        {
            Access = FileAccess.Read,
            Options = FileOptions.Asynchronous | FileOptions.SequentialScan,
        });
        if (stream.Length <= 0)
        {
            progress.Report(100);
            return [];
        }
        var buffer = new byte[1024 * 1024];
        var chunks = new System.Collections.Generic.List<byte[]>();
        var total = 0;
        var lastReported = -1d;
        int read;
        while ((read = await stream.ReadAsync(buffer)) > 0)
        {
            var chunk = new byte[read];
            Buffer.BlockCopy(buffer, 0, chunk, 0, read);
            chunks.Add(chunk);
            total += read;
            var percent = Math.Round(100d * total / stream.Length, 0);
            if (percent > lastReported)
            {
                lastReported = percent;
                progress.Report(percent);
            }
        }
        progress.Report(100);
        var bytes = new byte[total];
        var offset = 0;
        foreach (var chunk in chunks)
        {
            Buffer.BlockCopy(chunk, 0, bytes, offset, chunk.Length);
            offset += chunk.Length;
        }
        return bytes;
    }

    private static bool TryDecodeGb18030(byte[] bytes, out string text)
    {
        text = string.Empty;
        var start = bytes.Length >= 3 && bytes[0] == 0xEF && bytes[1] == 0xBB && bytes[2] == 0xBF ? 3 : 0;
        if (start == bytes.Length) return false;
        try
        {
            var gb = (Encoding)Encoding.GetEncoding("GB18030").Clone();
            gb.DecoderFallback = DecoderFallback.ExceptionFallback;
            text = gb.GetString(bytes, start, bytes.Length - start);
            return !text.Contains('\uFFFD');
        }
        catch (DecoderFallbackException error)
        {
            CodeWF.Toolkit.Logging.Logger.Warn($"[Document.Encoding] gb18030 probe rejected: {error.Message}", error);
            return false;
        }
    }

    public bool IsCurrent(string path) => FilePath is not null && string.Equals(Path.GetFullPath(FilePath),
        Path.GetFullPath(path), OperatingSystem.IsWindows() ? StringComparison.OrdinalIgnoreCase : StringComparison.Ordinal);

    public void Relocate(string path)
    {
        _documentId++;
        FilePath = path;
        SavedAtUtc = File.GetLastWriteTimeUtc(path);
        NotifyDocument();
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
            var diskText = ConvertNewline(markdown);
            if (IsCurrent(path) && _diskBaseline is { Lossy: true }) throw new InvalidDataException(path);
            var baseline = await WriteAtomicallyAsync(path, diskText, encoding, document);
            if (document != _documentId || baseline is null) return;
            _diskBaseline = baseline;
            if (before == Markdown)
            {
                Apply(path, markdown, encoding, resetHistory: false, baseline);
            }
            else
            {
                FilePath = path;
                SavedBaseline = markdown;
                Encoding = encoding;
                SavedAtUtc = File.GetLastWriteTimeUtc(path);
                NotifyDocument();
            }
            EventBus.Default.Publish(new DocumentSavedCommand(path) { DocumentSource = SourceId });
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
        _history.Record(markdown, coalesce && IsDirty);
        Markdown = markdown;
        EventBus.Default.Publish(new MarkdownTextChangedCommand(markdown, 1, 1, markdown.Count(c => c == '\n') + 1) { DocumentSource = SourceId });
    }

    private void NotifyDocument() => EventBus.Default.Publish(
        new MarkdownDocumentChangedCommand(Markdown, FilePath) { DocumentSource = SourceId });

    private DocumentSnapshot Apply(string? path, string markdown, Encoding encoding, bool resetHistory, DiskState? baseline = null)
    {
        var unchanged = string.Equals(Markdown, markdown, StringComparison.Ordinal);
        FilePath = string.IsNullOrEmpty(path) ? null : path;
        Markdown = markdown;
        SavedBaseline = markdown;
        _diskBaseline = baseline;
        Encoding = encoding;
        SavedAtUtc = File.Exists(path) ? File.GetLastWriteTimeUtc(path) : DateTime.MinValue;
        if (resetHistory)
        {
            _documentId++;
            _history.Reset(markdown);
        }
        else if (!unchanged)
        {
            _history.Record(markdown, coalesceWithPrevious: false);
        }
        NotifyDocument();
        return new DocumentSnapshot { FilePath = path ?? string.Empty, Markdown = markdown, Encoding = encoding };
    }

    private string ConvertNewline(string markdown) => NewlineMode switch
    {
        "lf" => markdown.Replace("\r\n", "\n"),
        "crlf" => markdown.Replace("\r\n", "\n").Replace("\n", "\r\n"),
        _ => markdown,
    };

    private async Task<DiskState?> WriteAtomicallyAsync(string path, string markdown, Encoding encoding, int document)
    {
        var directory = Path.GetDirectoryName(Path.GetFullPath(path)) ?? ".";
        var temporary = Path.Combine(directory, "." + Path.GetFileName(path) + "." + Guid.NewGuid().ToString("N") + ".tmp");
        try
        {
            var strict = (Encoding)encoding.Clone();
            strict.EncoderFallback = EncoderFallback.ExceptionFallback;
            await File.WriteAllTextAsync(temporary, markdown, strict);
            byte[] digest;
            using (var stream = File.OpenRead(temporary)) digest = SHA256.HashData(stream);
            lock (CommitLock)
            {
                if (document != _documentId) return null;
                if (IsCurrent(path) && HasExternalChanges()) throw new DocumentConflictException(path);
                File.Move(temporary, path, overwrite: true);
            }
            return new DiskState(digest, false);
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
