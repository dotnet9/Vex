using Avalonia;
using Avalonia.Media;
using Avalonia.Media.Imaging;
using Avalonia.Media.TextFormatting;

namespace CodeWF.Avalonia.Markdown.Editor.Controls.Wysiwyg;

public sealed class InlineImageDrawableRun : DrawableTextRun
{
    private readonly Bitmap _bitmap;
    private readonly double _maxWidth;

    public InlineImageDrawableRun(Bitmap bitmap, double maxWidth)
    {
        _bitmap = bitmap;
        _maxWidth = maxWidth;
        var scale = Math.Min(1, maxWidth / Math.Max(1, bitmap.PixelSize.Width));
        var width = Math.Max(1, bitmap.PixelSize.Width * scale);
        var height = Math.Max(1, bitmap.PixelSize.Height * scale);
        Size = new Size(width, height);
    }

    public override Size Size { get; }

        public override double Baseline => Size.Height;

    public override void Draw(DrawingContext drawingContext, Point origin)
    {
        drawingContext.DrawImage(_bitmap, new Rect(origin, Size));
    }
}
