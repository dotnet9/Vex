using AwAUI;
using AwAUI.UI;
using StreamMark.AwAUI.Extensions;
using StreamMark.AwAUI.Selection;
using StreamMark.Core.Model;
using StreamMark.Core.Parsing;

namespace StreamMark.AwAUI.Rendering;

/// <summary>
/// 行内富文本视图（表格单元格等宿主用）：把一段 markdown 行内文本按阅读模式同一内核渲染
/// （样式/图片/点击放大/授权与重试齐全）。纯文本宿主可继续用轻量 text 节点，仅富语法单元格挂本组件。
/// </summary>
public sealed class InlineTextView : Component
{
    private readonly Ref<Element> _surfaceRef = new();
    private readonly TextSegmentView _view = new();
    private readonly State<Node?> _overlay = new(default(Node));
    private readonly SelectionModel _selection = new();
    private SegmentKey _key = new(0, 1, 0);

    public string Text { get; set; } = string.Empty;
    public MarkdownServices? Services { get; set; }
    public MarkdownStyle? Style { get; set; }
    public string? ImageBaseUri { get; set; }
    public double FontSize { get; set; } = 14;

    protected override bool PropsEqual(Component other) =>
        other is InlineTextView o && o.Text == Text
            && ReferenceEquals(o.Services, Services)
            && ReferenceEquals(o.Style, Style)
            && o.ImageBaseUri == ImageBaseUri
            && o.FontSize == FontSize;

    protected override void OnMount()
    {
        _view.Attach(Root, _surfaceRef.Current as DrawingSurfaceElement);
        Refresh();
    }

    protected override void OnUnmount()
    {
        _view.Detach();
    }

    protected override Node Build()
    {
        Refresh();
        var children = new NodeList(2)
        {
            new DrawingSurface
            {
                Ref = _surfaceRef,
                Style = "display:block;width:100%;user-select:none;",
                Measure = _view.MeasureSurface,
                Draw = _view.PaintSurface,
                OnPointerMove = _view.HandlePointerMove,
                OnPointerLeave = _view.HandlePointerLeave,
                OnPointerUp = _view.HandlePointerUp,
            },
        };
        if (_overlay.Value is { } overlay)
        {
            children.Add(overlay);
        }
        return new Div
        {
            Style = "display:block;width:100%;position:relative;",
            Children = children,
        };
    }

    private void Refresh()
    {
        var style = Style ?? MarkdownStyle.DefaultLight;
        var services = Services ?? MarkdownServices.Default;
        var context = new RenderContext(style, services, _selection, 0, null, null, ImageBaseUri)
        {
            SetOverlay = node => _overlay.Value = node,
        };
        _key = new SegmentKey(0, (int)KeyFor(Text), 0);
        _view.Set(context, _key, ResolveContent(Text), FontSize);
    }

    private static long KeyFor(string text)
    {
        var hash = 17;
        foreach (var ch in text)
        {
            hash = hash * 31 + ch;
        }
        return hash == 0 ? 1 : hash;
    }

    private static InlineContent ResolveContent(string text)
    {
        if (string.IsNullOrWhiteSpace(text)) return InlineContent.Empty;
        foreach (var block in MarkdownParser.Parse(text))
        {
            if (block is ParagraphBlock paragraph && !paragraph.Content.IsEmpty) return paragraph.Content;
        }
        return InlineContent.Empty;
    }

    public bool HasFailedImageSlots => _view.HasFailedImageSlots;
}
