using AwAUI;
using StreamMark.AwAUI.Extensions;
using StreamMark.Core.Model;

namespace StreamMark.AwAUI.Rendering;

/// <summary>HTML 作者颜色到 <see cref="Color"/> 的转换（按 <see cref="MarkdownServices.HtmlColors"/> 处理可读性）。</summary>
internal static class HtmlPaint
{
    public static Color ToColor(CssColor color) => Color.FromRgba(color.R, color.G, color.B, color.A);

    public static Color? Foreground(RenderContext context, CssColor? color, CssColor? background = null)
    {
        if (color is not { } c || context.Services.HtmlColors == HtmlColorMode.Ignore)
        {
            return null;
        }
        if (context.Services.HtmlColors == HtmlColorMode.Readable)
        {
            var bg = background ?? context.HtmlBackground ?? ThemeBackground(context);
            if (Contrast(c, bg) < 2.2)
            {
                return null;
            }
        }
        return ToColor(c);
    }

    public static Color? Background(RenderContext context, CssColor? color) =>
        color is { A: > 0 } c && context.Services.HtmlColors != HtmlColorMode.Ignore ? ToColor(c) : null;

    private static CssColor ThemeBackground(RenderContext context)
    {
        var fg = context.Style.ForegroundColor;
        var lum = Luminance((byte)(fg.R * 255), (byte)(fg.G * 255), (byte)(fg.B * 255));
        return lum > 0.5 ? new CssColor(255, 0x1E, 0x1E, 0x1E) : new CssColor(255, 0xFF, 0xFF, 0xFF);
    }

    private static double Contrast(CssColor a, CssColor b)
    {
        var la = Luminance(a.R, a.G, a.B);
        var lb = Luminance(b.R, b.G, b.B);
        return (Math.Max(la, lb) + 0.05) / (Math.Min(la, lb) + 0.05);
    }

    private static double Luminance(byte r, byte g, byte b)
    {
        static double Channel(byte v)
        {
            var c = v / 255.0;
            return c <= 0.03928 ? c / 12.92 : Math.Pow((c + 0.055) / 1.055, 2.4);
        }
        return 0.2126 * Channel(r) + 0.7152 * Channel(g) + 0.0722 * Channel(b);
    }
}
