using CodeWF.Avalonia.Markdown.Shared.Rendering;

namespace CodeWF.Avalonia.Markdown.Helpers;

internal static class UrlHelper
{
    internal static bool IsAllowedExternalUri(string? url)
    {
		return MarkdownUrlPolicy.IsAllowedExternalUri(url);
	}

        public static void Open(string url)
    {
		MarkdownUrlPolicy.Open(url);
    }
}
