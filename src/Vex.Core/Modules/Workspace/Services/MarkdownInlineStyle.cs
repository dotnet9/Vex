using System.Text.RegularExpressions;
using Vex.Core.Messaging;

namespace Vex.Modules.Workspace.Services;

public static partial class MarkdownInlineStyle
{
    [GeneratedRegex("""<span\s+style\s*=\s*["']([^"'<>]*)["']\s*>""", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant)]
    private static partial Regex Opening();

    public static bool ValidColor(string value) =>
        value.Length is 4 or 7 && value[0] == '#' && value.Skip(1).All(Uri.IsHexDigit);

    private static bool Valid(string property, string value) => property switch
    {
        "color" or "background-color" => ValidColor(value),
        "font-size" => value.EndsWith("px", StringComparison.Ordinal) && int.TryParse(value[..^2], out var size) && size is >= 8 and <= 64,
        _ => false
    };

    public static EditorSelectionInfo? Change(string document, EditorSelectionInfo selection, string property, string value)
    {
        var start = selection.StartOffset;
        var length = selection.Length;
        if (start < 0 || start > document.Length || length <= 0 || length != selection.Text.Length
            || !document.AsSpan(start).StartsWith(selection.Text, StringComparison.Ordinal)
            || property != "clear" && !Valid(property, value)) return null;
        var content = selection.Text;
        var opening = Opening().Match(content);
        var wrapped = opening.Success && opening.Index == 0
            && content.IndexOf("</span>", StringComparison.OrdinalIgnoreCase) == content.Length - 7;
        if (!wrapped && document.AsSpan(start + length).StartsWith("</span>", StringComparison.OrdinalIgnoreCase) && start > 0)
        {
            var index = document.LastIndexOf('<', start - 1);
            if (index >= 0 && Opening().Match(document, index) is { Success: true } preceding && preceding.Index == index && index + preceding.Length == start)
            {
                opening = preceding;
                start = index;
                length += preceding.Length + 7;
                wrapped = true;
                content = document.Substring(start, length);
            }
        }
        var declarations = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
        if (wrapped)
        {
            content = content[opening.Length..^7];
            foreach (var declaration in opening.Groups[1].Value.Split(';', StringSplitOptions.RemoveEmptyEntries))
            {
                var pair = declaration.Split(':', 2, StringSplitOptions.TrimEntries);
                if (pair.Length == 2 && Valid(pair[0], pair[1])) declarations[pair[0]] = pair[1];
            }
        }
        if (property == "clear")
        {
            declarations.Clear();
            content = Opening().Replace(content, "").Replace("</span>", "", StringComparison.OrdinalIgnoreCase);
        }
        else if (declarations.TryGetValue(property, out var current) && current.Equals(value, StringComparison.OrdinalIgnoreCase))
            declarations.Remove(property);
        else declarations[property] = value;
        if (declarations.Count > 0)
        {
            var style = string.Join(';', declarations.Select(pair => $"{pair.Key}:{pair.Value}"));
            content = $"<span style=\"{style}\">{content}</span>";
        }
        return new EditorSelectionInfo(content, start, length);
    }
}
