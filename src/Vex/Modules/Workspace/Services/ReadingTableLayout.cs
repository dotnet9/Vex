using System;
using System.Collections.Generic;
using AwAUI.Graphics.Text;
using AwAUI.UI;
using StreamMark.AwAUI;
using StreamMark.AwAUI.Rendering;
using StreamMark.AwAUI.Selection;
using StreamMark.Core.Model;

namespace Vex.Modules.Workspace.Services;

internal sealed class ReadingTableLayout
{
    internal sealed record Placement(int Key, DocumentTable Table, float Left, float Top, float Width)
    {
        internal string Position => FormattableString.Invariant($"left:{Left:0.##}px;top:{Top:0.##}px;width:{Width:0.##}px;");
    }
    private sealed record Entry(TableBlock Block, DocumentTable Table, Element Slot)
    {
        internal int Key => Block.Key;
    }
    private readonly List<Entry> _tables = [];
    private StreamMark.Core.Streaming.DocumentSnapshot? _snapshot;
    private Element? _container;
    private MarkdownStyle? _style;

    internal IReadOnlyList<Placement> Bars { get; private set; } = [];

    internal bool Update(MarkdownView? view, Element? body)
    {
        var host = (ISelectionHost?)view;
        var container = host?.HostElement;
        var snapshot = view?.Snapshot;
        if (container != _container || snapshot != _snapshot || view?.Style != _style)
        {
            if (container is not null && snapshot is not null && container.ElementChildren.Count < snapshot.Count) return false;
            foreach (var item in _tables)
            {
                item.Slot.SetStyleOverride("visibility", null);
                item.Slot.SetStyleOverride("height", null);
            }
            _tables.Clear();
            _container = container;
            _snapshot = snapshot;
            _style = view?.Style;
            if (container is not null && snapshot is not null)
            {
                for (var index = 0; index < snapshot.Count; index++)
                {
                    if (snapshot[index] is not TableBlock block) continue;
                    var children = container.ElementChildren[index].ElementChildren;
                    if (children.Count == 0 || children[0].ElementChildren.Count != 2) continue;
                    var raw = host!.GetSource(0, block.Range.Start, block.Range.Length).TrimEnd('\r', '\n');
                    if (DocumentTable.TryParse(raw) is not { } table) continue;
                    var slot = children[0].ElementChildren[0];
                    slot.SetStyleOverride("height", "48px");
                    slot.SetStyleOverride("visibility", "hidden");
                    _tables.Add(new Entry(block, table, slot));
                }
                if (_tables.Count > 0 && view is not null) FormatCells(view, host!);
            }
        }
        if (body is null || _tables.Count == 0)
        {
            if (Bars.Count == 0) return false;
            Bars = [];
            return true;
        }
        var origin = body.GetBoundingClientRect();
        List<Placement>? placements = null;
        var count = 0;
        foreach (var entry in _tables)
        {
            var box = entry.Slot.GetBoundingClientRect();
            if (box.Width <= 0) continue;
            var left = box.Left - origin.Left;
            var top = box.Top - origin.Top;
            if (placements is null && count < Bars.Count && ReferenceEquals(Bars[count].Table, entry.Table)
                && Bars[count].Left == left && Bars[count].Top == top && Bars[count].Width == box.Width)
            {
                count++;
                continue;
            }
            placements ??= Prefix(count);
            placements.Add(new Placement(entry.Key, entry.Table, left, top, box.Width));
            count++;
        }
        if (placements is null && Bars.Count == count) return false;
        Bars = placements ?? Prefix(count);
        return true;
    }

    private void FormatCells(MarkdownView view, ISelectionHost host)
    {
        if (view.Style is not { } style || view.Services is not { } services) return;
        var size = style.FontSize * 0.75;
        var cellStyle = new MarkdownStyle
        {
            FontSize = size,
            LineHeight = size * 1.9,
            FontFamilies = style.FontFamilies,
            MonospaceFontFamilies = style.MonospaceFontFamilies,
            IsDark = style.IsDark,
            ForegroundColor = style.ForegroundColor,
            SecondaryForegroundColor = style.SecondaryForegroundColor,
            LinkForegroundColor = style.LinkForegroundColor,
            SelectionBackgroundColor = style.SelectionBackgroundColor,
            SearchHighlightBackgroundColor = style.SearchHighlightBackgroundColor,
            SearchCurrentBackgroundColor = style.SearchCurrentBackgroundColor,
            InlineCodeForegroundColor = style.InlineCodeForegroundColor,
            InlineCodeBackgroundColor = style.InlineCodeBackgroundColor,
            CodeBackgroundColor = style.CodeBackgroundColor,
            CodeBorderColor = style.CodeBorderColor
        };
        var context = new RenderContext(cellStyle, services, view.Selection, 0, null, imageBaseUri: view.ImageBaseUri);
        var tables = new Dictionary<int, Entry>(_tables.Count);
        foreach (var entry in _tables) tables.Add(entry.Key, entry);
        foreach (var segment in host.RealizedSegments())
        {
            if (segment is not TextSegmentView cell || !tables.TryGetValue(cell.Key.BlockKey, out var entry)) continue;
            var block = entry.Block;
            var columns = entry.Table.ColumnStyles.Length;
            if (columns == 0 || block.Columns.Length != columns) continue;
            var column = cell.Key.Segment % columns;
            var row = cell.Key.Segment / columns;
            if (row >= block.Rows.Length || row >= entry.Table.Rows.Length) continue;
            var header = block.Rows[row].IsHeader;
            var align = block.Columns[column] switch
            {
                TableAlignment.Center => AwAUI.Text.TextAlign.Center,
                TableAlignment.Right => AwAUI.Text.TextAlign.Right,
                _ => AwAUI.Text.TextAlign.Left
            };
            if (cell.Element?.Parent is { } container)
            {
                var columnStyle = entry.Table.ColumnStyles[column];
                var width = columnStyle["width:".Length..columnStyle.IndexOf(';')];
                container.SetStyleOverride("flex", "1 1 " + width);
                container.SetStyleOverride("min-width", "52px");
                container.SetStyleOverride("padding", "10px 13px");
                if (header && column == 0 && container.Parent is { } rowElement)
                    rowElement.SetStyleOverride("background-color", "var(--accent-soft)");
            }
            if (entry.Table.Rows[row][column].AsSpan().IndexOfAny("[]<>${}") >= 0) continue;
            cell.Set(context, cell.Key, cell.Content, size, header ? FontWeight.SemiBold : FontWeight.Normal, null, align);
        }
    }

    private List<Placement> Prefix(int count)
    {
        var result = new List<Placement>(_tables.Count);
        for (var i = 0; i < count; i++) result.Add(Bars[i]);
        return result;
    }
}
