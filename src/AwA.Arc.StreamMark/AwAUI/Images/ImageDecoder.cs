using System.Buffers.Binary;
using System.Text;
using AwAUI;
using AwAUI.Graphics;
using AwAUI.Svg;
using AwAUI.Text;
using AwAUI.UI;

namespace StreamMark.AwAUI.Images;

/// <summary>图片格式。</summary>
internal enum ImageFormat
{
    Unknown,
    Png,
    Jpeg,
    Gif,
    WebP,
    Bmp,
    Ico,
    Svg,
}

/// <summary>
/// 识别图片格式、只读文件头取像素尺寸（不解码），以及按宽度档位解码。
/// 光栅使用纯 C# <see cref="AwAUI.Imaging.ImageDecoder"/>；SVG 默认使用原生 <see cref="SvgDocument"/> 矢量渲染。
/// </summary>
internal static class ImageDecoder
{
    private static readonly Lazy<TextEngine> s_svgTextEngine = new(() => new DefaultTextEngine(SystemFonts.CreateCollection()));

    public static ImageFormat Sniff(ReadOnlySpan<byte> data, string? contentType)
    {
        if (data.Length >= 8 && data[..8].SequenceEqual((ReadOnlySpan<byte>)[0x89, 0x50, 0x4E, 0x47, 0x0D, 0x0A, 0x1A, 0x0A]))
        {
            return ImageFormat.Png;
        }
        if (data.Length >= 3 && data[0] == 0xFF && data[1] == 0xD8 && data[2] == 0xFF)
        {
            return ImageFormat.Jpeg;
        }
        if (data.Length >= 6 && data[0] == 'G' && data[1] == 'I' && data[2] == 'F' && data[3] == '8')
        {
            return ImageFormat.Gif;
        }
        if (data.Length >= 12 && data[..4].SequenceEqual("RIFF"u8) && data.Slice(8, 4).SequenceEqual("WEBP"u8))
        {
            return ImageFormat.WebP;
        }
        if (data.Length >= 2 && data[0] == 'B' && data[1] == 'M')
        {
            return ImageFormat.Bmp;
        }
        if (data.Length >= 4 && data[0] == 0 && data[1] == 0 && data[2] == 1 && data[3] == 0)
        {
            return ImageFormat.Ico;
        }
        if (contentType is not null && contentType.StartsWith("image/svg", StringComparison.OrdinalIgnoreCase))
        {
            return ImageFormat.Svg;
        }
        var head = data[..Math.Min(data.Length, 512)];
        var start = 0;
        while (start < head.Length && (head[start] is (byte)' ' or (byte)'\t' or (byte)'\r' or (byte)'\n' or 0xEF or 0xBB or 0xBF))
        {
            start++;
        }
        head = head[start..];
        if (head.StartsWith("<svg"u8) || (head.StartsWith("<?xml"u8) && head.IndexOf("<svg"u8) >= 0))
        {
            return ImageFormat.Svg;
        }
        return ImageFormat.Unknown;
    }

    public static bool TryReadSize(ReadOnlySpan<byte> data, ImageFormat format, out PixelSize size)
    {
        size = default;
        int width = 0, height = 0;
        try
        {
            switch (format)
            {
                case ImageFormat.Png when data.Length >= 24:
                    width = BinaryPrimitives.ReadInt32BigEndian(data[16..]);
                    height = BinaryPrimitives.ReadInt32BigEndian(data[20..]);
                    break;
                case ImageFormat.Gif when data.Length >= 10:
                    width = BinaryPrimitives.ReadUInt16LittleEndian(data[6..]);
                    height = BinaryPrimitives.ReadUInt16LittleEndian(data[8..]);
                    break;
                case ImageFormat.Bmp when data.Length >= 26:
                    var headerSize = BinaryPrimitives.ReadInt32LittleEndian(data[14..]);
                    if (headerSize == 12)
                    {
                        width = BinaryPrimitives.ReadUInt16LittleEndian(data[18..]);
                        height = BinaryPrimitives.ReadUInt16LittleEndian(data[20..]);
                    }
                    else
                    {
                        width = BinaryPrimitives.ReadInt32LittleEndian(data[18..]);
                        height = Math.Abs(BinaryPrimitives.ReadInt32LittleEndian(data[22..]));
                    }
                    break;
                case ImageFormat.WebP when data.Length >= 30:
                    var chunk = data.Slice(12, 4);
                    if (chunk.SequenceEqual("VP8 "u8))
                    {
                        width = BinaryPrimitives.ReadUInt16LittleEndian(data[26..]) & 0x3FFF;
                        height = BinaryPrimitives.ReadUInt16LittleEndian(data[28..]) & 0x3FFF;
                    }
                    else if (chunk.SequenceEqual("VP8L"u8))
                    {
                        var bits = BinaryPrimitives.ReadUInt32LittleEndian(data[21..]);
                        width = (int)(bits & 0x3FFF) + 1;
                        height = (int)((bits >> 14) & 0x3FFF) + 1;
                    }
                    else if (chunk.SequenceEqual("VP8X"u8))
                    {
                        width = (data[24] | (data[25] << 8) | (data[26] << 16)) + 1;
                        height = (data[27] | (data[28] << 8) | (data[29] << 16)) + 1;
                    }
                    break;
                case ImageFormat.Jpeg:
                    return TryReadJpegSize(data, out size);
            }
        }
        catch (ArgumentOutOfRangeException)
        {
            return false;
        }
        if (width <= 0 || height <= 0 || width > 1 << 16 || height > 1 << 16)
        {
            return false;
        }
        size = new PixelSize(width, height);
        return true;
    }

    private static bool TryReadJpegSize(ReadOnlySpan<byte> data, out PixelSize size)
    {
        size = default;
        var i = 2;
        while (i + 9 < data.Length)
        {
            if (data[i] != 0xFF)
            {
                i++;
                continue;
            }
            var marker = data[i + 1];
            if (marker == 0xFF)
            {
                i++;
                continue;
            }
            if (marker is 0xD8 or 0x01 or (>= 0xD0 and <= 0xD7))
            {
                i += 2;
                continue;
            }
            var length = BinaryPrimitives.ReadUInt16BigEndian(data[(i + 2)..]);
            if (marker is >= 0xC0 and <= 0xCF and not 0xC4 and not 0xC8 and not 0xCC)
            {
                var height = BinaryPrimitives.ReadUInt16BigEndian(data[(i + 5)..]);
                var width = BinaryPrimitives.ReadUInt16BigEndian(data[(i + 7)..]);
                if (width == 0 || height == 0)
                {
                    return false;
                }
                size = new PixelSize(width, height);
                return true;
            }
            i += 2 + length;
        }
        return false;
    }

    /// <summary>宽度档位：按 256px 向上取整；0 或负数表示原始尺寸（档位 0）。</summary>
    public static int Bucket(int decodeWidth) => decodeWidth <= 0 ? 0 : (decodeWidth + 255) / 256 * 256;

    /// <summary>解码光栅位图，并在 <paramref name="bucket"/> 大于 0 且原图更宽时做高质量缩小。</summary>
    public static Bitmap? Decode(byte[] data, int bucket)
    {
        try
        {
            var bmp = global::AwAUI.Imaging.ImageDecoder.Decode(data);
            if (bucket > 0 && bmp.Width > bucket)
            {
                var targetHeight = Math.Max(1, (int)Math.Round(bmp.Height * (bucket / (double)bmp.Width)));
                var scaled = ResizeBilinear(bmp, bucket, targetHeight);
                bmp.Dispose();
                return scaled;
            }
            return bmp;
        }
        catch (Exception)
        {
            return null;
        }
    }

    /// <summary>用原生 AwAUI.Svg 解析并录制矢量 SVG。</summary>
    public static SvgMarkdownImage? DecodeSvg(byte[] data, out PixelSize naturalSize)
    {
        naturalSize = default;
        try
        {
            var xml = Encoding.UTF8.GetString(data);
            var textRenderer = new TextEngineSvgTextRenderer(s_svgTextEngine.Value);
            var doc = SvgDocument.Parse(xml, new SvgParseOptions { TextRenderer = textRenderer });
            var w = doc.IntrinsicSize.Width > 0 ? doc.IntrinsicSize.Width : doc.ViewBox.Width;
            var h = doc.IntrinsicSize.Height > 0 ? doc.IntrinsicSize.Height : doc.ViewBox.Height;
            if (!float.IsFinite(w) || w <= 0) w = 300f;
            if (!float.IsFinite(h) || h <= 0) h = 150f;
            var viewport = new Size(w, h);
            naturalSize = new PixelSize(Math.Max(1, (int)Math.Ceiling(w)), Math.Max(1, (int)Math.Ceiling(h)));
            return new SvgMarkdownImage(doc, textRenderer, viewport);
        }
        catch (Exception)
        {
            return null;
        }
    }

    /// <summary>高质量双线性缩小位图（预乘 RGBA/BGRA 通道独立插值）。</summary>
    internal static Bitmap ResizeBilinear(Bitmap src, int dstW, int dstH)
    {
        var dst = new Bitmap(new PixelSize(dstW, dstH), src.Format);
        int srcW = src.Width, srcH = src.Height;
        double scaleX = (double)srcW / dstW;
        double scaleY = (double)srcH / dstH;
        for (int y = 0; y < dstH; y++)
        {
            double sy = (y + 0.5) * scaleY - 0.5;
            int y0 = Math.Clamp((int)Math.Floor(sy), 0, srcH - 1);
            int y1 = Math.Clamp(y0 + 1, 0, srcH - 1);
            double fy = Math.Clamp(sy - y0, 0, 1);
            double wy0 = 1.0 - fy;
            var row0 = src.GetRow(y0);
            var row1 = src.GetRow(y1);
            var dstRow = dst.GetRow(y);
            for (int x = 0; x < dstW; x++)
            {
                double sx = (x + 0.5) * scaleX - 0.5;
                int x0 = Math.Clamp((int)Math.Floor(sx), 0, srcW - 1);
                int x1 = Math.Clamp(x0 + 1, 0, srcW - 1);
                double fx = Math.Clamp(sx - x0, 0, 1);
                double wx0 = 1.0 - fx;

                int i00 = x0 * 4, i10 = x1 * 4;
                int o = x * 4;
                double w00 = wx0 * wy0, w10 = fx * wy0, w01 = wx0 * fy, w11 = fx * fy;
                dstRow[o] = (byte)Math.Clamp((int)Math.Round(row0[i00] * w00 + row0[i10] * w10 + row1[i00] * w01 + row1[i10] * w11), 0, 255);
                dstRow[o + 1] = (byte)Math.Clamp((int)Math.Round(row0[i00 + 1] * w00 + row0[i10 + 1] * w10 + row1[i00 + 1] * w01 + row1[i10 + 1] * w11), 0, 255);
                dstRow[o + 2] = (byte)Math.Clamp((int)Math.Round(row0[i00 + 2] * w00 + row0[i10 + 2] * w10 + row1[i00 + 2] * w01 + row1[i10 + 2] * w11), 0, 255);
                dstRow[o + 3] = (byte)Math.Clamp((int)Math.Round(row0[i00 + 3] * w00 + row0[i10 + 3] * w10 + row1[i00 + 3] * w01 + row1[i10 + 3] * w11), 0, 255);
            }
        }
        dst.Invalidate();
        return dst;
    }
}
