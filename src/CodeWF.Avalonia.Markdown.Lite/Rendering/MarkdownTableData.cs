using global::Avalonia.Controls;

namespace CodeWF.Avalonia.Markdown.Rendering;

public sealed class MarkdownTableData
{
    public MarkdownTableData(IEnumerable<IEnumerable<string>> rows, bool hasHeader)
    {
        Rows = Array.AsReadOnly(rows.Select(row =>
            (IReadOnlyList<string>)Array.AsReadOnly(row.ToArray())).ToArray());
        HasHeader = hasHeader;
    }

    public IReadOnlyList<IReadOnlyList<string>> Rows { get; }
    public bool HasHeader { get; }
}

public delegate Control? MarkdownTableToolsFactory(IMarkdownRenderContext context, MarkdownTableData data);
