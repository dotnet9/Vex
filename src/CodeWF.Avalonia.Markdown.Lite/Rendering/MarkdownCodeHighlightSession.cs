using CodeWF.Avalonia.Markdown.Shared.Rendering;
namespace CodeWF.Avalonia.Markdown.Rendering;

public sealed class MarkdownCodeHighlightSession
{
		public delegate object? TokenizeLineHandler(string line, object? startState, out object? endState);

	private sealed record LineEntry(string Text, object Tokens, object? EndState);

	private readonly List<LineEntry> _entries = [];

		public object? Tag { get; set; }

		public int CachedLineCount => _entries.Count;

		public IReadOnlyList<object> Update(string code, TokenizeLineHandler tokenizeLine)
	{
		ArgumentNullException.ThrowIfNull(code);
		ArgumentNullException.ThrowIfNull(tokenizeLine);

		var lines = code.Replace("\r\n", "\n").Split('\n');
		var result = new object[lines.Length];

		
		
		
		
		if (CrossSwitchCache.TryGet((Tag, code), out var seeded))
		{
			_entries.Clear();
			_entries.AddRange(seeded);
			for (var i = 0; i < seeded.Count; i++)
			{
				result[i] = seeded[i].Tokens;
			}
			return result;
		}

		var reuseCount = 0;
		var limit = Math.Min(_entries.Count, lines.Length);
		while (reuseCount < limit && _entries[reuseCount].Text == lines[reuseCount])
		{
			reuseCount++;
		}

		for (var i = 0; i < reuseCount; i++)
		{
			result[i] = _entries[i].Tokens;
		}

		if (_entries.Count > reuseCount)
		{
			_entries.RemoveRange(reuseCount, _entries.Count - reuseCount);
		}

		
		var startState = reuseCount > 0 ? _entries[reuseCount - 1].EndState : null;
		for (var i = reuseCount; i < lines.Length; i++)
		{
			var tokens = tokenizeLine(lines[i], startState, out var endState)
				?? throw new InvalidOperationException(MarkdownLocalization.GetResource(MarkdownL.HighlightNullTokens));
			startState = endState;
			_entries.Add(new LineEntry(lines[i], tokens, endState));
			result[i] = tokens;
		}

		
		CrossSwitchCache.Set((Tag, code), _entries.ToArray());

		return result;
	}

		private static readonly BlockResultCache<(object? Tag, string Code), IReadOnlyList<LineEntry>> CrossSwitchCache = new(CrossSwitchCacheCapacity);

	private const int CrossSwitchCacheCapacity = 64;

		public static int CrossSwitchCacheCount => CrossSwitchCache.Count;

		public void Reset() => _entries.Clear();
}
