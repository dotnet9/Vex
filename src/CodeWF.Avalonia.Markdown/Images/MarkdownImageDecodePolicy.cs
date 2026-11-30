namespace CodeWF.Avalonia.Markdown.Controls;

/// <summary>
/// 正文图片分桶解码策略：显示用位图按「估算显示宽度 × 渲染缩放」取目标宽，只降不升。
/// 桶间向上取桶保证清晰度；低于最小桶按需精确；达到桶顶则保持原图宽（不为超宽容器
/// 无上限放大内存）。已知原图宽来自尺寸缓存（MarkdownImage.DimensionCachePathResolver），
/// 未知（首看）返回 null 走全尺寸解码，解码结果回填尺寸缓存后稳态吃降采样红利。
/// 预览窗/另存始终使用原始字节，不受本策略影响。参照 TKCode.Arc 图片管线的
/// 按显示宽度分桶解码 + 密度上限思路（MIT，tkcode-arc-streammark 参照分析）。
/// </summary>
public static class MarkdownImageDecodePolicy
{
    internal static readonly int[] Buckets = [480, 768, 1024, 1440, 2048];

    /// <summary>
    /// 选择解码目标宽。<paramref name="naturalWidth"/> 未知（null 或非正）返回 null；
    /// 目标永远 ≤ 原图宽（不放大）。<paramref name="renderScaling"/> ≤ 0 按 1 处理。
    /// </summary>
    public static int? SelectTargetWidth(int? naturalWidth, double? displayWidth, double renderScaling = 1)
    {
        if (naturalWidth is not { } natural || natural <= 0)
        {
            return null;
        }

        var scale = renderScaling > 0 ? renderScaling : 1;
        var desired = displayWidth is { } width && width > 0
            ? width * scale
            : Math.Min(natural, Buckets[^1]);

        if (desired >= Buckets[^1])
        {
            // 有明确显示宽：容器确实宽，保持原图宽；无线索（displayWidth 缺省）：按桶顶封顶。
            return displayWidth is null ? Math.Min(natural, Buckets[^1]) : natural;
        }

        if (desired <= Buckets[0])
        {
            return Math.Min((int)Math.Ceiling(desired), natural);
        }

        foreach (var bucket in Buckets)
        {
            if (bucket >= desired)
            {
                return Math.Min(bucket, natural);
            }
        }

        return natural;
    }
}
