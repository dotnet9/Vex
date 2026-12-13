using Markdig.Syntax;

namespace CodeWF.Avalonia.Markdown.Shared.Rendering;

public readonly record struct MarkdownTextSpan(int Start, int End)
{
	public int Length => Math.Max(0, End - Start);

	public static MarkdownTextSpan Empty { get; } = new(0, 0);
}

public sealed record MarkdownDocumentBlock(
	Block SyntaxBlock,
	MarkdownTextSpan SourceSpan,
	MarkdownTextSpan PlainTextSpan,
	MarkdownBlockKind Kind,
	MarkdownDependencyFlags DependencyFlags,
	ulong ContentHash,
	string PlainText,
	string SourceText,
	bool IsHeavy = false,
	IReadOnlyList<string>? UsedFootnoteLabels = null,
	IReadOnlyList<string>? UsedLinkRefLabels = null,
	IReadOnlyList<string>? DefinedLabels = null)
{
	public bool HasGlobalDependency => (DependencyFlags & MarkdownDependencyFlags.Global) != 0;
}

public sealed record MarkdownReferenceIndex(
	IReadOnlyDictionary<string, IReadOnlyList<int>> FootnoteUsers,
	IReadOnlyDictionary<string, IReadOnlyList<int>> LinkRefUsers,
	IReadOnlyDictionary<string, ulong> LinkReferenceDefinitions,
	ulong HeadingSignature,
	ulong FootnoteOrderSignature)
{
	public static MarkdownReferenceIndex Empty { get; } = new(
		new Dictionary<string, IReadOnlyList<int>>(),
		new Dictionary<string, IReadOnlyList<int>>(),
		new Dictionary<string, ulong>(),
		0,
		0);
}

public sealed record MarkdownDocumentModel(
	string Source,
	IReadOnlyList<MarkdownDocumentBlock> Blocks,
	string PlainText,
	MarkdownDependencyFlags DependencyFlags,
	MarkdownReferenceIndex? ReferenceIndex = null)
{
	public static MarkdownDocumentModel Empty { get; } = new(string.Empty, [], string.Empty, MarkdownDependencyFlags.None);
}
