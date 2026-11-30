namespace CodeWF.Avalonia.Markdown.Shared.Rendering;

public readonly record struct MarkdownRenderDiff(
	bool RequiresFullRender,
	int ReplaceStartIndex,
	int ReplaceEndIndex,
	int NewStartIndex,
	int NewEndIndex,
	IReadOnlyList<int>? ExtraInvalidatedKeys = null)
{
	public int OldRemoveCount => Math.Max(0, ReplaceEndIndex - ReplaceStartIndex);
	public int NewInsertCount => Math.Max(0, NewEndIndex - NewStartIndex);

	public IReadOnlyList<int> ExtraKeys => ExtraInvalidatedKeys ?? [];

	public static MarkdownRenderDiff Full { get; } = new(true, 0, 0, 0, 0);
	public static MarkdownRenderDiff NoChange { get; } = new(false, 0, 0, 0, 0);
}

public static class MarkdownDiffService
{
	private const int LargeDocumentThreshold = 4096;

	public static MarkdownRenderDiff Compare(MarkdownDocumentModel oldModel, MarkdownDocumentModel newModel)
	{
		if (ReferenceEquals(oldModel, newModel) || oldModel.Source == newModel.Source)
		{
			return MarkdownRenderDiff.NoChange;
		}

		if (oldModel.Blocks.Count == 0 || newModel.Blocks.Count == 0)
		{
			return MarkdownRenderDiff.Full;
		}

		if (ShouldFullRenderByTextChange(oldModel.Source, newModel.Source))
		{
			return MarkdownRenderDiff.Full;
		}

		if (HasGlobalDependencyRisk(oldModel, newModel, out var extraKeys))
		{
			return MarkdownRenderDiff.Full;
		}

		var prefix = 0;
		while (prefix < oldModel.Blocks.Count
			   && prefix < newModel.Blocks.Count
			   && CanReuse(oldModel.Blocks[prefix], newModel.Blocks[prefix]))
		{
			prefix++;
		}

		var oldSuffix = oldModel.Blocks.Count - 1;
		var newSuffix = newModel.Blocks.Count - 1;
		while (oldSuffix >= prefix
			   && newSuffix >= prefix
			   && CanReuse(oldModel.Blocks[oldSuffix], newModel.Blocks[newSuffix]))
		{
			oldSuffix--;
			newSuffix--;
		}

		var oldChangedCount = oldSuffix - prefix + 1;
		var newChangedCount = newSuffix - prefix + 1;
		if (oldChangedCount < 0 && newChangedCount < 0 && extraKeys.Count == 0)
		{
			return MarkdownRenderDiff.NoChange;
		}

		if (ShouldFullRenderByBlockChange(oldModel.Blocks.Count, newModel.Blocks.Count, oldChangedCount, newChangedCount))
		{
			return MarkdownRenderDiff.Full;
		}

		return new MarkdownRenderDiff(
			false,
			prefix,
			oldSuffix + 1,
			prefix,
			newSuffix + 1,
			DistinctExtras(extraKeys, prefix, oldSuffix + 1, newModel));
	}

	/// <summary>
	/// 叠加脏区间比较：变化集中在 <paramref name="dirtySpan"/> 内时，用窗口外块的
	/// 索引一致性（变化区间之外的文本逐字节相同，块索引与内容必然一致）证明可以
	/// 局部替换，避免长文一次局部编辑触发整篇全量渲染。
	/// 任一校验不通过（围栏块跨界、引用定义漂移、全局依赖变化等）返回 null，
	/// 由调用方降级到 <see cref="Compare"/> / 全量渲染。
	/// </summary>
	public static MarkdownRenderDiff? TryCompareWithinDirtySpan(
		MarkdownDocumentModel oldModel,
		MarkdownDocumentModel newModel,
		MarkdownTextSpan dirtySpan)
	{
		if (ReferenceEquals(oldModel, newModel) || oldModel.Source == newModel.Source)
		{
			return MarkdownRenderDiff.NoChange;
		}

		if (oldModel.Blocks.Count == 0 || newModel.Blocks.Count == 0 || dirtySpan.Length == 0)
		{
			return null;
		}

		if (HasGlobalDependencyRisk(oldModel, newModel, out var dirtyExtras) || dirtyExtras.Count > 0)
		{
			return null;
		}

		var oldWindowStart = FindFirstBlockIndexAtOrAfter(oldModel, dirtySpan.Start);
		var oldWindowEnd = FindFirstBlockIndexAfter(oldModel, dirtySpan.End);
		if (oldWindowStart > oldWindowEnd)
		{
			return null;
		}

		var prefix = 0;
		while (prefix < oldWindowStart
			   && prefix < oldModel.Blocks.Count
			   && prefix < newModel.Blocks.Count
			   && CanReuse(oldModel.Blocks[prefix], newModel.Blocks[prefix]))
		{
			prefix++;
		}

		if (prefix < oldWindowStart)
		{
			return null;
		}

		var requiredSuffix = oldModel.Blocks.Count - oldWindowEnd;
		var suffix = 0;
		var maxSuffix = Math.Min(oldModel.Blocks.Count, newModel.Blocks.Count) - prefix;
		while (suffix < maxSuffix - requiredSuffix
			   && CanReuse(
				   oldModel.Blocks[oldModel.Blocks.Count - suffix - 1],
				   newModel.Blocks[newModel.Blocks.Count - suffix - 1]))
		{
			suffix++;
		}

		// 窗口之后的旧块必须整体被后缀复用，否则说明变化影响到了窗口之外，降级全量。
		if (suffix != requiredSuffix)
		{
			return null;
		}

		// 块首行哈希校验：窗口两侧的邻接块首行必须一致，否则复用键不可信。
		if (prefix > 0
			&& newModel.Blocks.Count > prefix
			&& GetFirstLineHash(oldModel.Blocks[prefix - 1]) != GetFirstLineHash(newModel.Blocks[prefix - 1]))
		{
			return null;
		}

		if (requiredSuffix > 0
			&& newModel.Blocks.Count - requiredSuffix - 1 >= prefix
			&& GetFirstLineHash(oldModel.Blocks[oldModel.Blocks.Count - requiredSuffix])
			   != GetFirstLineHash(newModel.Blocks[newModel.Blocks.Count - requiredSuffix]))
		{
			return null;
		}

		var oldReplaceEnd = oldModel.Blocks.Count - suffix;
		var newReplaceEnd = newModel.Blocks.Count - suffix;
		if (oldReplaceEnd < prefix || newReplaceEnd < prefix)
		{
			return null;
		}

		if (oldReplaceEnd == prefix && newReplaceEnd == prefix)
		{
			return MarkdownRenderDiff.NoChange;
		}

		return new MarkdownRenderDiff(false, prefix, oldReplaceEnd, prefix, newReplaceEnd);
	}

	/// <summary>
	/// 块首行哈希：用于容忍纯插入场景下的块定位（首行未变即视为同一段落的锚点）。
	/// </summary>
	public static ulong GetFirstLineHash(MarkdownDocumentBlock block)
	{
		var source = block.SourceText;
		var length = source.Length;
		var lineEnd = source.IndexOf('\n');
		if (lineEnd >= 0)
		{
			length = lineEnd;
		}

		var hash = 14695981039346656037UL;
		for (var i = 0; i < length; i++)
		{
			hash = (hash ^ source[i]) * 1099511628211UL;
		}

		return hash;
	}

	public static bool CanReuse(MarkdownDocumentBlock oldBlock, MarkdownDocumentBlock newBlock)
	{
		// 流式快照的冻结块跨快照共享同一实例（规格 §2 对象共享），引用相同直接短路：
		// 未变更前缀的比较成本从 O(总块数) 次哈希比较降到 O(新增块数)。
		return ReferenceEquals(oldBlock, newBlock)
			   || (oldBlock.ContentHash == newBlock.ContentHash
				   && oldBlock.Kind == newBlock.Kind
				   && oldBlock.DependencyFlags == newBlock.DependencyFlags);
	}

	private static int FindFirstBlockIndexAtOrAfter(MarkdownDocumentModel model, int offset)
	{
		for (var i = 0; i < model.Blocks.Count; i++)
		{
			if (model.Blocks[i].SourceSpan.End >= offset)
			{
				return i;
			}
		}

		return model.Blocks.Count;
	}

	private static int FindFirstBlockIndexAfter(MarkdownDocumentModel model, int offset)
	{
		for (var i = 0; i < model.Blocks.Count; i++)
		{
			if (model.Blocks[i].SourceSpan.Start > offset)
			{
				return i;
			}
		}

		return model.Blocks.Count;
	}

	/// <summary>
	/// 全局依赖风险判定（参照 TKCode.Arc StreamMark ReferenceRegistry 的定向刷新思路）：
	/// 有反向索引时把「全局哈希不等→全量」细化为「定义差异→受影响块散点失效」——
	/// 标题集变化只刷新 TOC 块；脚注编号序漂移只刷新引用块与脚注组；链接引用定义
	/// 变化只刷新使用该 label 的块。受影响块占比超九成仍回退全量（散点不如整篇）。
	/// 无索引（流式端暂不构建）走旧全局哈希保守口径。
	/// </summary>
	private static bool HasGlobalDependencyRisk(
		MarkdownDocumentModel oldModel,
		MarkdownDocumentModel newModel,
		out IReadOnlyList<int> extraInvalidatedKeys)
	{
		if ((oldModel.DependencyFlags & MarkdownDependencyFlags.Global)
			!= (newModel.DependencyFlags & MarkdownDependencyFlags.Global))
		{
			extraInvalidatedKeys = [];
			return true;
		}

		if ((oldModel.DependencyFlags & MarkdownDependencyFlags.Global) == 0)
		{
			extraInvalidatedKeys = [];
			return false;
		}

		var oldIndex = oldModel.ReferenceIndex;
		var newIndex = newModel.ReferenceIndex;
		if (oldIndex is null || newIndex is null)
		{
			extraInvalidatedKeys = [];
			return CombineGlobalHash(oldModel) != CombineGlobalHash(newModel);
		}

		var extras = new List<int>();

		// 1) 标题集变化：TOC 块自身文本恒为「[TOC]」（主区间复用不换血），定向重渲染。
		if (oldIndex.HeadingSignature != newIndex.HeadingSignature)
		{
			for (var i = 0; i < newModel.Blocks.Count; i++)
			{
				if (newModel.Blocks[i].Kind == MarkdownBlockKind.Toc)
				{
					extras.Add(newModel.Blocks[i].SourceSpan.Start);
				}
			}
		}

		// 2) 链接引用定义变化（URL/标题/增删 label）：段落源码未变哈希不变会被复用，
		//    但解析产物（LinkInline.Url）已按新定义重解析——使用块定向刷新。
		//    （脚注无需同款散点：Markdig 的 FootnoteGroup Span 覆盖整篇文档，组块哈希
		//    =全文哈希，任何编辑都会把组块拽进主区间重建，脚注编号随之刷新——旧逻辑
		//    在脚注文档上因同一原因「永远全量」，此处已收敛为主区间替换。）
		foreach (var label in CollectChangedLabels(oldIndex.LinkReferenceDefinitions, newIndex.LinkReferenceDefinitions))
		{
			if (newIndex.LinkRefUsers.TryGetValue(label, out var users))
			{
				extras.AddRange(users);
			}
		}

		if (extras.Count > 0)
		{
			extras.Sort();
		}

		extraInvalidatedKeys = extras;

		// 占比保护：受影响块超过九成（且绝对数超过下限——小文档散点仍然便宜），散点不如整篇。
		return extras.Count > 8 && extras.Count > newModel.Blocks.Count * 9 / 10;
	}

	private static IReadOnlyList<int> DistinctExtras(IReadOnlyList<int> keys, int replaceStart, int replaceEnd, MarkdownDocumentModel newModel)
	{
		if (keys.Count == 0)
		{
			return [];
		}

		var seen = new HashSet<int>();
		var result = new List<int>(keys.Count);
		foreach (var key in keys)
		{
			if (!seen.Add(key))
			{
				continue;
			}

			// 主区间内的块已被替换覆盖，不重复列入散点。
			if (key >= 0 && IsKeyWithinReplacedRange(key, replaceStart, replaceEnd, newModel))
			{
				continue;
			}

			result.Add(key);
		}

		return result;
	}

	private static bool IsKeyWithinReplacedRange(int key, int replaceStart, int replaceEnd, MarkdownDocumentModel newModel)
	{
		for (var i = replaceStart; i < replaceEnd && i < newModel.Blocks.Count; i++)
		{
			if (newModel.Blocks[i].SourceSpan.Start == key)
			{
				return true;
			}
		}

		return false;
	}

	private static IEnumerable<string> CollectChangedLabels(
		IReadOnlyDictionary<string, ulong> oldDefinitions,
		IReadOnlyDictionary<string, ulong> newDefinitions)
	{
		foreach (var pair in oldDefinitions)
		{
			if (!newDefinitions.TryGetValue(pair.Key, out var hash) || hash != pair.Value)
			{
				yield return pair.Key;
			}
		}

		foreach (var label in newDefinitions.Keys)
		{
			if (!oldDefinitions.ContainsKey(label))
			{
				yield return label;
			}
		}
	}

	private static ulong CombineGlobalHash(MarkdownDocumentModel model)
	{
		var hash = 14695981039346656037UL;
		foreach (var block in model.Blocks.Where(block => block.HasGlobalDependency))
		{
			hash ^= block.ContentHash;
			hash *= 1099511628211UL;
		}

		return hash;
	}

	private static bool ShouldFullRenderByBlockChange(int oldCount, int newCount, int oldChangedCount, int newChangedCount)
	{
		var maxCount = Math.Max(oldCount, newCount);
		if (maxCount <= 0)
		{
			return true;
		}

		var changedCount = Math.Max(oldChangedCount, newChangedCount);
		return maxCount > 80 && changedCount > Math.Max(80, maxCount * 9 / 10);
	}

	private static bool ShouldFullRenderByTextChange(string oldText, string newText)
	{
		var change = CalculateTextChange(oldText, newText);
		var preservedLength = change.OldStart + oldText.Length - change.OldEnd;
		if (oldText.Length > 0 && preservedLength < oldText.Length / 2)
		{
			return true;
		}

		var newChangedLength = change.NewEnd - change.NewStart;
		return newText.Length > LargeDocumentThreshold
			   && newChangedLength > Math.Max(LargeDocumentThreshold, newText.Length * 9 / 10);
	}

	private static TextChange CalculateTextChange(string oldText, string newText)
	{
		var prefixLength = 0;
		var minLength = Math.Min(oldText.Length, newText.Length);
		while (prefixLength < minLength && oldText[prefixLength] == newText[prefixLength])
		{
			prefixLength++;
		}

		var suffixLength = 0;
		while (suffixLength < oldText.Length - prefixLength
			   && suffixLength < newText.Length - prefixLength
			   && oldText[oldText.Length - suffixLength - 1] == newText[newText.Length - suffixLength - 1])
		{
			suffixLength++;
		}

		return new TextChange(prefixLength, oldText.Length - suffixLength, prefixLength, newText.Length - suffixLength);
	}

	private readonly record struct TextChange(int OldStart, int OldEnd, int NewStart, int NewEnd);
}
