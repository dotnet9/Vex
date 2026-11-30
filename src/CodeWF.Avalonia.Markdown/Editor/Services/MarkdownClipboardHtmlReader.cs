using System.Text;

using global::Avalonia.Input;
using global::Avalonia.Input.Platform;

namespace CodeWF.Avalonia.Markdown.Editor.Services;

/// <summary>
/// 剪贴板 HTML 三级读取（text/html → public.html → Windows「HTML Format」字节），
/// 粘贴级联与源码编辑器动作服务共用同一读取口径。
/// </summary>
internal static class MarkdownClipboardHtmlReader
{
    internal static async Task<string?> TryReadHtmlAsync(IClipboard clipboard)
    {
        var htmlFormat = DataFormat.CreateStringPlatformFormat(MarkdownHtmlPasteFormats.HtmlMime);
        var html = await clipboard.TryGetValueAsync(htmlFormat);
        if (!string.IsNullOrWhiteSpace(html))
        {
            return html;
        }

        var macHtmlFormat = DataFormat.CreateStringPlatformFormat(MarkdownHtmlPasteFormats.MacHtml);
        html = await clipboard.TryGetValueAsync(macHtmlFormat);
        if (!string.IsNullOrWhiteSpace(html))
        {
            return html;
        }

        var windowsHtmlFormat = DataFormat.CreateBytesPlatformFormat(MarkdownHtmlPasteFormats.WindowsHtml);
        var windowsHtml = await clipboard.TryGetValueAsync(windowsHtmlFormat);
        return windowsHtml is { Length: > 0 }
            ? Encoding.UTF8.GetString(windowsHtml)
            : null;
    }
}
