using Vex.Core.Models;

namespace Vex.Core.Services;

public interface IMarkdownExportService
{
    Task<string?> ExportMarkdownAsync(DocumentSnapshot document);

    Task<string?> ExportHtmlAsync(DocumentSnapshot document);

    Task<string?> ExportPdfAsync(DocumentSnapshot document);

    Task<string?> ExportPngAsync(DocumentSnapshot document);

    Task<string?> ExportWordAsync(DocumentSnapshot document);

    /// <summary>
    /// 富文本复制到目标平台（wechat/zhihu/juejin 或 null 走通用 HTML）。
    /// 选项仅对公众号目标生效：外链转文末引用（正文外链不可点）、
    /// mermaid 与公式转 PNG 内联（正文不执行 JS、不认 LaTeX）。
    /// </summary>
    Task<bool> CopyHtmlAsync(DocumentSnapshot document, string? target, WechatCopyOptions? options = null);

    Task<string?> OpenHtmlPrintPreviewAsync(DocumentSnapshot document);
}
