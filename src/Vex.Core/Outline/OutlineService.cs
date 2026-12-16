using System;
using System.Collections.Generic;
using System.Linq;
using Markdig;
using Markdig.Parsers;
using Markdig.Syntax;

namespace Vex.Core.Outline;

public sealed record OutlineItem(int Level, string Title, int Line, int SourceOffset)
{
    public string Number { get; init; } = string.Empty;
}

public static class OutlineService
{
    private static readonly MarkdownPipeline Pipeline = new MarkdownPipelineBuilder()
        .UseYamlFrontMatter()
        .Build();

    public static IReadOnlyList<OutlineItem> Extract(string markdown)
    {
        if (string.IsNullOrEmpty(markdown))
        {
            return [];
        }
        var source = markdown.Replace("\r\n", "\n");
        var document = MarkdownParser.Parse(source, Pipeline);
        var items = new List<OutlineItem>();
        foreach (var block in document.Descendants())
        {
            if (block is not HeadingBlock heading || heading.Inline is null)
            {
                continue;
            }
            var title = ExtractPlainText(heading.Inline).Trim();
            if (title.Length == 0)
            {
                continue;
            }
            items.Add(new OutlineItem(
                Math.Clamp(heading.Level, 1, 6),
                title,
                GetLine(source, block.Span.Start),
                block.Span.Start));
        }
        return items;
    }

    public static IReadOnlyList<OutlineItem> WithNumbers(IReadOnlyList<OutlineItem> items)
    {
        if (items.Count == 0)
        {
            return items;
        }
        var counters = new int[6];
        var results = new List<OutlineItem>(items.Count);
        foreach (var item in items)
        {
            var level = Math.Clamp(item.Level, 1, 6);
            counters[level - 1]++;
            Array.Clear(counters, level, 6 - level);
            results.Add(item with { Number = string.Join('.', counters.Take(level)) });
        }
        return results;
    }

    private static string ExtractPlainText(Markdig.Syntax.Inlines.ContainerInline container)
    {
        var builder = new System.Text.StringBuilder();
        foreach (var inline in container)
        {
            switch (inline)
            {
                case Markdig.Syntax.Inlines.LiteralInline literal:
                    builder.Append(literal.Content.ToString());
                    break;
                case Markdig.Syntax.Inlines.CodeInline code:
                    builder.Append(code.Content);
                    break;
                case Markdig.Syntax.Inlines.ContainerInline nested:
                    builder.Append(ExtractPlainText(nested));
                    break;
            }
        }
        return builder.ToString();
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
