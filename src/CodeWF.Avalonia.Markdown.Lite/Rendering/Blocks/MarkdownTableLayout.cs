using Avalonia;
using global::Avalonia.Controls;

namespace CodeWF.Avalonia.Markdown.Rendering;

public sealed class MarkdownTableLayout : AvaloniaObject
{
    public static readonly AttachedProperty<bool> FillAvailableWidthProperty =
        AvaloniaProperty.RegisterAttached<MarkdownTableLayout, Grid, bool>("FillAvailableWidth");
    public static readonly AttachedProperty<bool> CollapseBordersProperty =
        AvaloniaProperty.RegisterAttached<MarkdownTableLayout, Grid, bool>("CollapseBorders");

    static MarkdownTableLayout()
    {
        FillAvailableWidthProperty.Changed.AddClassHandler<Grid>((grid, _) => grid.InvalidateMeasure());
        CollapseBordersProperty.Changed.AddClassHandler<Grid>((grid, _) => grid.InvalidateMeasure());
    }
    public static bool GetFillAvailableWidth(Grid grid) => grid.GetValue(FillAvailableWidthProperty);
    public static void SetFillAvailableWidth(Grid grid, bool value) => grid.SetValue(FillAvailableWidthProperty, value);
        public static bool GetCollapseBorders(Grid grid) => grid.GetValue(CollapseBordersProperty);
    public static void SetCollapseBorders(Grid grid, bool value) => grid.SetValue(CollapseBordersProperty, value);
}
