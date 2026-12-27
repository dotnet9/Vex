using System;
using AwAUI;
using AwAUI.Graphics;
using AwAUI.Imaging;
using AwAUI.Render;
using static System.Math;

namespace Vex.FormulaMath;

public sealed record FormulaBitmap(
    byte[] Png,
    int PixelWidth,
    int PixelHeight,
    double LogicalWidth,
    double LogicalHeight,
    double Ascent);

public static class FormulaImage
{
    public static FormulaBitmap? TryRenderPng(
        string latex,
        bool display,
        double fontSize,
        string foregroundHex,
        string? backgroundHex,
        double rasterScale)
    {
        if (string.IsNullOrWhiteSpace(latex) || !double.IsFinite(fontSize) || fontSize <= 0) return null;
        var scale = double.IsFinite(rasterScale) && rasterScale > 0 ? Min(rasterScale, 4) : 1;
        if (FormulaRenderer.Instance.Layout(latex, display, out _) is not FormulaLayout layout) return null;
        try
        {
            lock (FormulaRenderer.DrawGate)
            {
                var logicalWidth = layout.Width * fontSize + 4;
                var logicalHeight = (layout.Ascent + layout.Descent) * fontSize + 4;
                var width = Max(1, (int)Ceiling(logicalWidth * scale));
                var height = Max(1, (int)Ceiling(logicalHeight * scale));
                var clear = string.IsNullOrWhiteSpace(backgroundHex)
                    ? AwAUI.Color.Transparent
                    : AwAUI.Color.Parse(backgroundHex);
                using var backend = new SoftwareRenderBackend();
                using var target = (BitmapRenderTarget)backend.CreateOffscreenTarget(new AwAUI.PixelSize(width, height), 1);
                using var context = new DrawingContext();
                layout.Draw(context, new Point(2f * (float)scale, 2f * (float)scale), fontSize * scale,
                    new SolidColorBrush(string.IsNullOrWhiteSpace(foregroundHex)
                        ? AwAUI.Color.Black
                        : AwAUI.Color.Parse(foregroundHex)));
                target.Render(context.Finish(), new RenderOptions(clear));
                var png = PngCodec.Encode(target.Bitmap);
                return new FormulaBitmap(png, width, height, logicalWidth, logicalHeight, layout.Ascent * fontSize + 2);
            }
        }
        catch (Exception error)
        {
            CodeWF.Toolkit.Logging.Logger.Warn($"[FormulaImage] {error.Message}", error);
            return null;
        }
    }
}
