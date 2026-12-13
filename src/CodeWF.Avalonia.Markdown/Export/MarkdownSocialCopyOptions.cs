namespace CodeWF.Avalonia.Markdown;

public sealed record MarkdownSocialCopyOptions
{
    public MarkdownSyntaxOptions? SyntaxOptions { get; init; }
	public string? Language { get; init; }

	public string? Title { get; init; }

	public bool IncludeFragmentMarkers { get; init; } = true;

	public string? ToolName { get; init; }

	public string? SuffixFormat { get; init; }

	public string Website { get; init; } = "https://codewf.com";

		public bool AllowRawHtml { get; init; }

		public bool LinkToFootnote { get; init; }

		public string FootnoteSectionTitle { get; init; } = "参考链接";

		public bool MermaidToImage { get; init; }

		public bool MathToImage { get; init; }
}
