using System.Text.RegularExpressions;
using CodeWF.Avalonia.Markdown.Controls;
using CodeWF.Avalonia.Markdown.Rendering;
using global::Avalonia.Controls;
using Markdig;
using Markdig.Extensions.Tables;
using Markdig.Syntax;
using Markdig.Syntax.Inlines;

namespace CodeWF.Avalonia.Markdown;

public static class CodeWFMarkdownHtmlExtensions
{
    private static readonly object RegistrationLock = new();
    private static bool _registered;

        public static void UseHtmlTables()
    {
        lock (RegistrationLock)
        {
            if (_registered) return;
            MarkdownViewer.RegisterBlockRenderer(new HtmlTableBlockRenderer());
            _registered = true;
        }
    }
}

internal sealed class HtmlTableBlockRenderer : IMarkdownBlockRenderer
{
    private static readonly MarkdownPipeline Pipeline = new MarkdownPipelineBuilder().UseAdvancedExtensions().Build();

    public Control? TryRender(Block block, string? sourceMarkdown, IMarkdownRenderContext context)
    {
        if (block is not HtmlBlock htmlBlock) return null;
        var html = htmlBlock.Lines.ToString().Trim();
        if (!Regex.IsMatch(html, @"^<table(?:\s[^>]*)?>", RegexOptions.IgnoreCase)
            || !html.EndsWith("</table>", StringComparison.OrdinalIgnoreCase)) return null;

        
        if (Regex.IsMatch(html, @"\b(?:rowspan|colspan)\s*=", RegexOptions.IgnoreCase)
            || Regex.Matches(html, @"<table(?:\s|>)", RegexOptions.IgnoreCase).Count != 1) return null;

        var markdown = MarkdownHtmlConverter.Html2Markdown(html);
        var document = Markdig.Markdown.Parse(markdown, Pipeline);
        if (document.Count != 1 || document[0] is not Table table) return null;

        
        foreach (var code in table.Descendants<CodeInline>())
            code.Content = code.Content.Replace("\\|", "|", StringComparison.Ordinal);

        
        var firstRow = Regex.Match(html, @"<tr\b[^>]*>(.*?)</tr>", RegexOptions.IgnoreCase | RegexOptions.Singleline);
        if (table.FirstOrDefault() is TableRow header)
            header.IsHeader = Regex.IsMatch(firstRow.Value, @"<th(?:\s|>)", RegexOptions.IgnoreCase);
        return new TableRenderer().TryRender(table, markdown, context);
    }
}
