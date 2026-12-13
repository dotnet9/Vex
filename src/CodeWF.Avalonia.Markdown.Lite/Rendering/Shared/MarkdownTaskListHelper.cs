using Markdig.Extensions.TaskLists;
using Markdig.Syntax;
using Markdig.Syntax.Inlines;

namespace CodeWF.Avalonia.Markdown.Shared.Rendering;

public static class MarkdownTaskListHelper
{
	public static bool TryReadTaskState(ListItemBlock item, out bool isChecked)
	{
		isChecked = false;
		if (item.FirstOrDefault() is not ParagraphBlock paragraph)
		{
			return false;
		}

		if (paragraph.Inline?.FirstChild is TaskList taskList)
		{
			isChecked = taskList.Checked;
			return true;
		}

		if (paragraph.Inline?.FirstChild is not LiteralInline literal)
		{
			return false;
		}

		var text = literal.Content.ToString();
		if (text.StartsWith("[x]", StringComparison.OrdinalIgnoreCase))
		{
			isChecked = true;
			return true;
		}

		return text.StartsWith("[ ]", StringComparison.Ordinal);
	}

	public static bool TryStripTaskPrefix(string text, out string stripped)
	{
		stripped = text;
		if (text.StartsWith("[x]", StringComparison.OrdinalIgnoreCase)
			|| text.StartsWith("[ ]", StringComparison.Ordinal))
		{
			stripped = text[3..];
			return true;
		}
		
		if (text.Length > 0 && char.IsWhiteSpace(text[0]))
		{
			stripped = text.TrimStart();
			return true;
		}

		return false;
	}
}
