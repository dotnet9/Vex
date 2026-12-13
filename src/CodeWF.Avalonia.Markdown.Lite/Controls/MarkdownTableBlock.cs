using global::Avalonia.Controls;
using CodeWF.Avalonia.Markdown.Rendering;

namespace CodeWF.Avalonia.Markdown.Controls;

public sealed class MarkdownTableBlock : Grid
{
    protected override Type StyleKeyOverride => typeof(Grid);

    internal MarkdownTableBlock(Border table, Control tools, MarkdownTableData data)
    {
        Data = data;
        Classes.Add(MarkdownStyleKeys.TableBlock);
        RowDefinitions = new RowDefinitions("Auto");
        
        
        
        tools.IsVisible = false;
        PointerEntered += (_, _) => tools.IsVisible = true;
        PointerExited += (_, _) => tools.IsVisible = false;
        Children.Add(tools);
        Children.Add(table);
        SetRow(table, 0);
        SetRow(tools, 0);
        tools.ZIndex = 1;
        tools.VerticalAlignment = global::Avalonia.Layout.VerticalAlignment.Top;
    }

    public MarkdownTableData Data { get; }
}
