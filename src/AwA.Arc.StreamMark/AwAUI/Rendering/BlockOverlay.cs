using AwAUI;
using AwAUI.Graphics;
using AwAUI.UI;
using StreamMark.AwAUI.Plugins;
using StreamMark.AwAUI.Selection;
using StreamMark.AwAUI.Themes;
using StreamMark.Core.Model;

namespace StreamMark.AwAUI.Rendering;

/// <summary><see cref="BlockOverlay"/> 的展示模式。</summary>
public enum BlockOverlayMode
{
    /// <summary>悬浮操作覆盖层（用于代码块、图表块、表格块右上角浮动操作栏）。</summary>
    FloatingActions,

    /// <summary>全屏块预览覆盖层（在 Portal 层居中展示带独立选区与滚动的块视图）。</summary>
    Fullscreen,
}

/// <summary><see cref="BlockOverlay"/> 中的单个操作按钮描述。</summary>
public sealed record BlockOverlayAction(
    string Id,
    string Label,
    VectorPath Icon,
    Action Execute,
    bool IsActive = false,
    string? DisplayText = null);

/// <summary>
/// 块覆盖层组件：
/// 1) <see cref="BlockOverlayMode.FloatingActions"/>：代码块 / 图表块 / 表格块的悬浮操作覆盖层（支持悬停显示与插件操作聚合）；
/// 2) <see cref="BlockOverlayMode.Fullscreen"/>：Portal 全屏块查看器（独立选区、滚轮滚动、Esc 或点击背景关闭）。
/// </summary>
public sealed class BlockOverlay : Component
{
    private readonly State<bool> _closed = new(false);
    private readonly State<bool> _hovered = new(false);

    public BlockOverlayMode Mode { get; set; } = BlockOverlayMode.FloatingActions;

    /// <summary>悬浮操作栏或全屏头部的操作按钮集合。</summary>
    public IReadOnlyList<BlockOverlayAction>? Actions { get; set; }

    /// <summary>可选标题（全屏模式下展示在顶部工具栏左侧）。</summary>
    public string? Title { get; set; }

    /// <summary>悬浮模式下要包覆的主体内容，或全屏模式下要展示的自定义节点。</summary>
    public Node? Content { get; set; }

    /// <summary>全屏模式下承载的独立 <see cref="BlockView"/>。</summary>
    public BlockView? View { get; set; }

    /// <summary>样式快照（缺省时自动从上下文中的 <see cref="MarkdownStyle"/> / <see cref="StreamMarkTheme"/> 获取）。</summary>
    public MarkdownStyle? Style { get; set; }

    /// <summary>悬浮操作栏是否始终可见（false 时仅悬停或有激活按钮时显示）。</summary>
    public bool AlwaysVisible { get; set; }

    /// <summary>全屏模式的 Portal ZOrder（默认 850）。</summary>
    public int ZOrder { get; set; } = 850;

    public Action? OnClose { get; set; }
    public Action<BlockOverlay>? OnReady { get; set; }

    /// <summary>覆盖层关闭时触发（幂等，只触发一次）。</summary>
    public event EventHandler? Closed;

    public bool IsClosed => _closed.Peek();
    public bool IsHovered => _hovered.Peek();

    /// <summary>关闭全屏覆盖层（幂等）。</summary>
    public void Close()
    {
        if (_closed.Peek()) return;
        _closed.Value = true;
        Closed?.Invoke(this, EventArgs.Empty);
        OnClose?.Invoke();
    }

    /// <summary>
    /// 参照参考实现创建全屏块覆盖层：为 <paramref name="block"/> 构造独立 <see cref="SelectionModel"/> 与副本视图，
    /// 不影响原文档选区。
    /// </summary>
    public static BlockOverlay CreateFullscreen(
        RenderContext context,
        MarkdownBlock block,
        Func<BlockView> createView,
        Action? onClose = null,
        string? title = null,
        IReadOnlyList<BlockOverlayAction>? actions = null)
    {
        ArgumentNullException.ThrowIfNull(context);
        ArgumentNullException.ThrowIfNull(block);
        ArgumentNullException.ThrowIfNull(createView);

        var view = createView();
        var ownContext = new RenderContext(
            context.Style,
            context.Services,
            new SelectionModel(),
            context.Entry,
            streaming: null,
            state: context.State,
            imageBaseUri: context.ImageBaseUri)
        {
            ImageMaxSize = context.ImageMaxSize,
        };
        var segment = 0;
        view.Update(ownContext, block, block.Key, ref segment);

        return new BlockOverlay
        {
            Mode = BlockOverlayMode.Fullscreen,
            View = view,
            Style = context.Style,
            Title = title,
            Actions = actions,
            OnClose = onClose,
        };
    }

    /// <summary>用自定义内容节点（如缩放图表或宽表）创建全屏块覆盖层。</summary>
    public static BlockOverlay CreateFullscreenContent(
        Node content,
        MarkdownStyle style,
        Action? onClose = null,
        string? title = null,
        IReadOnlyList<BlockOverlayAction>? actions = null)
    {
        ArgumentNullException.ThrowIfNull(content);
        ArgumentNullException.ThrowIfNull(style);
        return new BlockOverlay
        {
            Mode = BlockOverlayMode.Fullscreen,
            Content = content,
            Style = style,
            Title = title,
            Actions = actions,
            OnClose = onClose,
        };
    }

    /// <summary>为代码块 / 图表块 / 表格块构建悬浮操作覆盖层，并自动合并已注册的插件块操作。</summary>
    public static BlockOverlay CreateFloating(
        Node content,
        MarkdownStyle style,
        IReadOnlyList<BlockOverlayAction> actions,
        bool alwaysVisible = false)
    {
        ArgumentNullException.ThrowIfNull(content);
        ArgumentNullException.ThrowIfNull(style);
        return new BlockOverlay
        {
            Mode = BlockOverlayMode.FloatingActions,
            Content = content,
            Style = style,
            Actions = actions,
            AlwaysVisible = alwaysVisible,
        };
    }

    /// <summary>收集适用于 <paramref name="block"/> 的插件块操作为 <see cref="BlockOverlayAction"/> 列表。</summary>
    public static List<BlockOverlayAction> CollectPluginActions(
        RenderContext context,
        BlockActionTargets target,
        MarkdownBlock block,
        BlockView owner)
    {
        var result = new List<BlockOverlayAction>();
        var actions = context.Plugins.ActionsFor(target);
        if (actions.IsEmpty) return result;
        var fence = block is CodeBlock code ? CodeFenceInfo.Parse(code.Info) : null;
        for (var i = 0; i < actions.Length; i++)
        {
            var action = actions[i];
            if (!action.AppliesTo(block)) continue;
            var captured = action;
            result.Add(new BlockOverlayAction(
                captured.Id,
                captured.Label,
                captured.Icon,
                () => _ = captured.Execute(new BlockActionContext(block, owner, fence))));
        }
        return result;
    }

    private MarkdownStyle EffectiveStyle =>
        Style
        ?? (TryUse<MarkdownStyle>(out var styleCtx) ? styleCtx
            : TryUse<StreamMarkTheme>(out var themeCtx) ? themeCtx.ToMarkdownStyle()
            : MarkdownStyle.DefaultLight);

    protected override bool PropsEqual(Component other) =>
        other is BlockOverlay o
        && Mode == o.Mode
        && ReferenceEquals(Actions, o.Actions)
        && string.Equals(Title, o.Title, StringComparison.Ordinal)
        && ReferenceEquals(Content, o.Content)
        && ReferenceEquals(View, o.View)
        && ReferenceEquals(Style, o.Style)
        && AlwaysVisible == o.AlwaysVisible
        && ZOrder == o.ZOrder;

    protected override void AdoptProps(Component other)
    {
        var o = (BlockOverlay)other;
        Mode = o.Mode;
        Actions = o.Actions;
        Title = o.Title;
        Content = o.Content;
        View = o.View;
        Style = o.Style;
        AlwaysVisible = o.AlwaysVisible;
        ZOrder = o.ZOrder;
        OnClose = o.OnClose;
        OnReady = o.OnReady;
    }

    protected override void OnMount()
    {
        OnReady?.Invoke(this);
    }

    protected override Node Build()
    {
        if (_closed.Value)
        {
            return new Fragment();
        }

        var style = EffectiveStyle;
        return Mode == BlockOverlayMode.Fullscreen
            ? BuildFullscreen(style)
            : BuildFloatingActions(style);
    }

    private Node BuildFloatingActions(MarkdownStyle style)
    {
        var hovered = _hovered.Value;
        var actions = Actions;
        var hasActive = false;
        if (actions is not null)
        {
            for (var i = 0; i < actions.Count; i++)
            {
                if (actions[i].IsActive) { hasActive = true; break; }
            }
        }
        var visible = AlwaysVisible || hovered || hasActive;
        var bg = MarkdownStyle.ToCss(style.CodeBackgroundColor);
        var border = MarkdownStyle.ToCss(style.CodeBorderColor);

        var children = new NodeList(2);
        if (Content is not null)
        {
            children.Add(Content);
        }

        if (actions is { Count: > 0 })
        {
            var buttons = new NodeList(actions.Count);
            for (var i = 0; i < actions.Count; i++)
            {
                var action = actions[i];
                buttons.Add(MarkdownActionButton.Build(
                    action.Icon,
                    action.Label,
                    style.SecondaryForegroundColor,
                    style.HoverBackgroundColor,
                    action.IsActive,
                    action.Execute,
                    action.DisplayText));
            }
            var bar = new Div
            {
                Style = FormattableString.Invariant(
                    $"position:absolute;top:8px;right:8px;display:flex;align-items:center;gap:2px;padding:2px 4px;border-radius:6px;background:{bg};border:1px solid {border};opacity:{(visible ? "1" : "0")};pointer-events:{(visible ? "auto" : "none")};z-index:10;"),
                OnClick = e => e.StopPropagation(),
                Children = buttons,
            };
            bar.Attributes["data-slot"] = "streammark-block-overlay-actions";
            bar.Attributes["data-visible"] = visible ? "true" : "false";
            children.Add(bar);
        }

        var host = new Div
        {
            Style = "position:relative;display:block;width:100%;min-width:0;",
            OnPointerEnter = _ => { if (!_hovered.Peek()) _hovered.Value = true; },
            OnPointerLeave = _ => { if (_hovered.Peek()) _hovered.Value = false; },
            Children = children,
        };
        host.Attributes["data-slot"] = "streammark-block-overlay";
        host.Attributes["data-mode"] = "floating";
        return host;
    }

    private Node BuildFullscreen(MarkdownStyle style)
    {
        var bg = MarkdownStyle.ToCss(style.CodeBackgroundColor);
        var border = MarkdownStyle.ToCss(style.CodeBorderColor);
        var muted = MarkdownStyle.ToCss(style.SecondaryForegroundColor);

        var headerButtons = new NodeList((Actions?.Count ?? 0) + 1);
        if (Actions is not null)
        {
            for (var i = 0; i < Actions.Count; i++)
            {
                var action = Actions[i];
                headerButtons.Add(MarkdownActionButton.Build(
                    action.Icon,
                    action.Label,
                    style.SecondaryForegroundColor,
                    style.HoverBackgroundColor,
                    action.IsActive,
                    action.Execute,
                    action.DisplayText));
            }
        }
        headerButtons.Add(MarkdownActionButton.Build(
            MarkdownIcons.Close,
            "Close",
            style.SecondaryForegroundColor,
            style.HoverBackgroundColor,
            false,
            Close));

        var headerChildren = new NodeList(2);
        if (!string.IsNullOrWhiteSpace(Title))
        {
            headerChildren.Add(new Text(Title)
            {
                Style = FormattableString.Invariant($"font-size:{style.CodeFontSize * 0.95:F1}px;font-weight:600;color:{muted};"),
            });
        }
        else
        {
            headerChildren.Add(new Div());
        }
        headerChildren.Add(new Div
        {
            Style = "display:flex;align-items:center;gap:4px;",
            Children = headerButtons,
        });

        Node bodyNode = View is not null
            ? new BlockViewHost { Key = View.ViewId, View = View, Generation = View.StructureGeneration }
            : Content ?? new Div();

        var panel = new Div
        {
            Style = $"width:88vw;max-width:92vw;max-height:86vh;background:{bg};border:1px solid {border};border-radius:10px;padding:16px;display:flex;flex-direction:column;gap:10px;overflow:hidden;",
            OnClick = e => e.StopPropagation(),
            Children =
            [
                new Div
                {
                    Style = "display:flex;align-items:center;justify-content:space-between;gap:8px;flex-shrink:0;",
                    Children = headerChildren,
                },
                new Div
                {
                    Style = "flex:1 1 auto;min-height:0;width:100%;overflow:auto;",
                    Children = [bodyNode],
                },
            ],
        };
        panel.Attributes["data-slot"] = "streammark-block-overlay-panel";

        var backdrop = new Div
        {
            TabIndex = 0,
            Style = "position:fixed;inset:0;background:rgba(0,0,0,0.7);display:flex;align-items:center;justify-content:center;padding:32px;outline:none;",
            OnClick = _ => Close(),
            OnKeyDown = e =>
            {
                if (e.Key == "Escape")
                {
                    e.PreventDefault();
                    e.StopPropagation();
                    Close();
                }
            },
            Children = [panel],
        };
        backdrop.Attributes["data-slot"] = "streammark-block-overlay";
        backdrop.Attributes["data-mode"] = "fullscreen";

        return new Portal
        {
            ZOrder = ZOrder,
            Children = [backdrop],
        };
    }
}
