using SkiaSharp;

namespace CodeWF.Avalonia.Markdown.Mermaid.Extra;

/// <summary>自建家族的文字量测：与 Mermaider 输出一致用 Inter 度量（Sankey 适配同源），
/// 提供宽度测量、超宽省略与自动换行——Svg.Skia 不做自动换行，多行必须拆成多个 text 元素。</summary>
internal static class ExtraText
{
    private static readonly SKTypeface Typeface = SKTypeface.FromFamilyName("Inter") ?? SKTypeface.Default;

    public static float Measure(string text, float size, int weight = 400)
    {
        if (string.IsNullOrEmpty(text)) return 0;
        using var font = new SKFont(Typeface, size) { Embolden = weight >= 600 };
        return font.MeasureText(text);
    }

    /// <summary>把超宽文本截为「前文…」，保证宽度不超过 maxWidth；返回截后的文本。</summary>
    public static string Ellipsize(string text, float maxWidth, float size, int weight = 400)
    {
        if (Measure(text, size, weight) <= maxWidth) return text;
        const char ellipsis = '…';
        for (var keep = text.Length - 1; keep > 0; keep--)
        {
            var candidate = text[..keep] + ellipsis;
            if (Measure(candidate, size, weight) <= maxWidth) return candidate;
        }
        return ellipsis.ToString();
    }

    /// <summary>自动换行：显式 \n 直接分行；超宽的行贪心断行，优先断在空格（拉丁词），CJK 逐字断。</summary>
    public static List<string> Wrap(string text, float maxWidth, float size, int weight = 400)
    {
        var lines = new List<string>();
        foreach (var raw in text.Replace("\r\n", "\n").Split('\n'))
        {
            if (Measure(raw, size, weight) <= maxWidth)
            {
                lines.Add(raw);
                continue;
            }

            var current = string.Empty;
            var lastBreak = -1; // current 内最后一个可断位置（空格之后）
            foreach (var t in raw)
            {
                var candidate = current + t;
                if (Measure(candidate, size, weight) <= maxWidth)
                {
                    current = candidate;
                    if (t == ' ') lastBreak = current.Length;
                    continue;
                }
                if (current.Length == 0)
                {
                    // 单字符即超宽（极端窄框）：保底放入，避免死循环。
                    lines.Add(t.ToString());
                    continue;
                }
                if (lastBreak > 0)
                {
                    lines.Add(current[..lastBreak].TrimEnd());
                    current = current[lastBreak..] + t;
                }
                else
                {
                    lines.Add(current.TrimEnd());
                    current = t.ToString();
                }
                lastBreak = -1;
            }
            if (current.Length > 0) lines.Add(current.TrimEnd());
        }
        return lines;
    }
}
