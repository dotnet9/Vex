using System.Collections.Generic;
using AwAUI.UI;
using StreamMark.AwAUI;
using StreamMark.AwAUI.Selection;
using StreamMark.Core.Model;

namespace Vex.Modules.Workspace.Services;

internal sealed class ReadingBlockStyles
{
    private Dictionary<Element, bool> _styled = [];
    private StreamMark.Core.Streaming.DocumentSnapshot? _snapshot;
    private MarkdownView? _view;
    private double _size;

    internal void Apply(MarkdownView? view, double size)
    {
        var snapshot = view?.Snapshot;
        if (_view == view && _snapshot == snapshot && _size == size) return;
        var next = new Dictionary<Element, bool>();
        if (view is not null && snapshot is not null)
        {
            var host = (ISelectionHost)view;
            if (host.HostElement is not { } container || container.ElementChildren.Count < snapshot.Count) return;
            var i = 0;
            foreach (var block in snapshot.Blocks)
            {
                var wrapper = container.ElementChildren[i++];
                if (block is not (HeadingBlock { Level: 2 } or QuoteBlock)) continue;
                if (wrapper.ElementChildren.Count == 0) return;
                next[wrapper.ElementChildren[0]] = block is HeadingBlock;
            }
        }
        foreach (var (element, heading) in _styled)
        {
            if (!next.TryGetValue(element, out var current) || current != heading)
                SetStyle(element, heading, false);
        }
        foreach (var (element, heading) in next)
        {
            if (!_styled.TryGetValue(element, out var previous) || previous != heading)
                SetStyle(element, heading, true);
        }
        _styled = next;
        _view = view;
        _snapshot = snapshot;
        _size = size;
    }

    private static void SetStyle(Element element, bool heading, bool enabled)
    {
        if (heading)
        {
            element.SetStyleOverride("border-left-width", enabled ? "3px" : null);
            element.SetStyleOverride("border-left-style", enabled ? "solid" : null);
            element.SetStyleOverride("border-left-color", enabled ? "var(--accent)" : null);
            element.SetStyleOverride("padding-left", enabled ? "14px" : null);
        }
        else
        {
            element.SetStyleOverride("padding-top", enabled ? "9px" : null);
            element.SetStyleOverride("padding-bottom", enabled ? "8px" : null);
        }
    }
}
