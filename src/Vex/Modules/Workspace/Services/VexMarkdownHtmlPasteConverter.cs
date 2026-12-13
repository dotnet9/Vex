using CodeWF.Avalonia.Markdown;
using CodeWF.Avalonia.Markdown.Editor.Services;

namespace Vex.Modules.Workspace.Services;

public sealed class VexMarkdownHtmlPasteConverter : IMarkdownHtmlPasteConverter
{
    public string? Html2Markdown(string html) => MarkdownHtmlClipboard.Html2Markdown(html);

    public MarkdownHtmlConverter.MarkdownHtmlPasteResult Html2MarkdownWithIssues(string html)
    {
        var markdown = MarkdownHtmlConverter.Html2Markdown(html, out var issues);
        return new MarkdownHtmlConverter.MarkdownHtmlPasteResult(
            string.IsNullOrWhiteSpace(markdown) ? null : markdown,
            issues);
    }
}
