using Avalonia;
using Avalonia.Media;
using Avalonia.Media.Imaging;
using Avalonia.Media.TextFormatting;

namespace CodeWF.Avalonia.Markdown.Editor.Controls.Wysiwyg;

/// <summary>
/// 行内图片 drawable run（P1.5）：图片语法区间在编辑态排版源中占一个 U+FFFC
/// 对象替换符，TextFormatter 在该位置向 ITextSource 索取本 run——位图按等比
/// 缩放绘制（宽 320 上限，与旧叠绘管线一致），行高不足时由
/// IncrementalTextLayout 的 natural 行高回退机制撑行。
/// </summary>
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

    /// <summary>图片无文字基线概念：底对齐（基线=整高）。</summary>
    public override double Baseline => Size.Height;

    public override void Draw(DrawingContext drawingContext, Point origin)
    {
        drawingContext.DrawImage(_bitmap, new Rect(origin, Size));
    }
}
