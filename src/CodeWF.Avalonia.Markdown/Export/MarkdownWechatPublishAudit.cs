using System.Text.RegularExpressions;

using Markdig;
using Markdig.Syntax;
using Markdig.Syntax.Inlines;

namespace CodeWF.Avalonia.Markdown;

public enum MarkdownWechatAuditSeverity
{
		Info,

		Warning
}

public enum MarkdownWechatAuditCode
{
		ExternalLinks,

		RemoteImages,

		MermaidBlocks,

		MathBlocks,

		HtmlBlocks,

		WordCount
}

public sealed record MarkdownWechatAuditIssue(
	MarkdownWechatAuditSeverity Severity,
	MarkdownWechatAuditCode Code,
	int Count);

public sealed record MarkdownWechatAuditReport(
	int ExternalLinks,
	int AnchorLinks,
	int RemoteImages,
	int LocalImages,
	int MermaidBlocks,
	int MathBlocks,
	int HtmlBlocks,
	int WordCount,
	int ReadingMinutes,
	IReadOnlyList<MarkdownWechatAuditIssue> Issues);

public static partial class MarkdownWechatPublishAudit
{
	public const int ReadingWordsPerMinute = 400;

	[GeneratedRegex("```[\\s\\S]*?```|~~~[\\s\\S]*?~~~")]
	private static partial Regex FencePattern();

	[GeneratedRegex("\\$\\$[\\s\\S]+?\\$\\$")]
	private static partial Regex MathBlockPattern();

	[GeneratedRegex("!\\[[^\\]\\n]*\\]\\([^)\\n]*\\)")]
	private static partial Regex ImagePattern();

	[GeneratedRegex("<[^>]+\\s*/?>")]
	private static partial Regex HtmlTagPattern();

	[GeneratedRegex("[\\u4e00-\\u9fff\\u3040-\\u30ff\\uac00-\\ud7af]")]
	private static partial Regex CjkPattern();

	[GeneratedRegex("[A-Za-z0-9][A-Za-z0-9'_\\-]*")]
	private static partial Regex LatinWordPattern();

	public static MarkdownWechatAuditReport Analyze(string markdown, MarkdownPipeline? pipeline = null)
	{
		ArgumentNullException.ThrowIfNull(markdown);

		var document = Markdig.Markdown.Parse(markdown, pipeline ?? new MarkdownPipelineBuilder().UseAdvancedExtensions().Build());
		var externalLinks = 0;
		var anchorLinks = 0;
		var remoteImages = 0;
		var localImages = 0;
		foreach (var inline in document.Descendants<LinkInline>())
		{
			if (string.IsNullOrWhiteSpace(inline.Url))
			{
				continue;
			}

			var isRemote = Uri.TryCreate(inline.Url.Trim(), UriKind.Absolute, out var uri) && uri.Scheme is "http" or "https";
			if (inline.IsImage)
			{
				if (isRemote) remoteImages += 1;
				else if (!inline.Url.StartsWith("data:", StringComparison.OrdinalIgnoreCase)) localImages += 1;
				continue;
			}

			if (isRemote) externalLinks += 1;
			else anchorLinks += 1;
		}

		var mermaidBlocks = document.Descendants<FencedCodeBlock>()
			.Count(fenced => string.Equals(fenced.Info?.Trim(), "mermaid", StringComparison.OrdinalIgnoreCase));
		var htmlBlocks = document.Descendants<HtmlBlock>().Count();

		
		var fencedFree = FencePattern().Replace(markdown, string.Empty);
		var mathBlocks = MathBlockPattern().Matches(fencedFree).Count;
		var prose = HtmlTagPattern().Replace(ImagePattern().Replace(fencedFree, string.Empty), string.Empty);
		var wordCount = CjkPattern().Matches(prose).Count + LatinWordPattern().Matches(prose).Count;
		var readingMinutes = wordCount == 0 ? 0 : Math.Max(1, (int)Math.Ceiling(wordCount / (double)ReadingWordsPerMinute));

		var issues = new List<MarkdownWechatAuditIssue>();
		if (externalLinks > 0) issues.Add(new(MarkdownWechatAuditSeverity.Warning, MarkdownWechatAuditCode.ExternalLinks, externalLinks));
		if (remoteImages > 0) issues.Add(new(MarkdownWechatAuditSeverity.Warning, MarkdownWechatAuditCode.RemoteImages, remoteImages));
		if (mermaidBlocks > 0) issues.Add(new(MarkdownWechatAuditSeverity.Warning, MarkdownWechatAuditCode.MermaidBlocks, mermaidBlocks));
		if (mathBlocks > 0) issues.Add(new(MarkdownWechatAuditSeverity.Warning, MarkdownWechatAuditCode.MathBlocks, mathBlocks));
		if (htmlBlocks > 0) issues.Add(new(MarkdownWechatAuditSeverity.Warning, MarkdownWechatAuditCode.HtmlBlocks, htmlBlocks));
		if (wordCount > 0) issues.Add(new(MarkdownWechatAuditSeverity.Info, MarkdownWechatAuditCode.WordCount, wordCount));

		return new MarkdownWechatAuditReport(
			externalLinks, anchorLinks, remoteImages, localImages,
			mermaidBlocks, mathBlocks, htmlBlocks, wordCount, readingMinutes,
			issues);
	}
}
