using System.Globalization;
using System.IO.Compression;
using System.Text;
using AwAUI.Graphics;

namespace Vex.Export;

internal static class MarkdownPdfRenderer
{
    private const int Width = 900;
    private const int Height = 1280;

    public static void Render(MarkdownExportDocument document, string path, MarkdownExportStyle? style)
    {
        var destination = Path.GetFullPath(path);
        Directory.CreateDirectory(Path.GetDirectoryName(destination)!);
        var temporary = destination + "." + Guid.NewGuid().ToString("N") + ".tmp";
        try
        {
            using var frame = MarkdownPngRenderer.RenderFrame(document, style, new MarkdownPngExportOptions(), Width, Height, 1);
            using (var output = new FileStream(temporary, FileMode.CreateNew, FileAccess.Write))
                Write(output, frame);
            File.Move(temporary, destination, true);
        }
        finally
        {
            if (File.Exists(temporary)) File.Delete(temporary);
        }
    }

    private static void Write(Stream output, Bitmap frame)
    {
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
        var last = frame.Height;
        while (last > 1 && Blank(frame, last - 1)) last--;
        for (var start = 0; start < last;)
        {
            var end = Math.Min(last, start + Height);
            if (end < last)
            {
                var cut = end;
                while (cut > end - 120 && !Blank(frame, cut - 1)) cut--;
                if (cut > end - 120) end = cut;
            }
            var rows = end - start;
            var image = Start();
            using var compressed = Compress(frame, start, end);
            Emit($"<< /Type /XObject /Subtype /Image /Width {Width} /Height {rows} /ColorSpace /DeviceRGB /BitsPerComponent 8 /Filter /FlateDecode /Length {compressed.Length} >>\nstream\n");
            compressed.WriteTo(output);
            Emit("\nendstream\nendobj\n");
            var content = Start();
            var draw = FormattableString.Invariant($"q 540 0 0 {rows * 0.6:F2} 27.5 {805 - rows * 0.6:F2} cm /Im0 Do Q\n");
            Emit($"<< /Length {draw.Length} >>\nstream\n{draw}endstream\nendobj\n");
            pages.Add(Start());
            Emit($"<< /Type /Page /Parent 2 0 R /MediaBox [0 0 595 842] /Resources << /XObject << /Im0 {image} 0 R >> >> /Contents {content} 0 R >>\nendobj\n");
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
