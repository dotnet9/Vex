using Vex.Core.Models;
using Vex.Core.Services;
using Vex.Modules.Shell.ViewModels;

namespace Vex.Modules.Shell.Services;

public interface IShellDocumentUtilityActions
{

    Task<bool> ExportAsync(DocumentSnapshot document, string markdown, string? format);

    /// <summary>
    /// 富文本复制到目标平台。target=wechat 且未显式给 options 时，
    /// 自动应用公众号默认转换计划（外链转文末引用 + mermaid/公式转 PNG）。
    /// </summary>
    Task CopyHtmlAsync(DocumentSnapshot document, string markdown, string? target, WechatCopyOptions? options = null);

    Task PrintAsync(DocumentSnapshot document, string markdown);



    /// <summary>
    /// 按图片偏好复制资源并返回 Markdown 路径；未保存文档使用绝对文件 URI。
    /// </summary>
    string? CopyImageToAssets(string? documentPath, string imagePath);

    /// <summary>
    /// 剪贴板位图（截图等）按图片偏好写入资源目录并返回 Markdown 路径；
    /// 无文档路径或字节数为空返回 null。
    /// </summary>
    string? CopyImageBytesToAssets(string? documentPath, byte[] bytes, string extension);

}
