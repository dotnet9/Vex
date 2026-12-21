using AwAUI.UI;
using StreamMark.AwAUI.Rendering;
using StreamMark.Core.Parsing;
using StreamMark.Core.Streaming;

namespace StreamMark.AwAUI.Transcript;

/// <summary>会话中的一条内容。</summary>
public abstract class TranscriptEntry;

/// <summary>一条 Markdown 消息（静态、按需解析或流式）。每个顶层块成为会话面板中的一行，可独立虚拟化。</summary>
public sealed class MarkdownEntry : TranscriptEntry
{
    private string? _deferred;

    public MarkdownEntry(StreamingDocument document, StreamingState? state = null)
    {
        Document = document;
        State = state;
    }

    public MarkdownEntry(MarkdownStream stream) : this(stream.Document, stream.State)
    {
        Stream = stream;
    }

    public MarkdownStream? Stream { get; }

    public static MarkdownEntry FromText(string markdown, MarkdownProfile? profile = null, object? tag = null)
    {
        var document = new StreamingDocument(profile);
        document.LoadNow(markdown);
        return new MarkdownEntry(document) { Tag = tag };
    }

    public static MarkdownEntry FromTextDeferred(string markdown, MarkdownProfile? profile = null, object? tag = null) =>
        new(new StreamingDocument(profile)) { Tag = tag, _deferred = markdown };

    public bool IsParsed => Volatile.Read(ref _deferred) is null;
    public string? DeferredText => Volatile.Read(ref _deferred);

    public void EnsureParsed()
    {
        if (Interlocked.Exchange(ref _deferred, null) is { } text)
        {
            Document.LoadNow(text);
        }
    }

    public StreamingDocument Document { get; }
    public StreamingState? State { get; }
    public object? Tag { get; init; }
}

/// <summary>宿主提供的任意 AwAUI 内容（用户气泡、工具调用卡片、推理折叠块等）。整条内容作为一行虚拟化。</summary>
public sealed class ContentEntry : TranscriptEntry
{
    public ContentEntry(Node content)
    {
        ContentFactory = () => content;
        Tag = content;
    }

    public ContentEntry(Func<Node> contentFactory, object? tag = null)
    {
        ContentFactory = contentFactory ?? throw new ArgumentNullException(nameof(contentFactory));
        Tag = tag;
    }

    public Func<Node> ContentFactory { get; }
    public object? Tag { get; init; }
}
