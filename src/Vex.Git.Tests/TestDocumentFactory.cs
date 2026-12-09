using System.IO.Compression;
using System.Text;

namespace Vex.Git.Tests;

/// <summary>测试用最小 Office/PDF 文档构造器：程序化产出确定性字节，供提取器与 GitService diff 集成测试。</summary>
internal static class TestDocumentFactory
{
    /// <summary>构造 docx：按 (样式, 文本) 列表生成 word/document.xml（文本可含 XML 实体如 &amp;amp;）。</summary>
    public static byte[] Docx(params (string? Style, string Text)[] paragraphs)
    {
        var body = new StringBuilder();
        foreach (var (style, text) in paragraphs)
        {
            var pPr = style is null ? string.Empty : $"<w:pPr><w:pStyle w:val=\"{style}\"/></w:pPr>";
            body.Append(string.IsNullOrEmpty(text)
                ? "<w:p/>"
                : $"<w:p>{pPr}<w:r><w:t xml:space=\"preserve\">{text}</w:t></w:r></w:p>");
        }
        var documentXml =
            "<w:document xmlns:w=\"http://schemas.openxmlformats.org/wordprocessingml/2006/main\">" +
            "<w:body>" + body + "</w:body></w:document>";
        return Zip(("word/document.xml", documentXml));
    }

    /// <summary>构造 docx 表格（表内段落应按文档顺序出现在提取文本里）。</summary>
    public static byte[] DocxWithTable(params string[] cellTexts)
    {
        var cells = string.Concat(cellTexts.Select(c => $"<w:tc><w:p><w:r><w:t>{c}</w:t></w:r></w:p></w:tc>"));
        var documentXml =
            "<w:document xmlns:w=\"http://schemas.openxmlformats.org/wordprocessingml/2006/main\">" +
            "<w:body><w:tbl><w:tr>" + cells + "</w:tr></w:tbl></w:body></w:document>";
        return Zip(("word/document.xml", documentXml));
    }

    /// <summary>构造 xlsx：Sheet1 演示共享串、列空档（A1 有值 C1 有值）、内联串；Data 为空表。</summary>
    public static byte[] Xlsx()
    {
        const string mainNs = "http://schemas.openxmlformats.org/spreadsheetml/2006/main";
        var workbookXml =
            $"<x:workbook xmlns:x=\"{mainNs}\" xmlns:r=\"http://schemas.openxmlformats.org/officeDocument/2006/relationships\">" +
            "<x:sheets>" +
            "<x:sheet name=\"Sheet1\" sheetId=\"1\" r:id=\"rId1\"/>" +
            "<x:sheet name=\"Data\" sheetId=\"2\" r:id=\"rId2\"/>" +
            "</x:sheets></x:workbook>";
        var relsXml =
            "<Relationships xmlns=\"http://schemas.openxmlformats.org/package/2006/relationships\">" +
            "<Relationship Id=\"rId1\" Type=\"http://schemas.openxmlformats.org/officeDocument/2006/relationships/worksheet\" Target=\"worksheets/sheet1.xml\"/>" +
            "<Relationship Id=\"rId2\" Type=\"http://schemas.openxmlformats.org/officeDocument/2006/relationships/worksheet\" Target=\"worksheets/sheet2.xml\"/>" +
            "</Relationships>";
        var sharedStringsXml =
            $"<x:sst xmlns:x=\"{mainNs}\">" +
            "<x:si><x:t>Alpha</x:t></x:si>" +
            "<x:si><x:t>Beta</x:t></x:si>" +
            "</x:sst>";
        var sheet1Xml =
            $"<x:worksheet xmlns:x=\"{mainNs}\"><x:sheetData>" +
            "<x:row r=\"1\"><x:c r=\"A1\" t=\"s\"><x:v>0</x:v></x:c><x:c r=\"C1\"><x:v>123</x:v></x:c></x:row>" +
            "<x:row r=\"2\"><x:c r=\"A2\" t=\"inlineStr\"><x:is><x:t>Inline</x:t></x:is></x:c></x:row>" +
            "</x:sheetData></x:worksheet>";
        var sheet2Xml = $"<x:worksheet xmlns:x=\"{mainNs}\"><x:sheetData/></x:worksheet>";
        return Zip(
            ("xl/workbook.xml", workbookXml),
            ("xl/_rels/workbook.xml.rels", relsXml),
            ("xl/sharedStrings.xml", sharedStringsXml),
            ("xl/worksheets/sheet1.xml", sheet1Xml),
            ("xl/worksheets/sheet2.xml", sheet2Xml));
    }

    /// <summary>构造 pptx：按给定页码/段落生成 slide 部件（调用方可乱序传入以验证排序）。</summary>
    public static byte[] Pptx(params (int Number, string[] Paragraphs)[] slides)
    {
        var entries = new List<(string Name, string Content)>();
        foreach (var (number, paragraphs) in slides)
        {
            const string pNs = "http://schemas.openxmlformats.org/presentationml/2006/main";
            const string aNs = "http://schemas.openxmlformats.org/drawingml/2006/main";
            var body = string.Concat(paragraphs.Select(p => $"<a:p><a:r><a:t>{p}</a:t></a:r></a:p>"));
            var slideXml =
                $"<p:sld xmlns:p=\"{pNs}\" xmlns:a=\"{aNs}\"><p:cSld><p:spTree><p:sp><p:txBody>{body}</p:txBody></p:sp></p:spTree></p:cSld></p:sld>";
            entries.Add(($"ppt/slides/slide{number}.xml", slideXml));
        }
        return Zip([.. entries]);
    }

    /// <summary>构造最小合法 PDF（单页 + Helvetica 文本），xref 偏移精确计算（PdfPig 正常解析）。</summary>
    public static byte[] MinimalPdf(string text)
    {
        var streamBody = Encoding.ASCII.GetBytes($"BT /F1 12 Tf 20 100 Td ({text}) Tj ET");
        byte[] streamObject =
        [
            .. Encoding.ASCII.GetBytes($"<< /Length {streamBody.Length} >>\nstream\n"),
            .. streamBody,
            .. Encoding.ASCII.GetBytes("\nendstream"),
        ];
        var objects = new List<byte[]>
        {
            Encoding.ASCII.GetBytes("<< /Type /Catalog /Pages 2 0 R >>"),
            Encoding.ASCII.GetBytes("<< /Type /Pages /Kids [3 0 R] /Count 1 >>"),
            Encoding.ASCII.GetBytes("<< /Type /Page /Parent 2 0 R /MediaBox [0 0 200 200] /Resources << /Font << /F1 5 0 R >> >> /Contents 4 0 R >>"),
            streamObject,
            Encoding.ASCII.GetBytes("<< /Type /Font /Subtype /Type1 /BaseFont /Helvetica >>"),
        };

        using var output = new MemoryStream();
        void Write(byte[] bytes) => output.Write(bytes, 0, bytes.Length);
        Write(Encoding.ASCII.GetBytes("%PDF-1.4\n"));

        var offsets = new List<int>(objects.Count);
        for (var i = 0; i < objects.Count; i++)
        {
            offsets.Add((int)output.Position);
            Write(Encoding.ASCII.GetBytes($"{i + 1} 0 obj\n"));
            Write(objects[i]);
            Write(Encoding.ASCII.GetBytes("\nendobj\n"));
        }

        var xrefOffset = (int)output.Position;
        Write(Encoding.ASCII.GetBytes($"xref\n0 {objects.Count + 1}\n"));
        Write(Encoding.ASCII.GetBytes("0000000000 65535 f \n"));
        foreach (var offset in offsets)
        {
            Write(Encoding.ASCII.GetBytes($"{offset:D10} 00000 n \n"));
        }
        Write(Encoding.ASCII.GetBytes($"trailer\n<< /Size {objects.Count + 1} /Root 1 0 R >>\nstartxref\n{xrefOffset}\n%%EOF\n"));
        return output.ToArray();
    }

    /// <summary>把 (部件名, 内容) 打成 OPC 风格 zip 包字节。</summary>
    private static byte[] Zip(params (string Name, string Content)[] entries)
    {
        using var output = new MemoryStream();
        using (var archive = new ZipArchive(output, ZipArchiveMode.Create, leaveOpen: true))
        {
            foreach (var (name, content) in entries)
            {
                var entry = archive.CreateEntry(name);
                using var writer = new StreamWriter(entry.Open(), new UTF8Encoding(false));
                writer.Write(content);
            }
        }
        return output.ToArray();
    }
}
