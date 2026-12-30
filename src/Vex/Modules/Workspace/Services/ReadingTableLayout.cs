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
    private sealed record Entry(TableBlock Block, DocumentTable Table, Element Slot, Element Wrapper)
    {
        internal int Key => Block.Key;
    }
    private readonly List<Entry> _tables = [];
    private StreamMark.Core.Streaming.DocumentSnapshot? _snapshot;
    private Element? _container;
    private MarkdownStyle? _style;
    private bool _formatted;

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
                item.Wrapper.SetStyleOverride("margin-bottom", null);
            }
            _tables.Clear();
            _container = container;
            _snapshot = snapshot;
            _style = view?.Style;
            _formatted = false;
            if (container is not null && snapshot is not null)
            {
                for (var index = 0; index < snapshot.Count; index++)
                {
                    if (snapshot[index] is not TableBlock block) continue;
                    var wrapper = container.ElementChildren[index];
                    var children = wrapper.ElementChildren;
                    if (children.Count == 0 || children[0].ElementChildren.Count != 2) continue;
                    var raw = host!.GetSource(0, block.Range.Start, block.Range.Length).TrimEnd('\r', '\n');
                    if (DocumentTable.TryParse(raw) is not { } table) continue;
                    var slot = children[0].ElementChildren[0];
                    slot.SetStyleOverride("height", "47px");
                    slot.SetStyleOverride("visibility", "hidden");
                    wrapper.SetStyleOverride("margin-bottom", "-3px");
                    _tables.Add(new Entry(block, table, slot, wrapper));
                }
            }
        }
        if (body is null || _tables.Count == 0)
        {
            if (Bars.Count == 0) return false;
            Bars = [];
            return true;
        }
        var changed = false;
        if (!_formatted && view is not null)
        {
            _formatted = FormatCells(view, host!);
            changed |= _formatted;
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
        if (placements is not null || Bars.Count != count) changed = true;
        if (placements is null && Bars.Count == count) return changed;
        Bars = placements ?? Prefix(count);
        return true;
    }

    private bool FormatCells(MarkdownView view, ISelectionHost host)
    {
        if (view.Style is not { } style || view.Services is not { } services) return false;
        var size = style.FontSize;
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
        var styledTables = new HashSet<int>();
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
                var borderColor = StreamMark.AwAUI.Rendering.MarkdownStyle.ToCss(style.TableBorderColor);
                container.SetStyleOverride("flex", "1 1 " + width);
                container.SetStyleOverride("min-width", "52px");
                container.SetStyleOverride("padding", "10px 13px");
                container.SetStyleOverride("border-left", "1px solid " + borderColor);
                if (column == columns - 1) container.SetStyleOverride("border-right", "1px solid " + borderColor);
                if (header && column == 0 && container.Parent is { } rowElement)
                {
                    rowElement.SetStyleOverride("background-color", "var(--accent-soft)");
                    if (rowElement.Parent is { } tableElement)
                    {
                        tableElement.SetStyleOverride("border-top-width", "2px");
                        styledTables.Add(entry.Key);
                    }
                }
                if (!header && container.Parent is { } bodyRow)
                {
                    bodyRow.SetStyleOverride("border-top", "1px solid " + borderColor);
                    bodyRow.SetStyleOverride("border-bottom", "1px solid " + borderColor);
                }
            }
            if (entry.Table.Rows[row][column].AsSpan().IndexOfAny("[]<>${}") >= 0) continue;
            cell.Set(context, cell.Key, cell.Content, size, header ? FontWeight.SemiBold : FontWeight.Normal, null, align);
        }
        return styledTables.Count == _tables.Count;
    }

    private List<Placement> Prefix(int count)
    {
        var result = new List<Placement>(_tables.Count);
        for (var i = 0; i < count; i++) result.Add(Bars[i]);
        return result;
    }
}
