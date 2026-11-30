namespace CodeWF.Avalonia.Markdown.Editor.Services;

/// <summary>
/// 粘贴富 HTML 的可选接缝：编辑器包不依赖导出包，宿主若引用了
/// <c>CodeWF.Avalonia.Markdown.Export</c>，把 <c>MarkdownHtmlClipboard.Html2Markdown</c> 接进来即可获得
/// 「粘贴网页内容自动转 Markdown」；未接入时粘贴走普通文本。
/// </summary>
public interface IMarkdownHtmlPasteConverter
{
    /// <summary>把剪贴板里的 HTML 片段转成 Markdown；无法转换时返回 null。</summary>
    string? Html2Markdown(string html);

    /// <summary>带损失清单的转换（丢弃元素/未识别标签），供粘贴级联发转换损失提示。</summary>
    CodeWF.Avalonia.Markdown.MarkdownHtmlConverter.MarkdownHtmlPasteResult Html2MarkdownWithIssues(string html);
}

/// <summary>剪贴板 HTML 格式名（平台约定字符串，避免依赖导出包的类型）。</summary>
internal static class MarkdownHtmlPasteFormats
{
    public const string HtmlMime = "text/html";

    public const string MacHtml = "public.html";

    public const string WindowsHtml = "HTML Format";
}

/// <summary>HTML 粘贴转换完成事件参数：IssueCount=未能保留的元素数（0=无损）；
/// Issues=原始损失清单（Code+Detail），供宿主做分类明细。</summary>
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
