using ReverseMarkdown;

namespace Vex.Core.Paste;

public sealed class HtmlPasteConverter
{
    private readonly Converter _converter = new(new Config
    {
        GithubFlavored = true,
    });

    public string Convert(string html)
    {
        if (string.IsNullOrWhiteSpace(html))
        {
            return string.Empty;
        }
        var fragment = html
            .Replace("<!--StartFragment-->", string.Empty, StringComparison.OrdinalIgnoreCase)
            .Replace("<!--EndFragment-->", string.Empty, StringComparison.OrdinalIgnoreCase)
            .Trim();
        if (fragment.Length == 0)
        {
            return string.Empty;
        }
        return _converter.Convert(fragment).Trim();
    }
}
