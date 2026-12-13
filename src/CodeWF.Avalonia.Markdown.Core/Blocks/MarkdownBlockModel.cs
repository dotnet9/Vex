namespace CodeWF.Avalonia.Markdown.Core.Blocks;

public sealed class MarkdownBlockModel
{
        public int SourceLine { get; set; } = 1;

    public MarkdownBlockKind Kind { get; set; }

        public string Text { get; set; } = string.Empty;

        public int HeadingLevel { get; set; }

        public int OrderedNumber { get; set; }

        public bool IsOrdered { get; set; }

        public int IndentLevel { get; set; }

        public bool IsTask { get; set; }

        public bool IsChecked { get; set; }

        public int QuoteDepth { get; set; }

        public string Language { get; set; } = string.Empty;

        public bool IsFenced { get; set; } = true;

        public char FenceChar { get; set; } = '`';

        public int FenceLength { get; set; } = 3;

        public string? CodePrefix { get; set; }

        public bool HasHeader { get; set; }

        public IReadOnlyList<TableCellAlignment> Alignments { get; set; } = [];

        public List<List<string>> Cells { get; set; } = [];

        public string Raw { get; set; } = string.Empty;

        public MarkdownBlockSource? Source { get; set; }
}

public sealed record MarkdownBlockSource(string LeadingTrivia, string Markdown, string CanonicalMarkdown,
    string LineEnding, string TrailingTrivia)
{
    
    public bool IsGenerated { get; init; }
}

public enum MarkdownBlockKind
{
    Paragraph,
    Heading,
    ListItem,
    Quote,
    Code,
    Table,
    ThematicBreak,
    Raw
}

public enum TableCellAlignment
{
    None,
    Left,
    Center,
    Right
}
