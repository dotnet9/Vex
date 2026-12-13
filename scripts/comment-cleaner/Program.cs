using System.Text;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;

var root = Path.GetFullPath(args.Length > 0 ? args[0] : ".");
var artifactRoot = Path.GetFullPath(args.Length > 1 ? args[1] : Path.Combine(Path.GetTempPath(), "vex-comment-cleanup"));
var excluded = new HashSet<string>(StringComparer.OrdinalIgnoreCase)
{
    ".git", "bin", "obj", "artifacts", "node_modules", ".vs", ".idea"
};
var files = new[] { "*.cs", "*.axaml", "*.xaml", "*.xml", "*.csproj", "*.props", "*.targets", "*.config", "*.pubxml", "*.resx", "*.tt" }
    .SelectMany(pattern => Directory.EnumerateFiles(root, pattern, SearchOption.AllDirectories))
    .Where(path => !Path.GetRelativePath(root, path).Split(Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar)
        .Any(excluded.Contains))
    .Distinct(StringComparer.OrdinalIgnoreCase)
    .OrderBy(path => path, StringComparer.Ordinal)
    .ToArray();
var changed = new List<string>();
var removed = 0;
var commentKinds = new HashSet<SyntaxKind>
{
    SyntaxKind.SingleLineCommentTrivia,
    SyntaxKind.MultiLineCommentTrivia,
    SyntaxKind.SingleLineDocumentationCommentTrivia,
    SyntaxKind.MultiLineDocumentationCommentTrivia
};
foreach (var path in files)
{
    var bytes = File.ReadAllBytes(path);
    var hasBom = bytes.Length >= 3 && bytes[0] == 0xEF && bytes[1] == 0xBB && bytes[2] == 0xBF;
    var source = Encoding.UTF8.GetString(bytes, hasBom ? 3 : 0, bytes.Length - (hasBom ? 3 : 0));
    string cleaned;
    if (Path.GetExtension(path).Equals(".cs", StringComparison.OrdinalIgnoreCase))
    {
        var tree = CSharpSyntaxTree.ParseText(source, new CSharpParseOptions(LanguageVersion.Preview), path);
        var syntaxRoot = tree.GetRoot();
        var comments = syntaxRoot.DescendantTrivia(descendIntoTrivia: true)
            .Where(trivia => commentKinds.Contains(trivia.Kind()) && !IsRequiredNotice(trivia.ToFullString()))
            .ToArray();
        if (comments.Length == 0) continue;
        cleaned = syntaxRoot.ReplaceTrivia(comments, static (_, _) => default).ToFullString();
        removed += comments.Length;
    }
    else if (Path.GetExtension(path).Equals(".tt", StringComparison.OrdinalIgnoreCase))
    {
        cleaned = StripT4Comments(source, commentKinds, out var count);
        if (count == 0) continue;
        removed += count;
    }
    else
    {
        cleaned = StripXmlComments(source, out var count);
        if (count == 0) continue;
        removed += count;
    }
    if (string.Equals(source, cleaned, StringComparison.Ordinal)) continue;
    File.WriteAllText(path, cleaned, new UTF8Encoding(hasBom));
    var relative = Path.GetRelativePath(root, path);
    var destination = Path.Combine(artifactRoot, relative);
    Directory.CreateDirectory(Path.GetDirectoryName(destination)!);
    File.Copy(path, destination, true);
    changed.Add(relative);
}
Console.WriteLine($"C#, XAML, XML and T4 files scanned: {files.Length}; files changed: {changed.Count}; comment blocks removed: {removed}.");
Console.WriteLine($"Changed source artifact: {artifactRoot}");

static bool IsRequiredNotice(string text)
{
    return text.Contains("SPDX-License-Identifier", StringComparison.OrdinalIgnoreCase)
        || text.Contains("Copyright", StringComparison.OrdinalIgnoreCase)
        || text.Contains("Licensed under", StringComparison.OrdinalIgnoreCase)
        || text.Contains("All rights reserved", StringComparison.OrdinalIgnoreCase);
}

static string StripT4Comments(string source, HashSet<SyntaxKind> commentKinds, out int removed)
{
    var ranges = new List<(int Start, int End)>();
    var cursor = 0;
    while (cursor < source.Length)
    {
        var tagStart = source.IndexOf("<#", cursor, StringComparison.Ordinal);
        CollectCodeComments(source[cursor..(tagStart < 0 ? source.Length : tagStart)], cursor, ranges, commentKinds);
        if (tagStart < 0) break;
        if (source.AsSpan(tagStart).StartsWith("<#--", StringComparison.Ordinal))
        {
            var end = source.IndexOf("--#>", tagStart + 4, StringComparison.Ordinal);
            if (end < 0) throw new InvalidDataException("Unclosed T4 comment block.");
            var comment = source.Substring(tagStart, end + 4 - tagStart);
            if (!IsRequiredNotice(comment)) ranges.Add((tagStart, end + 4));
            cursor = end + 4;
            continue;
        }
        var close = source.IndexOf("#>", tagStart + 2, StringComparison.Ordinal);
        if (close < 0) throw new InvalidDataException("Unclosed T4 code block.");
        var isDirective = tagStart + 2 < source.Length && source[tagStart + 2] == '@';
        if (!isDirective)
        {
            var bodyStart = tagStart + (tagStart + 2 < source.Length && source[tagStart + 2] is '=' or '+' ? 3 : 2);
            CollectCodeComments(source[bodyStart..close], bodyStart, ranges, commentKinds);
        }
        cursor = close + 2;
    }
    removed = ranges.Count;
    if (removed == 0) return source;
    var characters = source.ToCharArray();
    foreach (var (start, end) in ranges.OrderByDescending(range => range.Start))
    {
        for (var index = start; index < end; index++)
        {
            if (characters[index] is not ('\r' or '\n')) characters[index] = ' ';
        }
    }
    return new string(characters);
}

static void CollectCodeComments(string source, int offset, List<(int Start, int End)> ranges, HashSet<SyntaxKind> commentKinds)
{
    if (source.Length == 0) return;
    var root = CSharpSyntaxTree.ParseText(source, new CSharpParseOptions(LanguageVersion.Preview)).GetRoot();
    foreach (var trivia in root.DescendantTrivia(descendIntoTrivia: true))
    {
        if (!commentKinds.Contains(trivia.Kind()) || IsRequiredNotice(trivia.ToFullString())) continue;
        ranges.Add((offset + trivia.SpanStart, offset + trivia.Span.End));
    }
}

static string StripXmlComments(string source, out int removed)
{
    var result = new StringBuilder(source.Length);
    removed = 0;
    var index = 0;
    while (index < source.Length)
    {
        if (source.AsSpan(index).StartsWith("<![CDATA[", StringComparison.Ordinal))
        {
            var end = source.IndexOf("]]>", index + 9, StringComparison.Ordinal);
            if (end < 0) throw new InvalidDataException("Unclosed CDATA section.");
            result.Append(source, index, end + 3 - index);
            index = end + 3;
            continue;
        }
        if (source.AsSpan(index).StartsWith("<!--", StringComparison.Ordinal))
        {
            var end = source.IndexOf("-->", index + 4, StringComparison.Ordinal);
            if (end < 0) throw new InvalidDataException("Unclosed XML comment.");
            var comment = source.Substring(index, end + 3 - index);
            if (IsRequiredNotice(comment))
            {
                result.Append(comment);
            }
            else
            {
                for (var cursor = index; cursor < end + 3; cursor++)
                {
                    if (source[cursor] is '\r' or '\n') result.Append(source[cursor]);
                }
                removed++;
            }
            index = end + 3;
            continue;
        }
        result.Append(source[index]);
        index++;
    }
    return result.ToString();
}
