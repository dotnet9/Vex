using System.Globalization;
using System.Net;

using CodeWF.Toolkit.Lang;
using CodeWF.Avalonia.Markdown.Shared.Rendering;

namespace CodeWF.Avalonia.Markdown;

public sealed record MarkdownHtmlDocumentOptions
{
    public MarkdownSyntaxOptions? SyntaxOptions { get; init; }
		public string? Language { get; init; }

		public string? Title { get; init; }

		public bool IncludeFragmentMarkers { get; init; }

		public bool IncludeDocumentWrapper { get; init; } = true;

		public bool IncludeViewportMeta { get; init; } = true;

		public bool IsPrintFriendly { get; init; }

		public bool EmbedLocalImages { get; init; } = true;
}

public static class MarkdownHtmlExporter
{
	public static void Export(
		MarkdownExportDocument document,
		string savePath,
		MarkdownExportStyle? style = null,
		MarkdownHtmlDocumentOptions? options = null)
	{
		ArgumentException.ThrowIfNullOrWhiteSpace(savePath);

		var html = RenderDocument(document, style, options);
		File.WriteAllText(savePath, html, new System.Text.UTF8Encoding(false));
	}

	public static void ExportMarkdown(
		string markdown,
		string savePath,
		string? themeName = null,
		string? typographySize = null,
		MarkdownHtmlDocumentOptions? options = null)
	{
		Export(
			new MarkdownExportDocument(markdown),
			savePath,
			MarkdownExportStyle.Resolve(themeName, typographySize),
			options);
	}

	public static string RenderDocument(
		MarkdownExportDocument document,
		MarkdownExportStyle? style = null,
		MarkdownHtmlDocumentOptions? options = null)
	{
		ArgumentNullException.ThrowIfNull(document);

		var resolvedOptions = options ?? new MarkdownHtmlDocumentOptions();
		var resolvedStyle = style ?? MarkdownExportStyle.Resolve(null, null);
		var content = CreateContent(
			document,
			resolvedOptions with
			{
				IncludeFragmentMarkers = resolvedOptions.IncludeDocumentWrapper && resolvedOptions.IncludeFragmentMarkers
			},
			resolvedStyle);
		return resolvedOptions.IncludeDocumentWrapper
			? content.Html
			: ExtractFragment(content.Html);
	}

	public static string RenderBody(
		MarkdownExportDocument document,
		MarkdownExportStyle? style = null,
		MarkdownHtmlDocumentOptions? options = null)
	{
		ArgumentNullException.ThrowIfNull(document);

		var resolvedOptions = options ?? new MarkdownHtmlDocumentOptions();
		if (resolvedOptions.IncludeFragmentMarkers)
		{
			return CreateContent(
				document,
				resolvedOptions,
				style ?? MarkdownExportStyle.Resolve(null, null)).Html;
		}

		return RenderDocument(
			document,
			style,
			resolvedOptions with { IncludeDocumentWrapper = false, IncludeFragmentMarkers = false });
	}

		public static MarkdownHtmlCopyContent CreateContent(
		MarkdownExportDocument document,
		MarkdownHtmlDocumentOptions? options = null,
		MarkdownExportStyle? style = null,
		CopyKind target = CopyKind.Wechat)
	{
		ArgumentNullException.ThrowIfNull(document);

		var resolvedOptions = options ?? new MarkdownHtmlDocumentOptions();
		var resolvedStyle = style ?? MarkdownExportStyle.Resolve(null, null);
		var copyOptions = new MarkdownSocialCopyOptions
		{
            SyntaxOptions = resolvedOptions.SyntaxOptions,
			Title = resolvedOptions.Title,
			Language = ResolveLanguage(resolvedOptions.Language),
			IncludeFragmentMarkers = resolvedOptions.IncludeFragmentMarkers
		};
		var content = MarkdownHtmlClipboard.CreateHtmlCopyContent(
			document,
			target,
			resolvedStyle,
			copyOptions);
		if (!resolvedOptions.EmbedLocalImages)
		{
			content = new MarkdownHtmlCopyContent(
				content.Text,
				RemoveEmbeddedImageDataUris(content.Html));
		}

		return content;
	}

	private static string ResolveLanguage(string? language)
	{
		if (!string.IsNullOrWhiteSpace(language))
		{
			return language;
		}

		try
		{
			return I18nManager.Instance.Culture?.Name ?? CultureInfo.CurrentUICulture.Name;
		}
		catch (InvalidOperationException ex)
		{
		    CodeWF.Toolkit.Logging.Logger.Warn($"[MarkdownHtmlExporter] {ex}", ex);
			return CultureInfo.CurrentUICulture.Name;
		}
	}

	private static string ExtractFragment(string html)
	{
		var start = html.IndexOf(MarkdownHtmlClipboard.StartFragmentMarker, StringComparison.Ordinal);
		if (start >= 0)
		{
			start += MarkdownHtmlClipboard.StartFragmentMarker.Length;
			var end = html.IndexOf(MarkdownHtmlClipboard.EndFragmentMarker, start, StringComparison.Ordinal);
			return (end < 0 ? html[start..] : html[start..end]).Trim();
		}

		var bodyStart = html.IndexOf("<body", StringComparison.OrdinalIgnoreCase);
		var bodyTagEnd = bodyStart < 0 ? -1 : html.IndexOf('>', bodyStart);
		if (bodyTagEnd >= 0)
		{
			bodyStart = bodyTagEnd + 1;
			var bodyEnd = html.IndexOf("</body", bodyStart, StringComparison.OrdinalIgnoreCase);
			return (bodyEnd < 0 ? html[bodyStart..] : html[bodyStart..bodyEnd]).Trim();
		}

		return html.Trim();
	}

	private static string RemoveEmbeddedImageDataUris(string html)
	{
		const string Marker = "src=\"data:";
		var builder = new System.Text.StringBuilder(html.Length);
		var index = 0;
		while (index < html.Length)
		{
			var start = html.IndexOf(Marker, index, StringComparison.OrdinalIgnoreCase);
			if (start < 0)
			{
				builder.Append(html, index, html.Length - index);
				break;
			}

			var valueStart = start + Marker.Length;
			var end = html.IndexOf('"', valueStart);
			if (end < 0)
			{
				builder.Append(html, index, html.Length - index);
				break;
			}

			builder.Append(html, index, start - index);
			builder.Append("src=\"\"");
			index = end + 1;
		}

		return builder.ToString();
	}
}
