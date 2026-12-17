using System;
using System.Collections.Generic;
using Vex.Core.Outline;

namespace Vex.Modules.Workspace.ViewModels;

public sealed record PresentationSlide(int Index, OutlineItem Heading, string Title, string Content)
{
    public string Label => $"{Index + 1}  {Heading.Title}";
}

public static class PresentationDeck
{
    public static PresentationSlide[] Create(string source, string fallback)
    {
        var pages = new List<PresentationSlide>();
        var start = -1;
        var body = 0;
        var title = string.Empty;
        OutlineItem? heading = null;
        void Append(int end)
        {
            if (start < 0 || heading is null) return;
            pages.Add(new PresentationSlide(pages.Count, heading, title, source[body..end].TrimEnd('\r', '\n')));
            start = -1;
            title = string.Empty;
        }

        foreach (var block in InstantEditing.Slice(source))
        {
            if (block.Kind == "frontmatter") continue;
            if (block.Kind is "heading" or "rule") Append(block.Start);
            if (block.Kind == "rule" || start >= 0) continue;
            start = block.Start;
            var hasTitle = block.Kind == "heading";
            var plainHeading = hasTitle && block.IsPlainHeading;
            title = plainHeading ? block.Plain : string.Empty;
            body = plainHeading ? block.End : start;
            while (body < source.Length && source[body] is '\r' or '\n') body++;
            heading = new OutlineItem(hasTitle ? block.Level : 1, hasTitle ? block.Plain : fallback,
                block.Line, start);
        }
        Append(source.Length);
        if (pages.Count == 0) pages.Add(new(0, new OutlineItem(1, fallback, 1, 0), string.Empty, string.Empty));
        return pages.ToArray();
    }
}
