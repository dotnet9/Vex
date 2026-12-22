using System.Globalization;
using AwAUI;
using AwAUI.Graphics;
using AwAUI.Graphics.Text;
using AwAUI.UI;
using StreamMark.AwAUI.Selection;
using StreamMark.Core.Model;

namespace StreamMark.AwAUI.Rendering;

/// <summary>引用块：左侧竖线。</summary>
public sealed class QuoteBlockView : StackBlockView
{
    protected override void OnUpdate(RenderContext context, MarkdownBlock? previous, MarkdownBlock block, int topKey, ref int segment, bool contextChanged) =>
        UpdateChildren(context, ((QuoteBlock)block).Children, topKey, ref segment);

    public override Node BuildNode()
    {
        var border = Context is not null ? MarkdownStyle.ToCss(Context.Style.QuoteBorderColor) : "#888";
        var background = Context is not null && Context.Style.QuoteBackgroundColor is { } quoteBackground
            ? FormattableString.Invariant(
                $"background-color:{MarkdownStyle.ToCss(quoteBackground)};border-radius:{Context.Style.QuoteCornerRadius ?? 0:F1}px;")
            : "";
        return new Div
        {
            Style = FormattableString.Invariant($"display:block;width:100%;padding-left:14px;border-left:3px solid {border};{background}"),
            Children = [BuildChildrenColumn()],
        };
    }
}

/// <summary>GitHub 提示块（NOTE / TIP / IMPORTANT / WARNING / CAUTION）：彩色竖线 + 标题。</summary>
public sealed class AlertBlockView : StackBlockView
{
    private string _kind = "NOTE";
    private string _title = "ⓘ  Note";

    protected override void OnUpdate(RenderContext context, MarkdownBlock? previous, MarkdownBlock block, int topKey, ref int segment, bool contextChanged)
    {
        var alert = (AlertBlock)block;
        if (contextChanged || previous is not AlertBlock old || old.Kind != alert.Kind)
        {
            _kind = alert.Kind;
            _title = alert.Kind switch
            {
                "NOTE" => "ⓘ  Note",
                "TIP" => "💡 Tip",
                "IMPORTANT" => "❗ Important",
                "WARNING" => "⚠  Warning",
                "CAUTION" => "⛔ Caution",
                _ => CultureInfo.InvariantCulture.TextInfo.ToTitleCase(alert.Kind.ToLowerInvariant()),
            };
            InvalidateStructure();
        }
        UpdateChildren(context, alert.Children, topKey, ref segment);
    }

    public override Node BuildNode()
    {
        var color = Context is not null ? MarkdownStyle.ToCss(Context.Style.AlertColor(_kind)) : "#0969da";
        var fontSize = Context?.Style.FontSize ?? 14;
        return new Div
        {
            Style = $"display:flex;flex-direction:column;gap:6px;width:100%;padding:2px 0 2px 14px;border-left:3px solid {color};",
            Children =
            [
                new Text(_title) { Style = FormattableString.Invariant($"font-size:{fontSize:F1}px;font-weight:600;color:{color};") },
                BuildChildrenColumn(),
            ],
        };
    }
}

/// <summary><c>:::</c> 自定义容器：带标题的边框盒。</summary>
public sealed class ContainerBlockView : StackBlockView
{
    private string _title = "";

    protected override void OnUpdate(RenderContext context, MarkdownBlock? previous, MarkdownBlock block, int topKey, ref int segment, bool contextChanged)
    {
        var container = (CustomContainerBlock)block;
        if (contextChanged || previous is not CustomContainerBlock old || old.Info != container.Info || old.Arguments != container.Arguments)
        {
            var hasInfo = !string.IsNullOrWhiteSpace(container.Info);
            var hasArgs = !string.IsNullOrWhiteSpace(container.Arguments);
            _title = hasInfo && hasArgs ? $"{container.Info} {container.Arguments}"
                : hasInfo ? container.Info!
                : hasArgs ? container.Arguments!
                : string.Empty;
            InvalidateStructure();
        }
        UpdateChildren(context, container.Children, topKey, ref segment);
    }

    public override Node BuildNode()
    {
        var style = Context?.Style ?? MarkdownStyle.DefaultLight;
        var bg = MarkdownStyle.ToCss(style.InlineCodeBackgroundColor);
        var border = MarkdownStyle.ToCss(style.TableBorderColor);
        var muted = MarkdownStyle.ToCss(style.SecondaryForegroundColor);
        var children = new NodeList(2);
        if (_title.Length > 0)
        {
            children.Add(new Text(_title) { Style = FormattableString.Invariant($"font-size:{style.FontSize:F1}px;font-weight:600;color:{muted};") });
        }
        children.Add(BuildChildrenColumn());
        return new Div
        {
            Style = FormattableString.Invariant($"display:flex;flex-direction:column;gap:6px;width:100%;padding:10px 12px;background:{bg};border:1px solid {border};border-radius:{style.CornerRadius:F0}px;"),
            Children = children,
        };
    }
}

/// <summary>有序 / 无序 / 任务列表。</summary>
public sealed class ListBlockView : BlockView
{
    private readonly List<ListItemBlockView> _items = [];
    private ListBlock? _list;
    private int _depth;

    internal void SetDepth(int depth) => _depth = depth;

    protected override void OnUpdate(RenderContext context, MarkdownBlock? previous, MarkdownBlock block, int topKey, ref int segment, bool contextChanged)
    {
        var oldList = _list;
        _list = (ListBlock)block;
        var items = _list.Items;
        var existingCount = _items.Count;
        var structureChanged = contextChanged || oldList is null || oldList.IsLoose != _list.IsLoose || existingCount != items.Length;
        var sameOrder = oldList is not null && oldList.IsOrdered == _list.IsOrdered && (!_list.IsOrdered || oldList.StartNumber == _list.StartNumber);
        var sameLoose = oldList is not null && oldList.IsLoose == _list.IsLoose;
        var unorderedMarker = (_depth % 3) switch { 0 => "•", 1 => "◦", _ => "▪" };

        for (var i = 0; i < items.Length; i++)
        {
            if (i >= _items.Count)
            {
                _items.Add(new ListItemBlockView(_depth + 1));
                structureChanged = true;
            }
            var itemView = _items[i];
            if (!contextChanged && sameOrder && sameLoose && i < existingCount
                && ReferenceEquals(itemView.CachedItem, items[i]) && itemView.CachedFirstSegment == segment)
            {
                segment += itemView.CachedSegmentCount;
                continue;
            }
            itemView.Marker = _list.IsOrdered ? (_list.StartNumber + i).ToString(CultureInfo.InvariantCulture) + "." : unorderedMarker;
            itemView.Task = items[i].Task;
            itemView.Tight = !_list.IsLoose;
            var startSegment = segment;
            itemView.Update(context, items[i], topKey, ref segment);
            itemView.CachedItem = items[i];
            itemView.CachedFirstSegment = startSegment;
            itemView.CachedSegmentCount = segment - startSegment;
        }
        while (_items.Count > items.Length)
        {
            _items.RemoveAt(_items.Count - 1);
            structureChanged = true;
        }
        if (structureChanged) InvalidateStructure();
    }

    public override Node BuildNode()
    {
        var gap = _list is { IsLoose: true } && Context is not null ? Context.Style.BlockSpacing : 4;
        var nodes = new NodeList(_items.Count);
        for (var i = 0; i < _items.Count; i++)
        {
            nodes.Add(new BlockViewHost { Key = _items[i].ViewId, View = _items[i], Generation = _items[i].StructureGeneration });
        }
        return new Div
        {
            Style = FormattableString.Invariant($"display:flex;flex-direction:column;gap:{gap:F1}px;width:100%;"),
            Children = nodes,
        };
    }

    public override TextSegmentView? LastSegment() => _items.Count > 0 ? _items[^1].LastSegment() : null;
    public override IEnumerable<ISelectableSegment> Segments() => _items.SelectMany(i => i.Segments());
}

/// <summary>列表项：左侧项目符号 / 序号 / 可交互任务复选框，右侧子块。</summary>
public sealed class ListItemBlockView(int childListDepth = 1) : StackBlockView
{
    public string Marker { get; set; } = "•";
    public bool? Task { get; set; }
    public bool Tight { get; set; }
    internal ListItemBlock? CachedItem;
    internal int CachedFirstSegment;
    internal int CachedSegmentCount;
    private string? _renderedMarker;
    private bool? _renderedTask;
    private bool _renderedTight;
    private bool _renderedInteractive;

    protected override double ChildSpacing => Tight ? 4 : base.ChildSpacing;

    protected override void OnUpdate(RenderContext context, MarkdownBlock? previous, MarkdownBlock block, int topKey, ref int segment, bool contextChanged)
    {
        var item = (ListItemBlock)block;
        UpdateChildren(context, item.Children, topKey, ref segment);
        for (var i = 0; i < ChildViews.Count; i++)
        {
            if (ChildViews[i] is ListBlockView nested) nested.SetDepth(childListDepth);
        }
        var interactive = Task.HasValue && context.TaskToggle is not null && item.TaskMarker.Length > 0;
        if (contextChanged || previous is null
            || !string.Equals(_renderedMarker, Marker, StringComparison.Ordinal)
            || _renderedTask != Task
            || _renderedTight != Tight
            || _renderedInteractive != interactive)
        {
            _renderedMarker = Marker;
            _renderedTask = Task;
            _renderedTight = Tight;
            _renderedInteractive = interactive;
            InvalidateStructure();
        }
    }

    public override Node BuildNode()
    {
        var style = Context?.Style ?? MarkdownStyle.DefaultLight;
        var markerColor = MarkdownStyle.ToCss(style.ListMarkerForegroundColor);
        var lineH = style.LineHeight;
        var markerW = Marker.Length > 2 ? Math.Max(26, Marker.Length * style.FontSize * 0.65) : 22;
        var interactive = Task.HasValue && Context?.TaskToggle is not null && Block is ListItemBlock { TaskMarker.Length: > 0 };

        Node gutter;
        if (Task is { } isChecked)
        {
            var boxSize = (float)Math.Round(style.FontSize * 0.96);
            var cb = new DrawingSurface
            {
                Width = boxSize + 4,
                Height = (float)lineH,
                TabIndex = interactive ? 0 : null,
                Role = Role.CheckBox,
                AriaLabel = isChecked ? "Checked task" : "Unchecked task",
                Style = FormattableString.Invariant($"width:{markerW:F0}px;height:{lineH:F1}px;flex-shrink:0;cursor:{(interactive ? "pointer" : "default")};"),
                Draw = ctx =>
                {
                    var y = (ctx.ContentBox.Height - boxSize) * 0.5f;
                    var rect = new Rect(ctx.ContentBox.X + 2f, ctx.ContentBox.Y + y, boxSize, boxSize);
                    var r = MathF.Max(2.5f, boxSize * 0.22f);
                    if (isChecked)
                    {
                        ctx.DrawingContext.FillRoundRect(new RoundRect(rect, r), style.LinkForegroundColor);
                        var pb = new PathBuilder();
                        pb.MoveTo(rect.X + boxSize * 0.24f, rect.Y + boxSize * 0.52f);
                        pb.LineTo(rect.X + boxSize * 0.44f, rect.Y + boxSize * 0.72f);
                        pb.LineTo(rect.X + boxSize * 0.78f, rect.Y + boxSize * 0.30f);
                        ctx.DrawingContext.StrokePath(pb.ToPath(), Color.White, new Stroke(1.6f, StrokeCap.Round, StrokeJoin.Round));
                    }
                    else
                    {
                        ctx.DrawingContext.StrokeRoundRect(new RoundRect(rect.Inflate(-0.6f), r), style.ListMarkerForegroundColor, new Stroke(1.3f));
                    }
                },
                OnClick = interactive
                    ? e =>
                    {
                        e.StopPropagation();
                        if (Block is ListItemBlock li) Context?.TaskToggle?.Invoke(li);
                    }
                    : null,
                OnKeyDown = interactive
                    ? e =>
                    {
                        if (e.Key is " " or "Enter" && Block is ListItemBlock li)
                        {
                            e.PreventDefault();
                            e.StopPropagation();
                            Context?.TaskToggle?.Invoke(li);
                        }
                    }
                    : null,
            };
            gutter = cb;
        }
        else
        {
            gutter = new Div
            {
                Style = FormattableString.Invariant($"width:{markerW:F0}px;flex-shrink:0;text-align:right;padding-right:6px;line-height:{lineH:F1}px;font-size:{style.FontSize:F1}px;color:{markerColor};user-select:none;"),
                Children = [new Text(Marker)],
            };
        }

        return new Div
        {
            Style = "display:flex;flex-direction:row;align-items:flex-start;width:100%;",
            Children =
            [
                gutter,
                new Div { Style = "flex:1;min-width:0;", Children = [BuildChildrenColumn()] },
            ],
        };
    }
}

/// <summary>脚注区：顶部分隔线 + 编号列表。</summary>
public sealed class FootnotesBlockView : BlockView
{
    private readonly List<FootnoteItemView> _items = [];

    protected override void OnUpdate(RenderContext context, MarkdownBlock? previous, MarkdownBlock block, int topKey, ref int segment, bool contextChanged)
    {
        var footnotes = (FootnotesBlock)block;
        var changed = contextChanged || _items.Count != footnotes.Footnotes.Length;
        for (var i = 0; i < footnotes.Footnotes.Length; i++)
        {
            if (i >= _items.Count) { _items.Add(new FootnoteItemView()); changed = true; }
            _items[i].UpdateDefinition(context, footnotes.Footnotes[i], topKey, ref segment);
        }
        while (_items.Count > footnotes.Footnotes.Length) { _items.RemoveAt(_items.Count - 1); changed = true; }
        if (changed) InvalidateStructure();
    }

    public override Node BuildNode()
    {
        var style = Context?.Style ?? MarkdownStyle.DefaultLight;
        var border = MarkdownStyle.ToCss(style.TableBorderColor);
        var nodes = new NodeList(_items.Count);
        for (var i = 0; i < _items.Count; i++) nodes.Add(new BlockViewHost { Key = _items[i].ViewId, View = _items[i], Generation = _items[i].StructureGeneration });
        return new Div
        {
            Style = $"display:flex;flex-direction:column;gap:6px;width:100%;padding-top:10px;border-top:1px solid {border};",
            Children = nodes,
        };
    }

    public override TextSegmentView? LastSegment() => _items.Count > 0 ? _items[^1].LastSegment() : null;
    public override IEnumerable<ISelectableSegment> Segments() => _items.SelectMany(i => i.Segments());

    private sealed class FootnoteItemView : BlockView
    {
        private readonly DefinitionBodyView _body = new() { Indent = 0 };

        private int _renderedOrder = -1;
        private RenderContext? _renderedContext;

        public int Order { get; set; }
        public DefinitionBodyView Body => _body;

        public void UpdateDefinition(RenderContext context, FootnoteDefinition fn, int topKey, ref int segment)
        {
            Order = fn.Order;
            var backLink = fn.BackLinks is { Length: > 0 } links ? links[0] : (int?)null;
            _body.UpdateBlocks(context, fn.Children, topKey, ref segment);
            if (_renderedOrder != Order || _renderedBackLink != backLink || !ReferenceEquals(_renderedContext, context))
            {
                _renderedOrder = Order;
                _renderedBackLink = backLink;
                _renderedContext = context;
                InvalidateStructure();
            }
        }

        internal int? BackLinkOffset { get; private set; }

        private int? _renderedBackLink;

        protected override void OnUpdate(RenderContext context, MarkdownBlock? previous, MarkdownBlock block, int topKey, ref int segment, bool contextChanged) { }

        public override Node BuildNode()
        {
            var style = Context?.Style ?? MarkdownStyle.DefaultLight;
            var muted = MarkdownStyle.ToCss(style.SecondaryForegroundColor);
            var accent = MarkdownStyle.ToCss(style.LinkForegroundColor);
            Node marker = BackLinkOffset is { } offset
                ? new Div
                {
                    Role = Role.Button,
                    AriaLabel = $"Back to reference {Order}",
                    Style = FormattableString.Invariant(
                        $"display:inline-flex;border:none;background:transparent;cursor:pointer;padding:0;font-size:{style.FontSize * 0.88:F1}px;color:{accent};flex-shrink:0;line-height:{style.LineHeight:F1}px;"),
                    OnClick = e =>
                    {
                        e.StopPropagation();
                        Context?.OnFootnoteBacklink?.Invoke(offset);
                    },
                    Children = [new Text($"[{Order}] ↩")],
                }
                : new Text($"[{Order}]") { Style = FormattableString.Invariant($"font-size:{style.FontSize * 0.88:F1}px;color:{muted};flex-shrink:0;line-height:{style.LineHeight:F1}px;") };
            return new Div
            {
                Style = "display:flex;flex-direction:row;align-items:flex-start;gap:8px;width:100%;",
                Children =
                [
                    marker,
                    new Div { Style = "flex:1;min-width:0;", Children = [new BlockViewHost { Key = _body.ViewId, View = _body, Generation = _body.StructureGeneration }] },
                ],
            };
        }

        public override TextSegmentView? LastSegment() => _body.LastSegment();
        public override IEnumerable<ISelectableSegment> Segments() => _body.Segments();
    }
}

/// <summary>定义列表（术语加粗 + 缩进释义，释义体由 <see cref="DefinitionBodyView"/> 承载）。</summary>
public sealed class DefinitionListBlockView : BlockView
{
    private sealed class ItemViews
    {
        public readonly List<TextSegmentView> Terms = [];
        public readonly DefinitionBodyView Body = new() { Indent = 24 };
    }

    private readonly List<ItemViews> _items = [];

    /// <summary>当前所有释义体视图（用于展开/折叠控制与测试检查）。</summary>
    public IReadOnlyList<DefinitionBodyView> DefinitionBodies => _items.ConvertAll(static x => x.Body);

    protected override void OnUpdate(RenderContext context, MarkdownBlock? previous, MarkdownBlock block, int topKey, ref int segment, bool contextChanged)
    {
        var list = (DefinitionListBlock)block;
        var changed = contextChanged || _items.Count != list.Items.Length;
        for (var i = 0; i < list.Items.Length; i++)
        {
            if (i >= _items.Count) { _items.Add(new ItemViews()); changed = true; }
            var entry = _items[i];
            var model = list.Items[i];
            while (entry.Terms.Count < model.Terms.Length) { entry.Terms.Add(new TextSegmentView()); changed = true; }
            while (entry.Terms.Count > model.Terms.Length) { entry.Terms.RemoveAt(entry.Terms.Count - 1); changed = true; }
            for (var t = 0; t < model.Terms.Length; t++)
            {
                entry.Terms[t].SetTracked(context, KeyFor(context, topKey, ref segment), model.Terms[t], context.Style.FontSize, FontWeight.SemiBold);
            }
            entry.Body.UpdateBlocks(context, model.Definitions, topKey, ref segment);
        }
        while (_items.Count > list.Items.Length) { _items.RemoveAt(_items.Count - 1); changed = true; }
        if (changed) InvalidateStructure();
    }

    public override Node BuildNode()
    {
        var nodes = new NodeList(_items.Count * 2);
        for (var i = 0; i < _items.Count; i++)
        {
            var entry = _items[i];
            for (var t = 0; t < entry.Terms.Count; t++)
            {
                nodes.Add(new TextSegmentViewHost { View = entry.Terms[t] });
            }
            nodes.Add(new Div
            {
                Style = "margin-bottom:6px;width:100%;",
                Children = [new BlockViewHost { Key = entry.Body.ViewId, View = entry.Body, Generation = entry.Body.StructureGeneration }],
            });
        }
        return new Div { Style = "display:flex;flex-direction:column;gap:4px;width:100%;", Children = nodes };
    }

    public override TextSegmentView? LastSegment()
    {
        for (var i = _items.Count - 1; i >= 0; i--)
        {
            if (_items[i].Body.LastSegment() is { } seg) return seg;
            if (_items[i].Terms.Count > 0) return _items[i].Terms[^1];
        }
        return null;
    }

    public override IEnumerable<ISelectableSegment> Segments()
    {
        foreach (var entry in _items)
        {
            foreach (var term in entry.Terms) yield return term;
            foreach (var seg in entry.Body.Segments()) yield return seg;
        }
    }
}
