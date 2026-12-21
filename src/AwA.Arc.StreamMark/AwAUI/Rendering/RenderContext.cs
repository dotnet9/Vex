using AwAUI;
using AwAUI.UI;
using StreamMark.AwAUI.Extensions;
using StreamMark.AwAUI.Plugins;
using StreamMark.AwAUI.Selection;
using StreamMark.Core.Model;

namespace StreamMark.AwAUI.Rendering;

/// <summary>一个文档的渲染上下文：样式、扩展服务、选区、流式状态与宿主事件回调。</summary>
public sealed class RenderContext
{
    public RenderContext(
        MarkdownStyle style,
        MarkdownServices services,
        SelectionModel selection,
        int entry,
        StreamingState? streaming,
        BlockStateStore? state = null,
        string? imageBaseUri = null)
    {
        Style = style;
        Services = services;
        Selection = selection;
        Entry = entry;
        Streaming = streaming;
        State = state ?? new BlockStateStore();
        ImageBaseUri = imageBaseUri;
    }

    public MarkdownStyle Style { get; }
    public MarkdownServices Services { get; }
    public PluginRegistry Plugins => Services.Registry;
    public string? ImageBaseUri { get; }
    public Size? ImageMaxSize { get; init; }
    public BlockStateStore State { get; }
    public SelectionModel Selection { get; }
    public int Entry { get; }
    public StreamingState? Streaming { get; }
    public HtmlTextStyle? Inherited { get; private init; }
    public CssColor? HtmlBackground { get; private init; }

    internal Func<ListItemBlock, bool>? TaskToggle { get; init; }
    internal Action<LinkClickedEventArgs>? OnLinkClicked { get; init; }
    internal Action<LinkHoveredEventArgs>? OnLinkHovered { get; init; }
    internal Action<ImageClickedEventArgs>? OnImageClicked { get; init; }
    internal Action<ComponentClickedEventArgs>? OnComponentClicked { get; init; }
    internal Action<CodeBlockView>? OnCodeExpandedChanged { get; init; }
    internal Action<Node?>? SetOverlay { get; init; }
    internal Func<IReadOnlyList<OutlineItem>>? OutlineProvider { get; init; }
    internal Action<TextPoint>? OnTocEntryClicked { get; init; }
    internal Action<int>? OnFootnoteBacklink { get; init; }
    internal Func<StreamMark.Core.Model.CodeBlock, string, bool>? OnDiagramSourceEdit { get; init; }

    public RenderContext With(MarkdownStyle? style = null, MarkdownServices? services = null, int? entry = null) =>
        new(style ?? Style, services ?? Services, Selection, entry ?? Entry, Streaming, State, ImageBaseUri)
        {
            ImageMaxSize = ImageMaxSize,
            Inherited = Inherited,
            HtmlBackground = HtmlBackground,
            TaskToggle = TaskToggle,
            OnLinkClicked = OnLinkClicked,
            OnLinkHovered = OnLinkHovered,
            OnImageClicked = OnImageClicked,
            OnComponentClicked = OnComponentClicked,
            OnCodeExpandedChanged = OnCodeExpandedChanged,
            SetOverlay = SetOverlay,
            OutlineProvider = OutlineProvider,
            OnTocEntryClicked = OnTocEntryClicked,
            OnFootnoteBacklink = OnFootnoteBacklink,
            OnDiagramSourceEdit = OnDiagramSourceEdit,
        };

    public RenderContext WithHtml(HtmlTextStyle text, CssColor? background) =>
        new(Style, Services, Selection, Entry, Streaming, State, ImageBaseUri)
        {
            ImageMaxSize = ImageMaxSize,
            Inherited = text.Over(Inherited ?? HtmlTextStyle.Default),
            HtmlBackground = background is { A: > 0 } ? background : HtmlBackground,
            TaskToggle = TaskToggle,
            OnLinkClicked = OnLinkClicked,
            OnLinkHovered = OnLinkHovered,
            OnImageClicked = OnImageClicked,
            OnComponentClicked = OnComponentClicked,
            OnCodeExpandedChanged = OnCodeExpandedChanged,
            SetOverlay = SetOverlay,
            OutlineProvider = OutlineProvider,
            OnTocEntryClicked = OnTocEntryClicked,
            OnFootnoteBacklink = OnFootnoteBacklink,
            OnDiagramSourceEdit = OnDiagramSourceEdit,
        };
}
