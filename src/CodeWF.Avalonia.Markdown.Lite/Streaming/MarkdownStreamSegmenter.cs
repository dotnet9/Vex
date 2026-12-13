namespace CodeWF.Avalonia.Markdown.Streaming;

public sealed class MarkdownStreamSegmenter
{
	private enum TopLevelState
	{
		Normal,
		Fence,
		Math,
		HtmlRaw,
		FrontMatter,
	}

	private TopLevelState _state = TopLevelState.Normal;
	private char _fenceChar;
	private int _fenceLength;
	private string _htmlCloseToken = string.Empty;

	
	private bool _prevLineBlank = true;

	
	private bool _atDocumentStart = true;

	
	private bool _prevParagraphish;

	
	
	
	
	private bool _containerOpen;

	
	
	private bool _htmlBlockOpen;

	
	private int _pendingBlankEnd = -1;

	
	private int _scanned;

		public int FrozenBoundary { get; private set; }

		public bool IsScanningFence => _state == TopLevelState.Fence;

		public (char Char, int Length) OpenFence => (_fenceChar, _fenceLength);

		public void Scan(string source, bool sourceComplete)
	{
		ArgumentNullException.ThrowIfNull(source);

		while (_scanned < source.Length)
		{
			var newline = source.IndexOf('\n', _scanned);
			var isLastLine = newline < 0;
			if (isLastLine && !sourceComplete)
			{
				
				TryFreezeBeforeIncompleteLine(source, _scanned);
				break;
			}

			var lineEnd = isLastLine ? source.Length : newline + 1;
			ProcessLine(source, _scanned, lineEnd);
			_scanned = lineEnd;
		}
	}

		public void Reset()
	{
		_state = TopLevelState.Normal;
		_fenceChar = default;
		_fenceLength = 0;
		_htmlCloseToken = string.Empty;
		_prevLineBlank = true;
		_atDocumentStart = true;
		_prevParagraphish = false;
		_containerOpen = false;
		_htmlBlockOpen = false;
		_pendingBlankEnd = -1;
		_scanned = 0;
		FrozenBoundary = 0;
	}

	private void ProcessLine(string source, int start, int end)
	{
		var line = source.Substring(start, end - start);

		
		switch (_state)
		{
			case TopLevelState.Fence:
				if (IsFenceClose(line))
				{
					_state = TopLevelState.Normal;
					Freeze(end);
				}

				return;
			case TopLevelState.Math:
				if (line.Contains("$$", StringComparison.Ordinal))
				{
					_state = TopLevelState.Normal;
					Freeze(end);
				}

				return;
			case TopLevelState.HtmlRaw:
				if (line.Contains(_htmlCloseToken, StringComparison.OrdinalIgnoreCase))
				{
					_state = TopLevelState.Normal;
					Freeze(end);
				}

				return;
			case TopLevelState.FrontMatter:
				
				var matterIndent = CountIndent(line, out var matterRest);
				if (matterIndent == 0 && matterRest.TrimEnd() == "---")
				{
					_state = TopLevelState.Normal;
					_prevLineBlank = true;
					Freeze(end);
				}

				return;
		}

		var indent = CountIndent(line, out var rest);
		var trimmed = rest.TrimEnd();
		var isDocumentStart = _atDocumentStart;
		_atDocumentStart = false;

		
		if (trimmed.Length == 0)
		{
			_pendingBlankEnd = end;
			_prevLineBlank = true;
			_prevParagraphish = false;
			_containerOpen = false;
			_htmlBlockOpen = false;
			return;
		}

		
		if (_pendingBlankEnd >= 0)
		{
			_pendingBlankEnd = -1;
			if (indent == 0 && IsSafeAfterBlank(trimmed))
			{
				Freeze(start);
			}
		}

		
		
		
		if (isDocumentStart && indent == 0 && trimmed == "---")
		{
			_state = TopLevelState.FrontMatter;
			_prevLineBlank = false;
			_prevParagraphish = false;
			return;
		}

		
		
		var followsBlank = _prevLineBlank;
		_prevLineBlank = false;

		
		
		if (_htmlBlockOpen)
		{
			_prevParagraphish = true;
			return;
		}

		
		var structuralIndentLimit = _containerOpen ? 0 : 3;
		var isStructuralIndent = indent <= structuralIndentLimit;

		
		if (isStructuralIndent && TryMatchFenceOpen(trimmed, out var fenceChar, out var fenceLength))
		{
			Freeze(start);
			_state = TopLevelState.Fence;
			_fenceChar = fenceChar;
			_fenceLength = fenceLength;
			_prevParagraphish = false;
			_containerOpen = false;
			return;
		}

		
		if (isStructuralIndent && IsAtxHeading(trimmed))
		{
			Freeze(end);
			_prevParagraphish = false;
			_containerOpen = false;
			return;
		}

		
		
		
		
		if (_prevParagraphish && !_containerOpen && indent <= 3 && IsSetextUnderline(trimmed))
		{
			Freeze(end);
			_prevParagraphish = false;
			return;
		}

		
		if (isStructuralIndent && IsThematicBreak(trimmed))
		{
			Freeze(end);
			_prevParagraphish = false;
			_containerOpen = false;
			return;
		}

		
		
		
		if (_prevParagraphish && !_containerOpen && indent <= 3 && IsDecisiveBlockStart(trimmed))
		{
			Freeze(start);
			_containerOpen = true;
			_prevParagraphish = false;
			return;
		}

		
		if (indent <= 3 && IsQuoteLine(trimmed))
		{
			_containerOpen = true;
			_prevParagraphish = false;
			return;
		}

		if (indent <= 3 && IsListItemLine(trimmed))
		{
			_containerOpen = true;
			_prevParagraphish = false;
			return;
		}

		
		
		if (followsBlank && indent <= structuralIndentLimit && IsMathOpen(trimmed, out var mathClosedInline))
		{
			if (mathClosedInline)
			{
				
				Freeze(end);
			}
			else
			{
				_state = TopLevelState.Math;
			}

			_prevParagraphish = false;
			return;
		}

		if (followsBlank && indent <= structuralIndentLimit && IsHtmlRawOpen(trimmed, out var htmlCloseToken, out var htmlClosedInline))
		{
			if (htmlClosedInline)
			{
				Freeze(end);
			}
			else
			{
				_state = TopLevelState.HtmlRaw;
				_htmlCloseToken = htmlCloseToken;
			}

			_prevParagraphish = false;
			return;
		}

		if (followsBlank && indent <= structuralIndentLimit && IsHtmlBlockStart(trimmed))
		{
			
			_htmlBlockOpen = true;
			_prevParagraphish = false;
			return;
		}

		
		_prevParagraphish = true;
	}

	private void Freeze(int offset)
	{
		if (offset > FrozenBoundary)
		{
			FrozenBoundary = offset;
		}
	}

		private void TryFreezeBeforeIncompleteLine(string source, int lineStart)
	{
		if (_state != TopLevelState.Normal || _htmlBlockOpen)
		{
			return;
		}

		
		var indent = 0;
		var index = lineStart;
		while (index < source.Length)
		{
			var c = source[index];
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

		if (index >= source.Length)
		{
			return;
		}

		var prefix = source[index..];

		
		if (_pendingBlankEnd >= 0)
		{
			if (indent == 0 && IsSafeAfterBlankPrefix(prefix))
			{
				Freeze(lineStart);
			}

			return;
		}

		
		if (_prevParagraphish && !_containerOpen && indent <= 3 && IsDecisiveBlockStartPrefix(prefix))
		{
			Freeze(lineStart);
		}
	}

		private static bool IsSafeAfterBlankPrefix(string prefix)
	{
		var first = prefix[0];
		if (first is '>' or '[' or ':')
		{
			return false;
		}

		if (first is '-' or '*' or '+')
		{
			return prefix.Length > 1 && prefix[1] is not (' ' or '\t');
		}

		if (first is >= '0' and <= '9')
		{
			var digits = 0;
			while (digits < prefix.Length && prefix[digits] is >= '0' and <= '9')
			{
				digits++;
			}

			if (digits == prefix.Length)
			{
				return false;
			}

			if (prefix[digits] is '.' or ')'
				&& (digits + 1 == prefix.Length || prefix[digits + 1] is ' ' or '\t'))
			{
				return false;
			}
		}

		return true;
	}

		private static bool IsDecisiveBlockStartPrefix(string prefix)
	{
		switch (prefix[0])
		{
			case '>':
				
				return prefix.Length == 1 || prefix[1] is ' ' or '\t' or '>';
			case '-' or '*' or '+':
				
				return prefix.Length >= 2 && prefix[1] is ' ' or '\t';
			case '1':
				return prefix.Length >= 3 && prefix[1] is '.' or ')' && prefix[2] is ' ' or '\t';
			case '`' or '~':
				return TryMatchFenceOpen(prefix, out _, out _);
			case '#':
			{
				var level = 0;
				while (level < prefix.Length && prefix[level] == '#')
				{
					level++;
				}

				return level is >= 1 and <= 6
					&& level < prefix.Length
					&& prefix[level] is ' ' or '\t';
			}

			default:
				return false;
		}
	}

		private static bool IsSafeAfterBlank(string trimmed)
	{
		var first = trimmed[0];

		
		
		if (first is '>' or '[' or ':')
		{
			return false;
		}

		
		
		if (first is '-' or '*' or '+')
		{
			return trimmed.Length > 1 && trimmed[1] is not (' ' or '\t');
		}

		if (first is >= '0' and <= '9')
		{
			var digits = 0;
			while (digits < trimmed.Length && trimmed[digits] is >= '0' and <= '9')
			{
				digits++;
			}

			if (digits < trimmed.Length
				&& trimmed[digits] is '.' or ')'
				&& (digits + 1 == trimmed.Length || trimmed[digits + 1] is ' ' or '\t'))
			{
				return false;
			}
		}

		return true;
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

		if (run < 3)
		{
			return false;
		}

		
		if (candidate == '`' && trimmed[run..].Contains('`'))
		{
			return false;
		}

		fenceChar = candidate;
		fenceLength = run;
		return true;
	}

	private bool IsFenceClose(string line)
	{
		var indent = CountIndent(line, out var rest);
		if (indent > 3)
		{
			return false;
		}

		var run = 0;
		while (run < rest.Length && rest[run] == _fenceChar)
		{
			run++;
		}

		return run >= _fenceLength && rest[run..].Trim().Length == 0;
	}

	private static bool IsAtxHeading(string trimmed)
	{
		var level = 0;
		while (level < trimmed.Length && trimmed[level] == '#')
		{
			level++;
		}

		return level is >= 1 and <= 6
			&& (level == trimmed.Length || trimmed[level] is ' ' or '\t');
	}

	private static bool IsSetextUnderline(string trimmed)
	{
		if (trimmed.Length == 0)
		{
			return false;
		}

		var c = trimmed[0];
		if (c is not ('=' or '-'))
		{
			return false;
		}

		return trimmed.AsSpan().IndexOfAnyExcept(c) < 0;
	}

	private static bool IsThematicBreak(string trimmed)
	{
		var candidate = default(char);
		var count = 0;
		foreach (var c in trimmed)
		{
			if (c is ' ' or '\t')
			{
				continue;
			}

			if (c is not ('-' or '*' or '_'))
			{
				return false;
			}

			if (candidate == default)
			{
				candidate = c;
			}
			else if (c != candidate)
			{
				return false;
			}

			count++;
		}

		return count >= 3;
	}

	private static bool IsDecisiveBlockStart(string trimmed)
	{
		switch (trimmed[0])
		{
			case '>':
				
				return trimmed.Length == 1 || trimmed[1] is ' ' or '\t' or '>';
			case '-' or '*' or '+':
				return trimmed.Length == 1 || trimmed[1] is ' ' or '\t';
			case '1':
				return trimmed.Length >= 2
					&& trimmed[1] is '.' or ')'
					&& (trimmed.Length == 2 || trimmed[2] is ' ' or '\t');
			default:
				return false;
		}
	}

	private static bool IsQuoteLine(string trimmed)
	{
		return trimmed[0] == '>';
	}

	private static bool IsListItemLine(string trimmed)
	{
		switch (trimmed[0])
		{
			case '-' or '*' or '+':
				return trimmed.Length == 1 || trimmed[1] is ' ' or '\t';
			case >= '0' and <= '9':
			{
				var digits = 0;
				while (digits < trimmed.Length && trimmed[digits] is >= '0' and <= '9')
				{
					digits++;
				}

				return digits < trimmed.Length
					&& trimmed[digits] is '.' or ')'
					&& (digits + 1 == trimmed.Length || trimmed[digits + 1] is ' ' or '\t');
			}

			default:
				return false;
		}
	}

	private static bool IsMathOpen(string trimmed, out bool closedInline)
	{
		closedInline = false;
		if (!trimmed.StartsWith("$$", StringComparison.Ordinal))
		{
			return false;
		}

		closedInline = trimmed.IndexOf("$$", 2, StringComparison.Ordinal) >= 0;
		return true;
	}

	private static bool IsHtmlRawOpen(string trimmed, out string closeToken, out bool closedInline)
	{
		closeToken = string.Empty;
		closedInline = false;

		
		if (trimmed.StartsWith("<!--", StringComparison.Ordinal))
		{
			closeToken = "-->";
		}
		else if (trimmed.StartsWith("<?", StringComparison.Ordinal))
		{
			closeToken = "?>";
		}
		else
		{
			foreach (var tag in (ReadOnlySpan<string>)["<script", "<style", "<pre", "<textarea"])
			{
				if (trimmed.StartsWith(tag, StringComparison.OrdinalIgnoreCase)
					&& (trimmed.Length == tag.Length || trimmed[tag.Length] is ' ' or '\t' or '>'))
				{
					closeToken = "</" + tag[1..] + ">";
					break;
				}
			}

			if (closeToken.Length == 0)
			{
				return false;
			}
		}

		closedInline = trimmed.Contains(closeToken, StringComparison.OrdinalIgnoreCase);
		return true;
	}

	private static bool IsHtmlBlockStart(string trimmed)
	{
		
		
		return trimmed[0] == '<' && trimmed.Length > 1 && char.IsAsciiLetter(trimmed[1]);
	}
}
