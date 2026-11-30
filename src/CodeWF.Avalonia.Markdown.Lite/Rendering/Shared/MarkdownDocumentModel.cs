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

/// <summary>
/// 文档级引用反向索引（标签 → 使用块 key），供块级 diff 做「定义变化 → 只刷新受影响块」
/// 的定向失效；参照 TKCode.Arc StreamMark 的 ReferenceRegistry（标签→依赖块 key 反向索引，
/// 迟到定义只定向重建受影响块）。块 key = SourceSpan.Start（与 Viewer._blockStates 块键同约定）。
/// 流式端模型暂不构建（ReferenceIndex 为 null 时 diff 走旧的全局哈希保守口径）。
/// </summary>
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
