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

    public static string NormalizeFontFamily(string? fontFamily) =>
        fontFamily is "serif" or "mono" ? fontFamily : "sans";

    public static string FontStack(string fontFamily) => NormalizeFontFamily(fontFamily) switch
    {
        "serif" => "var(--serif)",
        "mono" => "var(--mono)",
        _ => "var(--font)"
    };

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
            "compact" => (size - 2, leading),
            "relaxed" => (size + 2, leading),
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

    public StreamMark.AwAUI.Themes.StreamMarkTheme ReadingTheme(string key, bool dark)
    {
        var basis = dark ? StreamMark.AwAUI.Themes.StreamMarkTheme.Dark : StreamMark.AwAUI.Themes.StreamMarkTheme.Light;
        var decoration = AwAUI.Color.Parse(Decoration(key, dark));
        var theme = Find(key);
        var hex = dark ? theme?.DarkColor : theme?.LightColor;
        var accent = hex is not null && AwAUI.Color.TryParse(hex, out var parsed) ? parsed : decoration;
        var font = FontFor(key);
        return basis with
        {
            LinkForeground = accent,
            InlineCodeForeground = accent,
            ListMarkerForeground = accent,
            TableHeaderBackground = accent.WithAlpha(dark ? 0.20f : 0.09f),
            QuoteBorder = decoration,
            FontFamilies = key == "InkBlack" ? ["Noto Serif CJK SC", "SimSun", "serif"]
                : font == "serif" ? ["Iowan Old Style", "Noto Serif SC", "Songti SC", "SimSun", "serif"]
                : font == "mono" ? ["Cascadia Code", "SFMono-Regular", "Consolas", "monospace"]
                : basis.FontFamilies
        };
    }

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
