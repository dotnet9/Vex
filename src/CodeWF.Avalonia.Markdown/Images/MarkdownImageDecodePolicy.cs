namespace CodeWF.Avalonia.Markdown.Controls;

public static class MarkdownImageDecodePolicy
{
    internal static readonly int[] Buckets = [480, 768, 1024, 1440, 2048];

        public static int? SelectTargetWidth(int? naturalWidth, double? displayWidth, double renderScaling = 1)
    {
        if (naturalWidth is not { } natural || natural <= 0)
        {
            return null;
        }

        var scale = renderScaling > 0 ? renderScaling : 1;
        var desired = displayWidth is { } width && width > 0
            ? width * scale
            : Math.Min(natural, Buckets[^1]);

        if (desired >= Buckets[^1])
        {
            
            return displayWidth is null ? Math.Min(natural, Buckets[^1]) : natural;
        }

        if (desired <= Buckets[0])
        {
            return Math.Min((int)Math.Ceiling(desired), natural);
        }

        foreach (var bucket in Buckets)
        {
            if (bucket >= desired)
            {
                return Math.Min(bucket, natural);
            }
        }

        return natural;
    }
}
