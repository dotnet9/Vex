using System.Net;
using System.Text;
using System.Text.RegularExpressions;

using Avalonia.Media;

namespace CodeWF.Avalonia.Markdown;

internal sealed record MarkdownCodeHighlightPalette(
	string Text, string Comment, string String, string Keyword, string Number, string Method);

internal static partial class MarkdownCodeHighlighter
{
	private static readonly MarkdownCodeHighlightPalette DarkBackground = new(
		"#E4E4E7", "#A1A1AA", "#86EFAC", "#F87171", "#FB923C", "#60A5FA");

	private static readonly MarkdownCodeHighlightPalette LightBackground = new(
		"#24292F", "#6A737D", "#032F62", "#D73A49", "#005CC5", "#6F42C1");

	
	private static readonly Regex HashCommentLanguages = new(
		"^(?:py|python|sh|bash|shell|zsh|yaml|yml|toml|ruby|rb|perl|r|makefile|dockerfile|ini|conf|powershell|ps1|psm1)$",
		RegexOptions.IgnoreCase | RegexOptions.Compiled);

	private static readonly Regex DiffLanguages = new("^diff$", RegexOptions.IgnoreCase | RegexOptions.Compiled);

	private const string Keywords =
		"abstract|as|async|await|base|bool|break|byte|case|catch|char|class|const|constructor|continue|" +
		"def|default|delegate|delete|do|double|elif|else|end|enum|event|explicit|export|extends|extern|" +
		"false|final|finally|float|fn|for|foreach|from|func|function|get|global|goto|if|implements|" +
		"import|in|include|instanceof|int|interface|internal|is|lambda|let|lock|long|match|module|" +
		"namespace|new|null|nil|None|object|operator|out|override|package|params|private|protected|" +
		"public|readonly|ref|require|return|sealed|set|short|sizeof|static|struct|super|switch|" +
		"synchronized|this|throw|throws|true|try|type|typeof|uint|ulong|unsafe|ushort|using|var|" +
		"virtual|void|volatile|when|where|while|with|yield|" +
		"select|insert|update|create|drop|alter|join|union|values|into|and|or|not";

	[GeneratedRegex(
		"(?<comment>//[^\\n]*|/\\*[\\s\\S]*?\\*/|#[^\\n]*|<!--[\\s\\S]*?-->)" +
		"|(?<string>\"(?:\\\\.|[^\"\\\\])*\"|'(?:\\\\.|[^'\\\\])*'|`(?:\\\\.|[^`\\\\])*`)" +
		"|(?<keyword>\\b(?:" + Keywords + ")\\b)" +
		"|(?<number>\\b0x[\\da-fA-F]+\\b|\\b\\d+(?:\\.\\d+)?\\b)" +
		"|(?<method>[A-Za-z_$][\\w$]*)(?=\\s*\\()",
		RegexOptions.Compiled | RegexOptions.Multiline)]
	private static partial Regex TokenPattern();

	[GeneratedRegex(
		"(?<comment>//[^\\n]*|/\\*[\\s\\S]*?\\*/|^[ \\t]*#[^\\n]*|<!--[\\s\\S]*?-->)" +
		"|(?<string>\"(?:\\\\.|[^\"\\\\])*\"|'(?:\\\\.|[^'\\\\])*'|`(?:\\\\.|[^`\\\\])*`)" +
		"|(?<keyword>\\b(?:" + Keywords + ")\\b)" +
		"|(?<number>\\b0x[\\da-fA-F]+\\b|\\b\\d+(?:\\.\\d+)?\\b)" +
		"|(?<method>[A-Za-z_$][\\w$]*)(?=\\s*\\()",
		RegexOptions.Compiled | RegexOptions.Multiline)]
	private static partial Regex GenericTokenPattern();

		public static string Highlight(string code, string? language, string codeBackgroundColor)
	{
		ArgumentNullException.ThrowIfNull(code);

		var palette = ResolvePalette(codeBackgroundColor);

		if (DiffLanguages.IsMatch(language ?? string.Empty))
		{
			return HighlightDiff(code, palette);
		}

		
		
		var pattern = HashCommentLanguages.IsMatch(language ?? string.Empty) ? TokenPattern() : GenericTokenPattern();
		var builder = new StringBuilder(code.Length * 2);
		var cursor = 0;
		foreach (Match match in pattern.Matches(code))
		{
			if (match.Index > cursor)
			{
				builder.Append(WebUtility.HtmlEncode(code[cursor..match.Index]));
			}

			var color = match.Groups["comment"].Success ? palette.Comment
				: match.Groups["string"].Success ? palette.String
				: match.Groups["keyword"].Success ? palette.Keyword
				: match.Groups["number"].Success ? palette.Number
				: match.Groups["method"].Success ? palette.Method
				: palette.Text;
			builder.Append($"<span style=\"color:{color};\">").Append(WebUtility.HtmlEncode(match.Value)).Append("</span>");
			cursor = match.Index + match.Length;
		}

		if (cursor < code.Length)
		{
			builder.Append(WebUtility.HtmlEncode(code[cursor..]));
		}

		return builder.ToString();
	}

		private static string HighlightDiff(string code, MarkdownCodeHighlightPalette palette)
	{
		var builder = new StringBuilder(code.Length * 2);
		foreach (var line in code.Split('\n'))
		{
			var color = line.StartsWith('+') ? "#238636"
				: line.StartsWith('-') ? "#DA3633"
				: line.StartsWith("@@") ? "#6F42C1"
				: palette.Text;
			builder.Append($"<span style=\"color:{color};\">").Append(WebUtility.HtmlEncode(line)).Append("</span>");
			builder.Append('\n');
		}

		return builder.ToString().TrimEnd('\n');
	}

		private static MarkdownCodeHighlightPalette ResolvePalette(string codeBackgroundColor)
	{
		try
		{
			var color = Color.Parse(codeBackgroundColor);
			
			var luminance = (0.299 * color.R + 0.587 * color.G + 0.114 * color.B) / 255d;
			return luminance < 0.5 ? DarkBackground : LightBackground;
		}
		catch (FormatException ex)
		{
		    CodeWF.Toolkit.Logging.Logger.Debug($"[MarkdownCodeHighlighter] {ex}");
			return LightBackground;
		}
	}
}
