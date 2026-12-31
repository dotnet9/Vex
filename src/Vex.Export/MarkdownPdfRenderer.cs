using System.Globalization;
using System.IO.Compression;
using System.Text;
using AwAUI.Graphics;

namespace Vex.Export;

internal static class MarkdownPdfRenderer
{
    private const int Width = 900;
    private const int Height = 1280;

    public static void Render(MarkdownExportDocument document, string path, MarkdownExportStyle? style,
        MarkdownWatermarkOptions? watermark = null,
        object? markdownStyle = null,
        bool dark = false)
    {
        var destination = Path.GetFullPath(path);
        Directory.CreateDirectory(Path.GetDirectoryName(destination)!);
        var temporary = destination + "." + Guid.NewGuid().ToString("N") + ".tmp";
        try
        {
            var text = new PdfTextLayer();
            var options = new MarkdownPngExportOptions { DarkTheme = dark };
            using var frame = MarkdownPngRenderer.RenderFrame(document, style, options, Width, Height, 1, text, watermark, MarkdownPngRenderer.AsMarkdownStyle(markdownStyle));
            using (var output = new FileStream(temporary, FileMode.CreateNew, FileAccess.Write))
                Write(output, frame, text, style);
            File.Move(temporary, destination, true);
        }
        finally
        {
            if (File.Exists(temporary)) File.Delete(temporary);
        }
    }

    private static void Write(Stream output, Bitmap frame, PdfTextLayer text, MarkdownExportStyle? style)
    {
        var (pageWidth, pageHeight) = style?.PdfSize switch { "Letter" => (612, 792), "A5" => (420, 595), _ => (595, 842) };
        var marginMm = style?.PdfMargin ?? 10;
        var margin = (double.IsFinite(marginMm) ? Math.Clamp(marginMm, 10, 30) : 10) * 72 / 25.4;
        var scale = (pageWidth - 2 * margin) / Width;
        var pageRows = Math.Min(Height, (int)((pageHeight - 2 * margin) / scale));
        var offsets = new List<long> { 0 };
        var pages = new List<int>();
        void Emit(string text) => output.Write(Encoding.ASCII.GetBytes(text));
        int Start()
        {
            var id = offsets.Count;
            offsets.Add(output.Position);
            Emit($"{id} 0 obj\n");
            return id;
        }

        Emit("%PDF-1.4\n");
        Start();
        Emit("<< /Type /Catalog /Pages 2 0 R >>\nendobj\n");
        offsets.Add(0);
        var unicode = Start();
        var map = text.UnicodeMap();
        Emit($"<< /Length {map.Length} >>\nstream\n{map}endstream\nendobj\n");
        var descriptor = Start();
        Emit("<< /Type /FontDescriptor /FontName /VexText /Flags 4 /FontBBox [0 -200 1000 800] /ItalicAngle 0 /Ascent 800 /Descent -200 /CapHeight 700 /StemV 80 >>\nendobj\n");
        var cid = Start();
        Emit($"<< /Type /Font /Subtype /CIDFontType2 /BaseFont /VexText /CIDSystemInfo << /Registry (Adobe) /Ordering (Identity) /Supplement 0 >> /FontDescriptor {descriptor} 0 R /DW 1000 /CIDToGIDMap /Identity >>\nendobj\n");
        var font = Start();
        Emit($"<< /Type /Font /Subtype /Type0 /BaseFont /VexText /Encoding /Identity-H /DescendantFonts [{cid} 0 R] /ToUnicode {unicode} 0 R >>\nendobj\n");
        var last = frame.Height;
        while (last > 1 && Blank(frame, last - 1)) last--;
        for (var start = 0; start < last;)
        {
            var end = Math.Min(last, start + pageRows);
            if (end < last)
            {
                var cut = end;
                while (cut > end - 120 && !Blank(frame, cut - 1) && !Uniform(frame, cut - 1)) cut--;
                if (cut > end - 120)
                {
                    var bandEnd = cut;
                    while (cut > end - 120 && Uniform(frame, cut - 1)) cut--;
                    end = cut == bandEnd || Blank(frame, bandEnd - 1) ? cut : (cut + bandEnd) / 2;
                }
            }
            var rows = end - start;
            var image = Start();
            using var compressed = Compress(frame, start, end);
            Emit($"<< /Type /XObject /Subtype /Image /Width {Width} /Height {rows} /ColorSpace /DeviceRGB /BitsPerComponent 8 /Filter /FlateDecode /Length {compressed.Length} >>\nstream\n");
            compressed.WriteTo(output);
            Emit("\nendstream\nendobj\n");
            var content = Start();
            var draw = FormattableString.Invariant($"q {Width * scale:F3} 0 0 {rows * scale:F3} {margin:F3} {pageHeight - margin - rows * scale:F3} cm /Im0 Do Q\n")
                + text.Draw(start, end, scale, margin, pageHeight - margin);
            Emit($"<< /Length {draw.Length} >>\nstream\n{draw}endstream\nendobj\n");
            pages.Add(Start());
            Emit($"<< /Type /Page /Parent 2 0 R /MediaBox [0 0 {pageWidth} {pageHeight}] /Resources << /Font << /F1 {font} 0 R >> /XObject << /Im0 {image} 0 R >> >> /Contents {content} 0 R >>\nendobj\n");
            start = end;
        }
        offsets[2] = output.Position;
        Emit($"2 0 obj\n<< /Type /Pages /Count {pages.Count} /Kids [");
        foreach (var page in pages) Emit($"{page} 0 R ");
        Emit("] >>\nendobj\n");
        var xref = output.Position;
        Emit($"xref\n0 {offsets.Count}\n0000000000 65535 f \n");
        foreach (var offset in offsets.Skip(1))
            Emit(offset.ToString("D10", CultureInfo.InvariantCulture) + " 00000 n \n");
        Emit($"trailer\n<< /Size {offsets.Count} /Root 1 0 R >>\nstartxref\n{xref}\n%%EOF\n");
    }

    private static bool Blank(Bitmap frame, int y)
    {
        var row = frame.GetRow(y);
        for (var i = 4; i < Width * 4; i += 4)
            if (row[i] != row[0] || row[i + 1] != row[1] || row[i + 2] != row[2]) return false;
        return true;
    }

    private static bool Uniform(Bitmap frame, int y)
    {
        if (y <= 0) return false;
        var row = frame.GetRow(y);
        var above = frame.GetRow(y - 1);
        for (var i = 0; i < Width * 4; i += 4)
            if (row[i] != above[i] || row[i + 1] != above[i + 1] || row[i + 2] != above[i + 2]) return false;
        return true;
    }

    private static MemoryStream Compress(Bitmap frame, int start, int end)
    {
        var data = new MemoryStream();
        using var zlib = new ZLibStream(data, CompressionLevel.Fastest, true);
        var rgb = new byte[Width * 3];
        var red = frame.Format == PixelFormat.Bgra8888 ? 2 : 0;
        for (var y = start; y < end; y++)
        {
            var row = frame.GetRow(y);
            for (var x = 0; x < Width; x++)
            {
                rgb[x * 3] = row[x * 4 + red];
                rgb[x * 3 + 1] = row[x * 4 + 1];
                rgb[x * 3 + 2] = row[x * 4 + 2 - red];
            }
            zlib.Write(rgb);
        }
        return data;
    }
}
