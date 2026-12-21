using System.Buffers;
using System.Collections.Frozen;
using System.Globalization;
using StreamMark.Core.Model;

namespace StreamMark.Core.Html;

/// <summary>
/// 内联 <c>style</c> 与旧式表现属性（align、bgcolor、width、&lt;font color size&gt;）的子集解析。
/// 不支持的属性直接忽略；数值限制在合理范围内，防止撑坏版面。
/// </summary>
public static class CssStyle
{
    public const double MaxSpacing = 200;
    public const double MinFontSize = 8;
    public const double MaxFontSize = 64;

    // em / rem 换算成像素时的参考字号
    private const double ReferenceFontSize = 16;
    private static readonly SearchValues<char> s_tokenSeparators = SearchValues.Create(" \t\n\r");
    private static readonly SearchValues<char> s_rgbSeparators = SearchValues.Create(", /\t");

    /// <summary>从元素的属性得到盒子样式与文字样式。</summary>
    public static (HtmlBoxStyle Box, HtmlTextStyle Text) FromAttributes(string tag, ComponentAttributes attributes)
    {
        var box = HtmlBoxStyle.Default;
        var text = HtmlTextStyle.Default;
        // 表现属性（优先级低于 style）
        if (ParseAlign(attributes["align"]) is { } align and not TextAlign.Inherit && !IsImage(tag))
        {
            text = text with { Align = align };
        }
        if (string.Equals(tag, "center", StringComparison.OrdinalIgnoreCase))
        {
            text = text with { Align = TextAlign.Center };
        }
        if (TryParseColor(attributes["bgcolor"], out var bg))
        {
            box = box with { Background = bg };
        }
        if (!IsImage(tag) && ParseWidth(attributes["width"]) is var (px, percent) && (px ?? percent) is not null)
        {
            box = box with { Width = px, WidthPercent = percent };
        }
        if (string.Equals(tag, "font", StringComparison.OrdinalIgnoreCase))
        {
            if (TryParseColor(attributes["color"], out var color))
            {
                text = text with { Foreground = color };
            }
            if (attributes["size"] is { } size && FontTagScale(size) is { } scale)
            {
                text = text with { FontScale = scale };
            }
        }
        if (attributes["style"] is { Length: > 0 } style)
        {
            Apply(style, ref box, ref text, IsImage(tag));
        }
        return (box, text);
    }

    private static bool IsImage(string tag) => string.Equals(tag, "img", StringComparison.OrdinalIgnoreCase);

    /// <summary>解析 <c>style</c> 声明并叠加到给定样式上。</summary>
    public static void Apply(string css, ref HtmlBoxStyle box, ref HtmlTextStyle text, bool isImage = false)
    {
        var remaining = css.AsSpan();
        Span<char> nameBuf = stackalloc char[32];
        while (!remaining.IsEmpty)
        {
            var semi = remaining.IndexOf(';');
            var declaration = semi < 0 ? remaining : remaining[..semi];
            remaining = semi < 0 ? ReadOnlySpan<char>.Empty : remaining[(semi + 1)..];

            var colon = declaration.IndexOf(':');
            if (colon <= 0)
            {
                continue;
            }
            var rawName = declaration[..colon].Trim();
            if (rawName.IsEmpty || rawName.Length > nameBuf.Length)
            {
                continue;
            }
            var nameLen = rawName.ToLowerInvariant(nameBuf);
            ReadOnlySpan<char> name = nameBuf[..nameLen];
            var valueSpan = StripImportant(declaration[(colon + 1)..]);
            if (valueSpan.IsEmpty)
            {
                continue;
            }
            switch (name)
            {
                case "text-align":
                    if (ParseAlign(valueSpan) is { } align and not TextAlign.Inherit)
                    {
                        text = text with { Align = align };
                    }
                    break;
                case "color":
                    if (TryParseColor(valueSpan, out var color))
                    {
                        text = text with { Foreground = color };
                    }
                    break;
                case "background":
                case "background-color":
                    {
                        var cursor = valueSpan;
                        while (NextToken(ref cursor, out var part))
                        {
                            if (TryParseColor(part, out var background))
                            {
                                box = box with { Background = background };
                                text = text with { Background = background };
                                break;
                            }
                        }
                        break;
                    }
                case "font-size":
                    ApplyFontSize(valueSpan, ref text);
                    break;
                case "font-weight":
                    text = text with
                    {
                        Bold = valueSpan.Equals("bold", StringComparison.OrdinalIgnoreCase)
                            || valueSpan.Equals("bolder", StringComparison.OrdinalIgnoreCase)
                            || int.TryParse(valueSpan, NumberStyles.Integer, CultureInfo.InvariantCulture, out var weight) && weight >= 600
                    };
                    break;
                case "font-style":
                    text = text with
                    {
                        Italic = valueSpan.Equals("italic", StringComparison.OrdinalIgnoreCase)
                            || valueSpan.Equals("oblique", StringComparison.OrdinalIgnoreCase)
                    };
                    break;
                case "margin":
                    if (ParseEdges(valueSpan) is { } margin)
                    {
                        box = box with { Margin = margin };
                    }
                    break;
                case "margin-top":
                    box = box with { Margin = box.Margin with { Top = Spacing(valueSpan) } };
                    break;
                case "margin-right":
                    box = box with { Margin = box.Margin with { Right = Spacing(valueSpan) } };
                    break;
                case "margin-bottom":
                    box = box with { Margin = box.Margin with { Bottom = Spacing(valueSpan) } };
                    break;
                case "margin-left":
                    box = box with { Margin = box.Margin with { Left = Spacing(valueSpan) } };
                    break;
                case "padding":
                    if (ParseEdges(valueSpan) is { } padding)
                    {
                        box = box with { Padding = padding };
                    }
                    break;
                case "padding-top":
                    box = box with { Padding = box.Padding with { Top = Spacing(valueSpan) } };
                    break;
                case "padding-right":
                    box = box with { Padding = box.Padding with { Right = Spacing(valueSpan) } };
                    break;
                case "padding-bottom":
                    box = box with { Padding = box.Padding with { Bottom = Spacing(valueSpan) } };
                    break;
                case "padding-left":
                    box = box with { Padding = box.Padding with { Left = Spacing(valueSpan) } };
                    break;
                case "border":
                    {
                        var cursor = valueSpan;
                        var hasNone = false;
                        while (NextToken(ref cursor, out var part))
                        {
                            if (TryParseColor(part, out var borderColor))
                            {
                                box = box with { BorderColor = borderColor };
                            }
                            else if (TryParseLength(part, out var borderWidth, out _))
                            {
                                box = box with { BorderWidth = Math.Clamp(borderWidth, 0, 8) };
                            }
                            else if (part.Equals("none", StringComparison.OrdinalIgnoreCase))
                            {
                                box = box with { BorderWidth = 0 };
                                hasNone = true;
                            }
                        }
                        if (box.BorderColor is not null && box.BorderWidth == 0 && !hasNone && !valueSpan.Contains("none", StringComparison.Ordinal))
                        {
                            box = box with { BorderWidth = 1 };
                        }
                        break;
                    }
                case "border-color":
                    if (TryParseColor(valueSpan, out var bc))
                    {
                        box = box with { BorderColor = bc, BorderWidth = box.BorderWidth > 0 ? box.BorderWidth : 1 };
                    }
                    break;
                case "border-width":
                    if (TryParseLength(valueSpan, out var bw, out _))
                    {
                        box = box with { BorderWidth = Math.Clamp(bw, 0, 8) };
                    }
                    break;
                case "border-radius":
                    {
                        var cursor = valueSpan;
                        if (NextToken(ref cursor, out var first) && TryParseLength(first, out var radius, out _))
                        {
                            box = box with { BorderRadius = Math.Clamp(radius, 0, 64) };
                        }
                        break;
                    }
                case "width" when !isImage:
                    {
                        var (px, percent) = ParseWidth(valueSpan);
                        if ((px ?? percent) is not null)
                        {
                            box = box with { Width = px, WidthPercent = percent };
                        }
                        break;
                    }
                case "max-width" when !isImage:
                    if (TryParseLength(valueSpan, out var max, out var isPercent) && !isPercent)
                    {
                        box = box with { MaxWidth = Math.Max(0, max) };
                    }
                    break;
            }
        }
    }

    private static ReadOnlySpan<char> StripImportant(ReadOnlySpan<char> value)
    {
        value = value.Trim();
        const string suffix = "!important";
        while (value.EndsWith(suffix, StringComparison.OrdinalIgnoreCase))
        {
            value = value[..^suffix.Length].TrimEnd();
        }
        return value;
    }

    /// <summary>图片的 width / height：属性与 style 中的像素值（style 优先）。</summary>
    public static (double? Width, double? Height) ImageSize(ComponentAttributes attributes)
    {
        double? width = TryParseLength((attributes["width"] ?? "").AsSpan(), out var w, out var wp) && !wp ? w : null;
        double? height = TryParseLength((attributes["height"] ?? "").AsSpan(), out var h, out var hp) && !hp ? h : null;
        if (attributes["style"] is { Length: > 0 } style)
        {
            var remaining = style.AsSpan();
            while (!remaining.IsEmpty)
            {
                var semi = remaining.IndexOf(';');
                var declaration = semi < 0 ? remaining : remaining[..semi];
                remaining = semi < 0 ? ReadOnlySpan<char>.Empty : remaining[(semi + 1)..];
                var colon = declaration.IndexOf(':');
                if (colon <= 0)
                {
                    continue;
                }
                var name = declaration[..colon].Trim();
                var value = declaration[(colon + 1)..].Trim();
                if (name.Equals("width", StringComparison.OrdinalIgnoreCase) && TryParseLength(value, out var sw, out var swp) && !swp)
                {
                    width = sw;
                }
                else if (name.Equals("height", StringComparison.OrdinalIgnoreCase) && TryParseLength(value, out var sh, out var shp) && !shp)
                {
                    height = sh;
                }
            }
        }
        return (width is > 0 ? Math.Min(width.Value, 4096) : null, height is > 0 ? Math.Min(height.Value, 4096) : null);
    }

    public static TextAlign? ParseAlign(string? value) => value is null ? null : ParseAlign(value.AsSpan());

    private static TextAlign ParseAlign(ReadOnlySpan<char> value)
    {
        var trimmed = value.Trim();
        if (trimmed.Equals("left", StringComparison.OrdinalIgnoreCase) || trimmed.Equals("start", StringComparison.OrdinalIgnoreCase))
        {
            return TextAlign.Left;
        }
        if (trimmed.Equals("center", StringComparison.OrdinalIgnoreCase) || trimmed.Equals("middle", StringComparison.OrdinalIgnoreCase) || trimmed.Equals("-webkit-center", StringComparison.OrdinalIgnoreCase))
        {
            return TextAlign.Center;
        }
        if (trimmed.Equals("right", StringComparison.OrdinalIgnoreCase) || trimmed.Equals("end", StringComparison.OrdinalIgnoreCase))
        {
            return TextAlign.Right;
        }
        if (trimmed.Equals("justify", StringComparison.OrdinalIgnoreCase))
        {
            return TextAlign.Justify;
        }
        return TextAlign.Inherit;
    }

    private static void ApplyFontSize(ReadOnlySpan<char> value, ref HtmlTextStyle text)
    {
        Span<char> lowerBuf = stackalloc char[16];
        double? keywordScale = null;
        if (value.Length <= lowerBuf.Length)
        {
            var len = value.ToLowerInvariant(lowerBuf);
            ReadOnlySpan<char> lower = lowerBuf[..len];
            keywordScale = lower switch
            {
                "xx-small" => 0.6,
                "x-small" => 0.75,
                "small" => 0.89,
                "smaller" => 0.83,
                "medium" => 1.0,
                "large" => 1.2,
                "larger" => 1.2,
                "x-large" => 1.5,
                "xx-large" => 2.0,
                "xxx-large" => 3.0,
                _ => null,
            };
        }
        if (keywordScale is { } k)
        {
            text = text with { FontScale = k, FontSize = null };
            return;
        }
        var number = value.TrimEnd();
        if (number.Length > 0 && number[^1] == '%' && TryParseNumber(number[..^1], out var percent))
        {
            text = text with { FontScale = Math.Clamp(percent / 100, 0.5, 4), FontSize = null };
        }
        else if ((number.EndsWith("rem", StringComparison.OrdinalIgnoreCase) || number.EndsWith("em", StringComparison.OrdinalIgnoreCase))
                 && TryParseNumber(number.EndsWith("rem", StringComparison.OrdinalIgnoreCase) ? number[..^3] : number[..^2], out var em))
        {
            text = text with { FontScale = Math.Clamp(em, 0.5, 4), FontSize = null };
        }
        else if (TryParseLength(number, out var px, out var isPercent) && !isPercent)
        {
            text = text with { FontSize = Math.Clamp(px, MinFontSize, MaxFontSize), FontScale = null };
        }
    }

    private static double? FontTagScale(string size)
    {
        // <font size="1..7"> 或 "+1" / "-1"（相对 3）
        size = size.Trim();
        if (!int.TryParse(size, NumberStyles.AllowLeadingSign, CultureInfo.InvariantCulture, out var n))
        {
            return null;
        }
        var level = size[0] is '+' or '-' ? 3 + n : n;
        return Math.Clamp(level, 1, 7) switch
        {
            1 => 0.63,
            2 => 0.82,
            3 => 1.0,
            4 => 1.13,
            5 => 1.5,
            6 => 2.0,
            _ => 3.0,
        };
    }

    private static (double? Px, double? Percent) ParseWidth(string? value) =>
        value is null ? (null, null) : ParseWidth(value.AsSpan());

    private static (double? Px, double? Percent) ParseWidth(ReadOnlySpan<char> value)
    {
        if (!TryParseLength(value, out var number, out var isPercent) || number <= 0)
        {
            return (null, null);
        }
        return isPercent ? (null, Math.Min(number, 100)) : (Math.Min(number, 4096), null);
    }

    private static double Spacing(ReadOnlySpan<char> value) =>
        TryParseLength(value, out var px, out var isPercent) && !isPercent ? Math.Clamp(px, -MaxSpacing / 4, MaxSpacing) : 0;

    // CSS 简写：1 到 4 个值（上 右 下 左）；auto 视为 0
    private static Edges? ParseEdges(ReadOnlySpan<char> value)
    {
        Span<double> parts = stackalloc double[4];
        var count = 0;
        var cursor = value;
        while (count < 4 && NextToken(ref cursor, out var token))
        {
            parts[count++] = Spacing(token);
        }
        return count switch
        {
            1 => new Edges(parts[0], parts[0], parts[0], parts[0]),
            2 => new Edges(parts[0], parts[1], parts[0], parts[1]),
            3 => new Edges(parts[0], parts[1], parts[2], parts[1]),
            4 => new Edges(parts[0], parts[1], parts[2], parts[3]),
            _ => null,
        };
    }

    private static bool NextToken(ref ReadOnlySpan<char> cursor, out ReadOnlySpan<char> token)
    {
        var lead = cursor.IndexOfAnyExcept(s_tokenSeparators);
        if (lead < 0)
        {
            cursor = ReadOnlySpan<char>.Empty;
            token = ReadOnlySpan<char>.Empty;
            return false;
        }
        cursor = cursor[lead..];
        var end = cursor.IndexOfAny(s_tokenSeparators);
        if (end < 0)
        {
            token = cursor;
            cursor = ReadOnlySpan<char>.Empty;
        }
        else
        {
            token = cursor[..end];
            cursor = cursor[(end + 1)..];
        }
        return true;
    }

    /// <summary>解析长度：px（或无单位）、pt、em、rem、%。em / rem 按 16px 换算。</summary>
    public static bool TryParseLength(string value, out double px, out bool isPercent) =>
        TryParseLength(value.AsSpan(), out px, out isPercent);

    private static bool TryParseLength(ReadOnlySpan<char> value, out double px, out bool isPercent)
    {
        px = 0;
        isPercent = false;
        value = value.Trim();
        if (value.IsEmpty)
        {
            return false;
        }
        if (value.SequenceEqual("0") || value.Equals("auto", StringComparison.OrdinalIgnoreCase))
        {
            return true;
        }
        double scale = 1;
        if (value[^1] == '%')
        {
            isPercent = true;
            value = value[..^1];
        }
        else if (value.EndsWith("px", StringComparison.OrdinalIgnoreCase))
        {
            value = value[..^2];
        }
        else if (value.EndsWith("pt", StringComparison.OrdinalIgnoreCase))
        {
            value = value[..^2];
            scale = 96.0 / 72;
        }
        else if (value.EndsWith("rem", StringComparison.OrdinalIgnoreCase))
        {
            value = value[..^3];
            scale = ReferenceFontSize;
        }
        else if (value.EndsWith("em", StringComparison.OrdinalIgnoreCase))
        {
            value = value[..^2];
            scale = ReferenceFontSize;
        }
        if (!TryParseNumber(value, out var number))
        {
            return false;
        }
        px = number * scale;
        return double.IsFinite(px);
    }

    private static bool TryParseNumber(ReadOnlySpan<char> value, out double number) =>
        double.TryParse(value.Trim(), NumberStyles.Float, CultureInfo.InvariantCulture, out number);

    /// <summary>解析颜色：#rgb、#rgba、#rrggbb、#rrggbbaa、rgb()/rgba()、命名颜色、transparent。</summary>
    public static bool TryParseColor(string? value, out CssColor color)
    {
        if (string.IsNullOrWhiteSpace(value))
        {
            color = default;
            return false;
        }
        return TryParseColor(value.AsSpan(), out color);
    }

    private static bool TryParseColor(ReadOnlySpan<char> value, out CssColor color)
    {
        color = default;
        var v = value.Trim();
        if (v.IsEmpty)
        {
            return false;
        }
        if (v[0] == '#')
        {
            return TryParseHex(v[1..], out color);
        }
        if (v.StartsWith("rgb", StringComparison.OrdinalIgnoreCase))
        {
            var open = v.IndexOf('(');
            var close = v.IndexOf(')');
            if (open < 0 || close < open)
            {
                return false;
            }
            var inner = v[(open + 1)..close];
            Span<byte> channels = stackalloc byte[3];
            var idx = 0;
            byte alpha = 255;
            while (!inner.IsEmpty && idx < 4)
            {
                var lead = inner.IndexOfAnyExcept(s_rgbSeparators);
                if (lead < 0)
                {
                    break;
                }
                inner = inner[lead..];
                var sep = inner.IndexOfAny(s_rgbSeparators);
                var part = sep < 0 ? inner : inner[..sep];
                inner = sep < 0 ? ReadOnlySpan<char>.Empty : inner[(sep + 1)..];
                var isPercent = part.Length > 0 && part[^1] == '%';
                var numSpan = isPercent ? part[..^1] : part;
                if (idx < 3)
                {
                    if (!TryParseNumber(numSpan, out var n))
                    {
                        return false;
                    }
                    channels[idx] = (byte)Math.Clamp(Math.Round(isPercent ? n * 2.55 : n), 0, 255);
                }
                else if (TryParseNumber(numSpan, out var a))
                {
                    alpha = (byte)Math.Clamp(Math.Round((isPercent ? a / 100 : a) * 255), 0, 255);
                }
                idx++;
            }
            if (idx < 3)
            {
                return false;
            }
            color = new CssColor(alpha, channels[0], channels[1], channels[2]);
            return true;
        }
        if (v.Equals("transparent", StringComparison.OrdinalIgnoreCase))
        {
            color = new CssColor(0, 0, 0, 0);
            return true;
        }
        if (TryLookupNamedColor(v, out var rgb))
        {
            color = new CssColor(255, (byte)(rgb >> 16), (byte)(rgb >> 8), (byte)rgb);
            return true;
        }
        // 没有 # 的十六进制（bgcolor="ffcc00" 这种旧写法）
        return v.Length is 3 or 6 && TryParseHex(v, out color);
    }

    private static bool TryLookupNamedColor(ReadOnlySpan<char> name, out int rgb)
    {
#if NET9_0_OR_GREATER
        return NamedColors.GetAlternateLookup<ReadOnlySpan<char>>().TryGetValue(name, out rgb);
#else
        return NamedColors.TryGetValue(name.ToString(), out rgb);
#endif
    }

    private static int HexVal(char c) => c switch
    {
        >= '0' and <= '9' => c - '0',
        >= 'a' and <= 'f' => c - 'a' + 10,
        >= 'A' and <= 'F' => c - 'A' + 10,
        _ => -1,
    };

    private static bool TryParseHex(ReadOnlySpan<char> hex, out CssColor color)
    {
        color = default;
        switch (hex.Length)
        {
            case 3:
                {
                    int r = HexVal(hex[0]), g = HexVal(hex[1]), b = HexVal(hex[2]);
                    if ((r | g | b) < 0)
                    {
                        return false;
                    }
                    color = new CssColor(255, (byte)(r * 17), (byte)(g * 17), (byte)(b * 17));
                    return true;
                }
            case 4:
                {
                    int r = HexVal(hex[0]), g = HexVal(hex[1]), b = HexVal(hex[2]), a = HexVal(hex[3]);
                    if ((r | g | b | a) < 0)
                    {
                        return false;
                    }
                    color = new CssColor((byte)(a * 17), (byte)(r * 17), (byte)(g * 17), (byte)(b * 17));
                    return true;
                }
            case 6:
                {
                    int r1 = HexVal(hex[0]), r2 = HexVal(hex[1]), g1 = HexVal(hex[2]), g2 = HexVal(hex[3]), b1 = HexVal(hex[4]), b2 = HexVal(hex[5]);
                    if ((r1 | r2 | g1 | g2 | b1 | b2) < 0)
                    {
                        return false;
                    }
                    color = new CssColor(255, (byte)((r1 << 4) | r2), (byte)((g1 << 4) | g2), (byte)((b1 << 4) | b2));
                    return true;
                }
            case 8:
                {
                    int r1 = HexVal(hex[0]), r2 = HexVal(hex[1]), g1 = HexVal(hex[2]), g2 = HexVal(hex[3]), b1 = HexVal(hex[4]), b2 = HexVal(hex[5]), a1 = HexVal(hex[6]), a2 = HexVal(hex[7]);
                    if ((r1 | r2 | g1 | g2 | b1 | b2 | a1 | a2) < 0)
                    {
                        return false;
                    }
                    color = new CssColor((byte)((a1 << 4) | a2), (byte)((r1 << 4) | r2), (byte)((g1 << 4) | g2), (byte)((b1 << 4) | b2));
                    return true;
                }
            default:
                return false;
        }
    }

    private static readonly FrozenDictionary<string, int> NamedColors = new Dictionary<string, int>(StringComparer.OrdinalIgnoreCase)
    {
        ["black"] = 0x000000, ["silver"] = 0xC0C0C0, ["gray"] = 0x808080, ["grey"] = 0x808080, ["white"] = 0xFFFFFF,
        ["maroon"] = 0x800000, ["red"] = 0xFF0000, ["purple"] = 0x800080, ["fuchsia"] = 0xFF00FF, ["magenta"] = 0xFF00FF,
        ["green"] = 0x008000, ["lime"] = 0x00FF00, ["olive"] = 0x808000, ["yellow"] = 0xFFFF00, ["navy"] = 0x000080,
        ["blue"] = 0x0000FF, ["teal"] = 0x008080, ["aqua"] = 0x00FFFF, ["cyan"] = 0x00FFFF, ["orange"] = 0xFFA500,
        ["darkgray"] = 0xA9A9A9, ["darkgrey"] = 0xA9A9A9, ["lightgray"] = 0xD3D3D3, ["lightgrey"] = 0xD3D3D3, ["dimgray"] = 0x696969,
        ["gainsboro"] = 0xDCDCDC, ["whitesmoke"] = 0xF5F5F5, ["darkred"] = 0x8B0000, ["crimson"] = 0xDC143C, ["tomato"] = 0xFF6347,
        ["coral"] = 0xFF7F50, ["orangered"] = 0xFF4500, ["gold"] = 0xFFD700, ["darkorange"] = 0xFF8C00, ["khaki"] = 0xF0E68C,
        ["darkgreen"] = 0x006400, ["forestgreen"] = 0x228B22, ["seagreen"] = 0x2E8B57, ["limegreen"] = 0x32CD32, ["lightgreen"] = 0x90EE90,
        ["darkblue"] = 0x00008B, ["mediumblue"] = 0x0000CD, ["royalblue"] = 0x4169E1, ["steelblue"] = 0x4682B4, ["dodgerblue"] = 0x1E90FF,
        ["deepskyblue"] = 0x00BFFF, ["skyblue"] = 0x87CEEB, ["lightblue"] = 0xADD8E6, ["indigo"] = 0x4B0082, ["violet"] = 0xEE82EE,
        ["pink"] = 0xFFC0CB, ["hotpink"] = 0xFF69B4, ["brown"] = 0xA52A2A, ["chocolate"] = 0xD2691E, ["tan"] = 0xD2B48C,
        ["beige"] = 0xF5F5DC, ["ivory"] = 0xFFFFF0, ["lavender"] = 0xE6E6FA, ["salmon"] = 0xFA8072, ["turquoise"] = 0x40E0D0,
        ["slategray"] = 0x708090, ["slategrey"] = 0x708090, ["darkslategray"] = 0x2F4F4F, ["midnightblue"] = 0x191970, ["rebeccapurple"] = 0x663399,
    }.ToFrozenDictionary(StringComparer.OrdinalIgnoreCase);
}
