namespace CodeWF.Avalonia.Markdown.Editor.Services;

public interface IMarkdownHtmlPasteConverter
{
        string? Html2Markdown(string html);

        CodeWF.Avalonia.Markdown.MarkdownHtmlConverter.MarkdownHtmlPasteResult Html2MarkdownWithIssues(string html);
}

internal static class MarkdownHtmlPasteFormats
{
    public const string HtmlMime = "text/html";

    public const string MacHtml = "public.html";

    public const string WindowsHtml = "HTML Format";
}

public sealed class MarkdownHtmlPasteCompletedEventArgs : EventArgs
{
    public MarkdownHtmlPasteCompletedEventArgs(int issueCount)
    {
        IssueCount = issueCount;
    }

    public int IssueCount { get; }

    public IReadOnlyList<CodeWF.Avalonia.Markdown.MarkdownHtmlConverter.MarkdownHtmlConversionIssue> Issues { get; init; } =
        Array.Empty<CodeWF.Avalonia.Markdown.MarkdownHtmlConverter.MarkdownHtmlConversionIssue>();
}
