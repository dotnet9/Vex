using StreamMark.Core.Pacing;

namespace StreamMark.AwAUI.Rendering;

/// <summary>流式文本入场渲染效果类型。</summary>
public enum StreamRevealKind
{
    /// <summary>无入场动效，字符直接显示。</summary>
    None,

    /// <summary>默认柔和透明渐显。</summary>
    Fade,

    /// <summary>前沿彩色渐变软边缘（Soft edge）。</summary>
    SoftEdge,

    /// <summary>末尾字符以淡彩色占位符闪烁解码后落位（Decode）。</summary>
    Decode,

    /// <summary>新字符以轻像素块显形、飘散少量粒子再锐化（Pixel trail）。</summary>
    PixelTrail,

    /// <summary>每个入场单元在原位由模糊聚焦至清晰（Blur in）。</summary>
    BlurIn,

    /// <summary>每个入场单元伴随轻度模糊自下方微幅上浮落位（Rise）。</summary>
    Rise,
}

/// <summary>
/// 流式文字入场效果与节奏配置。兼容 5 种入场动效（Soft edge / Decode / Pixel trail / Blur in / Rise）
/// 与默认渐显（Fade），并统一控制入场粒度（Letter / Word / Phrase）与可选释放速率。
/// </summary>
public sealed record StreamRevealOptions
{
    public static StreamRevealOptions None { get; } = new() { Kind = StreamRevealKind.None, Duration = TimeSpan.Zero };

    public static StreamRevealOptions DefaultFade { get; } = new()
    {
        Kind = StreamRevealKind.Fade,
        Duration = TimeSpan.FromMilliseconds(220),
    };

    public StreamRevealKind Kind { get; init; } = StreamRevealKind.Fade;

    /// <summary>入场释放粒度：逐字/逐字母（Letter）、逐词（Word）或逐短语/逐句（Phrase）。</summary>
    public StreamRevealUnit Unit { get; init; } = StreamRevealUnit.Letter;

    /// <summary>可选固定释放速率（字符/秒，如 110）；为 null 时沿用自适应流式节奏。</summary>
    public double? CharsPerSecond { get; init; }

    /// <summary>时间型效果（Fade / BlurIn / Rise）的单单元入场时长。</summary>
    public TimeSpan Duration { get; init; } = TimeSpan.FromMilliseconds(220);

    // ---- Soft edge ----

    /// <summary>Soft edge 前沿渐变覆盖的字符宽度。</summary>
    public int EdgeChars { get; init; } = 18;

    /// <summary>Soft edge 彩色染色强度（0–1，默认 0.85）。</summary>
    public double Tint { get; init; } = 0.85;

    /// <summary>Soft edge 彩虹色相起始角度（0–360°，默认 140°）。</summary>
    public double HueDegrees { get; init; } = 140.0;

    // ---- Decode ----

    /// <summary>Decode 末尾处于闪烁解码中的字符宽度（默认 7）。</summary>
    public int TailChars { get; init; } = 7;

    /// <summary>Decode 占位字符闪烁切换周期（默认 55ms）。</summary>
    public TimeSpan FlickerInterval { get; init; } = TimeSpan.FromMilliseconds(55);

    /// <summary>Decode 占位字符染色与显现强度（0–1，默认 0.55）。</summary>
    public double Strength { get; init; } = 0.55;

    // ---- Pixel trail ----

    /// <summary>Pixel trail 前沿像素化过渡字符宽度（默认 8）。</summary>
    public int TrailWidthChars { get; init; } = 8;

    /// <summary>Pixel trail 像素块与飘散粒子尺寸（px，默认 3）。</summary>
    public float PixelSize { get; init; } = 3f;

    /// <summary>Pixel trail 像素色调透明度强度（0–1，默认 0.45）。</summary>
    public double Tone { get; init; } = 0.45;

    /// <summary>Pixel trail 每个入场字符飘散的粒子数量（默认 2）。</summary>
    public int ParticlesPerChar { get; init; } = 2;

    // ---- Blur in ----

    /// <summary>Blur in 初始高斯模糊半径（px，默认 1.5）。</summary>
    public float BlurRadius { get; init; } = 1.5f;

    // ---- Rise ----

    /// <summary>Rise 入场垂直上浮距离（px，默认 2）。</summary>
    public float RiseDistance { get; init; } = 2f;

    /// <summary>Rise 伴随的轻微模糊半径（px，默认 1.0）。</summary>
    public float RiseBlurRadius { get; init; } = 1.0f;

    public static StreamRevealOptions SoftEdge(
        int edgeChars = 18,
        double tint = 0.85,
        double hueDegrees = 140.0,
        StreamRevealUnit unit = StreamRevealUnit.Letter,
        double? charsPerSecond = null) => new()
        {
            Kind = StreamRevealKind.SoftEdge,
            EdgeChars = Math.Max(1, edgeChars),
            Tint = Math.Clamp(tint, 0.0, 1.0),
            HueDegrees = hueDegrees,
            Unit = unit,
            CharsPerSecond = charsPerSecond,
        };

    public static StreamRevealOptions Decode(
        int tailChars = 7,
        TimeSpan? flickerInterval = null,
        double strength = 0.55,
        StreamRevealUnit unit = StreamRevealUnit.Letter,
        double? charsPerSecond = null) => new()
        {
            Kind = StreamRevealKind.Decode,
            TailChars = Math.Max(1, tailChars),
            FlickerInterval = flickerInterval ?? TimeSpan.FromMilliseconds(55),
            Strength = Math.Clamp(strength, 0.0, 1.0),
            Unit = unit,
            CharsPerSecond = charsPerSecond,
        };

    public static StreamRevealOptions PixelTrail(
        int widthChars = 8,
        float pixelSize = 3f,
        double tone = 0.45,
        int particlesPerChar = 2,
        StreamRevealUnit unit = StreamRevealUnit.Letter,
        double? charsPerSecond = null) => new()
        {
            Kind = StreamRevealKind.PixelTrail,
            TrailWidthChars = Math.Max(1, widthChars),
            PixelSize = Math.Clamp(pixelSize, 1f, 8f),
            Tone = Math.Clamp(tone, 0.0, 1.0),
            ParticlesPerChar = Math.Clamp(particlesPerChar, 0, 8),
            Unit = unit,
            CharsPerSecond = charsPerSecond,
        };

    public static StreamRevealOptions BlurIn(
        TimeSpan? duration = null,
        float blurRadius = 1.5f,
        StreamRevealUnit unit = StreamRevealUnit.Letter,
        double? charsPerSecond = null) => new()
        {
            Kind = StreamRevealKind.BlurIn,
            Duration = duration ?? TimeSpan.FromMilliseconds(400),
            BlurRadius = Math.Clamp(blurRadius, 0f, 12f),
            Unit = unit,
            CharsPerSecond = charsPerSecond,
        };

    public static StreamRevealOptions Rise(
        TimeSpan? duration = null,
        float distance = 2f,
        float blurRadius = 1.0f,
        StreamRevealUnit unit = StreamRevealUnit.Phrase,
        double? charsPerSecond = null) => new()
        {
            Kind = StreamRevealKind.Rise,
            Duration = duration ?? TimeSpan.FromMilliseconds(500),
            RiseDistance = Math.Clamp(distance, 0f, 24f),
            RiseBlurRadius = Math.Clamp(blurRadius, 0f, 8f),
            Unit = unit,
            CharsPerSecond = charsPerSecond,
        };

    /// <summary>返回当前配置在给定速率下，单字符/单批次完成入场动画所需的最大持续时长。</summary>
    internal TimeSpan GetEffectiveDuration(double charsPerSecond)
    {
        var cps = Math.Clamp(CharsPerSecond is > 0 ? CharsPerSecond.Value : charsPerSecond, 20.0, 400.0);
        return Kind switch
        {
            StreamRevealKind.None => TimeSpan.Zero,
            StreamRevealKind.Fade => Duration > TimeSpan.Zero ? Duration : TimeSpan.Zero,
            StreamRevealKind.BlurIn => Duration > TimeSpan.Zero ? Duration : TimeSpan.Zero,
            StreamRevealKind.Rise => Duration > TimeSpan.Zero ? Duration : TimeSpan.Zero,
            StreamRevealKind.SoftEdge => TimeSpan.FromSeconds(Math.Clamp(Math.Max(1, EdgeChars) / cps, 0.16, 1.8)),
            StreamRevealKind.Decode => TimeSpan.FromSeconds(Math.Clamp(Math.Max(1, TailChars) / cps, 0.16, 1.5)),
            StreamRevealKind.PixelTrail => TimeSpan.FromSeconds(Math.Clamp(Math.Max(1, TrailWidthChars) / cps, 0.18, 1.6)),
            _ => Duration,
        };
    }

    internal StreamPacerOptions ApplyToPacer(StreamPacerOptions? baseOptions)
    {
        var src = baseOptions ?? StreamPacerOptions.Default;
        var unit = src.Unit != StreamRevealUnit.Letter ? src.Unit : Unit;
        var cps = src.CharsPerSecond ?? CharsPerSecond;
        if (unit == src.Unit && cps == src.CharsPerSecond)
        {
            return src;
        }
        return src with { Unit = unit, CharsPerSecond = cps };
    }
}
