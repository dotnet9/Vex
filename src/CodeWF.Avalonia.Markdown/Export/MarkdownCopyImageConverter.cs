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

/// <summary>转换产物：PNG 字节 + 逻辑尺寸（CSS 像素，供 img 样式按原尺寸展示）。</summary>
internal sealed record MarkdownCopyImage(byte[] PngBytes, double Width, double Height);

/// <summary>
/// 公众号复制转图：mermaid 块与数学公式在公众号环境都不渲染（前者不执行 JS、
/// 后者不认 LaTeX/MathML），源码降级没有阅读价值——复制时离屏渲染为 PNG 内联，
/// 走与本地图片相同的 data URI 路径（粘贴时公众号自动转存素材库）。
/// mermaid 复用 Mermaider 管线（纯 .NET，浅色主题——公众号正文白底）；
/// 公式复用 CSharpMath 排版器（MarkdownMathView 离屏量测绘制）。
/// 任何失败返回 null，调用方回落源码展示。
/// </summary>
internal static class MarkdownCopyImageConverter
{
	/// <summary>2x 光栅：公众号正文按逻辑像素展示，高倍屏下不糊。</summary>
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
			// 公众号正文是白底：固定浅色主题（GetRenderOptions 在无 Application 时本就回落浅色字面量）。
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
			// 解析失败时 CSharpMath 给 1px 占位：视为渲染失败，回落源码展示。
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

		// 超宽上限保护：按最长边钳制光栅倍率，逻辑尺寸不变（img 样式负责缩放展示）。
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
