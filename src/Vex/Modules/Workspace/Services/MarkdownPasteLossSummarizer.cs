using CodeWF.Avalonia.Markdown;

namespace Vex.Modules.Workspace.Services;

public static class MarkdownPasteLossSummarizer
{
    public const string CategoryStyles = "styles";
    public const string CategoryMetadata = "metadata";
    public const string CategoryImage = "image";
    public const string CategoryUnknown = "unknown";
    public const string CategoryOther = "other";

    private static readonly HashSet<string> StyleScriptTags = new(StringComparer.OrdinalIgnoreCase)
        { "svg", "script", "style", "noscript" };

    private static readonly HashSet<string> MetadataTags = new(StringComparer.OrdinalIgnoreCase)
        { "head", "meta", "link", "base", "title" };

        public static IReadOnlyList<(string Category, int Count)> Summarize(
        IReadOnlyList<MarkdownHtmlConverter.MarkdownHtmlConversionIssue> issues)
    {
        var order = new List<string>();
        var counts = new Dictionary<string, int>(StringComparer.Ordinal);
        foreach (var issue in issues)
        {
            var category = Categorize(issue.Code, issue.Detail);
            if (!counts.TryGetValue(category, out var count))
            {
                counts[category] = 0;
                order.Add(category);
            }

            counts[category] = count + 1;
        }

        return order.Select(category => (category, counts[category])).ToList();
    }

    private static string Categorize(string code, string detail)
    {
        if (code == "dropped-image")
        {
            return CategoryImage;
        }

        if (code == "unknown-element")
        {
            return CategoryUnknown;
        }

        if (code == "dropped-element")
        {
            if (StyleScriptTags.Contains(detail))
            {
                return CategoryStyles;
            }

            if (MetadataTags.Contains(detail))
            {
                return CategoryMetadata;
            }
        }

        return CategoryOther;
    }
}
