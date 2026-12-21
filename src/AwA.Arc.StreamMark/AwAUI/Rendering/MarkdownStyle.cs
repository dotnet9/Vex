using AwAUI;
using AwAUI.Graphics;
using StreamMark.Core.Highlighting;

namespace StreamMark.AwAUI.Rendering;

/// <summary>
/// 一次性解析出的不可变样式快照。块视图只读取这个对象，主题或参数变化时由宿主控件替换为新实例。
/// </summary>
public sealed class MarkdownStyle
{
    private readonly double? _codeFontSize;
    private readonly double? _codeLineHeight;

    public Color ForegroundColor { get; set; } = Color.FromRgb(0x18, 0x18, 0x1B);
    public Color SecondaryForegroundColor { get; set; } = Color.FromRgb(0x6E, 0x77, 0x81);
    public Color LinkForegroundColor { get; set; } = Color.FromRgb(0x09, 0x69, 0xDA);
    public Color SelectionBackgroundColor { get; set; } = Color.FromRgba(0x40, 0x96, 0xFF, 0x59);
    public Color CodeBackgroundColor { get; set; } = Color.FromRgb(0xF6, 0xF8, 0xFA);
    public Color CodeBorderColor { get; set; } = Color.FromRgba(0x1F, 0x23, 0x28, 0x26);
    public Color InlineCodeBackgroundColor { get; set; } = Color.FromRgba(0x80, 0x80, 0x80, 0x1F);
    public Color InlineCodeForegroundColor { get; set; } = Color.FromRgb(0x18, 0x18, 0x1B);
    public Color ListMarkerForegroundColor { get; set; } = Color.FromRgb(0x6E, 0x77, 0x81);
    public Color MarkBackgroundColor { get; set; } = Color.FromRgba(0xFF, 0xE0, 0x66, 0x66);
    public Color SearchHighlightBackgroundColor { get; set; } = Color.FromRgba(0xFF, 0xD2, 0x4D, 0x66);
    public Color SearchCurrentBackgroundColor { get; set; } = Color.FromRgba(0xFF, 0x96, 0x32, 0xCC);
    public Color QuoteBorderColor { get; set; } = Color.FromRgb(0xD0, 0xD7, 0xDE);
    public Color TableBorderColor { get; set; } = Color.FromRgb(0xD0, 0xD7, 0xDE);
    public Color TableHeaderBackgroundColor { get; set; } = Color.FromRgba(0x80, 0x80, 0x80, 0x10);
    public Color HoverBackgroundColor { get; set; } = Color.FromRgba(0x80, 0x80, 0x80, 0x26);

    public Brush ForegroundBrush => new SolidColorBrush(ForegroundColor);

    public IReadOnlyList<string> FontFamilies { get; set; } = ["-apple-system", "SF Pro Text", "Segoe UI", "Inter", "PingFang SC", "Microsoft YaHei", "sans-serif"];
    public IReadOnlyList<string> MonospaceFontFamilies { get; set; } = ["Menlo", "JetBrains Mono", "Cascadia Code", "Consolas", "SF Mono", "monospace"];
    public double FontSize { get; set; } = 14;
    public double LineHeight { get; set; } = 22.4;
    public double BlockSpacing { get; set; } = 12;
    public float CornerRadius { get; set; } = 6f;
    public bool IsDark { get; set; }

    public double CodeFontSize
    {
        get => _codeFontSize ?? Math.Round(FontSize * 0.9);
        init => _codeFontSize = value;
    }

    public double CodeLineHeight
    {
        get => _codeLineHeight ?? Math.Round(CodeFontSize * 1.55);
        init => _codeLineHeight = value;
    }

    public HighlightThemeKind HighlightTheme => IsDark ? HighlightThemeKind.Dark : HighlightThemeKind.Light;

    public double HeadingFontSize(int level) => level switch
    {
        1 => Math.Round(FontSize * 1.75),
        2 => Math.Round(FontSize * 1.5),
        3 => Math.Round(FontSize * 1.25),
        4 => Math.Round(FontSize * 1.1),
        _ => FontSize,
    };

    /// <summary>单级标题的排版规则；未指定的属性回落到内建默认。</summary>
    public sealed record HeadingRule
    {
        public double? FontSizeScale { get; set; }
        public int? FontWeight { get; set; }
        public global::AwAUI.Text.TextAlign? Alignment { get; set; }
        public Color? Foreground { get; set; }
        public Color? BorderColor { get; set; }
        public double? BorderThickness { get; set; }
        public double? BorderBottomPadding { get; set; }
        public double? TopMargin { get; set; }
        public Color? BackgroundColor { get; set; }
        public double? BackgroundPaddingX { get; set; }
        public double? BackgroundPaddingY { get; set; }
        public float? BackgroundCornerRadius { get; set; }
    }

    public IReadOnlyDictionary<int, HeadingRule>? HeadingRules { get; set; }

    public HeadingRule? HeadingRuleFor(int level) =>
        HeadingRules is { } rules && rules.TryGetValue(level, out var rule) ? rule : null;

    public Color? QuoteBackgroundColor { get; set; }
    public float? QuoteCornerRadius { get; set; }
    public double? ParagraphTextIndent { get; set; }

    public Color AlertColor(string kind) => kind switch
    {
        "TIP" => IsDark ? Color.FromRgb(0x3F, 0xB9, 0x50) : Color.FromRgb(0x1A, 0x7F, 0x37),
        "IMPORTANT" => IsDark ? Color.FromRgb(0xA3, 0x71, 0xF7) : Color.FromRgb(0x82, 0x50, 0xDF),
        "WARNING" => IsDark ? Color.FromRgb(0xD2, 0x99, 0x22) : Color.FromRgb(0x9A, 0x67, 0x00),
        "CAUTION" => IsDark ? Color.FromRgb(0xF8, 0x51, 0x49) : Color.FromRgb(0xCF, 0x22, 0x2E),
        _ => LinkForegroundColor,
    };

    public static MarkdownStyle DefaultLight { get; } = new()
    {
        IsDark = false,
    };

    public static MarkdownStyle DefaultDark { get; } = new()
    {
        ForegroundColor = Color.FromRgb(0xE6, 0xED, 0xF3),
        SecondaryForegroundColor = Color.FromRgb(0x8B, 0x94, 0x9E),
        LinkForegroundColor = Color.FromRgb(0x58, 0xA6, 0xFF),
        SelectionBackgroundColor = Color.FromRgba(0x40, 0x96, 0xFF, 0x59),
        CodeBackgroundColor = Color.FromRgb(0x16, 0x1B, 0x22),
        CodeBorderColor = Color.FromRgba(0xF0, 0xF6, 0xFC, 0x20),
        InlineCodeBackgroundColor = Color.FromRgba(0x9E, 0xA7, 0xB3, 0x26),
        InlineCodeForegroundColor = Color.FromRgb(0xE6, 0xED, 0xF3),
        ListMarkerForegroundColor = Color.FromRgb(0x8B, 0x94, 0x9E),
        MarkBackgroundColor = Color.FromRgba(0xE6, 0xB4, 0x22, 0x55),
        SearchHighlightBackgroundColor = Color.FromRgba(0xE6, 0xB4, 0x22, 0x4D),
        SearchCurrentBackgroundColor = Color.FromRgba(0xF5, 0x8A, 0x1F, 0xB3),
        QuoteBorderColor = Color.FromRgb(0x3D, 0x44, 0x4D),
        TableBorderColor = Color.FromRgb(0x3D, 0x44, 0x4D),
        TableHeaderBackgroundColor = Color.FromRgba(0xF0, 0xF6, 0xFC, 0x0C),
        HoverBackgroundColor = Color.FromRgba(0xB1, 0xBA, 0xC4, 0x26),
        IsDark = true,
    };

    public static MarkdownStyle Default(bool isDark) => isDark ? DefaultDark : DefaultLight;

    public static string ToCss(Color c)
    {
        static int B(float v) => (int)Math.Clamp(Math.Round(v * 255), 0, 255);
        return FormattableString.Invariant($"rgba({B(c.R)},{B(c.G)},{B(c.B)},{c.A:F3})");
    }
}
