using CodeWF.Avalonia.Markdown;

namespace Vex.Modules.Workspace.Services;

/// <summary>
/// HTML 粘贴转换损失的分类汇总：把损失清单按「样式与脚本 / 网页元数据 / 图片 /
/// 未识别标签 / 其他」归组计数（保持首次出现顺序），供 toast 明细文案使用。
/// </summary>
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

    /// <summary>归组计数：返回（类别键, 数量）序列，按首次出现顺序。</summary>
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
