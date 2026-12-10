namespace CodeWF.Avalonia.Markdown.Mermaid.Extra;

/// <summary>最简分层布局（UseCase/AgentFlow 等图论家族共用）：最长路径定层、
/// 声明序稳定排序、单轮父重心排序减交叉、层内留白。不做完整 Sugiyama——
/// 自建家族的目标是「文档级可读」，不是大数据集最优。位置语义一律为节点左上角。</summary>
internal static class ExtraLayeredLayout
{
    internal sealed record Result(IReadOnlyDictionary<string, (double X, double Y)> Positions, double Width, double Height);

    /// <summary>order 为节点声明序（层内稳定排序的兜底）；sizes 为已测好的节点尺寸。</summary>
    public static Result Arrange(
        IReadOnlyList<string> order,
        IReadOnlyDictionary<string, (double W, double H)> sizes,
        IReadOnlyList<(string From, string To)> edges,
        bool horizontal,
        double nodeGap = 32,
        double layerGap = 72)
    {
        var orderIndex = new Dictionary<string, int>(StringComparer.Ordinal);
        for (var i = 0; i < order.Count; i++) orderIndex.TryAdd(order[i], i);

        var rank = order.ToDictionary(id => id, _ => 0, StringComparer.Ordinal);

        // 最长路径分层：沿边松弛 rank[to] ≥ rank[from]+1；环用迭代上限截断（order.Count 轮后必收敛）。
        for (var round = 0; round < order.Count + 1; round++)
        {
            var changed = false;
            foreach (var (from, to) in edges)
            {
                if (!rank.TryGetValue(from, out var sourceRank) || !rank.TryGetValue(to, out var targetRank)) continue;
                if (targetRank < sourceRank + 1 && sourceRank + 1 < order.Count)
                {
                    rank[to] = sourceRank + 1;
                    changed = true;
                }
            }
            if (!changed) break;
        }

        var layers = order
            .GroupBy(id => rank[id])
            .OrderBy(group => group.Key)
            .Select(group => group.ToList())
            .ToList();

        // 单轮父重心排序：层内按「父节点在上一层的位置均值」排，减少边交叉；无父者按声明序沉底。
        for (var index = 1; index < layers.Count; index++)
        {
            var layer = layers[index];
            var previous = layers[index - 1];
            double Key(string id)
            {
                var parents = edges.Where(e => e.To == id && rank.TryGetValue(e.From, out var r) && r == rank[id] - 1)
                    .Select(e => e.From)
                    .Select(p => previous.IndexOf(p) is var i && i >= 0 ? i : previous.Count)
                    .ToList();
                return parents.Count == 0 ? previous.Count : parents.Average();
            }
            layer.Sort((a, b) =>
            {
                var comparison = Key(a).CompareTo(Key(b));
                return comparison != 0 ? comparison : orderIndex[a].CompareTo(orderIndex[b]);
            });
        }

        // 逐层放置：主轴按层累计，交叉轴各层内容整体居中，层内节点间留 nodeGap。
        var positions = new Dictionary<string, (double X, double Y)>(StringComparer.Ordinal);
        var layerExtents = layers
            .Select(layer => layer.Sum(id => (horizontal ? sizes[id].W : sizes[id].H) + nodeGap) - nodeGap)
            .ToList();
        var crossExtent = layerExtents.Count == 0 ? 0 : layerExtents.Max();
        double mainOffset = 0, maxMain = 0;

        for (var index = 0; index < layers.Count; index++)
        {
            var layer = layers[index];
            var crossOffset = (crossExtent - layerExtents[index]) / 2;
            foreach (var id in layer)
            {
                var (w, h) = sizes[id];
                positions[id] = horizontal ? (mainOffset, crossOffset) : (crossOffset, mainOffset);
                crossOffset += (horizontal ? h : w) + nodeGap;
            }
            var layerMain = layer.Count == 0 ? 0 : layer.Max(id => horizontal ? sizes[id].W : sizes[id].H);
            maxMain = Math.Max(maxMain, layerMain);
            mainOffset += layerMain + layerGap;
        }

        var width = horizontal ? Math.Max(mainOffset - layerGap, maxMain) : crossExtent;
        var height = horizontal ? crossExtent : Math.Max(mainOffset - layerGap, maxMain);
        return new Result(positions, width, height);
    }
}
