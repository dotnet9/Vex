using AwAUI.Graphics;
using AwAUI.Graphics.Text;
using AwAUI.UI;
using StreamMark.AwAUI.Rendering;
using StreamMark.AwAUI.Selection;
using StreamMark.Core.Model;
using StreamMark.Core.Parsing;

namespace StreamMark.AwAUI.Plugins;

/// <summary>
/// 内置组件（总是启用）：<c>&lt;details&gt;/&lt;summary&gt;</c>、<c>&lt;think&gt;</c> 折叠块、
/// <c>&lt;Citation /&gt;</c> 引用标签、<c>&lt;cite&gt;</c> 引用文字、以及 <c>diff</c>/<c>patch</c> 围栏视图。
/// </summary>
public sealed class BuiltInComponentsPlugin : IMarkdownPlugin
{
    public static BuiltInComponentsPlugin Instance { get; } = new();
    public string Name => "builtin-components";

    public void Configure(MarkdownPluginBuilder builder)
    {
        builder.AddBlockComponent("details", _ => new CollapsibleBlockView(), registerTag: false);
        builder.AddBlockComponent("think", _ => new CollapsibleBlockView(), registerTag: false);
        builder.AddInlineComponent("citation", CitationRenderer.Instance, registerTag: false);
        builder.AddInlineComponent("cite", CiteRenderer.Instance, ComponentKind.InlinePair, registerTag: false);
        builder.AddFenceView("diff", _ => new DiffBlockView(), whileStreaming: true);
        builder.AddFenceView("patch", _ => new DiffBlockView(), whileStreaming: true);
    }
}

/// <summary>未注册视图的块级组件：按普通容器显示其内容。</summary>
public sealed class ComponentContainerView : StackBlockView
{
    protected override void OnUpdate(RenderContext context, MarkdownBlock? previous, MarkdownBlock block, int topKey, ref int segment, bool contextChanged) =>
        UpdateChildren(context, ((ComponentBlock)block).Children, topKey, ref segment);
}

/// <summary>可折叠块：<c>&lt;details&gt;</c> 与 <c>&lt;think&gt;</c>（展开状态保存在 <see cref="BlockStateStore"/>）。</summary>
public sealed class CollapsibleBlockView : BlockView
{
    private readonly TextSegmentView _title = new();
    private readonly ContentStack _content = new();
    private bool _open;
    private bool _hasSummary;
    private string _stateName = "";

    public bool IsOpen => _open;

    private static string StateNameFor(ComponentBlock component, int topKey, int segment)
    {
        var baseName = "collapsible.open:" + component.Name;
        if (segment == 0 && component.Key == topKey) return baseName;
        if (component.Range.Length > 0 && component.Key != topKey)
        {
            return string.Concat(baseName, "@", (component.Key - topKey).ToString(System.Globalization.CultureInfo.InvariantCulture));
        }
        return StateKey(baseName, segment);
    }

    protected override void OnUpdate(RenderContext context, MarkdownBlock? previous, MarkdownBlock block, int topKey, ref int segment, bool contextChanged)
    {
        var component = (ComponentBlock)block;
        var startSegment = segment;
        var summary = component.Children.FirstOrDefault(c => c is ComponentBlock { Name: "summary" }) as ComponentBlock;
        var titleContent = summary?.Children.FirstOrDefault() is ParagraphBlock p
            ? p.Content
            : new InlineContent(component.Attributes["title"] ?? (component.Name == "think" ? "Thinking" : "Details"), [], [], []);
        var titleKey = summary is not null ? KeyFor(context, topKey, ref segment) : new SegmentKey(context.Entry, topKey, -1);
        _title.Set(context, titleKey, titleContent, context.Style.FontSize, FontWeight.SemiBold, context.Style.SecondaryForegroundColor);
        _hasSummary = summary is not null;
        if (summary is not null)
        {
            segment += Math.Max(0, BlockText.Segments(summary, context.Plugins).Count - 1);
        }
        _stateName = StateNameFor(component, topKey, startSegment);
        var defaultOpen = component.Attributes["open"] is not null;
        _open = context.State.Get(topKey, _stateName, defaultOpen);
        var children = component.Children.Where(c => !ReferenceEquals(c, summary)).ToList();
        _content.Update(context, children, topKey, ref segment);
        InvalidateStructure();
    }

    public void Toggle()
    {
        if (Context is null || Block is null) return;
        _open = !_open;
        Context.State.Set(TopKey, _stateName, _open);
        InvalidateStructure();
    }

    public override Node BuildNode()
    {
        var style = Context?.Style ?? MarkdownStyle.DefaultLight;
        var border = MarkdownStyle.ToCss(style.QuoteBorderColor);
        var arrowColor = style.SecondaryForegroundColor;

        var arrow = new DrawingSurface
        {
            Width = 16,
            Height = 16,
            Style = "width:16px;height:16px;flex-shrink:0;",
            AlwaysRepaint = true,
            Draw = ctx =>
            {
                var pb = new PathBuilder();
                if (_open)
                {
                    pb.MoveTo(4f, 6f); pb.LineTo(8f, 10f); pb.LineTo(12f, 6f);
                }
                else
                {
                    pb.MoveTo(6f, 4f); pb.LineTo(10f, 8f); pb.LineTo(6f, 12f);
                }
                ctx.DrawingContext.StrokePath(pb.ToPath(), arrowColor, new Stroke(1.4f, StrokeCap.Round, StrokeJoin.Round));
            },
        };

        var nodes = new NodeList(2);
        nodes.Add(new Div
        {
            Style = "display:flex;flex-direction:row;align-items:center;gap:6px;min-height:28px;cursor:pointer;padding:2px 4px;border-radius:5px;",
            OnClick = e =>
            {
                if (Context is { Selection.IsEmpty: true })
                {
                    Toggle();
                    e.StopPropagation();
                }
            },
            Children = [arrow, new Div { Style = "flex:1;min-width:0;", Children = [new TextSegmentViewHost { View = _title }] }],
        });

        if (_open)
        {
            nodes.Add(new Div
            {
                Style = $"display:block;width:100%;margin-left:9px;padding-left:12px;margin-top:4px;border-left:1px solid {border};",
                Children = [new BlockViewHost { Key = _content.ViewId, View = _content }],
            });
        }

        return new Div { Style = "display:flex;flex-direction:column;width:100%;", Children = nodes };
    }

    public override TextSegmentView? LastSegment() => _open ? _content.LastSegment() ?? _title : _title;

    public override IEnumerable<ISelectableSegment> Segments()
    {
        var title = _hasSummary ? (IEnumerable<ISelectableSegment>)[_title] : [];
        return _open ? [.. title, .. _content.Segments()] : title;
    }

    private sealed class ContentStack : StackBlockView
    {
        public void Update(RenderContext context, IReadOnlyList<MarkdownBlock> blocks, int topKey, ref int segment) =>
            UpdateChildren(context, blocks, topKey, ref segment);

        protected override void OnUpdate(RenderContext context, MarkdownBlock? previous, MarkdownBlock block, int topKey, ref int segment, bool contextChanged) { }
    }
}

internal sealed class CitationRenderer : IInlineComponentRenderer
{
    public static CitationRenderer Instance { get; } = new();

    public InlineObjectDrawable CreateDrawable(InlineObject component, InlineComponentContext context)
    {
        var label = component.Attributes["label"] ?? component.Attributes["id"] ?? "?";
        return new ChipInlineDrawable(label, context.FontSize * 0.72f, context.Style.LinkForegroundColor, context.Style.InlineCodeBackgroundColor, context.Style.FontFamilies, context.TextEngine);
    }

    public string ToPlainText(InlineObject component) => $"[{component.Attributes["label"] ?? component.Attributes["id"]}]";
    public bool IsClickable(ComponentAttributes attributes) => true;
}

internal sealed class CiteRenderer : IInlineComponentRenderer
{
    public static CiteRenderer Instance { get; } = new();

    public InlineComponentStyle GetStyle(InlineComponent component, MarkdownStyle style) =>
        new(style.LinkForegroundColor, Underline: component.Attributes["href"] is not null);

    public bool IsClickable(ComponentAttributes attributes) => attributes["href"] is not null || attributes["id"] is not null;
}
