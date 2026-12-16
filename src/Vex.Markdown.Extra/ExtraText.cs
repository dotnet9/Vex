namespace CodeWF.Avalonia.Markdown.Mermaid.Extra;

internal static class ExtraText
{
    public static float Measure(string text, float size, int weight = 400)
    {
        if (string.IsNullOrEmpty(text)) return 0;
        var width = 0f;
        foreach (var t in text)
        {
            width += CharWidth(t, size);
        }
        return weight >= 600 ? width * 1.05f : width;
    }

    private static float CharWidth(char t, float size)
    {
        if (t >= 0x2E80) return size;
        if (t == ' ') return size * 0.30f;
        if (char.IsUpper(t)) return size * 0.66f;
        if (char.IsDigit(t)) return size * 0.58f;
        if (char.IsLetter(t)) return size * 0.52f;
        if (t is '.' or ',' or ':' or ';' or '\'' or '"' or '!' or '|') return size * 0.28f;
        return size * 0.45f;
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
