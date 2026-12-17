using System.Text.RegularExpressions;

using Markdig.Extensions.Mathematics;
using Markdig.Extensions.TaskLists;
using Markdig.Syntax.Inlines;

namespace CodeWF.Avalonia.Markdown.Shared.Rendering;

public static class MarkdownPlainTextExtractor
{
	public static string ExtractPlainText(ContainerInline? container)
	{
		if (container is null)
		{
			return string.Empty;
		}

			var parts = new List<string>();
			var stripTaskSeparator = false;
			var child = container.FirstChild;
			while (child is not null)
			{
				var text = child switch
				{
					LiteralInline literal => literal.Content.ToString(),
					CodeInline code => code.Content,
					LineBreakInline lineBreak => lineBreak.IsHard ? "\n" : " ",
					TaskList => string.Empty,

					HtmlInline html when IsLineBreakTag(html.Tag) => "\n",
					HtmlInline html when IsSpanTag(html.Tag) => string.Empty,
					LinkInline { IsImage: true } image => ExtractImageText(image),
					Markdig.Extensions.Footnotes.FootnoteLink footnote => footnote.IsBackLink
						? "^"
						: $"[{Math.Max(1, footnote.Footnote?.Order ?? footnote.Index)}]",
					_ when MarkdownChemistry.TryGetChemInlinePlainText(child, out var chemText) => chemText,
					MathInline math => math.Content.ToString(),
					ContainerInline nested => ExtractPlainText(nested),
					_ => IsTypeNameFallback(child.ToString() ?? string.Empty, child.GetType())
						? string.Empty
						: MarkdownChemistry.ReplaceChemCommandsWithPlainText(child.ToString() ?? string.Empty)
				};
				if (stripTaskSeparator && child is LiteralInline) text = text.TrimStart();
				stripTaskSeparator = child is TaskList;
				parts.Add(text);
				child = child.NextSibling;
			}

			return string.Concat(parts);
		}

		private static bool IsSpanTag(string? tag)
		{
			return tag is not null && (tag.Equals("</span>", StringComparison.OrdinalIgnoreCase)
				|| (tag.StartsWith("<span", StringComparison.OrdinalIgnoreCase) && tag.EndsWith('>')));
		}

		private static bool IsLineBreakTag(string? tag)
		{
			return tag is not null && Regex.IsMatch(tag, @"^<br\s*/?>$", RegexOptions.IgnoreCase);
		}

	public static string ExtractImageText(LinkInline image)
	{
		var altText = ExtractPlainText((ContainerInline)image);
		if (!string.IsNullOrWhiteSpace(altText))
		{
			return altText;
		}

		return string.IsNullOrWhiteSpace(image.Url) ? "[image]" : image.Url!;
	}

		public static bool IsTypeNameFallback(string text, Type type)
	{
		return string.Equals(text, type.FullName, StringComparison.Ordinal)
			   || string.Equals(text, type.Name, StringComparison.Ordinal);
	}
}
