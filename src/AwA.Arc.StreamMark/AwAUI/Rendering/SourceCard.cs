using AwAUI;
using AwAUI.UI;
using StreamMark.AwAUI.Extensions;
using StreamMark.AwAUI.Themes;

namespace StreamMark.AwAUI.Rendering;

/// <summary>
/// AI 引用来源卡片：悬停 <c>&lt;Citation id&gt;</c> 时可显示在 Portal 覆盖层上，也可独立内联渲染。
/// 显示来源标题、网站名 · 主机与摘要片段；点击可打开来源地址并关闭卡片。
/// </summary>
public sealed class SourceCard : Component
{
    public const double DefaultCardWidth = 320;
    private const double ViewportMargin = 8;
    private const double AnchorGap = 6;

    private readonly State<bool> _closed = new(false);

    /// <summary>引用来源数据（标题、地址、站点名、摘要）。</summary>
    public CitationSource? Source { get; set; }

    /// <summary>Markdown 样式快照（未设置时自动从上下文中的 <see cref="MarkdownStyle"/> / <see cref="StreamMarkTheme"/> 获取）。</summary>
    public MarkdownStyle? Style { get; set; }

    /// <summary>锚点客户区矩形；提供后卡片默认通过 <see cref="Portal"/> 锚定在其下方（放不下时翻转到上方）。</summary>
    public Rect? AnchorRect { get; set; }

    /// <summary>可选视口尺寸，用于计算翻转与左右边界夹紧。</summary>
    public Size? ViewportSize { get; set; }

    /// <summary>卡片宽度（默认 320px）。</summary>
    public double CardWidth { get; set; } = DefaultCardWidth;

    /// <summary>是否使用 <see cref="Portal"/> 悬浮层（为 null 时在设置了 <see cref="AnchorRect"/> 时自动启用）。</summary>
    public bool? UsePortal { get; set; }

    /// <summary>Portal 层级（默认 700）。</summary>
    public int ZOrder { get; set; } = 700;

    /// <summary>指针离开卡片时是否自动关闭（仅在 Portal 浮层模式下默认生效）。</summary>
    public bool CloseOnPointerLeave { get; set; } = true;

    /// <summary>点击卡片打开来源时回调。</summary>
    public Action<CitationSource>? OnOpen { get; set; }

    /// <summary>卡片关闭时回调。</summary>
    public Action? OnClose { get; set; }

    /// <summary>组件挂载后回传存活实例。</summary>
    public Action<SourceCard>? OnReady { get; set; }

    public event EventHandler<CitationSource>? Opened;
    public event EventHandler? Closed;

    /// <summary>指针当前是否位于卡片内部。</summary>
    public bool IsPointerInside { get; private set; }

    /// <summary>卡片是否已关闭。</summary>
    public bool IsClosed => _closed.Peek();

    /// <summary>格式化后的站点与主机信息（如 <c>GitHub · github.com</c>）。</summary>
    public string SiteDisplay => FormatSite(Source);

    /// <summary>从 <see cref="CitationSource"/> 提取去重后的站点名与主机名。</summary>
    public static string FormatSite(CitationSource? source)
    {
        if (source is null) return "";
        var host = Uri.TryCreate(source.Url, UriKind.Absolute, out var uri) ? uri.Host : null;
        return string.Join(" · ",
            new[] { source.SiteName, host }
                .Where(static s => !string.IsNullOrWhiteSpace(s))
                .Distinct(StringComparer.OrdinalIgnoreCase));
    }

    /// <summary>
    /// 计算浮层卡片在视口内的定位：默认置于锚点下方，底部越界时翻转至锚点上方，并夹紧到视口安全边距内。
    /// </summary>
    public static Point ComputePosition(Rect anchorRect, Size viewportSize, double cardWidth = DefaultCardWidth, double estimatedHeight = 120)
    {
        var areaW = viewportSize.Width > 0 ? viewportSize.Width : double.MaxValue;
        var areaH = viewportSize.Height > 0 ? viewportSize.Height : double.MaxValue;
        var maxX = Math.Max(ViewportMargin, areaW - cardWidth - ViewportMargin);
        var x = Math.Clamp(anchorRect.X, ViewportMargin, maxX);
        var y = anchorRect.Bottom + AnchorGap;
        if (areaH < double.MaxValue && y + estimatedHeight > areaH - ViewportMargin)
        {
            y = Math.Max(ViewportMargin, anchorRect.Y - estimatedHeight - AnchorGap);
        }
        return new Point((float)x, (float)y);
    }

    /// <summary>在 <paramref name="anchorClientRect"/> 附近创建悬浮引用来源卡片（供 <see cref="RenderContext.SetOverlay"/> 使用）。</summary>
    public static Node CreateOverlay(Rect anchorClientRect, CitationSource source, MarkdownStyle style, Action? open, Action close)
    {
        ArgumentNullException.ThrowIfNull(source);
        ArgumentNullException.ThrowIfNull(style);
        return new SourceCard
        {
            Source = source,
            Style = style,
            AnchorRect = anchorClientRect,
            UsePortal = true,
            OnOpen = open is null ? null : _ => open(),
            OnClose = close,
        };
    }

    /// <summary>触发打开来源动作并关闭浮层卡片。</summary>
    public void Open()
    {
        if (Source is not { } src) return;
        Opened?.Invoke(this, src);
        OnOpen?.Invoke(src);
        if (IsPortalMode)
        {
            Close();
        }
    }

    /// <summary>关闭卡片（幂等）。</summary>
    public void Close()
    {
        if (_closed.Peek()) return;
        _closed.Value = true;
        Closed?.Invoke(this, EventArgs.Empty);
        OnClose?.Invoke();
    }

    private bool IsPortalMode => UsePortal ?? AnchorRect.HasValue;

    private MarkdownStyle EffectiveStyle =>
        Style
        ?? (TryUse<MarkdownStyle>(out var styleCtx) ? styleCtx
            : TryUse<StreamMarkTheme>(out var themeCtx) ? themeCtx.ToMarkdownStyle()
            : MarkdownStyle.DefaultLight);

    protected override bool PropsEqual(Component other) =>
        other is SourceCard o
        && Equals(Source, o.Source)
        && ReferenceEquals(Style, o.Style)
        && AnchorRect == o.AnchorRect
        && ViewportSize == o.ViewportSize
        && CardWidth.Equals(o.CardWidth)
        && UsePortal == o.UsePortal
        && ZOrder == o.ZOrder
        && CloseOnPointerLeave == o.CloseOnPointerLeave;

    protected override void AdoptProps(Component other)
    {
        var o = (SourceCard)other;
        Source = o.Source;
        Style = o.Style;
        AnchorRect = o.AnchorRect;
        ViewportSize = o.ViewportSize;
        CardWidth = o.CardWidth;
        UsePortal = o.UsePortal;
        ZOrder = o.ZOrder;
        CloseOnPointerLeave = o.CloseOnPointerLeave;
        OnOpen = o.OnOpen;
        OnClose = o.OnClose;
        OnReady = o.OnReady;
    }

    protected override void OnMount()
    {
        OnReady?.Invoke(this);
    }

    protected override Node Build()
    {
        if (_closed.Value || Source is not { } source)
        {
            return new Fragment();
        }

        var style = EffectiveStyle;
        var bg = MarkdownStyle.ToCss(style.CodeBackgroundColor);
        var border = MarkdownStyle.ToCss(style.CodeBorderColor);
        var fg = MarkdownStyle.ToCss(style.ForegroundColor);
        var muted = MarkdownStyle.ToCss(style.SecondaryForegroundColor);
        var linkColor = MarkdownStyle.ToCss(style.LinkForegroundColor);
        var site = FormatSite(source);
        var clickable = OnOpen is not null || Opened is not null || !string.IsNullOrWhiteSpace(source.Url);

        var items = new NodeList(3);
        items.Add(new Text(source.Title)
        {
            Style = FormattableString.Invariant($"font-size:{style.FontSize * 0.95:F1}px;font-weight:600;color:{fg};line-height:1.4;"),
        });
        if (site.Length > 0)
        {
            items.Add(new Text(site)
            {
                Style = FormattableString.Invariant($"font-size:{style.FontSize * 0.8:F1}px;color:{(clickable ? linkColor : muted)};margin-top:4px;"),
            });
        }
        if (!string.IsNullOrWhiteSpace(source.Snippet))
        {
            items.Add(new Text(source.Snippet)
            {
                Style = FormattableString.Invariant($"font-size:{style.FontSize * 0.85:F1}px;color:{muted};margin-top:6px;line-height:1.45;"),
            });
        }

        var estimatedHeight = 24 + 22 + (site.Length > 0 ? 18 : 0) + (!string.IsNullOrWhiteSpace(source.Snippet) ? 56 : 0);
        var portal = IsPortalMode;
        string positionCss;
        if (portal)
        {
            var vp = ViewportSize ?? (Root?.Pipeline is RenderPipeline rp ? rp.Viewport : default);
            var pos = AnchorRect is { } anchor
                ? ComputePosition(anchor, vp, CardWidth, estimatedHeight)
                : new Point((float)ViewportMargin, (float)ViewportMargin);
            positionCss = FormattableString.Invariant($"position:fixed;left:{pos.X:F0}px;top:{pos.Y:F0}px;");
        }
        else
        {
            positionCss = "position:relative;";
        }

        var card = new Div
        {
            TabIndex = clickable ? 0 : null,
            Style = FormattableString.Invariant(
                $"{positionCss}width:{CardWidth:F0}px;padding:12px;border-radius:8px;background:{bg};border:1px solid {border};box-shadow:0 4px 16px rgba(0,0,0,0.25);cursor:{(clickable ? "pointer" : "default")};display:flex;flex-direction:column;"),
            OnPointerEnter = _ => IsPointerInside = true,
            OnPointerLeave = _ =>
            {
                IsPointerInside = false;
                if (portal && CloseOnPointerLeave)
                {
                    Close();
                }
            },
            OnClick = e =>
            {
                e.StopPropagation();
                if (clickable)
                {
                    Open();
                }
            },
            OnKeyDown = e =>
            {
                if (e.Key == "Escape" && portal)
                {
                    e.PreventDefault();
                    e.StopPropagation();
                    Close();
                }
                else if (e.Key is "Enter" or " " && clickable)
                {
                    e.PreventDefault();
                    e.StopPropagation();
                    Open();
                }
            },
            Children = items,
        };
        card.Attributes["data-slot"] = "streammark-source-card";
        if (!string.IsNullOrWhiteSpace(source.Url))
        {
            card.Attributes["data-source-url"] = source.Url;
        }

        if (!portal)
        {
            return card;
        }

        return new Portal
        {
            ZOrder = ZOrder,
            Children = [card],
        };
    }
}
