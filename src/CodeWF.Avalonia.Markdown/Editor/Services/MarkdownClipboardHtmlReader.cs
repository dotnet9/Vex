using System.Text;

using global::Avalonia.Input;
using global::Avalonia.Input.Platform;

namespace CodeWF.Avalonia.Markdown.Editor.Services;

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
