using System.Text.RegularExpressions;
using ReverseMarkdown;

namespace Vex.Core.Paste;

public sealed record HtmlPasteResult(string Markdown, int LostImages, int LostColors)
{
    public bool HasLoss => LostImages > 0 || LostColors > 0;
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
            return new HtmlPasteResult(string.Empty, 0, 0);
        }
        var fragment = html
            .Replace("<!--StartFragment-->", string.Empty, StringComparison.OrdinalIgnoreCase)
            .Replace("<!--EndFragment-->", string.Empty, StringComparison.OrdinalIgnoreCase)
            .Trim();
        if (fragment.Length == 0)
        {
            return new HtmlPasteResult(string.Empty, 0, 0);
        }
        var dataUriImages = Regex.Matches(fragment, "<img\\b[^>]*src\\s*=\\s*[\"']data:", RegexOptions.IgnoreCase).Count;
        var markdown = _converter.Convert(fragment).Trim();
        var lostColors = Regex.Matches(fragment, "color\\s*:", RegexOptions.IgnoreCase).Count;
        return new HtmlPasteResult(markdown, dataUriImages, lostColors);
    }
}
