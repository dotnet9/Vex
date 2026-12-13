using Markdig.Syntax;

namespace CodeWF.Avalonia.Markdown.Shared.Rendering;

public sealed record MarkdownOutlineItem(int Level, string Title, int Line, int SourceOffset)
{
		public string Number { get; init; } = string.Empty;
}

public static class MarkdownOutlineExtractor
{
	public static IReadOnlyList<MarkdownOutlineItem> Extract(MarkdownDocumentModel? model)
	{
		if (model is null || model.Blocks.Count == 0)
		{
			return [];
		}

		var items = new List<MarkdownOutlineItem>();
		var source = model.Source;
		foreach (var block in model.Blocks)
		{
			if (block.Kind != MarkdownBlockKind.Heading || block.SyntaxBlock is not HeadingBlock heading)
			{
				continue;
			}

			var title = heading.Inline is null
				? string.Empty
				: MarkdownPlainTextExtractor.ExtractPlainText(heading.Inline).Trim();
			if (title.Length == 0)
			{
				continue;
			}

			items.Add(new MarkdownOutlineItem(
				Math.Clamp(heading.Level, 1, 6),
				title,
				GetLine(source, block.SourceSpan.Start),
				block.SourceSpan.Start));
		}

		return items;
	}

		public static IReadOnlyList<MarkdownOutlineItem> ExtractFromText(string markdown, Markdig.MarkdownPipeline pipeline)
	{
		if (string.IsNullOrEmpty(markdown))
		{
			return [];
		}

		var items = new List<MarkdownOutlineItem>();
		var source = markdown.Replace("\r\n", "\n");
		try
		{
			items.AddRange(Extract(MarkdownParser.Parse(source, pipeline)));
		}
		catch (Exception ex)
		{
		    CodeWF.Toolkit.Logging.Logger.Warn($"[MarkdownOutlineExtractor] {ex}", ex);
			
		}

		if (items.Count == 0)
		{
			var inFence = false;
			var offset = 0; 
			var lines = source.Split('\n');
			for (var i = 0; i < lines.Length; i++)
			{
				var line = lines[i];
				var lineOffset = offset;
				offset += line.Length + 1;
				var trimmed = line.TrimStart();
				if (trimmed.StartsWith("```", StringComparison.Ordinal) || trimmed.StartsWith("~~~", StringComparison.Ordinal))
				{
					inFence = !inFence;
					continue;
				}
				if (inFence)
				{
					continue;
				}

				var match = System.Text.RegularExpressions.Regex.Match(line, "^(#{1,3})\\s+(.+?)\\s*#*\\s*$");
				if (!match.Success)
				{
					continue;
				}

				var title = match.Groups[2].Value.Trim();
				if (title.Length == 0)
				{
					continue;
				}

				items.Add(new MarkdownOutlineItem(match.Groups[1].Value.Length, title, i + 1, lineOffset));
			}
		}

		return items;
	}

		public static string? FindFirstHeading(MarkdownDocumentModel? model)
	{
		var items = Extract(model);
		return items.Count == 0 ? null : items[0].Title;
	}

	private static int GetLine(string source, int offset)
	{
		var line = 1;
		var limit = Math.Clamp(offset, 0, source.Length);
		for (var i = 0; i < limit; i++)
		{
			if (source[i] == '\n')
			{
				line++;
			}
		}

		return line;
	}
}
