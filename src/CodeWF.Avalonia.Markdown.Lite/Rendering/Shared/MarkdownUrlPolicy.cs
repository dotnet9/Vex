using System.Diagnostics;

namespace CodeWF.Avalonia.Markdown.Shared.Rendering;

internal static class MarkdownUrlPolicy
{
	public static bool IsAllowedExternalUri(string? url)
	{
		return Uri.TryCreate(url?.Trim(), UriKind.Absolute, out var uri)
			&& uri.Scheme is "http" or "https" or "mailto";
	}

		internal static Action<string>? OpenOverride;

		public static bool IsMisleadingLinkText(string? linkText, string? url)
	{
		if (string.IsNullOrWhiteSpace(linkText) || string.IsNullOrWhiteSpace(url))
		{
			return false;
		}

		var text = linkText.Trim();
		var looksLikeUrl = text.StartsWith("http://", StringComparison.OrdinalIgnoreCase)
			|| text.StartsWith("https://", StringComparison.OrdinalIgnoreCase)
			|| text.StartsWith("www.", StringComparison.OrdinalIgnoreCase);
		if (!looksLikeUrl)
		{
			return false;
		}

		if (!Uri.TryCreate(text.StartsWith("www.", StringComparison.OrdinalIgnoreCase) ? "https://" + text : text, UriKind.Absolute, out var textUri)
			|| !Uri.TryCreate(url.Trim(), UriKind.Absolute, out var targetUri))
		{
			return false;
		}

		return !string.Equals(textUri.Host, targetUri.Host, StringComparison.OrdinalIgnoreCase);
	}

	public static void Open(string? url)
	{
		if (!IsAllowedExternalUri(url))
		{
			return;
		}

		if (OpenOverride is { } opener)
		{
			opener(url!.Trim());
			return;
		}

		try
		{
			Process.Start(new ProcessStartInfo(url!) { UseShellExecute = true });
		}
		catch (Exception ex)
		{
		    CodeWF.Toolkit.Logging.Logger.Warn($"[MarkdownUrlPolicy] {ex}", ex);
			
		}
	}
}
