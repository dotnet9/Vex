using AwAUI;
using AwAUI.Graphics;
using AwAUI.Graphics.Text;
using AwAUI.UI;
using StreamMark.AwAUI.Selection;
using StreamMark.Core.Model;

namespace StreamMark.AwAUI.Rendering;

/// <summary>
/// 块视图基类：持有增量模型状态、后台任务与自绘失效能力。
/// 视图按块模型更新自身；同类型的新模型复用同一个视图（流式中尾部块每帧更新）。
/// 通过 <see cref="BlockViewHost"/> 挂载到 AwAUI 组件树中；纯重绘 / 纯自绘测量变化直接失效底层 <see cref="DrawingSurfaceElement"/>，
/// 不触发父组件重建。
/// </summary>
public abstract class BlockView
{
    private static long s_nextId;
    [ThreadStatic]
    internal static int SuppressStateWriteDepth;
    private readonly State<int> _structureVersion = new(0);
    private int _structureGeneration;
    private BackgroundJob? _job;

    public long ViewId { get; } = Interlocked.Increment(ref s_nextId);
    public MarkdownBlock? Block { get; private set; }
    protected RenderContext? Context { get; private set; }
    public RenderContext? CurrentContext => Context;
    public int TopKey { get; private set; }

    /// <summary>当前挂载到的 <see cref="UIRoot"/>；未挂载时为 null。</summary>
    public UIRoot? Root { get; private set; }

    /// <summary>宿主容器元素（用于定位、滚动与高度读取）。</summary>
    public Element? HostElement { get; private set; }

    /// <summary>结构版本号：仅在子块增删或结构性 DOM 变化时递增。</summary>
    internal State<int> StructureVersion => _structureVersion;
    internal int StructureGeneration => _structureGeneration;

    internal void Attach(UIRoot? root, Element? hostElement)
    {
        var wasAttached = Root is not null;
        Root = root;
        HostElement = hostElement;
        if (!wasAttached && root is not null)
        {
            OnAttachedToTree();
        }
    }

    internal void Detach()
    {
        if (Root is null && HostElement is null) return;
        OnDetachedFromTree();
        Root = null;
        HostElement = null;
    }

    internal void Update(RenderContext context, MarkdownBlock block, int topKey, ref int segment)
    {
        var contextChanged = !ReferenceEquals(Context, context);
        Context = context;
        TopKey = topKey;
        var previous = Block;
        Block = block;
        OnUpdate(context, previous, block, topKey, ref segment, contextChanged);
    }

    internal void ReplaceBlockReference(MarkdownBlock block) => Block = block;

    protected abstract void OnUpdate(RenderContext context, MarkdownBlock? previous, MarkdownBlock block, int topKey, ref int segment, bool contextChanged);

    /// <summary>构建此块视图对应的 AwAUI 节点树。</summary>
    public abstract Node BuildNode();

    /// <summary>通知宿主需要重建此块视图的节点结构。</summary>
    protected void InvalidateStructure()
    {
        _structureGeneration++;
        if (Root is not null && SuppressStateWriteDepth == 0)
        {
            _structureVersion.Value = _structureGeneration;
        }
    }

    /// <summary>纯重绘失效（默认触发结构刷新；自绘子类覆盖为直接调用 <see cref="DrawingSurfaceElement.InvalidatePaint"/>）。</summary>
    public virtual void InvalidateVisual() => InvalidateStructure();

    /// <summary>测量失效（默认触发结构刷新；自绘子类覆盖为直接调用 <see cref="DrawingSurfaceElement.InvalidateLayout"/>）。</summary>
    public virtual void InvalidateMeasure() => InvalidateStructure();

    /// <summary>深度优先的最后一个文本片段（用于流式渐显和光标）。</summary>
    public virtual TextSegmentView? LastSegment() => null;

    /// <summary>按阅读顺序列出所有文本片段视图（用于选区命中）。</summary>
    public virtual IEnumerable<ISelectableSegment> Segments() => [];

    protected static SegmentKey KeyFor(RenderContext context, int topKey, ref int segment) => new(context.Entry, topKey, segment++);

    internal static string StateKey(string name, int segment) =>
        segment == 0 ? name : string.Concat(name, "#", segment.ToString(System.Globalization.CultureInfo.InvariantCulture));

    /// <summary>
    /// 在后台执行慢工作（数学公式、图表渲染等），结果回到 UI 线程交给 <paramref name="apply"/>。
    /// 相同 key 去重；新 key 自动取消旧任务；离开树取消，重新挂载自动重跑。
    /// </summary>
    protected void RunInBackground<T>(ulong key, Func<CancellationToken, Task<T>> work, Action<T> apply, Action<Exception>? failed = null)
    {
        if (_job is { Abandoned: false } current && current.Key == key)
        {
            return;
        }
        _job?.Cancellation.Cancel();
        var job = new BackgroundJob(key, () => RunInBackground(key, work, apply, failed));
        _job = job;
        var token = job.Cancellation.Token;
        var root = Root;
        _ = Task.Run(async () =>
        {
            T result;
            try
            {
                result = await work(token).ConfigureAwait(false);
            }
            catch (OperationCanceledException) when (token.IsCancellationRequested)
            {
                return;
            }
            catch (Exception e)
            {
                StreamUiDispatch.Post(Root ?? root, () =>
                {
                    if (ReferenceEquals(_job, job) && !token.IsCancellationRequested)
                    {
                        job.Completed = true;
                        failed?.Invoke(e);
                    }
                });
                return;
            }
            StreamUiDispatch.Post(Root ?? root, () =>
            {
                if (ReferenceEquals(_job, job) && !token.IsCancellationRequested)
                {
                    job.Completed = true;
                    apply(result);
                }
            });
        }, CancellationToken.None);
    }

    protected void CancelBackgroundWork()
    {
        _job?.Cancellation.Cancel();
        _job = null;
    }

    protected virtual void OnDetachedFromTree()
    {
        if (_job is { Completed: false, Abandoned: false } job)
        {
            job.Cancellation.Cancel();
            job.Abandoned = true;
        }
    }

    protected virtual void OnAttachedToTree()
    {
        if (_job is { Abandoned: true } job)
        {
            _job = null;
            job.Restart();
        }
    }

    private sealed class BackgroundJob(ulong key, Action restart)
    {
        public ulong Key { get; } = key;
        public Action Restart { get; } = restart;
        public CancellationTokenSource Cancellation { get; } = new();
        public bool Completed { get; set; }
        public bool Abandoned { get; set; }
    }
}

/// <summary>将保留的 <see cref="BlockView"/> 桥接到 AwAUI 声明式组件树，仅订阅该块自己的 <see cref="BlockView.StructureVersion"/>。</summary>
internal sealed class BlockViewHost : Component
{
    private readonly Ref<Element> _hostRef = new();
    private BlockView? _attached;

    public required BlockView View { get; set; }
    public int Generation { get; set; }

    protected override bool PropsEqual(Component other) =>
        other is BlockViewHost o && ReferenceEquals(View, o.View) && Generation == o.Generation;

    protected override void AdoptProps(Component other)
    {
        var o = (BlockViewHost)other;
        Generation = o.Generation;
        if (!ReferenceEquals(View, o.View))
        {
            _attached?.Detach();
            _attached = null;
            View = o.View;
        }
    }

    protected override void OnMount()
    {
        _attached = View;
        View.Attach(Root, _hostRef.Current);
    }

    protected override void OnUnmount()
    {
        _attached?.Detach();
        _attached = null;
    }

    protected override Node Build()
    {
        _ = View.StructureVersion.Value;
        var inner = View.BuildNode();
        return new Div
        {
            Ref = _hostRef,
            Style = "display:block;width:100%;min-width:0;",
            Children = [inner],
        };
    }
}

/// <summary>纵向排列子块的容器视图（引用、提示块、列表项、脚注等）。</summary>
public abstract class StackBlockView : BlockView
{
    private readonly List<BlockView> _children = [];
    private readonly List<(MarkdownBlock? Block, int FirstSegment, int SegmentCount)> _childCache = [];
    private RenderContext? _childrenContext;

    protected IReadOnlyList<BlockView> ChildViews => _children;
    protected virtual double ChildSpacing => Context?.Style.BlockSpacing ?? 12;

    protected void UpdateChildren(RenderContext context, IReadOnlyList<MarkdownBlock> blocks, int topKey, ref int segment)
    {
        var contextChanged = !ReferenceEquals(_childrenContext, context);
        var structureChanged = contextChanged;
        _childrenContext = context;
        for (var i = 0; i < blocks.Count; i++)
        {
            var block = blocks[i];
            if (!contextChanged && i < _children.Count && i < _childCache.Count
                && ReferenceEquals(_childCache[i].Block, block) && _childCache[i].FirstSegment == segment)
            {
                segment += _childCache[i].SegmentCount;
                continue;
            }
            var firstSeg = segment;
            if (i < _children.Count && BlockViewFactory.CanReuse(_children[i], block, context))
            {
                _children[i].Update(context, block, topKey, ref segment);
            }
            else
            {
                var view = BlockViewFactory.Create(block, context);
                view.Update(context, block, topKey, ref segment);
                if (i < _children.Count) _children[i] = view;
                else _children.Add(view);
                structureChanged = true;
            }
            var entry = (block, firstSeg, segment - firstSeg);
            if (i < _childCache.Count) _childCache[i] = entry;
            else _childCache.Add(entry);
        }
        while (_children.Count > blocks.Count)
        {
            _children.RemoveAt(_children.Count - 1);
            structureChanged = true;
        }
        while (_childCache.Count > blocks.Count)
        {
            _childCache.RemoveAt(_childCache.Count - 1);
        }
        if (structureChanged)
        {
            InvalidateStructure();
        }
    }

    protected Node BuildChildrenColumn()
    {
        var children = new NodeList(_children.Count);
        for (var i = 0; i < _children.Count; i++)
        {
            var child = _children[i];
            children.Add(new BlockViewHost { Key = child.ViewId, View = child, Generation = child.StructureGeneration });
        }
        return new Div
        {
            Style = FormattableString.Invariant($"display:flex;flex-direction:column;gap:{ChildSpacing:F1}px;width:100%;min-width:0;"),
            Children = children,
        };
    }

    public override Node BuildNode() => BuildChildrenColumn();

    public override TextSegmentView? LastSegment()
    {
        for (var i = _children.Count - 1; i >= 0; i--)
        {
            if (_children[i].LastSegment() is { } segment) return segment;
        }
        return null;
    }

    public override IEnumerable<ISelectableSegment> Segments()
    {
        for (var i = 0; i < _children.Count; i++)
        {
            foreach (var segment in _children[i].Segments())
            {
                yield return segment;
            }
        }
    }
}

/// <summary>段落、标题、HTML 块：单个 <see cref="TextSegmentView"/>。</summary>
public sealed class TextBlockView : BlockView
{
    private readonly TextSegmentView _text = new();
    private int _level;

    protected override void OnUpdate(RenderContext context, MarkdownBlock? previous, MarkdownBlock block, int topKey, ref int segment, bool contextChanged)
    {
        var style = context.Style;
        var key = KeyFor(context, topKey, ref segment);
        var level = 0;
        switch (block)
        {
            case HeadingBlock heading:
                {
                    var rule = style.HeadingRuleFor(heading.Level);
                    var fontSize = rule is { FontSizeScale: { } scale }
                        ? Math.Round(style.FontSize * scale)
                        : style.HeadingFontSize(heading.Level);
                    var weight = rule is { FontWeight: { } w } ? new FontWeight(w) : heading.Level <= 4 ? FontWeight.SemiBold : FontWeight.Bold;
                    var alignment = rule?.Alignment ?? global::AwAUI.Text.TextAlign.Left;
                    _text.SetTracked(context, key, heading.Content, fontSize, weight, foreground: rule?.Foreground, alignment: alignment, textIndent: 0);
                    level = heading.Level;
                    break;
                }
            case ParagraphBlock paragraph:
                _text.SetTracked(context, key, paragraph.Content, style.FontSize, textIndent: style.ParagraphTextIndent ?? 0);
                break;
            case HtmlBlock html:
                if (contextChanged || previous is not HtmlBlock oldHtml || oldHtml.Html != html.Html || _text.Key != key)
                {
                    _text.SetTracked(context, key, new InlineContent(html.Html, [new InlineSpan(0, html.Html.Length, InlineStyle.Code)], [], []),
                        style.FontSize, foreground: style.SecondaryForegroundColor, textIndent: 0);
                }
                break;
        }
        if (_level != level || contextChanged)
        {
            _level = level;
            InvalidateStructure();
        }
    }

    public override void InvalidateVisual() => _text.InvalidateVisual();
    public override void InvalidateMeasure() => _text.InvalidateMeasure();

    public override Node BuildNode()
    {
        var style = Context?.Style;
        var rule = _level > 0 ? style?.HeadingRuleFor(_level) : null;
        var topMargin = rule is { TopMargin: { } margin }
            ? margin
            : _level > 0 ? Math.Round((style?.FontSize ?? 14) * 0.4) : 0;
        var hasDefaultRule = _level is 1 or 2 && rule is not { BorderColor: not null };
        var borderBottomPadding = rule is { BorderColor: not null } ? rule.BorderBottomPadding ?? 8 : hasDefaultRule ? 8 : 0;
        var borderCss = rule is { BorderColor: { } borderColor }
            ? $"border-bottom:{rule.BorderThickness ?? 1:F2}px solid {MarkdownStyle.ToCss(borderColor)};"
            : hasDefaultRule && style is not null
                ? $"border-bottom:1px solid {MarkdownStyle.ToCss(style.TableBorderColor)};"
                : "";
        var backgroundCss = rule is { BackgroundColor: { } background }
            ? FormattableString.Invariant(
                $"background-color:{MarkdownStyle.ToCss(background)};padding:{rule.BackgroundPaddingY ?? 0:F2}px {rule.BackgroundPaddingX ?? 0:F2}px {borderBottomPadding:F2}px {rule.BackgroundPaddingX ?? 0:F2}px;border-radius:{rule.BackgroundCornerRadius ?? 0:F1}px;")
            : "";
        var layoutCss = borderCss.Length > 0 || backgroundCss.Length > 0
            ? FormattableString.Invariant($"padding-bottom:{borderBottomPadding:F2}px;")
            : "";
        return new Div
        {
            Style = FormattableString.Invariant($"display:block;width:100%;margin-top:{topMargin:F2}px;{layoutCss}{borderCss}{backgroundCss}"),
            Children = [new TextSegmentViewHost { View = _text }],
        };
    }

    public override TextSegmentView? LastSegment() => _text;
    public override IEnumerable<ISelectableSegment> Segments() => [_text];
}

/// <summary>分隔线。</summary>
public sealed class ThematicBreakBlockView : BlockView
{
    protected override void OnUpdate(RenderContext context, MarkdownBlock? previous, MarkdownBlock block, int topKey, ref int segment, bool contextChanged)
    {
        if (contextChanged || previous is null) InvalidateStructure();
    }

    public override Node BuildNode()
    {
        var color = Context is not null ? MarkdownStyle.ToCss(Context.Style.TableBorderColor) : "rgba(128,128,128,0.3)";
        return new Div
        {
            Style = "display:flex;align-items:center;height:17px;width:100%;",
            Children = [new Div { Style = $"height:1px;width:100%;background:{color};" }],
        };
    }
}
