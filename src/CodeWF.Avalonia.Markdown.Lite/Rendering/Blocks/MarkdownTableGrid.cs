using Avalonia;
using global::Avalonia.Controls;

namespace CodeWF.Avalonia.Markdown.Rendering;

internal sealed class MarkdownTableGrid : Grid
{
    private bool _collapsedBorders;
    protected override Type StyleKeyOverride => typeof(Grid);

    protected override Size MeasureOverride(Size availableSize)
    {
        var widths = new double[ColumnDefinitions.Count];
        var collapseBorders = MarkdownTableLayout.GetCollapseBorders(this);
        foreach (var child in Children)
        {
            
            if ((collapseBorders || _collapsedBorders) && child is Border cell)
                cell.Margin = collapseBorders ? new Thickness(
                    GetColumn(cell) > 0 ? -cell.BorderThickness.Left : 0,
                    GetRow(cell) > 0 ? -cell.BorderThickness.Top : 0, 0, 0) : default;
            child.Measure(Size.Infinity);
            var column = GetColumn(child);
            var span = Math.Min(GetColumnSpan(child), widths.Length - column);
            if (span <= 0) continue;
            var width = child.DesiredSize.Width / span;
            for (var index = column; index < column + span; index++)
                widths[index] = Math.Max(widths[index], width);
        }
        _collapsedBorders = collapseBorders;

        var naturalWidth = widths.Sum();
        
        if (MarkdownTableLayout.GetFillAvailableWidth(this) && naturalWidth > 0 &&
            double.IsFinite(availableSize.Width) && naturalWidth < availableSize.Width)
        {
            for (var index = 0; index < widths.Length; index++) widths[index] *= availableSize.Width / naturalWidth;
        }
        if (double.IsFinite(availableSize.Width) && naturalWidth > availableSize.Width && widths.Length > 0)
        {
            
            var minimum = Math.Min(56, availableSize.Width / widths.Length);
            var minimumTotal = widths.Sum(width => Math.Min(width, minimum));
            var ratio = Math.Clamp((availableSize.Width - minimumTotal) / (naturalWidth - minimumTotal), 0, 1);
            for (var index = 0; index < widths.Length; index++)
            {
                var floor = Math.Min(widths[index], minimum);
                widths[index] = floor + (widths[index] - floor) * ratio;
            }
        }

        for (var index = 0; index < widths.Length; index++)
            ColumnDefinitions[index].Width = new GridLength(widths[index]);

        return base.MeasureOverride(availableSize);
    }
}
