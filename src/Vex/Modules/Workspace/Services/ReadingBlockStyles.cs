using System;
using System.Collections.Generic;
using System.Globalization;
using AwAUI.UI;
using StreamMark.AwAUI;
using StreamMark.AwAUI.Selection;
using StreamMark.Core.Model;

namespace Vex.Modules.Workspace.Services;

internal sealed class ReadingBlockStyles
{
    private const double BaseGap = 12;
    private const double BaseSize = 16;
    private Dictionary<Element, bool> _styled = [];
    private Dictionary<Element, (string Property, string Value)> _spacing = [];
    private StreamMark.Core.Streaming.DocumentSnapshot? _snapshot;
    private MarkdownView? _view;
    private double _size;

    internal void Apply(MarkdownView? view, double size)
    {
        var snapshot = view?.Snapshot;
        if (_view == view && _snapshot == snapshot && _size == size) return;
        var styled = new Dictionary<Element, bool>();
        var spacing = new Dictionary<Element, (string Property, string Value)>();
        if (view is not null && snapshot is not null)
        {
            var host = (ISelectionHost)view;
            if (host.HostElement is not { } container || container.ElementChildren.Count < snapshot.Count) return;
            var i = 0;
            MarkdownBlock? previous = null;
            foreach (var block in snapshot.Blocks)
            {
                var wrapper = container.ElementChildren[i++];
                if (wrapper.ElementChildren.Count == 0)
                {
                    previous = block;
                    continue;
                }
                var inner = wrapper.ElementChildren[0];
                if (previous is not null && Margin(previous) is { } before && Margin(block) is { } after)
                {
                    var gap = Math.Max(before.Bottom, after.Top) + (previous is TableBlock ? 1 : 0);
                    spacing[wrapper] = ("margin-top", Px(gap * size - BaseGap - Overhang(previous, size) - Shift(block, size)));
                }
                if (block is HeadingBlock { Level: 2 } or HeadingBlock { Level: 3 })
                {
                    spacing[inner] = ("margin-top", "0");
                    if (block is HeadingBlock { Level: 2 }) styled[inner] = true;
                }
                else if (block is QuoteBlock) styled[inner] = false;
                else if (block is ListBlock { IsLoose: false })
                {
                    for (var item = 0; item < inner.ElementChildren.Count - 1; item++)
                    {
                        spacing[inner.ElementChildren[item]] = ("margin-bottom", Px(0.04 * size - 4));
                    }
                }
                previous = block;
            }
        }
        foreach (var (element, style) in _spacing)
        {
            if (!spacing.TryGetValue(element, out var current) || current != style) element.SetStyleOverride(style.Property, null);
        }
        foreach (var (element, style) in spacing)
        {
            if (!_spacing.TryGetValue(element, out var before) || before != style) element.SetStyleOverride(style.Property, style.Value);
        }
        foreach (var (element, heading) in _styled)
        {
            if (!styled.TryGetValue(element, out var current) || current != heading)
                SetStyle(element, heading, false);
        }
        foreach (var (element, heading) in styled)
        {
            if (!_styled.TryGetValue(element, out var before) || before != heading)
                SetStyle(element, heading, true);
        }
        _styled = styled;
        _spacing = spacing;
        _view = view;
        _snapshot = snapshot;
        _size = size;
    }

    private static string Px(double value) => Math.Round(value).ToString(CultureInfo.InvariantCulture) + "px";

    private static (double Top, double Bottom)? Margin(MarkdownBlock block) => block switch
    {
        HeadingBlock { Level: 1 } => (0, 1.1),
        HeadingBlock { Level: 2 } => (2.52, 0.868),
        HeadingBlock { Level: 3 } => (1.5525, 0.4025),
        ParagraphBlock => (0, 0.85),
        ListBlock => (0.5, 1.15),
        QuoteBlock => (1.1, 1.1),
        TableBlock => (1, 1),
        _ => null,
    };

    private static double Overhang(MarkdownBlock block, double size) => size / BaseSize * block switch
    {
        HeadingBlock { Level: 1 } => 5.6,
        HeadingBlock { Level: 2 } => 0.75,
        HeadingBlock { Level: 3 } => 6.44,
        ParagraphBlock => 0.9,
        ListBlock { IsLoose: false } => 0.4,
        QuoteBlock => -0.6,
        TableBlock => -1.93,
        _ => 0,
    };

    private static double Shift(MarkdownBlock block, double size) => size / BaseSize * block switch
    {
        HeadingBlock { Level: 2 } => 2,
        HeadingBlock { Level: 3 } => 2.75,
        ListBlock { IsLoose: false } => 2,
        QuoteBlock => 1,
        _ => 0,
    };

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
