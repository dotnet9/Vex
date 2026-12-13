namespace CodeWF.Avalonia.Markdown;

public sealed record MarkdownSocialCopyProfile(
	string TargetName,
	MarkdownSocialCopyFormat Format)
{
	public bool AppendSuffix { get; init; }

	public string SuffixContainerId { get; init; } = "vex-suffix-juejin-container";

	public string SuffixContainerClass { get; init; } = "vex-suffix-juejin-container";

	public string SuffixLinkText { get; init; } = "codewf.com";

	public string SuffixLinkUrl { get; init; } = "https://codewf.com";
}
