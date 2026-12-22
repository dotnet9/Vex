using System.Collections.Concurrent;
using System.Runtime.CompilerServices;
using AwA.Arc;
using AwAUI;
using AwAUI.UI;
using StreamMark.AwAUI.Rendering;

namespace StreamMark.AwAUI.Themes;

/// <summary>
/// 统一的 StreamMark 主题配置对象（NativeAOT 安全）。
/// 提供开箱即用的 <see cref="Light"/> / <see cref="Dark"/> 预设，并可直接与 <see cref="ArcTheme"/> /
/// <see cref="ArcDesignTokens"/> 联动，缓存输出的 <see cref="MarkdownStyle"/> 以保留块布局缓存。
/// </summary>
public sealed record StreamMarkTheme
{
    private static readonly IReadOnlyList<string> s_defaultSans =
        ["Inter", "-apple-system", "SF Pro Text", "Segoe UI", "PingFang SC", "Microsoft YaHei", "sans-serif"];
    private static readonly IReadOnlyList<string> s_defaultMono =
        ["Menlo", "JetBrains Mono", "Cascadia Code", "Consolas", "SF Mono", "monospace"];

    private static readonly ConditionalWeakTable<ArcDesignTokens, ConcurrentDictionary<ArcThemeCacheKey, StreamMarkTheme>> s_arcCache = new();

    private MarkdownStyle? _cachedStyle;

    public bool IsDark { get; init; }
    public Color Foreground { get; init; } = Color.FromRgba(0x00, 0x00, 0x00, 0xE6);
    public Color SecondaryForeground { get; init; } = Color.FromRgba(0x00, 0x00, 0x00, 0x73);
    public Color LinkForeground { get; init; } = Color.FromRgb(0x16, 0x77, 0xFF);
    public Color SelectionBackground { get; init; } = Color.FromRgba(0x16, 0x77, 0xFF, 0x40);
    public Color CodeBackground { get; init; } = Color.FromRgb(0xF6, 0xF8, 0xFA);
    public Color CodeBorder { get; init; } = Color.FromRgba(0x00, 0x00, 0x00, 0x1F);
    public Color InlineCodeBackground { get; init; } = Color.FromRgba(0x00, 0x00, 0x00, 0x0F);
    public Color InlineCodeForeground { get; init; } = Color.FromRgba(0x00, 0x00, 0x00, 0xE6);
    public Color ListMarkerForeground { get; init; } = Color.FromRgba(0x00, 0x00, 0x00, 0x73);
    public Color MarkBackground { get; init; } = Color.FromRgba(0xFF, 0xE0, 0x66, 0x66);
    public Color SearchHighlightBackground { get; init; } = Color.FromRgba(0xFF, 0xD2, 0x4D, 0x66);
    public Color SearchCurrentBackground { get; init; } = Color.FromRgba(0xFF, 0x96, 0x32, 0xCC);
    public Color QuoteBorder { get; init; } = Color.FromRgba(0x00, 0x00, 0x00, 0x26);
    public Color TableBorder { get; init; } = Color.FromRgba(0x00, 0x00, 0x00, 0x1F);
    public Color TableHeaderBackground { get; init; } = Color.FromRgba(0x00, 0x00, 0x00, 0x0A);
    public Color HoverBackground { get; init; } = Color.FromRgba(0x00, 0x00, 0x00, 0x14);

    public IReadOnlyList<string> FontFamilies { get; init; } = s_defaultSans;
    public IReadOnlyList<string> MonospaceFontFamilies { get; init; } = s_defaultMono;
    public double FontSize { get; init; } = 14;
    public double? LineHeight { get; init; }
    public double Leading { get; init; } = 1.6;
    public double? CodeFontSize { get; init; }
    public double? CodeLineHeight { get; init; }
    public double BlockSpacing { get; init; } = 12;
    public float CornerRadius { get; init; } = 6f;

    /// <summary>默认亮色 StreamMark 主题（对齐 StreamMarkTheme.axaml Light 调色板）。</summary>
    public static StreamMarkTheme Light { get; } = new()
    {
        IsDark = false,
    };

    /// <summary>默认暗色 StreamMark 主题（对齐 StreamMarkTheme.axaml Dark 调色板）。</summary>
    public static StreamMarkTheme Dark { get; } = new()
    {
        IsDark = true,
        Foreground = Color.FromRgba(0xFF, 0xFF, 0xFF, 0xE6),
        SecondaryForeground = Color.FromRgba(0xFF, 0xFF, 0xFF, 0x73),
        LinkForeground = Color.FromRgb(0x40, 0x96, 0xFF),
        SelectionBackground = Color.FromRgba(0x40, 0x96, 0xFF, 0x59),
        CodeBackground = Color.FromRgb(0x16, 0x1B, 0x22),
        CodeBorder = Color.FromRgba(0xFF, 0xFF, 0xFF, 0x1F),
        InlineCodeBackground = Color.FromRgba(0xFF, 0xFF, 0xFF, 0x1A),
        InlineCodeForeground = Color.FromRgba(0xFF, 0xFF, 0xFF, 0xE6),
        ListMarkerForeground = Color.FromRgba(0xFF, 0xFF, 0xFF, 0x73),
        MarkBackground = Color.FromRgba(0xE6, 0xB4, 0x22, 0x55),
        SearchHighlightBackground = Color.FromRgba(0xE6, 0xB4, 0x22, 0x4D),
        SearchCurrentBackground = Color.FromRgba(0xF5, 0x8A, 0x1F, 0xB3),
        QuoteBorder = Color.FromRgba(0xFF, 0xFF, 0xFF, 0x33),
        TableBorder = Color.FromRgba(0xFF, 0xFF, 0xFF, 0x26),
        TableHeaderBackground = Color.FromRgba(0xFF, 0xFF, 0xFF, 0x0F),
        HoverBackground = Color.FromRgba(0xFF, 0xFF, 0xFF, 0x1F),
    };

    /// <summary>按深浅外观返回默认主题预设。</summary>
    public static StreamMarkTheme ForDark(bool isDark) => isDark ? Dark : Light;

    /// <summary>按 <see cref="ArcAppearance"/> 返回默认主题预设。</summary>
    public static StreamMarkTheme ForAppearance(ArcAppearance appearance) =>
        appearance == ArcAppearance.Dark ? Dark : Light;

    /// <summary>
    /// 从当前全局 <see cref="ArcTheme.Tokens"/> 构造（并按令牌缓存）StreamMark 主题。
    /// 在 AwAUI 组件的 <c>Build()</c> 中调用时会自动订阅 <see cref="ArcThemeManager.Tokens"/> 响应式更新。
    /// </summary>
    public static StreamMarkTheme FromArcTheme(
        double fontSize = 14,
        double leading = 1.6,
        double blockSpacing = 12,
        IReadOnlyList<string>? fontFamilies = null,
        IReadOnlyList<string>? monospaceFontFamilies = null) =>
        FromArcTokens(ArcThemeManager.Tokens, fontSize, leading, blockSpacing, fontFamilies, monospaceFontFamilies);

    /// <summary>从指定 <see cref="ArcThemeState"/> 构造 StreamMark 主题。</summary>
    public static StreamMarkTheme FromArcState(
        ArcThemeState state,
        double fontSize = 14,
        double leading = 1.6,
        double blockSpacing = 12,
        IReadOnlyList<string>? fontFamilies = null,
        IReadOnlyList<string>? monospaceFontFamilies = null)
    {
        ArgumentNullException.ThrowIfNull(state);
        return FromArcTokens(state.ResolveTokens(), fontSize, leading, blockSpacing, fontFamilies, monospaceFontFamilies);
    }

    /// <summary>从 <see cref="ArcDesignTokens"/> 构造（并缓存）与 Arc 设计系统联动的 StreamMark 主题。</summary>
    public static StreamMarkTheme FromArcTokens(
        ArcDesignTokens tokens,
        double fontSize = 14,
        double leading = 1.6,
        double blockSpacing = 12,
        IReadOnlyList<string>? fontFamilies = null,
        IReadOnlyList<string>? monospaceFontFamilies = null)
    {
        ArgumentNullException.ThrowIfNull(tokens);
        var sans = fontFamilies ?? s_defaultSans;
        var mono = monospaceFontFamilies ?? s_defaultMono;
        var table = s_arcCache.GetOrCreateValue(tokens);
        var key = new ArcThemeCacheKey(fontSize, leading, blockSpacing, sans, mono);
        if (table.TryGetValue(key, out var cached))
        {
            return cached;
        }

        var radius = (float)Math.Clamp(tokens.RadiusControl * 0.5, 0, 12);
        var theme = new StreamMarkTheme
        {
            IsDark = tokens.IsDark,
            Foreground = tokens.Foreground,
            SecondaryForeground = tokens.TextSecondary,
            LinkForeground = tokens.AccentStrong,
            SelectionBackground = tokens.AccentSubtle,
            CodeBackground = tokens.Surface,
            CodeBorder = tokens.Border,
            InlineCodeBackground = tokens.SurfaceMuted,
            InlineCodeForeground = tokens.Foreground,
            ListMarkerForeground = tokens.TextMuted,
            MarkBackground = tokens.WarningSubtle,
            SearchHighlightBackground = tokens.WarningSubtle,
            SearchCurrentBackground = tokens.Warning,
            QuoteBorder = tokens.BorderStrong,
            TableBorder = tokens.Border,
            TableHeaderBackground = tokens.SurfaceMuted,
            HoverBackground = tokens.SurfaceMuted,
            FontFamilies = sans,
            MonospaceFontFamilies = mono,
            FontSize = fontSize,
            Leading = leading,
            BlockSpacing = blockSpacing,
            CornerRadius = radius,
        };

        if (table.Count < 32)
        {
            table.TryAdd(key, theme);
        }
        return theme;
    }

    /// <summary>
    /// 订阅 <see cref="ArcThemeManager.Changed"/>，每当全局 <see cref="ArcTheme"/> 变更时推送最新的 <see cref="StreamMarkTheme"/>。
    /// </summary>
    public static IDisposable BindToArcTheme(
        Action<StreamMarkTheme> onThemeChanged,
        bool invokeImmediately = true,
        double fontSize = 14,
        double leading = 1.6,
        double blockSpacing = 12,
        IReadOnlyList<string>? fontFamilies = null,
        IReadOnlyList<string>? monospaceFontFamilies = null)
    {
        ArgumentNullException.ThrowIfNull(onThemeChanged);
        Action<ArcThemeState> handler = state =>
            onThemeChanged(FromArcState(state, fontSize, leading, blockSpacing, fontFamilies, monospaceFontFamilies));
        ArcThemeManager.Changed += handler;
        if (invokeImmediately)
        {
            handler(ArcThemeManager.Peek());
        }
        return new ArcThemeSubscription(handler);
    }

    /// <summary>
    /// 解析为不可变 <see cref="MarkdownStyle"/> 快照；同一 <see cref="StreamMarkTheme"/> 实例会缓存结果，
    /// 避免在组件重建时破坏 StreamMark 的块布局缓存。
    /// </summary>
    public MarkdownStyle ToMarkdownStyle(
        IReadOnlyDictionary<int, MarkdownStyle.HeadingRule>? headingRules = null,
        global::AwAUI.Color? quoteBackground = null,
        float? quoteCornerRadius = null,
        double? paragraphTextIndent = null)
    {
        var hasExtras = headingRules is not null
            || quoteBackground is not null
            || quoteCornerRadius is not null
            || paragraphTextIndent is not null;
        if (!hasExtras && _cachedStyle is { } cached)
        {
            return cached;
        }
        var resolvedLineHeight = LineHeight ?? Math.Round(FontSize * Leading, 1);
        var resolvedCodeFontSize = CodeFontSize ?? Math.Round(FontSize * 0.9);
        var resolvedCodeLineHeight = CodeLineHeight ?? Math.Round(resolvedCodeFontSize * 1.55);
        var style = new MarkdownStyle
        {
            IsDark = IsDark,
            ForegroundColor = Foreground,
            SecondaryForegroundColor = SecondaryForeground,
            LinkForegroundColor = LinkForeground,
            SelectionBackgroundColor = SelectionBackground,
            CodeBackgroundColor = CodeBackground,
            CodeBorderColor = CodeBorder,
            InlineCodeBackgroundColor = InlineCodeBackground,
            InlineCodeForegroundColor = InlineCodeForeground,
            ListMarkerForegroundColor = ListMarkerForeground,
            MarkBackgroundColor = MarkBackground,
            SearchHighlightBackgroundColor = SearchHighlightBackground,
            SearchCurrentBackgroundColor = SearchCurrentBackground,
            QuoteBorderColor = QuoteBorder,
            TableBorderColor = TableBorder,
            TableHeaderBackgroundColor = TableHeaderBackground,
            HoverBackgroundColor = HoverBackground,
            FontFamilies = FontFamilies,
            MonospaceFontFamilies = MonospaceFontFamilies,
            FontSize = FontSize,
            LineHeight = resolvedLineHeight,
            CodeFontSize = resolvedCodeFontSize,
            CodeLineHeight = resolvedCodeLineHeight,
            BlockSpacing = BlockSpacing,
            CornerRadius = CornerRadius,
            HeadingRules = headingRules,
            QuoteBackgroundColor = quoteBackground,
            QuoteCornerRadius = quoteCornerRadius,
            ParagraphTextIndent = paragraphTextIndent,
        };
        if (!hasExtras)
        {
            _cachedStyle = style;
        }
        return style;
    }

    /// <summary>将主题颜色与排版参数导出为 CSS 自定义属性（<c>--md-*</c>）。</summary>
    public IReadOnlyDictionary<string, string> ToCssVariables()
    {
        var style = ToMarkdownStyle();
        return new Dictionary<string, string>(StringComparer.Ordinal)
        {
            ["--md-foreground"] = MarkdownStyle.ToCss(style.ForegroundColor),
            ["--md-secondary-foreground"] = MarkdownStyle.ToCss(style.SecondaryForegroundColor),
            ["--md-link-foreground"] = MarkdownStyle.ToCss(style.LinkForegroundColor),
            ["--md-selection-background"] = MarkdownStyle.ToCss(style.SelectionBackgroundColor),
            ["--md-code-background"] = MarkdownStyle.ToCss(style.CodeBackgroundColor),
            ["--md-code-border"] = MarkdownStyle.ToCss(style.CodeBorderColor),
            ["--md-inline-code-background"] = MarkdownStyle.ToCss(style.InlineCodeBackgroundColor),
            ["--md-inline-code-foreground"] = MarkdownStyle.ToCss(style.InlineCodeForegroundColor),
            ["--md-list-marker-foreground"] = MarkdownStyle.ToCss(style.ListMarkerForegroundColor),
            ["--md-mark-background"] = MarkdownStyle.ToCss(style.MarkBackgroundColor),
            ["--md-search-highlight-background"] = MarkdownStyle.ToCss(style.SearchHighlightBackgroundColor),
            ["--md-search-current-background"] = MarkdownStyle.ToCss(style.SearchCurrentBackgroundColor),
            ["--md-quote-border"] = MarkdownStyle.ToCss(style.QuoteBorderColor),
            ["--md-table-border"] = MarkdownStyle.ToCss(style.TableBorderColor),
            ["--md-table-header-background"] = MarkdownStyle.ToCss(style.TableHeaderBackgroundColor),
            ["--md-hover-background"] = MarkdownStyle.ToCss(style.HoverBackgroundColor),
            ["--md-font-size"] = FormattableString.Invariant($"{style.FontSize:F1}px"),
            ["--md-line-height"] = FormattableString.Invariant($"{style.LineHeight:F1}px"),
            ["--md-code-font-size"] = FormattableString.Invariant($"{style.CodeFontSize:F1}px"),
            ["--md-code-line-height"] = FormattableString.Invariant($"{style.CodeLineHeight:F1}px"),
            ["--md-block-spacing"] = FormattableString.Invariant($"{style.BlockSpacing:F1}px"),
            ["--md-corner-radius"] = FormattableString.Invariant($"{style.CornerRadius:F1}px"),
        };
    }

    /// <summary>按 <see cref="MarkdownResourceKeys"/> 键名导出资源字典（便于兼容 <c>Md.*</c> 主题查找）。</summary>
    public IReadOnlyDictionary<string, object> ToResourceDictionary()
    {
        var style = ToMarkdownStyle();
        return new Dictionary<string, object>(StringComparer.Ordinal)
        {
            [MarkdownResourceKeys.Foreground] = style.ForegroundColor,
            [MarkdownResourceKeys.SecondaryForeground] = style.SecondaryForegroundColor,
            [MarkdownResourceKeys.LinkForeground] = style.LinkForegroundColor,
            [MarkdownResourceKeys.SelectionBackground] = style.SelectionBackgroundColor,
            [MarkdownResourceKeys.FontFamily] = style.FontFamilies,
            [MarkdownResourceKeys.MonospaceFontFamily] = style.MonospaceFontFamilies,
            [MarkdownResourceKeys.FontSize] = style.FontSize,
            [MarkdownResourceKeys.LineHeight] = style.LineHeight,
            [MarkdownResourceKeys.CodeFontSize] = style.CodeFontSize,
            [MarkdownResourceKeys.CodeLineHeight] = style.CodeLineHeight,
            [MarkdownResourceKeys.BlockSpacing] = style.BlockSpacing,
            [MarkdownResourceKeys.CodeBackground] = style.CodeBackgroundColor,
            [MarkdownResourceKeys.CodeBorderBrush] = style.CodeBorderColor,
            [MarkdownResourceKeys.InlineCodeBackground] = style.InlineCodeBackgroundColor,
            [MarkdownResourceKeys.InlineCodeForeground] = style.InlineCodeForegroundColor,
            [MarkdownResourceKeys.ListMarkerForeground] = style.ListMarkerForegroundColor,
            [MarkdownResourceKeys.MarkBackground] = style.MarkBackgroundColor,
            [MarkdownResourceKeys.SearchHighlightBackground] = style.SearchHighlightBackgroundColor,
            [MarkdownResourceKeys.SearchCurrentBackground] = style.SearchCurrentBackgroundColor,
            [MarkdownResourceKeys.QuoteBorderBrush] = style.QuoteBorderColor,
            [MarkdownResourceKeys.TableBorderBrush] = style.TableBorderColor,
            [MarkdownResourceKeys.TableHeaderBackground] = style.TableHeaderBackgroundColor,
            [MarkdownResourceKeys.CornerRadius] = style.CornerRadius,
            [MarkdownResourceKeys.HoverBackground] = style.HoverBackgroundColor,
        };
    }

    private readonly record struct ArcThemeCacheKey(
        double FontSize,
        double Leading,
        double BlockSpacing,
        IReadOnlyList<string> FontFamilies,
        IReadOnlyList<string> MonospaceFontFamilies);

    private sealed class ArcThemeSubscription(Action<ArcThemeState> handler) : IDisposable
    {
        private Action<ArcThemeState>? _handler = handler;

        public void Dispose()
        {
            var h = Interlocked.Exchange(ref _handler, null);
            if (h is not null)
            {
                ArcThemeManager.Changed -= h;
            }
        }
    }
}

/// <summary>
/// StreamMark 主题作用域组件：向子树提供 <see cref="StreamMarkTheme"/> 与 <see cref="MarkdownStyle"/> 上下文；
/// 当未显式传入 <see cref="Theme"/> 且 <see cref="FollowArcTheme"/> 为 true 时自动响应全局 <see cref="ArcTheme"/> 切换。
/// </summary>
public sealed class StreamMarkThemeScope : Component
{
    public StreamMarkTheme? Theme { get; set; }
    public bool FollowArcTheme { get; set; } = true;
    public double FontSize { get; set; } = 14;
    public double Leading { get; set; } = 1.6;
    public double BlockSpacing { get; set; } = 12;
    public IReadOnlyList<string>? FontFamilies { get; set; }
    public IReadOnlyList<string>? MonospaceFontFamilies { get; set; }
    public Node? Child { get; set; }
    public NodeList? Children { get; set; }

    protected override bool PropsEqual(Component other) => false;

    protected override void AdoptProps(Component other)
    {
        var o = (StreamMarkThemeScope)other;
        Theme = o.Theme;
        FollowArcTheme = o.FollowArcTheme;
        FontSize = o.FontSize;
        Leading = o.Leading;
        BlockSpacing = o.BlockSpacing;
        FontFamilies = o.FontFamilies;
        MonospaceFontFamilies = o.MonospaceFontFamilies;
        Child = o.Child;
        Children = o.Children;
    }

    protected override Node Build()
    {
        var resolvedTheme = Theme
            ?? (FollowArcTheme
                ? StreamMarkTheme.FromArcTheme(FontSize, Leading, BlockSpacing, FontFamilies, MonospaceFontFamilies)
                : StreamMarkTheme.Light);
        var style = resolvedTheme.ToMarkdownStyle();

        Node content;
        if (Child is not null)
        {
            content = Child;
        }
        else if (Children is { Count: > 0 })
        {
            content = new Fragment(Children);
        }
        else
        {
            content = new Fragment();
        }

        return Provide(resolvedTheme, Provide(style, content));
    }
}
