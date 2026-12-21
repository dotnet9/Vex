using AwAUI;
using AwAUI.Graphics;

namespace StreamMark.AwAUI.Extensions;

/// <summary>
/// 图表渲染的环境信息。颜色会被叠到真实底色上变成不透明色；调用方传入半透明颜色时可用 <see cref="Flatten"/>。
/// </summary>
public sealed record DiagramRenderContext(bool IsDark, Color Foreground, Color Background, Color Accent, string? FontFamily, double FontSize)
{
    /// <summary>把带透明度的 <paramref name="color"/> 叠到 <paramref name="backdrop"/> 上，得到视觉上等效的不透明色。</summary>
    public static Color Flatten(Color color, Color backdrop)
    {
        if (color.A >= 0.999f)
        {
            return new Color(color.R, color.G, color.B, 1f);
        }
        if (color.A <= 0.001f)
        {
            return new Color(backdrop.R, backdrop.G, backdrop.B, 1f);
        }
        var a = Math.Clamp(color.A, 0f, 1f);
        var inv = 1f - a;
        return new Color(
            color.R * a + backdrop.R * inv,
            color.G * a + backdrop.G * inv,
            color.B * a + backdrop.B * inv,
            1f);
    }
}

/// <summary>代码块图表渲染器（如 Mermaid）。代码块闭合后才会调用；<see cref="RenderAsync"/> 可在后台线程执行。</summary>
public interface IDiagramRenderer
{
    /// <summary>是否处理这个围栏语言（如 "mermaid"）。</summary>
    bool CanRender(string? language);

    /// <summary>渲染图表。失败时返回 null。</summary>
    Task<DiagramResult?> RenderAsync(string language, string code, DiagramRenderContext context, CancellationToken cancellationToken);
}

/// <summary>渲染好的图表，可按任意尺寸绘制。</summary>
public abstract class DiagramResult : IDisposable
{
    /// <summary>图表的自然尺寸（设备无关像素）。</summary>
    public abstract Size Size { get; }

    /// <summary>警告信息（部分渲染时可用）。</summary>
    public virtual string? Warning => null;

    /// <summary>绘制到目标矩形（保持宽高比由调用方负责）。必须在界面线程调用。</summary>
    public abstract void Draw(DrawingContext context, Rect destination);

    public virtual void Dispose()
    {
        GC.SuppressFinalize(this);
    }
}
