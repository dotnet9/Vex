using System.Text;

using Avalonia;
using Avalonia.Media;
using Avalonia.Media.Imaging;
using Avalonia.Styling;

using SkiaSharp;
using Svg.Skia;

using CodeWF.Avalonia.Markdown.Mermaid;

using MermaidRenderOptions = Mermaider.Models.RenderOptions;

namespace CodeWF.Avalonia.Markdown;

internal sealed record MarkdownCopyImage(byte[] PngBytes, double Width, double Height);

internal static class MarkdownCopyImageConverter
{
		private const double RasterScale = 2d;
	private const double MaxRasterDimension = 4096;

	public static MarkdownCopyImage? TryRenderMermaid(string source)
	{
		if (string.IsNullOrWhiteSpace(source))
		{
			return null;
		}

		try
		{
			
			var options = MermaidBlockRenderer.GetRenderOptions(source, ThemeVariant.Light);
			var svg = MermaidBlockRenderer.PrepareMermaidSvg(source, options);
			return svg is null ? null : RasterizeSvg(svg);
		}
		catch (Exception ex) when (ex is IOException or InvalidOperationException or InvalidDataException)
		{
			return null;
		}
	}

	public static MarkdownCopyImage? TryRenderMath(string latex, bool displayStyle, double fontSize, Color foreground)
	{
		if (string.IsNullOrWhiteSpace(latex))
		{
			return null;
		}

		try
		{
			var view = new MathRendering.MarkdownMathView
			{
				LaTeX = latex,
				FontSize = (float)fontSize,
				Foreground = new SolidColorBrush(foreground),
				LineStyle = displayStyle
					? CSharpMath.Atom.LineStyle.Display
					: CSharpMath.Atom.LineStyle.Text,
				DisplayErrorInline = false
			};
			view.Measure(new Size(double.PositiveInfinity, double.PositiveInfinity));
			var size = view.DesiredSize;
			
			if (size.Width <= 2 || size.Height <= 2)
			{
				return null;
			}

			view.Arrange(new Rect(size));
			var pixelWidth = Math.Max(1, (int)Math.Ceiling(size.Width * RasterScale));
			var pixelHeight = Math.Max(1, (int)Math.Ceiling(size.Height * RasterScale));
			using var bitmap = new RenderTargetBitmap(
				new PixelSize(pixelWidth, pixelHeight),
				new Vector(96 * RasterScale, 96 * RasterScale));
			bitmap.Render(view);
			using var stream = new MemoryStream();
			bitmap.Save(stream);
			return new MarkdownCopyImage(stream.ToArray(), size.Width, size.Height);
		}
		catch (Exception ex) when (ex is IOException or InvalidOperationException or InvalidDataException)
		{
			return null;
		}
	}

	private static MarkdownCopyImage? RasterizeSvg(string svg)
	{
		using var skSvg = new SKSvg();
		var prepared = MarkdownSvgRasterizer.PrepareForSkia(Encoding.UTF8.GetBytes(svg));
		using var stream = new MemoryStream(prepared);
		var picture = skSvg.Load(stream) ?? skSvg.Picture;
		if (picture is null)
		{
			return null;
		}

		var bounds = picture.CullRect;
		if (bounds.Width <= 0 || bounds.Height <= 0)
		{
			return null;
		}

		
		var longest = Math.Max(bounds.Width, bounds.Height);
		var scale = Math.Min(RasterScale, MaxRasterDimension / longest);
		var pixelWidth = Math.Max(1, (int)Math.Ceiling(bounds.Width * scale));
		var pixelHeight = Math.Max(1, (int)Math.Ceiling(bounds.Height * scale));
		using var surface = SKSurface.Create(new SKImageInfo(pixelWidth, pixelHeight, SKColorType.Rgba8888, SKAlphaType.Premul));
		if (surface is null)
		{
			return null;
		}

		var canvas = surface.Canvas;
		canvas.Clear(SKColors.Transparent);
		canvas.Scale((float)scale);
		canvas.Translate(-bounds.Left, -bounds.Top);
		canvas.DrawPicture(picture);
		canvas.Flush();
		using var image = surface.Snapshot();
		using var data = image.Encode(SKEncodedImageFormat.Png, 100);
		return data is null ? null : new MarkdownCopyImage(data.ToArray(), bounds.Width, bounds.Height);
	}
}
