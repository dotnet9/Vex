using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.Json;

using Vex.Serialization;

namespace Vex.Modules.Appearance.Services;

public sealed record TypographyTheme(string Key, string Label, string English, string Rules, string LightColor, string DarkColor,
    string DecorationLight = "", string DecorationDark = "")
{
    public string BuildCss(bool dark)
    {
        var accent = dark ? DarkColor : LightColor;
        var decoration = dark
            ? (DecorationDark.Length > 0 ? DecorationDark : DarkColor)
            : (DecorationLight.Length > 0 ? DecorationLight : LightColor);
        return "--typography-accent:" + accent + ";--type-decoration:" + decoration + ";\n" + Rules;
    }
}

public sealed record CustomTypographySpec(
    string Key,
    string Name,
    string Light,
    string Dark,
    string DecorationLight,
    string DecorationDark,
    double Leading,
    string HeadingStyle,
    string FontFamily = "sans");

public sealed class TypographyService
{
    private const string BaseRules = "BODY{--type-size:15px;--type-leading:{leading}}BODY h1{border-bottom:1px solid color-mix(in srgb,var(--typography-accent) 45%,transparent);padding-bottom:.45em}BODY blockquote{border-left:3px solid var(--type-decoration);color:var(--muted)}";

    private readonly List<TypographyTheme> _themes = [];
    private readonly List<CustomTypographySpec> _custom = [];

    public TypographyService(string catalogPath)
    {
        if (File.Exists(catalogPath))
        {
            var document = JsonSerializer.Deserialize(File.ReadAllText(catalogPath), VexJsonContext.Default.ListTypographyThemeDto);
            if (document is not null)
            {
                _themes.AddRange(document.Select(dto => new TypographyTheme(
                    dto.Key, dto.Label, dto.En, dto.Rules, dto.Light, dto.Dark)));
            }
        }
    }

    public IReadOnlyList<TypographyTheme> Themes => _themes;

    public IReadOnlyList<CustomTypographySpec> CustomSpecs => _custom;

    public TypographyTheme? Find(string key) =>
        _themes.FirstOrDefault(t => string.Equals(t.Key, key, StringComparison.OrdinalIgnoreCase));

    public string BuildExportCss(string key, bool dark)
    {
        var theme = Find(key) ?? _themes.FirstOrDefault();
        return theme?.BuildCss(dark) ?? string.Empty;
    }

    public static string ComposeRules(double leading, string headingStyle, string fontFamily = "sans")
    {
        var rules = BaseRules.Replace("{leading}", leading.ToString("0.0#", System.Globalization.CultureInfo.InvariantCulture));
        return "BODY{font-family:" + FontStack(fontFamily) + "}\n" + rules + "\n" + HeadingDecorationCss(headingStyle);
    }

    public static string NormalizeFontFamily(string? fontFamily)
    {
        if (string.IsNullOrWhiteSpace(fontFamily) || fontFamily is "sans") return "sans";
        if (fontFamily is "serif" or "mono") return fontFamily;
        return fontFamily.Trim();
    }

    public static bool IsExplicitFontFamily(string? fontFamily) =>
        NormalizeFontFamily(fontFamily) is not ("sans" or "serif" or "mono");

    public static string FontStack(string fontFamily)
    {
        var normalized = NormalizeFontFamily(fontFamily);
        return normalized switch
        {
            "serif" => "var(--serif)",
            "mono" => "var(--mono)",
            "sans" => "var(--font)",
            _ => "\"" + normalized.Replace("\"", "'") + "\",\"Microsoft YaHei UI\",\"Segoe UI\",\"PingFang SC\",\"Noto Sans CJK SC\",sans-serif"
        };
    }

    public static string EditorFontStack(string? bodyFont)
    {
        if (string.IsNullOrWhiteSpace(bodyFont) || bodyFont == "system")
        {
            return "\"Microsoft YaHei\",\"Segoe UI\",\"PingFang SC\",\"Noto Sans CJK SC\",sans-serif";
        }
        if (bodyFont == "serif")
        {
            return "\"Iowan Old Style\",\"Noto Serif SC\",\"Songti SC\",SimSun,serif";
        }
        if (bodyFont == "mono")
        {
            return "\"Cascadia Code\",\"Cascadia Mono\",Consolas,\"JetBrains Mono\",\"Microsoft YaHei UI\",monospace";
        }
        var family = bodyFont.Trim().Trim('\'', '"');
        return "\"" + family.Replace("\"", "'") + "\",\"Microsoft YaHei\",\"Segoe UI\",\"PingFang SC\",\"Noto Sans CJK SC\",sans-serif";
    }

    public string FontFor(string key) =>
        _custom.Find(spec => spec.Key == key)?.FontFamily ?? "sans";

    public static string HeadingDecorationCss(string headingStyle)
    {
        return headingStyle switch
        {
            "underline" => "BODY h2{border-bottom:1.5px solid var(--type-decoration);padding-bottom:.35em}",
            "block" => "BODY h2{background:color-mix(in srgb,var(--type-decoration) 16%,transparent);padding:.2em .55em;border-radius:4px}",
            "none" => "BODY h2{color:var(--fg)}",
            _ => "BODY h2{border-left:3px solid var(--type-decoration);padding-left:.6em}",
        };
    }

    public static bool IsValidColor(string value)
    {
        return value.Length is 4 or 7 && value[0] == '#' && value.AsSpan(1).IndexOfAnyExcept("0123456789abcdefABCDEF") < 0;
    }

    public (double Size, double Leading) ReadingMetrics(string key, string density)
    {
        var (size, leading) = GetWritingMetrics(key);
        return density switch
        {
            "compact" => (size * 0.87, leading),
            "relaxed" => (size * 1.13, leading),
            _ => (size, leading)
        };
    }

    public string Decoration(string key, bool dark)
    {
        var theme = Find(key);
        var decoration = dark ? theme?.DecorationDark : theme?.DecorationLight;
        if (decoration is not null && IsValidColor(decoration)) return decoration;
        return (dark ? theme?.DarkColor : theme?.LightColor) ?? (dark ? "#dddddd" : "#343b43");
    }

    public string HeadingStyle(string key) => _custom.Find(spec => spec.Key == key)?.HeadingStyle ?? string.Empty;

    private AwAUI.Color? _paletteAccentLight;
    private AwAUI.Color? _paletteAccentDark;

    public void SetPaletteAccent(string? light, string? dark)
    {
        _paletteAccentLight = light is not null && AwAUI.Color.TryParse(light, out var parsedLight) ? parsedLight : null;
        _paletteAccentDark = dark is not null && AwAUI.Color.TryParse(dark, out var parsedDark) ? parsedDark : null;
    }

    private AwAUI.Color? PaletteAccent(bool dark) =>
        (dark ? _paletteAccentDark : _paletteAccentLight)
        ?? (dark ? _paletteAccentLight : _paletteAccentDark);

    public StreamMark.AwAUI.Themes.StreamMarkTheme ReadingTheme(string key, bool dark)
    {
        var basis = dark ? StreamMark.AwAUI.Themes.StreamMarkTheme.Dark : StreamMark.AwAUI.Themes.StreamMarkTheme.Light;
        var decoration = AwAUI.Color.Parse(Decoration(key, dark));
        var theme = Find(key);
        var hex = dark ? theme?.DarkColor : theme?.LightColor;
        var accent = PaletteAccent(dark)
            ?? (hex is not null && AwAUI.Color.TryParse(hex, out var parsed) ? parsed : decoration);
        var font = NormalizeFontFamily(FontFor(key));
        return basis with
        {
            LinkForeground = accent,
            InlineCodeForeground = hex is not null && AwAUI.Color.TryParse(hex, out var inlineParsed) ? inlineParsed : decoration,
            ListMarkerForeground = AwAUI.Color.Parse(dark ? "#4B4B4E" : "#D0D0D4"),
            TableHeaderBackground = (PaletteAccent(dark) ?? AwA.Arc.ArcThemeManager.Tokens.Accent).WithAlpha(0.05f),
            TableBorder = AwAUI.Color.Parse(dark ? "#363638" : "#E2E2E4"),
            QuoteBorder = decoration,
            FontFamilies = key == "InkBlack" ? ["Noto Serif SC", "Songti SC", "SimSun", "serif"]
                : font == "serif" ? ["Noto Serif SC", "Songti SC", "SimSun", "serif"]
                : font == "mono" ? ["Cascadia Code", "Cascadia Mono", "Consolas", "monospace"]
                : font == "sans" ? ["Microsoft YaHei UI", "Segoe UI", "PingFang SC", "Noto Sans CJK SC", "sans-serif"]
                : [font, "Microsoft YaHei UI", "Segoe UI", "PingFang SC", "Noto Sans CJK SC", "sans-serif"],
            MonospaceFontFamilies = ["Cascadia Code", "Cascadia Mono", "Consolas", "monospace"]
        };
    }

    public StreamMark.AwAUI.Rendering.MarkdownStyle BuildMarkdownStyle(string key, bool dark, double size, double leading)
    {
        var theme = Find(key);
        var accent = dark ? theme?.DarkColor : theme?.LightColor;
        var decoration = Decoration(key, dark);
        var baseForeground = ReadingTheme(key, dark).Foreground;
        var neutralBorder = dark ? "#363638" : "#E2E2E4";
        var headingRules = new Dictionary<int, StreamMark.AwAUI.Rendering.MarkdownStyle.HeadingRule>();
        double? paragraphIndent = null;
        AwAUI.Color? quoteBackground = null;
        float? quoteRadius = null;
        if (theme is not null)
        {
            foreach (var (selectorGroup, declarations) in ParseRuleBlocks(theme.Rules))
            foreach (var selector in selectorGroup.Split(','))
            {
                var name = selector.Trim();
                var level = name.Length == 7 && name.StartsWith("BODY h", StringComparison.Ordinal) && char.IsAsciiDigit(name[6])
                    ? name[6] - '0'
                    : default(int?);
                if (level is { } headingLevel)
                {
                    var rule = BuildHeadingRule(declarations, headingLevel, size, accent, decoration, neutralBorder, dark, baseForeground);
                    if (headingRules.TryGetValue(headingLevel, out var existing))
                    {
                        headingRules[headingLevel] = existing with
                        {
                            FontSizeScale = existing.FontSizeScale ?? rule.FontSizeScale,
                            FontWeight = existing.FontWeight ?? rule.FontWeight,
                            Alignment = existing.Alignment ?? rule.Alignment,
                            Foreground = existing.Foreground ?? rule.Foreground,
                            BorderColor = existing.BorderColor ?? rule.BorderColor,
                            BorderThickness = existing.BorderThickness ?? rule.BorderThickness,
                            BorderBottomPadding = existing.BorderBottomPadding ?? rule.BorderBottomPadding,
                            TopMargin = existing.TopMargin ?? rule.TopMargin,
                            BackgroundColor = existing.BackgroundColor ?? rule.BackgroundColor,
                            BackgroundPaddingX = existing.BackgroundPaddingX ?? rule.BackgroundPaddingX,
                            BackgroundPaddingY = existing.BackgroundPaddingY ?? rule.BackgroundPaddingY,
                            BackgroundCornerRadius = existing.BackgroundCornerRadius ?? rule.BackgroundCornerRadius,
                        };
                    }
                    else
                    {
                        headingRules[headingLevel] = rule;
                    }
                }
                else if (name == "BODY blockquote" && quoteBackground is null)
                {
                    foreach (var (property, value) in ParseDeclarations(declarations))
                    {
                        if (property == "background" || property == "background-color")
                        {
                            if (ResolveColor(value, accent, decoration, dark) is { } color) quoteBackground = color;
                        }
                        else if (property == "border-radius" && float.TryParse(value.TrimEnd("px"), System.Globalization.CultureInfo.InvariantCulture, out var radius))
                        {
                            quoteRadius = radius;
                        }
                    }
                }
                else if (name == "BODY p" && paragraphIndent is null)
                {
                    var indent = ExtractDeclaration(declarations, "text-indent");
                    if (indent.EndsWith("em") && double.TryParse(indent[..^2], System.Globalization.CultureInfo.InvariantCulture, out var ems))
                        paragraphIndent = ems * size;
                    else if (indent.EndsWith("px") && double.TryParse(indent[..^2], System.Globalization.CultureInfo.InvariantCulture, out var px))
                        paragraphIndent = px;
                }
            }
        }
        if (key == "Simple" && headingRules.TryGetValue(1, out var first))
        {
            headingRules[1] = first with
            {
                FontSizeScale = 2,
                TopMargin = -size * .55,
                BorderBottomPadding = size * .7
            };
        }
        if (key == "Simple" && headingRules.TryGetValue(2, out var second))
        {
            headingRules[2] = second with
            {
                BorderColor = AwAUI.Color.Transparent,
                BorderThickness = 0,
                BorderBottomPadding = 0,
                FontSizeScale = 1.4,
                TopMargin = size * 1.65,
            };
        }
        var basis = ReadingTheme(key, dark) with
        {
            FontSize = (float)size,
            LineHeight = (float)(size * leading),
            Leading = leading,
        };
        return basis.ToMarkdownStyle(
            headingRules.Count > 0 ? headingRules : null,
            quoteBackground,
            quoteRadius,
            paragraphIndent);
    }

    public Vex.Export.MarkdownExportStyle BuildPlatformExportStyle(string key, string density, bool dark = false)
    {
        var (size, leading) = ReadingMetrics(key, density);
        var style = BuildMarkdownStyle(key, dark, size, leading);
        var theme = ReadingTheme(key, dark);
        var headings = BuildExportHeadings(key, dark, size, style);
        return new Vex.Export.MarkdownExportStyle(
            string.Join(",", theme.FontFamilies),
            string.Join(",", theme.MonospaceFontFamilies),
            Math.Round(size, 1),
            Math.Round(style.HeadingFontSize(1), 1),
            Math.Round(style.HeadingFontSize(2), 1),
            Math.Round(style.HeadingFontSize(3), 1),
            Math.Round(style.HeadingFontSize(4), 1),
            Math.Round(style.HeadingFontSize(5), 1),
            Math.Round(style.HeadingFontSize(6), 1),
            Math.Round(style.CodeFontSize, 1),
            Math.Round(size * 0.9, 1),
            Math.Round(leading, 2),
            "#ffffff",
            OpaqueHex(style.ForegroundColor),
            "#1f2328",
            OpaqueHex(style.SecondaryForegroundColor),
            OpaqueHex(style.TableBorderColor),
            OpaqueHex(style.CodeBackgroundColor),
            OpaqueHex(style.ForegroundColor),
            OpaqueHex(style.InlineCodeBackgroundColor),
            OpaqueHex(theme.InlineCodeForeground),
            OpaqueHex(theme.LinkForeground),
            OpaqueHex(theme.TableHeaderBackground),
            OpaqueHex(theme.QuoteBorder))
        {
            QuoteBackgroundColor = ResolveQuoteBackground(key, dark, theme),
            CodeBorderColor = OpaqueHex(style.CodeBorderColor),
            CodeLineHeight = 1.55,
            HeadingStyles = headings,
        };
    }

    private List<Vex.Export.MarkdownHeadingExportStyle> BuildExportHeadings(
        string key, bool dark, double size, StreamMark.AwAUI.Rendering.MarkdownStyle style)
    {
        var theme = Find(key);
        var accent = dark ? theme?.DarkColor : theme?.LightColor;
        var decoration = Decoration(key, dark);
        var neutralBorder = dark ? "#363638" : "#E2E2E4";
        var baseForeground = ReadingTheme(key, dark).Foreground;
        var parsed = new Dictionary<int, (double? Scale, int? Weight, AwAUI.Text.TextAlign? Align, AwAUI.Color? Fg,
            string? Left, string? Bottom, double? TopMargin)>();
        if (theme is not null)
        {
            foreach (var (selectorGroup, declarations) in ParseRuleBlocks(theme.Rules))
            foreach (var selector in selectorGroup.Split(','))
            {
                var name = selector.Trim();
                var level = name.Length == 7 && name.StartsWith("BODY h", StringComparison.Ordinal) && char.IsAsciiDigit(name[6])
                    ? name[6] - '0'
                    : default(int?);
                if (level is not { } headingLevel) continue;
                var emSize = size;
                double? scale = null;
                int? weight = null;
                AwAUI.Text.TextAlign? align = null;
                AwAUI.Color? fg = null;
                string? left = null;
                string? bottom = null;
                double? topMargin = null;
                foreach (var (property, value) in ParseDeclarations(declarations))
                {
                    switch (property)
                    {
                        case "font-size" when value.EndsWith("em")
                            && double.TryParse(value[..^2], System.Globalization.CultureInfo.InvariantCulture, out var emValue):
                            scale = emValue;
                            break;
                        case "font-weight" when int.TryParse(value, System.Globalization.CultureInfo.InvariantCulture, out var weightValue):
                            weight = weightValue;
                            break;
                        case "color":
                            fg = ResolveColor(value, accent, decoration, dark)
                                ?? (value == "var(--fg)" ? baseForeground : null);
                            break;
                        case "text-align":
                            align = value switch
                            {
                                "center" => AwAUI.Text.TextAlign.Center,
                                "right" => AwAUI.Text.TextAlign.Right,
                                _ => AwAUI.Text.TextAlign.Left,
                            };
                            break;
                        case "border-left" or "border-bottom":
                            var parts = value.Split(' ', 3);
                            if (parts.Length == 3
                                && double.TryParse(parts[0].TrimEnd("px"), System.Globalization.CultureInfo.InvariantCulture, out var thickness))
                            {
                                var resolvedBorder = ResolveColor(parts[2], accent, decoration, dark)
                                    ?? (parts[2] == "var(--border)" ? AwAUI.Color.Parse(neutralBorder) : (AwAUI.Color?)null);
                                if (resolvedBorder is { } borderColor)
                                {
                                    var css = BorderCss(thickness, borderColor);
                                    if (property == "border-left") left = css;
                                    else bottom = css;
                                }
                            }
                            break;
                        case "margin-top" when value.EndsWith("em")
                            && double.TryParse(value[..^2], System.Globalization.CultureInfo.InvariantCulture, out var marginEm):
                            topMargin = marginEm * size;
                            break;
                    }
                }
                if (parsed.TryGetValue(headingLevel, out var existing))
                {
                    parsed[headingLevel] = (existing.Scale ?? scale, existing.Weight ?? weight, existing.Align ?? align,
                        existing.Fg ?? fg, existing.Left ?? left, existing.Bottom ?? bottom, existing.TopMargin ?? topMargin);
                }
                else
                {
                    parsed[headingLevel] = (scale, weight, align, fg, left, bottom, topMargin);
                }
            }
        }
        if (key == "Simple" && parsed.TryGetValue(1, out var first))
        {
            parsed[1] = first with { Scale = 2 };
        }
        if (key == "Simple" && parsed.TryGetValue(2, out var second))
        {
            parsed[2] = second with { Left = null, Bottom = null, Scale = 1.4 };
        }
        var result = new List<Vex.Export.MarkdownHeadingExportStyle>(6);
        for (var level = 1; level <= 6; level++)
        {
            var rule = parsed.TryGetValue(level, out var found) ? found : default;
            var fontSize = (rule.Scale ?? level switch { 1 => 1.75, 2 => 1.5, 3 => 1.25, 4 => 1.1, _ => 1.0 }) * size;
            var foreground = rule.Fg ?? style.ForegroundColor;
            result.Add(new Vex.Export.MarkdownHeadingExportStyle(
                Math.Round(fontSize, 1),
                rule.Weight ?? 700,
                OpaqueHex(foreground),
                rule.Left,
                rule.Bottom,
                rule.Align == AwAUI.Text.TextAlign.Center,
                rule.TopMargin.HasValue ? Math.Round(rule.TopMargin.Value, 1) : 0));
        }
        return result;
    }

    private string ResolveQuoteBackground(string key, bool dark, StreamMark.AwAUI.Themes.StreamMarkTheme theme)
    {
        var themeEntry = Find(key);
        if (themeEntry is null) return string.Empty;
        var accent = dark ? themeEntry.DarkColor : themeEntry.LightColor;
        var decoration = Decoration(key, dark);
        foreach (var (selectorGroup, declarations) in ParseRuleBlocks(themeEntry.Rules))
        {
            if (!selectorGroup.Split(',').Any(selector => selector.Trim() == "BODY blockquote")) continue;
            foreach (var (property, value) in ParseDeclarations(declarations))
            {
                if (property is "background" or "background-color"
                    && ResolveColor(value, accent, decoration, dark) is { } color)
                {
                    return OpaqueHex(color);
                }
            }
        }
        return string.Empty;
    }

    private static string OpaqueHex(AwAUI.Color color) =>
        Vex.Export.MarkdownExportStyle.ToOpaqueHex(StreamMark.AwAUI.Rendering.MarkdownStyle.ToCss(color));

    private static string BorderCss(double thickness, AwAUI.Color color) =>
        FormattableString.Invariant($"{thickness:0.#}px solid {OpaqueHex(color)}");

    private static StreamMark.AwAUI.Rendering.MarkdownStyle.HeadingRule BuildHeadingRule(
        string declarations, int level, double size, string? accent, string decoration, string neutralBorder,
        bool dark, AwAUI.Color baseForeground)
    {
        double? fontSizeScale = null;
        foreach (var (property, value) in ParseDeclarations(declarations))
        {
            if (property == "font-size" && value.EndsWith("em")
                && double.TryParse(value[..^2], System.Globalization.CultureInfo.InvariantCulture, out var scale))
            {
                fontSizeScale = scale;
            }
        }
        var emSize = (fontSizeScale ?? 1.0) * size;
        int? fontWeight = null;
        AwAUI.Color? foreground = null;
        AwAUI.Text.TextAlign? alignment = null;
        double? borderThickness = null;
        AwAUI.Color? borderColor = null;
        double? borderBottomPadding = null;
        double? topMargin = null;
        AwAUI.Color? backgroundColor = null;
        double? backgroundPaddingX = null;
        double? backgroundPaddingY = null;
        foreach (var (property, value) in ParseDeclarations(declarations))
        {
            double? em = null;
            if (value.EndsWith("em")
                && double.TryParse(value[..^2], System.Globalization.CultureInfo.InvariantCulture, out var emValue))
            {
                em = emValue * emSize;
            }
            switch (property)
            {
                case "font-weight":
                    if (int.TryParse(value, System.Globalization.CultureInfo.InvariantCulture, out var weight)) fontWeight = weight;
                    break;
                case "color":
                    foreground = value == "var(--typography-accent)" && AwAUI.Color.TryParse(accent, out var accentColor) ? accentColor
                        : value == "var(--type-decoration)" && AwAUI.Color.TryParse(decoration, out var decorationColor) ? decorationColor
                        : value == "var(--fg)" ? baseForeground
                        : AwAUI.Color.TryParse(value, out var directColor) ? directColor
                        : (AwAUI.Color?)null;
                    break;
                case "text-align":
                    alignment = value switch
                    {
                        "center" => AwAUI.Text.TextAlign.Center,
                        "right" => AwAUI.Text.TextAlign.Right,
                        _ => AwAUI.Text.TextAlign.Left,
                    };
                    break;
                case "border-bottom" or "border-left":
                    var borderParts = value.Split(' ', 3);
                    if (borderParts.Length == 3
                        && double.TryParse(borderParts[0].TrimEnd("px"), System.Globalization.CultureInfo.InvariantCulture, out var thickness))
                    {
                        borderThickness = thickness;
                        borderColor = ResolveColor(borderParts[2], accent, decoration, dark)
                            ?? (borderParts[2] == "var(--border)" ? AwAUI.Color.Parse(neutralBorder) : null);
                        if (property == "border-bottom") borderBottomPadding = em;
                    }
                    break;
                case "background" or "background-color":
                    if (ResolveColor(value, accent, decoration, dark) is { } backgroundColorResolved)
                    {
                        backgroundColor = backgroundColorResolved;
                        var padding = ExtractDeclaration(declarations, "padding");
                        if (padding.Length > 0)
                        {
                            var parts = padding.Split(' ', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries);
                            var vertical = parts[0].EndsWith("em") && double.TryParse(parts[0][..^2], System.Globalization.CultureInfo.InvariantCulture, out var vEm) ? vEm * emSize : 0;
                            var horizontal = parts.Length > 1 && parts[1].EndsWith("em") && double.TryParse(parts[1][..^2], System.Globalization.CultureInfo.InvariantCulture, out var hEm) ? hEm * emSize : vertical;
                            backgroundPaddingY = vertical;
                            backgroundPaddingX = horizontal;
                        }
                    }
                    break;
                case "margin-top":
                    topMargin = em ?? 0;
                    break;
            }
        }
        return new StreamMark.AwAUI.Rendering.MarkdownStyle.HeadingRule
        {
            FontSizeScale = fontSizeScale,
            FontWeight = fontWeight,
            Alignment = alignment,
            Foreground = foreground,
            BorderColor = borderColor,
            BorderThickness = borderThickness,
            BorderBottomPadding = borderBottomPadding,
            TopMargin = topMargin,
            BackgroundColor = backgroundColor,
            BackgroundPaddingX = backgroundPaddingX,
            BackgroundPaddingY = backgroundPaddingY,
        };
    }

    internal static AwAUI.Color? ResolveColor(string value, string? accent, string decoration, bool dark)
    {
        var token = value.Trim();
        if (token.StartsWith("color-mix("))
        {
            var open = token.IndexOf('(');
            var close = token.LastIndexOf(')');
            var inner = token[(open + 1)..close];
            var parts = inner.Split(',');
            var sourceToken = parts.Length > 1 ? parts[1].Trim() : string.Empty;
            var separator = sourceToken.LastIndexOf(' ');
            if (separator <= 0) return null;
            var source = sourceToken[..separator].Trim();
            var percentText = sourceToken[(separator + 1)..].Trim().TrimEnd('%');
            if (!double.TryParse(percentText, System.Globalization.CultureInfo.InvariantCulture, out var percent)) return null;
            var baseColor = source == "var(--typography-accent)" ? accent
                : source == "var(--type-decoration)" ? decoration
                : null;
            if (baseColor is null || !AwAUI.Color.TryParse(baseColor, out var parsed)) return null;
            return parsed.WithAlpha((float)(percent / 100.0));
        }
        if (token.StartsWith("var("))
        {
            return token == "var(--typography-accent)" && AwAUI.Color.TryParse(accent, out var varAccent) ? varAccent
                : token == "var(--type-decoration)" && AwAUI.Color.TryParse(decoration, out var varDecoration) ? varDecoration
                : (AwAUI.Color?)null;
        }
        return AwAUI.Color.TryParse(token, out var direct) ? direct : null;
    }

    public bool IsBuiltIn(string key) => _themes.Find(theme => string.Equals(theme.Key, key, StringComparison.OrdinalIgnoreCase)) is not null
        && _custom.Find(spec => spec.Key == key) is null;

    public string BuildBlockCss(string key)
    {
        var theme = Find(key);
        if (theme is null) return string.Empty;
        var scope = "[data-typography=\"" + key + "\"]";
        var pieces = new List<string>();
        var bodyFontFamily = string.Empty;
        foreach (var (selectorGroup, declarations) in ParseRuleBlocks(theme.Rules))
        foreach (var selector in selectorGroup.Split(','))
        {
            var name = selector.Trim();
            var level = name.Length == 7 && name.StartsWith("BODY h", StringComparison.Ordinal) && char.IsAsciiDigit(name[6])
                ? name[6]
                : default(char?);
            if (level is { } headingLevel)
            {
                var container = new List<string>();
                var label = new List<string>();
                foreach (var (property, value) in ParseDeclarations(declarations))
                {
                    if (property is "font-size" or "margin-top" or "margin-bottom") container.Add(property + ":" + value);
                    else label.Add(NormalizeDeclaration(property, value));
                }
                if (container.Count > 0) pieces.Add(scope + " .instant-heading[data-level=\"" + headingLevel + "\"]{" + string.Join(";", container) + "}");
                if (label.Count > 0) pieces.Add(scope + " .instant-heading[data-level=\"" + headingLevel + "\"] .heading-label{" + string.Join(";", label) + "}");
            }
            else if (name == "BODY blockquote")
            {
                pieces.Add(scope + " .plain-quote .paragraph-text{" + NormalizeDeclarations(declarations) + "}");
            }
            else if (name == "BODY p")
            {
                pieces.Add(scope + " .plain-paragraph{" + NormalizeDeclarations(declarations) + "}");
            }
            else if (name == "BODY")
            {
                var fontFamily = ExtractDeclaration(declarations, "font-family");
                if (fontFamily.Length > 0) bodyFontFamily = fontFamily;
            }
        }
        if (bodyFontFamily.Length > 0)
        {
            pieces.Add(scope + " .heading-label," + scope + " .paragraph-text," + scope + " .preview-body{font-family:" + bodyFontFamily + "}");
        }
        return string.Join("\n", pieces);
    }

    private static IEnumerable<(string Selectors, string Declarations)> ParseRuleBlocks(string rules)
    {
        foreach (System.Text.RegularExpressions.Match match
            in System.Text.RegularExpressions.Regex.Matches(rules, "([^{}]+)\\{([^{}]*)\\}"))
        {
            yield return (match.Groups[1].Value, match.Groups[2].Value);
        }
    }

    private static IEnumerable<(string Property, string Value)> ParseDeclarations(string declarations) =>
        declarations.Split(';', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries)
            .Select(declaration =>
            {
                var separator = declaration.IndexOf(':');
                return separator <= 0
                    ? (string.Empty, string.Empty)
                    : (declaration[..separator].Trim(), declaration[(separator + 1)..].Trim());
            })
            .Where(pair => pair.Item1.Length > 0)
            .Select(pair => (pair.Item1, pair.Item2));

    private static string NormalizeDeclarations(string declarations) => string.Join(";", ParseDeclarations(declarations)
        .Select(pair => NormalizeProperty(pair.Property) + ":" + pair.Value));

    private static string NormalizeDeclaration(string property, string value) => NormalizeProperty(property) + ":" + value;

    private static string NormalizeProperty(string property) => property == "background" ? "background-color" : property;

    private static string ExtractDeclaration(string declarations, string property) =>
        ParseDeclarations(declarations).FirstOrDefault(pair => pair.Property == property).Value ?? string.Empty;

    public TypographyTheme RegisterCustom(CustomTypographySpec spec)
    {
        spec = spec with { FontFamily = NormalizeFontFamily(spec.FontFamily) };
        var theme = new TypographyTheme(
            spec.Key, spec.Name, "Custom", ComposeRules(spec.Leading, spec.HeadingStyle, spec.FontFamily),
            spec.Light, spec.Dark, spec.DecorationLight, spec.DecorationDark);
        _custom.RemoveAll(existing => existing.Key == spec.Key);
        _custom.Add(spec);
        _themes.RemoveAll(existing => existing.Key == spec.Key);
        _themes.Add(theme);
        return theme;
    }

    public bool RemoveCustom(string key)
    {
        var removed = _custom.RemoveAll(existing => existing.Key == key) > 0;
        _themes.RemoveAll(existing => existing.Key == key);
        return removed;
    }

    public void RestoreCustom(IEnumerable<CustomTypographySpec> specs)
    {
        foreach (var spec in specs)
        {
            RegisterCustom(spec);
        }
    }

    public void LoadCustomBlob(string? persisted)
    {
        if (string.IsNullOrWhiteSpace(persisted)) return;
        foreach (var record in persisted.Split(';', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries))
        {
            var fields = record.Split('|');
            if (fields.Length is not (8 or 9)) continue;
            if (!double.TryParse(fields[7], System.Globalization.CultureInfo.InvariantCulture, out var leading)) continue;
            RegisterCustom(new CustomTypographySpec(
                fields[0], fields[1], fields[2], fields[3], fields[4], fields[5],
                leading, fields.Length == 9 ? fields[8] : "none", fields[6]));
        }
    }

    public string CustomBlob => string.Join(';', CustomSpecs.Select(spec => string.Join('|',
        spec.Key, spec.Name, spec.Light, spec.Dark, spec.DecorationLight, spec.DecorationDark,
        spec.FontFamily, spec.Leading.ToString(System.Globalization.CultureInfo.InvariantCulture), spec.HeadingStyle)));

    public (double Size, double Leading) GetWritingMetrics(string key)
    {
        var rules = Find(key)?.Rules ?? string.Empty;
        var size = 16.0;
        var leading = 1.9;
        var sizeToken = "--type-size:";
        var sizeIndex = rules.IndexOf(sizeToken, StringComparison.Ordinal);
        if (sizeIndex >= 0)
        {
            var end = rules.IndexOf("px", sizeIndex, StringComparison.Ordinal);
            if (end > sizeIndex && double.TryParse(rules.AsSpan(sizeIndex + sizeToken.Length, end - sizeIndex - sizeToken.Length), out var parsed))
            {
                size = parsed;
            }
        }
        var leadingToken = "--type-leading:";
        var leadingIndex = rules.IndexOf(leadingToken, StringComparison.Ordinal);
        if (leadingIndex >= 0)
        {
            var end = leadingIndex + leadingToken.Length;
            while (end < rules.Length && (char.IsDigit(rules[end]) || rules[end] == '.'))
            {
                end++;
            }
            if (double.TryParse(rules.AsSpan(leadingIndex + leadingToken.Length, end - leadingIndex - leadingToken.Length), out var parsedLeading))
            {
                leading = parsedLeading;
            }
        }
        return (size, leading);
    }
}

public sealed class TypographyThemeDto
{
    [System.Text.Json.Serialization.JsonPropertyName("key")]
    public string Key { get; set; } = string.Empty;
    [System.Text.Json.Serialization.JsonPropertyName("label")]
    public string Label { get; set; } = string.Empty;
    [System.Text.Json.Serialization.JsonPropertyName("en")]
    public string En { get; set; } = string.Empty;
    [System.Text.Json.Serialization.JsonPropertyName("rules")]
    public string Rules { get; set; } = string.Empty;
    [System.Text.Json.Serialization.JsonPropertyName("light")]
    public string Light { get; set; } = string.Empty;
    [System.Text.Json.Serialization.JsonPropertyName("dark")]
    public string Dark { get; set; } = string.Empty;
}
