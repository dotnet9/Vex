using System.Text;

namespace CodeWF.Avalonia.Markdown.Streaming;

public sealed record MarkdownTailRemendResult(string RemendedText, MarkdownTailOffsetMap OffsetMap)
{
	public static MarkdownTailRemendResult Identity(string tail) =>
		new(tail, MarkdownTailOffsetMap.Identity(tail.Length));
}

public sealed class MarkdownTailOffsetMap
{
	private readonly record struct InsertionSpan(int OriginalPosition, int TempStart, int Length);

	private readonly List<InsertionSpan> _insertions;
	private readonly int _remainedLength;
	private readonly int _originalLength;

	private MarkdownTailOffsetMap(List<InsertionSpan> insertions, int remainedLength, int originalLength)
	{
		_insertions = insertions;
		_remainedLength = remainedLength;
		_originalLength = originalLength;
	}

	public static MarkdownTailOffsetMap Identity(int length) =>
		new([], length, length);

		public int OriginalLength => _originalLength;

		public int MapTempToOriginal(int temp)
	{
		var original = temp;
		foreach (var insertion in _insertions)
		{
			if (original >= insertion.TempStart + insertion.Length)
			{
				original -= insertion.Length;
			}
			else
			{
				break;
			}
		}

		return Math.Min(original, _remainedLength);
	}

		public bool IsSpanClean(int tempStart, int tempEnd)
	{
		if (tempEnd > _remainedLength)
		{
			return false;
		}

		foreach (var insertion in _insertions)
		{
			if (insertion.TempStart < tempEnd && insertion.TempStart + insertion.Length > tempStart)
			{
				return false;
			}
		}

		return true;
	}

	internal static MarkdownTailOffsetMap Build(
		int remainedLength,
		int originalLength,
		IReadOnlyList<(int OriginalPosition, string Text)> insertions)
	{
		var spans = new List<InsertionSpan>(insertions.Count);
		var temp = 0;
		var original = 0;
		foreach (var (position, text) in insertions)
		{
			temp += position - original;
			original = position;
			spans.Add(new InsertionSpan(position, temp, text.Length));
			temp += text.Length;
		}

		return new MarkdownTailOffsetMap(spans, remainedLength, originalLength);
	}
}

public static class MarkdownTailRemender
{
		public const string PendingLinkUri = "codewf-md:pending";

		public static MarkdownTailRemendResult Apply(string tail)
	{
		ArgumentNullException.ThrowIfNull(tail);
		if (tail.Length == 0)
		{
			return MarkdownTailRemendResult.Identity(tail);
		}

		
		var insertions = new List<(int Position, string Text)>();
		string remained;
		if (TryMatchFenceState(tail, out var fenceChar, out var fenceLength))
		{
			remained = tail;
			insertions.Add((tail.Length, "\n" + new string(fenceChar, Math.Max(3, fenceLength))));
		}
		else
		{
			
			remained = TryStripHalfHtmlTag(tail, out var stripPosition) ? tail[..stripPosition] : tail;

			
			if (HasUnclosedLinkParenthesis(remained))
			{
				insertions.Add((remained.Length, ")"));
			}
			else if (HasUnclosedBracket(remained))
			{
				insertions.Add((remained.Length, "](" + PendingLinkUri + ")"));
			}

			
			if (CountOccurrences(remained, "**") % 2 == 1)
			{
				insertions.Add((remained.Length, "**"));
			}

			if (CountOccurrences(remained, "__") % 2 == 1)
			{
				insertions.Add((remained.Length, "__"));
			}

			if ((CountCharacter(remained, '*') - 2 * CountOccurrences(remained, "**")) % 2 == 1)
			{
				insertions.Add((remained.Length, "*"));
			}

			
			if (CountCharacter(remained, '`') % 2 == 1)
			{
				insertions.Add((remained.Length, "`"));
			}

			
			if (CountOccurrences(remained, "~~") % 2 == 1)
			{
				insertions.Add((remained.Length, "~~"));
			}

			
			if (CountOccurrences(remained, "$$") % 2 == 1)
			{
				insertions.Add((remained.Length, "\n$$"));
			}

			
			
			
			if (EndsWithIncompleteSetextUnderline(remained))
			{
				insertions.Add((remained.Length, "\u200B"));
			}
		}

		if (insertions.Count == 0)
		{
			return new MarkdownTailRemendResult(remained, MarkdownTailOffsetMap.Build(remained.Length, tail.Length, []));
		}

		var builder = new StringBuilder(remained.Length + 16);
		var cursor = 0;
		foreach (var (position, text) in insertions)
		{
			builder.Append(remained, cursor, position - cursor);
			builder.Append(text);
			cursor = position;
		}

		builder.Append(remained, cursor, remained.Length - cursor);

		return new MarkdownTailRemendResult(
			builder.ToString(),
			MarkdownTailOffsetMap.Build(remained.Length, tail.Length, insertions));
	}

		private static bool EndsWithIncompleteSetextUnderline(string text)
	{
		var lastNewline = text.LastIndexOf('\n');
		var lastLine = lastNewline < 0 ? text : text[(lastNewline + 1)..];
		var trimmed = lastLine.Trim(' ', '\t');
		if (trimmed is not ("=" or "==" or "-" or "--"))
		{
			return false;
		}

		
		var scanEnd = lastNewline;
		while (scanEnd > 0)
		{
			var lineStart = text.LastIndexOf('\n', scanEnd - 1);
			lineStart = lineStart < 0 ? 0 : lineStart + 1;
			if (text[lineStart..scanEnd].Trim(' ', '\t').Length > 0)
			{
				return true;
			}

			scanEnd = lineStart - 1;
		}

		return false;
	}

		private static bool TryStripHalfHtmlTag(string tail, out int stripPosition)
	{
		stripPosition = -1;
		var lastNewline = tail.LastIndexOf('\n');
		var scanStart = lastNewline < 0 ? 0 : lastNewline + 1;
		var open = tail.LastIndexOf('<', tail.Length - 1, tail.Length - scanStart);
		if (open < scanStart || open + 1 >= tail.Length)
		{
			return false;
		}

		var next = tail[open + 1];
		if (next is not ('/' or '!' or '?') && !char.IsAsciiLetter(next))
		{
			return false;
		}

		
		if (tail.IndexOf('>', open) >= 0)
		{
			return false;
		}

		stripPosition = open;
		return true;
	}

		private static bool TryMatchFenceState(string text, out char fenceChar, out int fenceLength)
	{
		fenceChar = default;
		fenceLength = 0;
		var inFence = false;
		var offset = 0;
		while (offset <= text.Length)
		{
			var newline = text.IndexOf('\n', offset);
			var end = newline < 0 ? text.Length : newline + 1;
			var line = text[offset..end];
			if (inFence)
			{
				if (IsFenceClose(line, fenceChar, fenceLength))
				{
					inFence = false;
				}
			}
			else if (CountIndent(line, out var rest) <= 3 && TryMatchFenceOpen(rest, out fenceChar, out fenceLength))
			{
				inFence = true;
			}

			if (newline < 0)
			{
				break;
			}

			offset = end;
		}

		return inFence;
	}

	private static bool HasUnclosedLinkParenthesis(string text)
	{
		var paren = text.LastIndexOf("](", StringComparison.Ordinal);
		return paren >= 0 && text.IndexOf(')', paren + 2) < 0;
	}

	private static bool HasUnclosedBracket(string text)
	{
		var bracket = text.LastIndexOf('[');
		return bracket >= 0 && text.IndexOf(']', bracket + 1) < 0;
	}

	private static int CountOccurrences(string text, string token)
	{
		var count = 0;
		var offset = 0;
		while ((offset = text.IndexOf(token, offset, StringComparison.Ordinal)) >= 0)
		{
			count++;
			offset += token.Length;
		}

		return count;
	}

	private static int CountCharacter(string text, char value)
	{
		var count = 0;
		foreach (var c in text)
		{
			if (c == value)
			{
				count++;
			}
		}

		return count;
	}

	private static int CountIndent(string line, out string rest)
	{
		var indent = 0;
		var index = 0;
		while (index < line.Length)
		{
			var c = line[index];
			if (c == ' ')
			{
				indent++;
				index++;
			}
			else if (c == '\t')
			{
				indent += 4 - (indent % 4);
				index++;
			}
			else
			{
				break;
			}
		}

		rest = line[index..];
		return indent;
	}

	private static bool TryMatchFenceOpen(string trimmed, out char fenceChar, out int fenceLength)
	{
		fenceChar = default;
		fenceLength = 0;
		if (trimmed.Length < 3)
		{
			return false;
		}

		var candidate = trimmed[0];
		if (candidate is not ('`' or '~'))
		{
			return false;
		}

		var run = 1;
		while (run < trimmed.Length && trimmed[run] == candidate)
		{
			run++;
		}

		if (run < 3 || (candidate == '`' && trimmed[run..].Contains('`')))
		{
			return false;
		}

		fenceChar = candidate;
		fenceLength = run;
		return true;
	}

	private static bool IsFenceClose(string line, char fenceChar, int fenceLength)
	{
		var indent = CountIndent(line, out var rest);
		if (indent > 3)
		{
			return false;
		}

		var run = 0;
		while (run < rest.Length && rest[run] == fenceChar)
		{
			run++;
		}

		return run >= fenceLength && rest[run..].Trim().Length == 0;
	}
}
