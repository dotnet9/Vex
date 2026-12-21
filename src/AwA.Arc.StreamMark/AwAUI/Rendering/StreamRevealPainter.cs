using System.Collections.Concurrent;
using AwAUI;
using AwAUI.Graphics;
using AwAUI.Graphics.Text;
using AwAUI.Text;
using StreamMark.Core.Model;

namespace StreamMark.AwAUI.Rendering;

internal readonly record struct LocalRevealBatch(int Start, int End, TimeSpan Time);

/// <summary>
/// 负责将 <see cref="StreamRevealOptions"/> 对应的 6 种入场渲染效果（Fade / SoftEdge / Decode / PixelTrail / BlurIn / Rise）
/// 以零重排、零额外控件分配的方式绘制到 <see cref="DrawingContext"/>。
/// </summary>
internal sealed class StreamRevealPainter
{
    private const string AsciiCipherAlphabet = "0123456789abcdefghijklmnopqrstuvwxyz";
    private const string WideCipherAlphabet = "0123456789ABCDEF#%&+*~";

    // 按 0.1px 步长缓存高斯模糊 Filter，避免 60fps 动画帧每帧分配 Filter 实例
    private static readonly ConcurrentDictionary<int, Filter> s_blurFilterCache = new();

    private readonly List<int> _breakScratch = new(16);
    private readonly List<float> _progressScratch = new(16);
    private readonly List<int> _bucketEndScratch = new(16);
    private readonly List<Rect> _rectScratch = new(8);
    private readonly Dictionary<long, TextLayout> _glyphCache = new();
    private int[]? _cachedBreaks;
    private TextEngine? _glyphCacheEngine;
    private IReadOnlyList<string>? _glyphCacheFamilies;

    public static Filter GetCachedBlurFilter(float sigma)
    {
        var key = Math.Clamp((int)MathF.Round(sigma * 10f), 1, 200);
        return s_blurFilterCache.GetOrAdd(key, static k => new Filter(FilterOperation.Blur(k * 0.1f)));
    }

    public static double GetMaxKeepSeconds(StreamRevealOptions options, double effectiveCps, int batchLength)
    {
        var baseSec = options.GetEffectiveDuration(effectiveCps).TotalSeconds;
        if (baseSec <= 0) return 0;
        if (options.Kind is StreamRevealKind.SoftEdge or StreamRevealKind.Decode or StreamRevealKind.PixelTrail && batchLength > 1)
        {
            var cps = Math.Clamp(options.CharsPerSecond is > 0 ? options.CharsPerSecond.Value : effectiveCps, 20.0, 400.0);
            var intra = Math.Min((batchLength - 1) / cps, baseSec * 0.65);
            return baseSec + intra;
        }
        return baseSec;
    }

    public bool Paint(
        DrawingContext dc,
        TextEngine textEngine,
        TextLayout layout,
        Point origin,
        string text,
        float fontSize,
        Color baseForeground,
        IReadOnlyList<string> fontFamilies,
        StreamRevealOptions options,
        double effectiveCps,
        IReadOnlyList<LocalRevealBatch> batches,
        TimeSpan now)
    {
        var len = text.Length;
        if (len == 0 || batches.Count == 0 || options.Kind == StreamRevealKind.None)
        {
            layout.Paint(dc, origin);
            return false;
        }

        var durationSec = options.GetEffectiveDuration(effectiveCps).TotalSeconds;
        if (durationSec <= 0.001)
        {
            layout.Paint(dc, origin);
            return false;
        }

        var cps = Math.Clamp(options.CharsPerSecond is > 0 ? options.CharsPerSecond.Value : effectiveCps, 20.0, 400.0);

        return options.Kind switch
        {
            StreamRevealKind.Fade => PaintFade(dc, layout, origin, len, batches, now, durationSec),
            StreamRevealKind.SoftEdge => PaintSoftEdge(dc, layout, origin, len, baseForeground, options, batches, now, durationSec, cps),
            StreamRevealKind.Decode => PaintDecode(dc, textEngine, layout, origin, text, fontSize, baseForeground, fontFamilies, options, batches, now, durationSec, cps),
            StreamRevealKind.PixelTrail => PaintPixelTrail(dc, layout, origin, text, baseForeground, options, batches, now, durationSec, cps),
            StreamRevealKind.BlurIn => PaintBlurOrRise(dc, layout, origin, len, options, batches, now, durationSec, isRise: false),
            StreamRevealKind.Rise => PaintBlurOrRise(dc, layout, origin, len, options, batches, now, durationSec, isRise: true),
            _ => PaintPlain(dc, layout, origin),
        };
    }

    private static bool PaintPlain(DrawingContext dc, TextLayout layout, Point origin)
    {
        layout.Paint(dc, origin);
        return false;
    }

    private bool PaintFade(
        DrawingContext dc,
        TextLayout layout,
        Point origin,
        int textLen,
        IReadOnlyList<LocalRevealBatch> batches,
        TimeSpan now,
        double durationSec)
    {
        BuildTimeBuckets(batches, textLen, now, durationSec, maxBuckets: 8);
        if (_breakScratch.Count == 0)
        {
            layout.Paint(dc, origin);
            return false;
        }

        var breaks = GetOrReuseBreaks();
        var segCount = breaks.Length + 1;
        Span<int> labels = segCount <= 32 ? stackalloc int[segCount] : new int[segCount];
        for (var i = 0; i < segCount; i++) labels[i] = i;

        if (breaks[0] > 0)
        {
            layout.Paint(dc, origin, breaks, labels, 0);
        }

        for (var i = 1; i < segCount; i++)
        {
            var t = _progressScratch[i];
            var op = Math.Clamp(EaseOutQuad(t), 0.04f, 1f);
            if (op >= 0.995f)
            {
                layout.Paint(dc, origin, breaks, labels, i);
            }
            else if (op > 0.01f)
            {
                dc.PushLayer(new LayerOptions(op));
                layout.Paint(dc, origin, breaks, labels, i);
                dc.PopLayer();
            }
        }
        return true;
    }

    private bool PaintSoftEdge(
        DrawingContext dc,
        TextLayout layout,
        Point origin,
        int textLen,
        Color baseForeground,
        StreamRevealOptions options,
        IReadOnlyList<LocalRevealBatch> batches,
        TimeSpan now,
        double durationSec,
        double cps)
    {
        BuildSpatialBuckets(batches, textLen, now, durationSec, cps, maxBuckets: 16);
        if (_breakScratch.Count == 0)
        {
            layout.Paint(dc, origin);
            return false;
        }

        var breaks = GetOrReuseBreaks();
        var segCount = breaks.Length + 1;
        Span<int> labels = segCount <= 32 ? stackalloc int[segCount] : new int[segCount];
        for (var i = 0; i < segCount; i++) labels[i] = i;

        if (breaks[0] > 0)
        {
            layout.Paint(dc, origin, breaks, labels, 0);
        }

        var isLightFg = RelativeLuminance(baseForeground) > 0.45f;
        var baseHue = (options.HueDegrees + 150.0) % 360.0;
        if (baseHue < 0) baseHue += 360.0;
        var tint = (float)Math.Clamp(options.Tint, 0.0, 1.0);
        var baseAlpha = Math.Clamp(baseForeground.A, 0f, 1f);

        for (var i = 1; i < segCount; i++)
        {
            var t = Math.Clamp(_progressScratch[i], 0f, 1f);
            if (t >= 0.995f)
            {
                layout.Paint(dc, origin, breaks, labels, i);
                continue;
            }

            var alpha = Math.Clamp(SmoothStep(0f, 1f, t), 0.04f, 1f);
            var hue = (baseHue + (1f - t) * 85.0) % 360.0;
            var rainbow = HslToColor(hue, isLightFg ? 0.85 : 0.78, isLightFg ? 0.72 : 0.56);
            var tintWeight = tint * MathF.Pow(1f - t, 0.72f);
            var blended = LerpColor(baseForeground, rainbow, tintWeight);
            var finalColor = blended.WithAlpha(baseAlpha * alpha);
            layout.Paint(dc, origin, breaks, labels, i, new Paint(finalColor));
        }

        return true;
    }

    private bool PaintDecode(
        DrawingContext dc,
        TextEngine textEngine,
        TextLayout layout,
        Point origin,
        string text,
        float fontSize,
        Color baseForeground,
        IReadOnlyList<string> fontFamilies,
        StreamRevealOptions options,
        IReadOnlyList<LocalRevealBatch> batches,
        TimeSpan now,
        double durationSec,
        double cps)
    {
        var len = text.Length;
        var activeStart = Math.Clamp(batches[0].Start, 0, len);
        if (activeStart >= len)
        {
            layout.Paint(dc, origin);
            return false;
        }

        // 找出仍在乱码闪烁区（t < 0.82）的最早位置，以及锁定期（0.82 <= t < 1）的区间
        var firstScramble = len;
        var firstLocking = len;
        for (var i = activeStart; i < len; i++)
        {
            var t = EvaluateSpatialProgress(batches, i, now, durationSec, cps);
            if (t < 0.82f)
            {
                firstScramble = Math.Min(firstScramble, i);
                break;
            }
            if (t < 0.995f)
            {
                firstLocking = Math.Min(firstLocking, i);
            }
        }

        if (firstScramble == len && firstLocking == len)
        {
            layout.Paint(dc, origin);
            return false;
        }

        // 用断点把文本分为：[0..stableEnd) 正常绘制，[stableEnd..firstScramble) 锁定过渡，[firstScramble..len) 跳过真实字形改绘占位字形
        var stableEnd = Math.Min(firstLocking, firstScramble);
        _breakScratch.Clear();
        if (stableEnd > 0 && stableEnd < len) _breakScratch.Add(stableEnd);
        if (firstScramble > stableEnd && firstScramble < len) _breakScratch.Add(firstScramble);

        if (_breakScratch.Count == 0)
        {
            if (stableEnd >= len)
            {
                layout.Paint(dc, origin);
                return false;
            }
            // 全段都处于锁定或解码中
            if (firstScramble > 0)
            {
                // stableEnd == 0 && firstScramble == len -> 处于锁定期
                var lockT = EvaluateSpatialProgress(batches, 0, now, durationSec, cps);
                var lockColor = ComputeDecodeLockColor(baseForeground, lockT, options.Strength);
                layout.Paint(dc, origin, new Paint(lockColor));
            }
        }
        else
        {
            var breaks = GetOrReuseBreaks();
            var segCount = breaks.Length + 1;
            Span<int> labels = segCount <= 16 ? stackalloc int[segCount] : new int[segCount];
            for (var i = 0; i < segCount; i++) labels[i] = i;

            if (stableEnd > 0)
            {
                layout.Paint(dc, origin, breaks, labels, 0);
            }
            if (firstScramble > stableEnd)
            {
                var segIdx = stableEnd > 0 ? 1 : 0;
                var mid = (stableEnd + firstScramble) / 2;
                var lockT = EvaluateSpatialProgress(batches, mid, now, durationSec, cps);
                var lockColor = ComputeDecodeLockColor(baseForeground, lockT, options.Strength);
                layout.Paint(dc, origin, breaks, labels, segIdx, new Paint(lockColor));
            }
        }

        // 绘制 [firstScramble..len) 的淡彩色闪烁占位字形
        if (firstScramble < len)
        {
            EnsureGlyphCache(textEngine, fontFamilies);
            var flickerMs = Math.Max(16.0, options.FlickerInterval.TotalMilliseconds);
            var tick = (long)(now.TotalMilliseconds / flickerMs);
            var strength = (float)Math.Clamp(options.Strength, 0.05, 1.0);
            var isLightFg = RelativeLuminance(baseForeground) > 0.45f;
            var baseAlpha = Math.Clamp(baseForeground.A, 0f, 1f);

            for (var idx = firstScramble; idx < len; idx++)
            {
                var ch = text[idx];
                if (char.IsWhiteSpace(ch) || char.IsControl(ch) || ch == InlineObject.Placeholder)
                {
                    continue;
                }
                if (char.IsLowSurrogate(ch)) continue;

                var t = EvaluateSpatialProgress(batches, idx, now, durationSec, cps);
                if (t >= 0.82f)
                {
                    // 偶尔夹在中间的已锁定字符直接用单字占位画真实字形
                    DrawSingleGlyphAtCell(dc, textEngine, layout, origin, idx, ch, fontSize, fontFamilies, ComputeDecodeLockColor(baseForeground, t, strength));
                    continue;
                }

                _rectScratch.Clear();
                layout.GetSelectionRects(new TextRange(idx, idx + 1), _rectScratch);
                if (_rectScratch.Count == 0) continue;
                var cell = _rectScratch[0];
                if (cell.Width <= 0.5f || cell.Height <= 0.5f) continue;

                var h = Hash2((uint)idx, (uint)tick);
                var isWide = cell.Width > fontSize * 0.78f;
                var alphabet = isWide ? WideCipherAlphabet : AsciiCipherAlphabet;
                var standIn = alphabet[(int)(h % (uint)alphabet.Length)];

                var colorSeed = Hash2((uint)idx, (uint)(tick >> 1));
                var hue = (colorSeed % 4u) switch
                {
                    0u => 198.0, // soft cyan
                    1u => 272.0, // soft violet
                    2u => 28.0,  // warm amber
                    _ => 338.0,  // soft rose
                };
                var tintColor = HslToColor(hue, isLightFg ? 0.65 : 0.55, isLightFg ? 0.72 : 0.52);
                var glyphColor = LerpColor(baseForeground, tintColor, Math.Clamp(strength * 0.85f, 0.2f, 0.9f));
                var alpha = Math.Clamp(strength * (0.35f + 0.65f * (t / 0.82f)), 0.14f, 0.92f) * baseAlpha;

                var glyphLayout = GetOrCreateGlyphLayout(textEngine, standIn, fontSize, fontFamilies);
                var drawX = origin.X + cell.X + MathF.Max(0f, (cell.Width - glyphLayout.Width) * 0.5f);
                var drawY = origin.Y + cell.Y + (cell.Height - glyphLayout.Height) * 0.5f;
                glyphLayout.Paint(dc, new Point(drawX, drawY), new Paint(glyphColor.WithAlpha(alpha)));
            }
        }

        return true;
    }

    private void DrawSingleGlyphAtCell(
        DrawingContext dc,
        TextEngine textEngine,
        TextLayout layout,
        Point origin,
        int idx,
        char ch,
        float fontSize,
        IReadOnlyList<string> fontFamilies,
        Color color)
    {
        _rectScratch.Clear();
        layout.GetSelectionRects(new TextRange(idx, idx + 1), _rectScratch);
        if (_rectScratch.Count == 0) return;
        var cell = _rectScratch[0];
        var glyphLayout = GetOrCreateGlyphLayout(textEngine, ch, fontSize, fontFamilies);
        var drawX = origin.X + cell.X + MathF.Max(0f, (cell.Width - glyphLayout.Width) * 0.5f);
        var drawY = origin.Y + cell.Y + (cell.Height - glyphLayout.Height) * 0.5f;
        glyphLayout.Paint(dc, new Point(drawX, drawY), new Paint(color));
    }

    private bool PaintPixelTrail(
        DrawingContext dc,
        TextLayout layout,
        Point origin,
        string text,
        Color baseForeground,
        StreamRevealOptions options,
        IReadOnlyList<LocalRevealBatch> batches,
        TimeSpan now,
        double durationSec,
        double cps)
    {
        var len = text.Length;
        BuildSpatialBuckets(batches, len, now, durationSec, cps, maxBuckets: 10);
        if (_breakScratch.Count == 0)
        {
            layout.Paint(dc, origin);
            return false;
        }

        var breaks = GetOrReuseBreaks();
        var segCount = breaks.Length + 1;
        Span<int> labels = segCount <= 32 ? stackalloc int[segCount] : new int[segCount];
        for (var i = 0; i < segCount; i++) labels[i] = i;

        // 1. 稳定前缀直接绘制
        if (breaks[0] > 0)
        {
            layout.Paint(dc, origin, breaks, labels, 0);
        }

        // 2. 前沿真实文字随进度从像素态锐化显现
        for (var i = 1; i < segCount; i++)
        {
            var t = Math.Clamp(_progressScratch[i], 0f, 1f);
            var glyphAlpha = SmoothStep(0.32f, 0.96f, t);
            if (glyphAlpha >= 0.995f)
            {
                layout.Paint(dc, origin, breaks, labels, i);
            }
            else if (glyphAlpha > 0.02f)
            {
                dc.PushLayer(new LayerOptions(glyphAlpha));
                layout.Paint(dc, origin, breaks, labels, i);
                dc.PopLayer();
            }
        }

        // 3. 在前沿字符位置绘制轻像素块与飘散像素粒子
        var px = Math.Clamp(options.PixelSize, 1f, 8f);
        var tone = (float)Math.Clamp(options.Tone, 0.05, 1.0);
        var particles = Math.Clamp(options.ParticlesPerChar, 0, 8);
        var baseAlpha = Math.Clamp(baseForeground.A, 0f, 1f);
        var activeStart = breaks[0];
        var animBucket = (uint)(now.TotalMilliseconds / 45.0);

        for (var idx = activeStart; idx < len; idx++)
        {
            var ch = text[idx];
            if (char.IsWhiteSpace(ch) || char.IsControl(ch) || ch == InlineObject.Placeholder || char.IsLowSurrogate(ch))
            {
                continue;
            }

            var t = EvaluateSpatialProgress(batches, idx, now, durationSec, cps);
            if (t >= 0.995f) continue;

            _rectScratch.Clear();
            layout.GetSelectionRects(new TextRange(idx, idx + 1), _rectScratch);
            if (_rectScratch.Count == 0) continue;
            var cell = _rectScratch[0];
            if (cell.Width <= 0.5f || cell.Height <= 0.5f) continue;

            var inkTop = cell.Y + cell.Height * 0.20f;
            var inkH = MathF.Max(px, cell.Height * 0.62f);
            var inkW = MathF.Max(px, cell.Width);

            // 3a. 字符主体像素块（前半段显现，后半段随着真实字形清晰而消退）
            if (t < 0.78f)
            {
                var blockFade = 1f - SmoothStep(0.24f, 0.78f, t);
                var cols = Math.Max(1, (int)MathF.Ceiling(inkW / px));
                var rows = Math.Max(2, (int)MathF.Ceiling(inkH / px));
                var blockCount = Math.Clamp(cols * 2 + 1, 3, 6);
                for (var k = 0; k < blockCount; k++)
                {
                    var h = Hash2((uint)(idx * 31 + k), animBucket ^ (uint)(k * 17));
                    var c = (int)(h % (uint)cols);
                    var r = (int)((h >> 8) % (uint)rows);
                    var bx = origin.X + cell.X + c * px;
                    var by = origin.Y + inkTop + r * px;
                    var jitter = 0.55f + 0.45f * (((h >> 16) & 0xFF) / 255f);
                    var a = Math.Clamp(tone * blockFade * jitter * baseAlpha, 0f, 1f);
                    if (a > 0.02f)
                    {
                        dc.FillRect(new Rect(bx, by, px, px), baseForeground.WithAlpha(a));
                    }
                }
            }

            // 3b. 飘散的像素粒子（向斜上方轻微脱落并淡出）
            if (particles > 0)
            {
                var drift = EaseOutCubic(t);
                var pAlpha = MathF.Sin(Math.Clamp(t, 0f, 1f) * MathF.PI) * tone * 0.95f * baseAlpha;
                if (pAlpha > 0.02f)
                {
                    for (var p = 0; p < particles; p++)
                    {
                        var h = Hash2((uint)idx, (uint)(p * 97 + 13));
                        var fx = ((h & 0xFF) / 255f);
                        var fy = (((h >> 8) & 0xFF) / 255f);
                        var dx = ((((h >> 16) & 0xFF) / 255f) - 0.35f) * px * 3.8f;
                        var dy = -(0.8f + (((h >> 24) & 0xFF) / 255f) * 2.2f) * px * 2.6f;

                        var sx = cell.X + fx * MathF.Max(0f, inkW - px);
                        var sy = inkTop + fy * MathF.Max(0f, inkH - px);
                        var pxRect = new Rect(origin.X + sx + dx * drift, origin.Y + sy + dy * drift, px, px);
                        dc.FillRect(pxRect, baseForeground.WithAlpha(pAlpha * (0.7f + 0.3f * fy)));
                    }
                }
            }
        }

        return true;
    }

    private bool PaintBlurOrRise(
        DrawingContext dc,
        TextLayout layout,
        Point origin,
        int textLen,
        StreamRevealOptions options,
        IReadOnlyList<LocalRevealBatch> batches,
        TimeSpan now,
        double durationSec,
        bool isRise)
    {
        BuildTimeBuckets(batches, textLen, now, durationSec, maxBuckets: 8);
        if (_breakScratch.Count == 0)
        {
            layout.Paint(dc, origin);
            return false;
        }

        var breaks = GetOrReuseBreaks();
        var segCount = breaks.Length + 1;
        Span<int> labels = segCount <= 32 ? stackalloc int[segCount] : new int[segCount];
        for (var i = 0; i < segCount; i++) labels[i] = i;

        if (breaks[0] > 0)
        {
            layout.Paint(dc, origin, breaks, labels, 0);
        }

        var maxBlur = isRise ? Math.Max(0f, options.RiseBlurRadius) : Math.Max(0f, options.BlurRadius);
        var maxRise = isRise ? Math.Max(0f, options.RiseDistance) : 0f;

        for (var i = 1; i < segCount; i++)
        {
            var t = Math.Clamp(_progressScratch[i], 0f, 1f);
            var eased = isRise ? EaseOutCubic(t) : EaseOutSmooth(t);
            var op = Math.Clamp(eased, 0.02f, 1f);
            var sigma = maxBlur * (1f - eased);
            var offsetY = maxRise * (1f - eased);
            var segOrigin = offsetY > 0.01f ? new Point(origin.X, origin.Y + offsetY) : origin;

            if (op >= 0.995f && sigma < 0.08f && offsetY < 0.05f)
            {
                layout.Paint(dc, origin, breaks, labels, i);
                continue;
            }

            if (sigma >= 0.08f)
            {
                var start = breaks[i - 1];
                var end = i < breaks.Length ? breaks[i] : textLen;
                if (TryGetRangeBounds(layout, start, end, out var rangeRect))
                {
                    var pad = MathF.Ceiling(sigma * 3f) + 4f;
                    var bounds = rangeRect.Offset(segOrigin.X, segOrigin.Y).Inflate(pad);
                    dc.PushLayer(new LayerOptions(op, BlendMode.SrcOver, bounds, GetCachedBlurFilter(sigma)));
                    layout.Paint(dc, segOrigin, breaks, labels, i);
                    dc.PopLayer();
                    continue;
                }
            }

            if (op < 0.995f)
            {
                dc.PushLayer(new LayerOptions(op));
                layout.Paint(dc, segOrigin, breaks, labels, i);
                dc.PopLayer();
            }
            else
            {
                layout.Paint(dc, segOrigin, breaks, labels, i);
            }
        }

        return true;
    }

    private bool TryGetRangeBounds(TextLayout layout, int start, int end, out Rect bounds)
    {
        bounds = default;
        if (end <= start) return false;
        _rectScratch.Clear();
        layout.GetSelectionRects(new TextRange(start, end), _rectScratch);
        if (_rectScratch.Count == 0) return false;

        var minX = float.PositiveInfinity;
        var minY = float.PositiveInfinity;
        var maxX = float.NegativeInfinity;
        var maxY = float.NegativeInfinity;
        for (var i = 0; i < _rectScratch.Count; i++)
        {
            var r = _rectScratch[i];
            if (r.Left < minX) minX = r.Left;
            if (r.Top < minY) minY = r.Top;
            if (r.Right > maxX) maxX = r.Right;
            if (r.Bottom > maxY) maxY = r.Bottom;
        }
        if (!float.IsFinite(minX) || maxX <= minX || maxY <= minY) return false;
        bounds = new Rect(minX, minY, maxX - minX, maxY - minY);
        return true;
    }

    private void BuildTimeBuckets(
        IReadOnlyList<LocalRevealBatch> batches,
        int textLen,
        TimeSpan now,
        double durationSec,
        int maxBuckets)
    {
        _breakScratch.Clear();
        _progressScratch.Clear();
        _progressScratch.Add(1f); // 段 0 为已稳定前缀

        var activeCount = 0;
        for (var i = 0; i < batches.Count; i++)
        {
            var b = batches[i];
            if (b.Start >= textLen) continue;
            var t = (now - b.Time).TotalSeconds / durationSec;
            if (t < 1.0) activeCount++;
        }
        if (activeCount == 0) return;

        var step = Math.Max(1, (activeCount + maxBuckets - 1) / maxBuckets);
        var lastBreak = -1;
        var seen = 0;
        for (var i = 0; i < batches.Count; i++)
        {
            var b = batches[i];
            if (b.Start >= textLen) continue;
            var t = (float)Math.Clamp((now - b.Time).TotalSeconds / durationSec, 0.0, 1.0);
            if (t >= 1f) continue;

            if (seen % step == 0)
            {
                var start = Math.Clamp(b.Start, 0, textLen - 1);
                if (start > lastBreak)
                {
                    _breakScratch.Add(start);
                    _progressScratch.Add(t);
                    lastBreak = start;
                }
            }
            seen++;
        }
    }

    private void BuildSpatialBuckets(
        IReadOnlyList<LocalRevealBatch> batches,
        int textLen,
        TimeSpan now,
        double durationSec,
        double cps,
        int maxBuckets)
    {
        _breakScratch.Clear();
        _progressScratch.Clear();
        _bucketEndScratch.Clear();
        _progressScratch.Add(1f);

        var firstActive = -1;
        var scanFrom = Math.Clamp(batches[0].Start, 0, textLen);
        for (var i = scanFrom; i < textLen; i++)
        {
            if (EvaluateSpatialProgress(batches, i, now, durationSec, cps) < 0.995f)
            {
                firstActive = i;
                break;
            }
        }
        if (firstActive < 0) return;

        var spanLen = textLen - firstActive;
        var bucketCount = Math.Min(maxBuckets, spanLen);
        var lastBreak = -1;
        for (var b = 0; b < bucketCount; b++)
        {
            var start = firstActive + (b * spanLen) / bucketCount;
            var end = firstActive + ((b + 1) * spanLen) / bucketCount;
            if (start >= textLen || start <= lastBreak) continue;
            var mid = start + Math.Max(0, (end - start - 1) / 2);
            var t = EvaluateSpatialProgress(batches, mid, now, durationSec, cps);
            _breakScratch.Add(start);
            _progressScratch.Add(t);
            _bucketEndScratch.Add(end);
            lastBreak = start;
        }
    }

    private static float EvaluateSpatialProgress(
        IReadOnlyList<LocalRevealBatch> batches,
        int charIndex,
        TimeSpan now,
        double durationSec,
        double cps)
    {
        // batches 按 Start 严格递增，反向查找更快（活跃区在尾部）
        for (var i = batches.Count - 1; i >= 0; i--)
        {
            var b = batches[i];
            if (charIndex >= b.Start && charIndex < b.End)
            {
                var intra = Math.Min((charIndex - b.Start) / cps, durationSec * 0.65);
                var elapsed = (now - b.Time).TotalSeconds - intra;
                return (float)Math.Clamp(elapsed / durationSec, 0.0, 1.0);
            }
            if (charIndex >= b.End)
            {
                break;
            }
        }
        return 1f;
    }

    private int[] GetOrReuseBreaks()
    {
        var breaks = _cachedBreaks;
        var same = breaks is not null && breaks.Length == _breakScratch.Count;
        if (same)
        {
            for (var i = 0; i < breaks!.Length; i++)
            {
                if (breaks[i] != _breakScratch[i])
                {
                    same = false;
                    break;
                }
            }
        }
        if (!same)
        {
            breaks = _breakScratch.ToArray();
            _cachedBreaks = breaks;
        }
        return breaks!;
    }

    private void EnsureGlyphCache(TextEngine engine, IReadOnlyList<string> fontFamilies)
    {
        if (!ReferenceEquals(_glyphCacheEngine, engine) || !ReferenceEquals(_glyphCacheFamilies, fontFamilies))
        {
            _glyphCache.Clear();
            _glyphCacheEngine = engine;
            _glyphCacheFamilies = fontFamilies;
        }
        else if (_glyphCache.Count > 256)
        {
            _glyphCache.Clear();
        }
    }

    private TextLayout GetOrCreateGlyphLayout(TextEngine engine, char ch, float fontSize, IReadOnlyList<string> fontFamilies)
    {
        var sizeKey = (int)MathF.Round(fontSize * 10f);
        var key = ((long)sizeKey << 16) | ch;
        if (_glyphCache.TryGetValue(key, out var cached))
        {
            return cached;
        }
        var pStyle = new ParagraphStyle
        {
            TextStyle = new TextStyle
            {
                FontFamilies = fontFamilies,
                FontSize = fontSize,
                Color = Color.Black,
            },
            WhiteSpace = WhiteSpace.Pre,
        };
        var layout = engine.CreateLayout(ch.ToString(), pStyle, float.PositiveInfinity);
        _glyphCache[key] = layout;
        return layout;
    }

    private static Color ComputeDecodeLockColor(Color baseFg, float t, double strength)
    {
        var lockProgress = Math.Clamp((t - 0.82f) / 0.18f, 0f, 1f);
        var isLightFg = RelativeLuminance(baseFg) > 0.45f;
        var accent = HslToColor(215.0, 0.55, isLightFg ? 0.72 : 0.50);
        var blend = (float)(Math.Clamp(strength, 0.0, 1.0) * 0.45 * (1f - lockProgress));
        var alpha = Math.Clamp(baseFg.A, 0f, 1f) * (0.75f + 0.25f * lockProgress);
        return LerpColor(baseFg, accent, blend).WithAlpha(alpha);
    }

    private static float SmoothStep(float edge0, float edge1, float x)
    {
        var t = Math.Clamp((x - edge0) / MathF.Max(0.0001f, edge1 - edge0), 0f, 1f);
        return t * t * (3f - 2f * t);
    }

    private static float EaseOutQuad(float t)
    {
        t = Math.Clamp(t, 0f, 1f);
        return 1f - (1f - t) * (1f - t);
    }

    private static float EaseOutSmooth(float t)
    {
        t = Math.Clamp(t, 0f, 1f);
        return 1f - MathF.Pow(1f - t, 2.2f);
    }

    private static float EaseOutCubic(float t)
    {
        t = Math.Clamp(t, 0f, 1f);
        var inv = 1f - t;
        return 1f - inv * inv * inv;
    }

    private static uint Hash2(uint a, uint b)
    {
        var x = a * 0x9E3779B1u ^ (b * 0x85EBCA77u + 0xC2B2AE3Du);
        x ^= x >> 16;
        x *= 0x7FEB352Du;
        x ^= x >> 15;
        x *= 0x846CA68Bu;
        x ^= x >> 16;
        return x;
    }

    private static float RelativeLuminance(Color c) =>
        0.2126f * c.R + 0.7152f * c.G + 0.0722f * c.B;

    private static Color LerpColor(Color a, Color b, float t) =>
        Color.Lerp(a, b, Math.Clamp(t, 0f, 1f));

    private static Color HslToColor(double hueDegrees, double saturation, double lightness)
    {
        var h = ((hueDegrees % 360.0) + 360.0) % 360.0;
        var s = Math.Clamp(saturation, 0.0, 1.0);
        var l = Math.Clamp(lightness, 0.0, 1.0);
        var c = (1.0 - Math.Abs(2.0 * l - 1.0)) * s;
        var x = c * (1.0 - Math.Abs((h / 60.0) % 2.0 - 1.0));
        var m = l - c / 2.0;

        (double r, double g, double b) = h switch
        {
            < 60 => (c, x, 0.0),
            < 120 => (x, c, 0.0),
            < 180 => (0.0, c, x),
            < 240 => (0.0, x, c),
            < 300 => (x, 0.0, c),
            _ => (c, 0.0, x),
        };

        return new Color(
            Math.Clamp((float)(r + m), 0f, 1f),
            Math.Clamp((float)(g + m), 0f, 1f),
            Math.Clamp((float)(b + m), 0f, 1f),
            1f);
    }
}
