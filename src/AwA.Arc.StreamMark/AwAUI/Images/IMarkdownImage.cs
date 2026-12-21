using System.Numerics;
using AwAUI;
using AwAUI.Graphics;
using AwAUI.Svg;

namespace StreamMark.AwAUI.Images;

/// <summary>可绘制的 Markdown 图片抽象（支持光栅 <see cref="Bitmap"/> 与原生矢量 <see cref="SvgDocument"/>）。</summary>
public interface IMarkdownImage : IDisposable
{
    /// <summary>自然逻辑尺寸。</summary>
    Size Size { get; }

    /// <summary>若底层为位图则返回它（用于磁盘缩略图编码等）；矢量图返回 null。</summary>
    Bitmap? Bitmap { get; }

    /// <summary>绘制到目标矩形。</summary>
    void Draw(DrawingContext dc, Rect destination, float opacity = 1f);
}

/// <summary>光栅位图实现。</summary>
public sealed class BitmapMarkdownImage(Bitmap bitmap) : IMarkdownImage
{
    public Bitmap Bitmap { get; } = bitmap ?? throw new ArgumentNullException(nameof(bitmap));

    public Size Size => new(Bitmap.Width, Bitmap.Height);

    public void Draw(DrawingContext dc, Rect destination, float opacity = 1f)
    {
        if (Bitmap.IsDisposed || Bitmap.Width <= 0 || Bitmap.Height <= 0)
        {
            return;
        }
        dc.DrawImage(Bitmap, new Rect(0, 0, Bitmap.Width, Bitmap.Height), destination, ImageSampling.Linear, opacity);
    }

    public void Dispose() => Bitmap.Dispose();
}

/// <summary>原生 <see cref="SvgDocument"/> 矢量实现（按目标尺寸等比矢量绘制，支持 &lt;marker&gt; 与 &lt;text&gt;）。</summary>
public sealed class SvgMarkdownImage : IMarkdownImage
{
    private readonly SvgDocument _document;
    private readonly SvgTextRenderer? _textRenderer;
    private readonly Size _naturalSize;

    public SvgMarkdownImage(SvgDocument document, SvgTextRenderer? textRenderer, Size naturalSize)
    {
        _document = document;
        _textRenderer = textRenderer;
        _naturalSize = naturalSize;
    }

    public Size Size => _naturalSize;

    public Bitmap? Bitmap => null;

    public void Draw(DrawingContext dc, Rect destination, float opacity = 1f)
    {
        if (_naturalSize.Width <= 0 || _naturalSize.Height <= 0 || destination.IsEmpty)
        {
            return;
        }
        _document.Draw(dc, destination, new SvgRenderOptions { Opacity = opacity, TextRenderer = _textRenderer });
    }

    public void Dispose() { }
}
