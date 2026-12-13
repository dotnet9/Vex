namespace CodeWF.Avalonia.Markdown.Shared.Rendering;

public static class MarkdownOutlineNumbering
{
		public static IReadOnlyList<MarkdownOutlineItem> WithNumbers(this IReadOnlyList<MarkdownOutlineItem> items)
	{
		if (items.Count == 0)
		{
			return items;
		}

		var counters = new int[6];
		var results = new List<MarkdownOutlineItem>(items.Count);
		foreach (var item in items)
		{
			var level = Math.Clamp(item.Level, 1, 6);
			counters[level - 1]++;
			Array.Clear(counters, level, 6 - level);
			results.Add(item with { Number = string.Join('.', counters.Take(level)) });
		}

		return results;
	}
}
