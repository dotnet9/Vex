namespace CodeWF.Avalonia.Markdown;

/// <summary>
/// Options used when rendering Markdown for rich social-editor clipboard HTML.
/// </summary>
public sealed record MarkdownSocialCopyOptions
{
    public MarkdownSyntaxOptions? SyntaxOptions { get; init; }
	public string? Language { get; init; }

	public string? Title { get; init; }

	public bool IncludeFragmentMarkers { get; init; } = true;

	public string? ToolName { get; init; }

	public string? SuffixFormat { get; init; }

	public string Website { get; init; } = "https://codewf.com";

	/// <summary>
	/// Allows raw HTML blocks and inline tags to pass through to clipboard HTML.
	/// Keep disabled for untrusted Markdown.
	/// </summary>
	public bool AllowRawHtml { get; init; }

	/// <summary>
	/// 把正文外链（http/https）转成文末引用：锚点 [n] + 文末清单。
	/// 微信公众号正文外链不可点击（客户端剥除超链接），保留 &lt;a&gt; 只会损失
	/// 引用信息；知乎/掘金正文外链可点，无需开启。
	/// </summary>
	public bool LinkToFootnote { get; init; }

	/// <summary>文末引用清单的标题，仅在 <see cref="LinkToFootnote"/> 生效且存在外链时出现。</summary>
	public string FootnoteSectionTitle { get; init; } = "参考链接";
}
