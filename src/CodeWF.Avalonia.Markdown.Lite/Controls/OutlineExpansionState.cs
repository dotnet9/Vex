using System.ComponentModel;

namespace CodeWF.Avalonia.Markdown.Controls;

public static class OutlineExpansionState
{
	public static string PathKey(string path)
	{
		var full = Path.GetFullPath(path).TrimEnd(Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar);
		return OperatingSystem.IsWindows() ? full.ToUpperInvariant() : full;
	}

	public static HashSet<string> Read(string? value) => new(
		(value ?? string.Empty).Split('\n', StringSplitOptions.RemoveEmptyEntries), StringComparer.Ordinal);

	public static string Encode(string key) => Uri.EscapeDataString(key);

	public static string Set(string? value, string key, bool collapsed)
	{
		var entries = Read(value);
		if (collapsed) entries.Add(key); else entries.Remove(key);
		return string.Join('\n', entries.Order(StringComparer.Ordinal));
	}
}

public static class OutlineExpansionKey
{
	public static IReadOnlyDictionary<OutlineRow, string> Build(
		IReadOnlyList<OutlineRow> rows, string documentKey)
	{
		var keys = new Dictionary<OutlineRow, string>();
		var ancestors = new Stack<OutlineRow>();
		var occurrences = new Dictionary<string, int>(StringComparer.Ordinal);
		foreach (var row in rows)
		{
			while (ancestors.Count > 0 && ancestors.Peek().Level >= row.Level) ancestors.Pop();
			var parentKey = ancestors.Count > 0 ? keys[ancestors.Peek()] : documentKey;
			var key = parentKey + "/" + row.Level + ":" + OutlineExpansionState.Encode(row.Title);
			occurrences.TryGetValue(key, out var occurrence);
			occurrences[key] = occurrence + 1;
			keys[row] = key + ":" + occurrence;
			ancestors.Push(row);
		}

		return keys;
	}

		public static IReadOnlyList<string> BuildSequence(IEnumerable<(int Level, string Title)> items, string documentKey)
	{
		var keys = new List<string>();
		var ancestors = new Stack<int>(); 
		var ancestorsKeys = new Stack<string>();
		var occurrences = new Dictionary<string, int>(StringComparer.Ordinal);
		foreach (var (level, title) in items)
		{
			while (ancestors.Count > 0 && ancestors.Peek() >= level)
			{
				ancestors.Pop();
				ancestorsKeys.Pop();
			}

			var parentKey = ancestorsKeys.Count > 0 ? ancestorsKeys.Peek() : documentKey;
			var key = parentKey + "/" + level + ":" + OutlineExpansionState.Encode(title);
			occurrences.TryGetValue(key, out var occurrence);
			occurrences[key] = occurrence + 1;
			var final = key + ":" + occurrence;
			keys.Add(final);
			ancestors.Push(level);
			ancestorsKeys.Push(final);
		}

		return keys;
	}
}
