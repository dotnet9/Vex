using System;
using System.Collections.Generic;



namespace CodeWF.Avalonia.Markdown.Controls;

public static class WindowedRealization
{
        public static bool[] Resolve(
        IReadOnlyList<double> heights,
        IReadOnlyList<bool> pinned,
        double spacing,
        double windowTop,
        double windowBottom)
    {
        var result = new bool[heights.Count];
        var noWindow = double.IsNegativeInfinity(windowTop) || double.IsPositiveInfinity(windowBottom);
        var y = 0d;
        for (var i = 0; i < heights.Count; i++)
        {
            var height = Math.Max(0, heights[i]);
            result[i] = noWindow
                        || (i < pinned.Count && pinned[i])
                        || (y + height >= windowTop && y <= windowBottom);
            y += height + spacing;
        }

        return result;
    }

        public static (double Top, double Bottom) ResolveWindow(
        double offsetY,
        double viewportHeight,
        double overscanViewports)
    {
        var height = double.IsFinite(viewportHeight) && viewportHeight > 0 ? viewportHeight : 0d;
        if (height <= 0)
        {
            return (double.NegativeInfinity, double.PositiveInfinity);
        }

        var margin = Math.Max(0, overscanViewports) * height;
        return (offsetY - margin, offsetY + height + margin);
    }

        public static bool[] ResolveInPlace(
        IReadOnlyList<double> heights,
        IReadOnlyList<bool> pinned,
        IReadOnlyList<bool> realized,
        IReadOnlyList<bool> inWindow,
        bool hasWindow,
        double keepAliveBudget,
        double keepAliveMinItemHeight,
        int keepAliveUnknownCount,
        IReadOnlyList<bool>? keepAliveCandidate = null,
        bool scrollDown = true)
    {
        var result = new bool[heights.Count];
        var budget = double.IsFinite(keepAliveBudget) && keepAliveBudget > 0 ? keepAliveBudget : 0d;
        var unknownQuota = Math.Max(0, keepAliveUnknownCount);
        if (!hasWindow || budget <= 0 && unknownQuota == 0)
        {
            return result;
        }

        var candidates = new List<int>();
        for (var i = 0; i < heights.Count; i++)
        {
            if (keepAliveCandidate is not null && !IsCandidate(keepAliveCandidate, i))
            {
                continue;
            }

            if (!IsRealized(realized, i)
                || IsPinned(pinned, i)
                || IsInWindow(inWindow, i))
            {
                continue;
            }

            candidates.Add(i);
        }

        
        if (unknownQuota > 0)
        {
            var unknownCandidates = new List<int>();
            foreach (var index in candidates)
            {
                if (IsUnknown(heights, index))
                {
                    unknownCandidates.Add(index);
                }
            }

            foreach (var index in OrderUnknownByProximity(heights, inWindow, unknownCandidates, scrollDown))
            {
                if (unknownQuota == 0)
                {
                    break;
                }

                result[index] = true;
                unknownQuota--;
            }
        }

        if (budget <= 0)
        {
            return result;
        }

        
        var known = new List<int>();
        var minHeight = double.IsFinite(keepAliveMinItemHeight) && keepAliveMinItemHeight > 0
            ? keepAliveMinItemHeight
            : 0d;
        foreach (var index in candidates)
        {
            if (result[index] || IsUnknown(heights, index) || ItemHeight(heights, index) < minHeight)
            {
                continue;
            }

            known.Add(index);
        }

        known.Sort((left, right) => ItemHeight(heights, right).CompareTo(ItemHeight(heights, left)));
        foreach (var index in known)
        {
            var height = ItemHeight(heights, index);
            if (height > budget)
            {
                continue;
            }

            result[index] = true;
            budget -= height;
        }

        return result;
    }

        private static List<int> OrderUnknownByProximity(
        IReadOnlyList<double> heights,
        IReadOnlyList<bool> inWindow,
        List<int> unknownCandidates,
        bool scrollDown)
    {
        var result = new List<int>(unknownCandidates.Count);
        var firstInWindow = -1;
        var lastInWindow = -1;
        for (var i = 0; i < heights.Count; i++)
        {
            if (!IsInWindow(inWindow, i))
            {
                continue;
            }

            if (firstInWindow < 0)
            {
                firstInWindow = i;
            }

            lastInWindow = i;
        }

        if (firstInWindow < 0)
        {
            
            result.AddRange(unknownCandidates);
            return result;
        }

        var windowTop = CumulativeTop(heights, firstInWindow);
        var windowBottom = CumulativeTop(heights, lastInWindow) + ItemHeight(heights, lastInWindow);

        var above = new List<int>();
        var below = new List<int>();
        foreach (var index in unknownCandidates)
        {
            if (index < firstInWindow)
            {
                above.Add(index);
            }
            else
            {
                below.Add(index);
            }
        }

        above.Reverse();
        var aboveCursor = 0;
        var belowCursor = 0;
        while (aboveCursor < above.Count || belowCursor < below.Count)
        {
            if (aboveCursor >= above.Count)
            {
                result.Add(below[belowCursor++]);
                continue;
            }

            if (belowCursor >= below.Count)
            {
                result.Add(above[aboveCursor++]);
                continue;
            }

            var aboveIndex = above[aboveCursor];
            var belowIndex = below[belowCursor];
            var aboveDistance = windowTop - CumulativeTop(heights, aboveIndex) - ItemHeight(heights, aboveIndex);
            var belowDistance = CumulativeTop(heights, belowIndex) - windowBottom;
            if (scrollDown ? aboveDistance <= belowDistance : aboveDistance < belowDistance)
            {
                result.Add(above[aboveCursor++]);
            }
            else
            {
                result.Add(below[belowCursor++]);
            }
        }

        return result;
    }

    private static double CumulativeTop(IReadOnlyList<double> heights, int index)    {
        var top = 0d;
        for (var i = 0; i < index && i < heights.Count; i++)
        {
            top += ItemHeight(heights, i);
        }

        return top;
    }

    private static bool IsRealized(IReadOnlyList<bool> realized, int index) =>
        index < realized.Count && realized[index];

    private static bool IsCandidate(IReadOnlyList<bool> candidate, int index) =>
        index < candidate.Count && candidate[index];

    private static bool IsPinned(IReadOnlyList<bool> pinned, int index) =>
        index < pinned.Count && pinned[index];

    private static bool IsInWindow(IReadOnlyList<bool> inWindow, int index) =>
        index < inWindow.Count && inWindow[index];

    private static bool IsUnknown(IReadOnlyList<double> heights, int index) =>
        index >= heights.Count || !double.IsFinite(heights[index]) || heights[index] <= 0;

    private static double ItemHeight(IReadOnlyList<double> heights, int index) =>
        index < heights.Count && double.IsFinite(heights[index]) ? Math.Max(0, heights[index]) : 0d;
}
