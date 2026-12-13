using System.Text;

namespace CodeWF.Avalonia.Markdown.Streaming;

public enum SnapshotLineFate
{
		Unchanged,
		Shifted,
		Replaced,
		Deleted,
		Inserted,
}

public readonly record struct SnapshotLineEdit(
	SnapshotLineFate Fate,
	int OldStartLine,
	int OldLineCount,
	int NewStartLine,
	int NewLineCount);

public sealed class MarkdownSnapshotEdit
{
		private const int LcsCellBudget = 250_000;

	private readonly int[] _oldLineStarts;
	private readonly int[] _newLineStarts;
	private readonly int[] _oldToNewLine;

	private MarkdownSnapshotEdit(
		int[] oldLineStarts,
		int[] newLineStarts,
		int[] oldToNewLine,
		IReadOnlyList<SnapshotLineEdit> edits,
		int commonPrefixLines,
		int commonSuffixLines)
	{
		_oldLineStarts = oldLineStarts;
		_newLineStarts = newLineStarts;
		_oldToNewLine = oldToNewLine;
		Edits = edits;
		CommonPrefixLines = commonPrefixLines;
		CommonSuffixLines = commonSuffixLines;
	}

		public IReadOnlyList<SnapshotLineEdit> Edits { get; }

		public int CommonPrefixLines { get; }

		public int CommonSuffixLines { get; }

		public bool IsIdentity => Edits.Count == 0;

		public IReadOnlyList<int> OldLineToNewLine => _oldToNewLine;

		public int OldLineCount => _oldToNewLine.Length;

		public static MarkdownSnapshotEdit Compare(string? oldText, string? newText)
	{
		oldText ??= string.Empty;
		newText ??= string.Empty;

		var oldLines = SplitLines(oldText, out var oldLineStarts);
		var newLines = SplitLines(newText, out var newLineStarts);

		
		var prefix = 0;
		while (prefix < oldLines.Length && prefix < newLines.Length
			&& string.Equals(oldLines[prefix], newLines[prefix], StringComparison.Ordinal))
		{
			prefix++;
		}

		
		var suffix = 0;
		while (suffix < oldLines.Length - prefix && suffix < newLines.Length - prefix
			&& string.Equals(oldLines[oldLines.Length - 1 - suffix], newLines[newLines.Length - 1 - suffix], StringComparison.Ordinal))
		{
			suffix++;
		}

		var oldMiddle = oldLines.Length - prefix - suffix;
		var newMiddle = newLines.Length - prefix - suffix;
		var map = new int[oldLines.Length];
		Array.Fill(map, -1);

		for (var i = 0; i < prefix; i++)
		{
			map[i] = i;
		}

		for (var i = 0; i < suffix; i++)
		{
			map[oldLines.Length - 1 - i] = newLines.Length - 1 - i;
		}

		
		var pairedOld = new bool[Math.Max(0, oldMiddle)];
		var pairedNew = new bool[Math.Max(0, newMiddle)];
		if (oldMiddle > 0 && newMiddle > 0)
		{
			if ((long)oldMiddle * newMiddle <= LcsCellBudget)
			{
				LcsPair(oldLines, prefix, oldMiddle, newLines, prefix, newMiddle, pairedOld, pairedNew, map);
			}
			else
			{
				
				for (var i = 0; i < oldMiddle && i < newMiddle; i++)
				{
					if (string.Equals(oldLines[prefix + i], newLines[prefix + i], StringComparison.Ordinal))
					{
						pairedOld[i] = pairedNew[i] = true;
						map[prefix + i] = prefix + i;
					}
				}
			}
		}

		var edits = BuildEdits(prefix, oldMiddle, newMiddle, pairedOld, pairedNew);
		return new MarkdownSnapshotEdit(oldLineStarts, newLineStarts, map, edits, prefix, suffix);
	}

		public SnapshotLineFate FateOf(int oldLine)
	{
		if (oldLine < 0 || oldLine >= _oldToNewLine.Length)
		{
			throw new ArgumentOutOfRangeException(nameof(oldLine));
		}

		var newLine = _oldToNewLine[oldLine];
		if (newLine >= 0)
		{
			return newLine == oldLine ? SnapshotLineFate.Unchanged : SnapshotLineFate.Shifted;
		}

		foreach (var edit in Edits)
		{
			if (edit.Fate == SnapshotLineFate.Replaced
				&& oldLine >= edit.OldStartLine && oldLine < edit.OldStartLine + edit.OldLineCount)
			{
				return SnapshotLineFate.Replaced;
			}
		}

		return SnapshotLineFate.Deleted;
	}

		public int? MapOffset(int oldOffset)
	{
		if (oldOffset < 0 || _oldLineStarts.Length == 0)
		{
			return null;
		}

		var line = Array.BinarySearch(_oldLineStarts, oldOffset);
		if (line < 0)
		{
			line = ~line - 1;
		}

		if (line < 0 || line >= _oldToNewLine.Length)
		{
			return null;
		}

		var newLine = _oldToNewLine[line];
		if (newLine < 0)
		{
			return null;
		}

		var relative = oldOffset - _oldLineStarts[line];
		return _newLineStarts[newLine] + relative;
	}

		private static string[] SplitLines(string text, out int[] lineStarts)
	{
		var lines = text.Length == 0 ? [string.Empty] : text.Split('\n');
		var starts = new int[lines.Length];
		var offset = 0;
		for (var i = 0; i < lines.Length; i++)
		{
			starts[i] = offset;
			
			offset += lines[i].Length + 1;
		}

		lineStarts = starts;
		return lines;
	}

		private static void LcsPair(
		string[] oldLines, int oldStart, int oldCount,
		string[] newLines, int newStart, int newCount,
		bool[] pairedOld, bool[] pairedNew, int[] map)
	{
		var width = newCount + 1;
		var table = new int[(oldCount + 1) * width];
		for (var i = oldCount - 1; i >= 0; i--)
		{
			for (var j = newCount - 1; j >= 0; j--)
			{
				table[i * width + j] = string.Equals(oldLines[oldStart + i], newLines[newStart + j], StringComparison.Ordinal)
					? table[(i + 1) * width + j + 1] + 1
					: Math.Max(table[(i + 1) * width + j], table[i * width + j + 1]);
			}
		}

		var x = 0;
		var y = 0;
		while (x < oldCount && y < newCount)
		{
			if (string.Equals(oldLines[oldStart + x], newLines[newStart + y], StringComparison.Ordinal))
			{
				pairedOld[x] = true;
				pairedNew[y] = true;
				map[oldStart + x] = newStart + y;
				x++;
				y++;
			}
			else if (table[(x + 1) * width + y] >= table[x * width + y + 1])
			{
				x++;
			}
			else
			{
				y++;
			}
		}
	}

		private static IReadOnlyList<SnapshotLineEdit> BuildEdits(
		int prefix, int oldMiddle, int newMiddle,
		bool[] pairedOld, bool[] pairedNew)
	{
		var edits = new List<SnapshotLineEdit>();
		var x = 0;
		var y = 0;
		while (x < oldMiddle || y < newMiddle)
		{
			if (x < oldMiddle && y < newMiddle && pairedOld[x] && pairedNew[y])
			{
				x++;
				y++;
				continue;
			}

			var startOld = x;
			var startNew = y;
			while (x < oldMiddle && !pairedOld[x])
			{
				x++;
			}

			while (y < newMiddle && !pairedNew[y])
			{
				y++;
			}

			var oldCount = x - startOld;
			var newCount = y - startNew;
			var fate = oldCount == 0 ? SnapshotLineFate.Inserted
				: newCount == 0 ? SnapshotLineFate.Deleted
				: SnapshotLineFate.Replaced;
			edits.Add(new SnapshotLineEdit(fate, prefix + startOld, oldCount, prefix + startNew, newCount));
		}

		return edits;
	}

		public override string ToString()
	{
		if (Edits.Count == 0)
		{
			return $"identity(prefix={CommonPrefixLines}, suffix={CommonSuffixLines})";
		}

		var builder = new StringBuilder();
		foreach (var edit in Edits)
		{
			if (builder.Length > 0)
			{
				builder.Append("; ");
			}

			builder.Append($"{edit.Fate} old={edit.OldStartLine}+{edit.OldLineCount} new={edit.NewStartLine}+{edit.NewLineCount}");
		}

		return builder.ToString();
	}
}
