using SkiaSharp;

namespace CodeWF.Avalonia.Markdown.Mermaid.Extra;

internal static class ExtraText
{
    private static readonly SKTypeface Typeface = SKTypeface.FromFamilyName("Inter") ?? SKTypeface.Default;

    public static float Measure(string text, float size, int weight = 400)
    {
        if (string.IsNullOrEmpty(text)) return 0;
        using var font = new SKFont(Typeface, size) { Embolden = weight >= 600 };
        return font.MeasureText(text);
    }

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
            var lastBreak = -1; 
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
