using System;
using AwAUI;
using AwAUI.Graphics;
using AwAUI.Imaging;
using AwAUI.Render;
using StreamMark.AwAUI.Extensions;
using Vex.FormulaMath;

namespace Vex.Services;

public static class SocialImageRaster
{
    private const double Scale = 2.0;

    public static Vex.Export.ExportRasterImage? MermaidToPng(string code)
    {
        try
        {
            var context = new DiagramRenderContext(false,
                Color.Parse("#27272A"), Color.Parse("#FFFFFF"), Color.Parse("#24766B"), null, 14);
            using var result = Modules.Workspace.Services.VexMermaidDiagramRenderer.Shared.Render(code, context);
            if (result is null) return null;
            var width = (int)Math.Ceiling(Math.Clamp(result.Size.Width, 40, 1600));
            var height = (int)Math.Ceiling(Math.Clamp(result.Size.Height, 40, 1200));
            var rasterWidth = (int)Math.Ceiling(width * Scale);
            var rasterHeight = (int)Math.Ceiling(height * Scale);
            var bytes = RenderToPng(rasterWidth, rasterHeight, Color.White,
                dc => result.Draw(dc, new Rect(0, 0, rasterWidth, rasterHeight)));
            if (bytes is null) return null;
            return new Vex.Export.ExportRasterImage(bytes, width, height);
        }
        catch (Exception error)
        {
            CodeWF.Toolkit.Logging.Logger.Warn($"[SocialRaster] mermaid-export: {error.Message}", error);
            return null;
        }
    }

    public static string? MermaidToDataUri(string code)
    {
        try
        {
            var renderer = new StreamMark.Mermaid.MermaidDiagramRenderer();
            var context = new DiagramRenderContext(false,
                Color.Parse("#27272A"), Color.Parse("#FFFFFF"), Color.Parse("#24766B"), null, 14);
            using var result = renderer.Render(code, context) as StreamMark.Mermaid.SvgDiagramResult;
            if (result is null) return null;
            var width = (int)Math.Ceiling(Math.Clamp(result.Size.Width, 40, 1600) * Scale);
            var height = (int)Math.Ceiling(Math.Clamp(result.Size.Height, 40, 1200) * Scale);
            return RenderToDataUri(width, height, Color.White, dc => result.Draw(dc, new Rect(0, 0, width, height)));
        }
        catch (Exception error)
        {
            CodeWF.Toolkit.Logging.Logger.Warn($"[SocialRaster] mermaid: {error.Message}", error);
            return null;
        }
    }

    public static string? MathToDataUri(string latex)
    {
        try
        {
            var renderer = FormulaRenderer.Instance;
            var display = latex.Contains('\n') || latex.Length > 40;
            var layout = renderer.Layout(latex, display, out _);
            if (layout is null) return null;
            var fontSize = 18.0;
            var width = (int)Math.Ceiling(Math.Clamp(layout.Width * fontSize + 8, 20, 1600));
            var height = (int)Math.Ceiling(Math.Clamp((layout.Ascent + layout.Descent) * fontSize + 6, 16, 400));
            var baseline = (float)(layout.Ascent * fontSize);
            return RenderToDataUri(width, height, Color.White, dc =>
                layout.Draw(dc, new Point(4, height - baseline - (float)(layout.Descent * fontSize)), fontSize, new SolidColorBrush(Color.Parse("#27272A"))));
        }
        catch (Exception error)
        {
            CodeWF.Toolkit.Logging.Logger.Warn($"[SocialRaster] math: {error.Message}", error);
            return null;
        }
    }

    private static string? RenderToDataUri(int width, int height, Color background, Action<DrawingContext> draw)
    {
        var png = RenderToPng(width, height, background, draw);
        return png is null ? null : "data:image/png;base64," + Convert.ToBase64String(png);
    }

    private static byte[]? RenderToPng(int width, int height, Color background, Action<DrawingContext> draw)
    {
        try
        {
            using var backend = new SoftwareRenderBackend();
            using var target = (BitmapRenderTarget)backend.CreateOffscreenTarget(new PixelSize(width, height), 1);
            using var context = new DrawingContext();
            context.FillRect(new Rect(0, 0, width, height), background);
            draw(context);
            target.Render(context.Finish(), new RenderOptions(background));
            return PngCodec.Encode(target.Bitmap);
        }
        catch (Exception error)
        {
            CodeWF.Toolkit.Logging.Logger.Warn($"[SocialRaster] render: {error.Message}", error);
            return null;
        }
    }
}
