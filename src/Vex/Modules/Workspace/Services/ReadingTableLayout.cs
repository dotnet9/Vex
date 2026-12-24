using System;
using System.Collections.Generic;
using AwAUI.UI;
using StreamMark.AwAUI;
using StreamMark.AwAUI.Selection;
using StreamMark.Core.Model;

namespace Vex.Modules.Workspace.Services;

internal sealed class ReadingTableLayout
{
    internal sealed record Placement(int Key, DocumentTable Table, float Left, float Top, float Width)
    {
        internal string Position => FormattableString.Invariant($"left:{Left:0.##}px;top:{Top:0.##}px;width:{Width:0.##}px;");
    }
    private sealed record Entry(int Key, DocumentTable Table, Element Slot);
    private readonly List<Entry> _tables = [];
    private StreamMark.Core.Streaming.DocumentSnapshot? _snapshot;
    private Element? _container;

    internal IReadOnlyList<Placement> Bars { get; private set; } = [];

    internal bool Update(MarkdownView? view, Element? body)
    {
        var host = (ISelectionHost?)view;
        var container = host?.HostElement;
        var snapshot = view?.Snapshot;
        if (container != _container || snapshot != _snapshot)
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
                    _tables.Add(new Entry(block.Key, table, slot));
                }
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

    private List<Placement> Prefix(int count)
    {
        var result = new List<Placement>(_tables.Count);
        for (var i = 0; i < count; i++) result.Add(Bars[i]);
        return result;
    }
}
