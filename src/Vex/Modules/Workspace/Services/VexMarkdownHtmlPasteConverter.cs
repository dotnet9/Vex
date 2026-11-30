using CodeWF.Avalonia.Markdown;
using CodeWF.Avalonia.Markdown.Editor.Services;

namespace Vex.Modules.Workspace.Services;

/// <summary>
/// 把导出包（CodeWF.Avalonia.Markdown.Export）的 HTML → Markdown 转换接到编辑器动作服务上，
/// 保留 Vex「粘贴网页内容自动转 Markdown」的行为；带损失清单的重载供粘贴级联发提示。
/// </summary>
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
