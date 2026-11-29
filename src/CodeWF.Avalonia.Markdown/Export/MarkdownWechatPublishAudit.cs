using System.Text.RegularExpressions;

using Markdig;
using Markdig.Syntax;
using Markdig.Syntax.Inlines;

namespace CodeWF.Avalonia.Markdown;

public enum MarkdownWechatAuditSeverity
{
	/// <summary>纯信息行（不构成发布障碍）。</summary>
	Info,

	/// <summary>公众号环境不支持的元素，建议先转换或确认。</summary>
	Warning
}

public enum MarkdownWechatAuditCode
{
	/// <summary>正文外链：公众号正文里不可点击。</summary>
	ExternalLinks,

	/// <summary>远程图片：非微信白名单域名可能被清理，本地图会自动内联为 data URI。</summary>
	RemoteImages,

	/// <summary>mermaid 块：公众号不渲染，建议先导出为图片。</summary>
	MermaidBlocks,

	/// <summary>数学公式块：公众号不渲染，建议先转图片或文字。</summary>
	MathBlocks,

	/// <summary>原始 HTML 块：默认被转义为纯文本展示。</summary>
	HtmlBlocks,

	/// <summary>字数与预计阅读时长（信息行）。</summary>
	WordCount
}

/// <summary>单项审计结论：类别 + 严重度 + 计数。文案由宿主按 <see cref="Code"/> 本地化。</summary>
public sealed record MarkdownWechatAuditIssue(
	MarkdownWechatAuditSeverity Severity,
	MarkdownWechatAuditCode Code,
	int Count);

/// <summary>公众号发布审计结果：各元素的原始计数 + 非零项的问题清单。</summary>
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

/// <summary>
/// 公众号发布前审计：统计公众号环境不友好或不可渲染的元素（外链、远程图、
/// mermaid、公式、原始 HTML），并按中文口径估字数与阅读时长（CJK 每字计 1、
/// 连续拉丁/数字串计 1，每分钟 400 字）。只做统计与分级，不做转换——
/// 转换由 <see cref="MarkdownSocialCopyRenderer"/> 的 <c>LinkToFootnote</c> 等选项承担。
/// </summary>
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

		// 数学块与字数按文本口径统计（先剥掉围栏代码，避免代码示例里的 $$ 误报）。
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
