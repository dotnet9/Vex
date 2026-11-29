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
    /// linkToFootnote：把正文外链转成「锚点 [n] + 文末清单」——公众号正文外链
    /// 不可点击，转引用才能保住链接信息；footnoteSectionTitle 为清单标题文案。
    /// </summary>
    Task<bool> CopyHtmlAsync(DocumentSnapshot document, string? target, bool linkToFootnote = false, string? footnoteSectionTitle = null);

    Task<string?> OpenHtmlPrintPreviewAsync(DocumentSnapshot document);
}
