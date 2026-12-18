using System.Text.RegularExpressions;
using ReverseMarkdown;

namespace Vex.Core.Paste;

public sealed record HtmlPasteLoss(string Category, int Count);

public sealed record HtmlPasteResult(
    string Markdown,
    int LostImages,
    int LostColors,
    IReadOnlyList<HtmlPasteLoss> Losses)
{
    public bool HasLoss => Losses.Count > 0;
}

public sealed class HtmlPasteConverter
{
    private readonly Converter _converter = new(new Config
    {
        GithubFlavored = true,
    });

    public string Convert(string html)
    {
        return Analyze(html).Markdown;
    }

    public HtmlPasteResult Analyze(string html)
    {
        if (string.IsNullOrWhiteSpace(html))
        {
            return Empty;
        }
        var fragment = html
            .Replace("<!--StartFragment-->", string.Empty, StringComparison.OrdinalIgnoreCase)
            .Replace("<!--EndFragment-->", string.Empty, StringComparison.OrdinalIgnoreCase)
            .Trim();
        if (fragment.Length == 0)
        {
            return Empty;
        }

        var lostImages = CountTags(fragment, "img\\b[^>]*src\\s*=\\s*[\"']data:");
        var lostStyles = CountTags(fragment, "(?:svg|script|style|noscript)\\b");
        var lostMetadata = CountTags(fragment, "(?:head|meta|link|base|title)\\b");
        var lostColors = Regex.Matches(fragment, "color\\s*:", RegexOptions.IgnoreCase).Count;

        var markdown = _converter.Convert(fragment).Trim();

        var losses = new List<HtmlPasteLoss>();
        if (lostImages > 0) losses.Add(new HtmlPasteLoss("image", lostImages));
        if (lostStyles > 0) losses.Add(new HtmlPasteLoss("styles", lostStyles));
        if (lostMetadata > 0) losses.Add(new HtmlPasteLoss("metadata", lostMetadata));
        if (lostColors > 0) losses.Add(new HtmlPasteLoss("styles", lostColors));

        return new HtmlPasteResult(markdown, lostImages, lostColors, losses);
    }

    private static readonly HtmlPasteResult Empty = new(string.Empty, 0, 0, Array.Empty<HtmlPasteLoss>());

    private static int CountTags(string input, string pattern)
    {
        return Regex.Matches(input, "<" + pattern, RegexOptions.IgnoreCase).Count;
    }
}
