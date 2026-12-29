using System.IO.Compression;
using UglyToad.PdfPig.Content;
using UglyToad.PdfPig.Core;
using UglyToad.PdfPig.Fonts.Standard14Fonts;
using UglyToad.PdfPig.Writer;

namespace Vex.Tests.UiVerification;

internal static class GitSampleFiles
{
    private const string Relationships = "http://schemas.openxmlformats.org/officeDocument/2006/relationships";
    private const string Package = "http://schemas.openxmlformats.org/package/2006/relationships";
    private const string ContentType = "application/vnd.openxmlformats-officedocument.";

    internal static void WriteDocuments(string folder, bool revised)
    {
        var scope = revised ? "支持 Markdown 与 Office 文档内容差异。" : "仅支持 Markdown 文档管理。";
        var goal = revised ? "完善编辑器与 Git 工作区体验" : "完善编辑器体验";
        var state = revised ? "已完成" : "待开发";
        WritePackage(Path.Combine(folder, "文档/产品需求.docx"), "word/document.xml", "wordprocessingml.document.main",
            $"""<w:document xmlns:w="http://schemas.openxmlformats.org/wordprocessingml/2006/main"><w:body><w:p><w:r><w:t>{scope}</w:t></w:r></w:p></w:body></w:document>""");
        WritePackage(Path.Combine(folder, "演示/季度计划.pptx"), "ppt/presentation.xml", "presentationml.presentation.main",
            $"""<p:presentation xmlns:p="http://schemas.openxmlformats.org/presentationml/2006/main" xmlns:r="{Relationships}"><p:sldIdLst><p:sldId id="256" r:id="rId1"/></p:sldIdLst></p:presentation>""",
            "slides/slide1.xml", "presentationml.slide", "slide",
            $"""<p:sld xmlns:p="http://schemas.openxmlformats.org/presentationml/2006/main" xmlns:a="http://schemas.openxmlformats.org/drawingml/2006/main"><p:cSld><p:spTree><p:sp><p:txBody><a:p><a:r><a:t>{goal}</a:t></a:r></a:p></p:txBody></p:sp></p:spTree></p:cSld></p:sld>""");
        WritePackage(Path.Combine(folder, "数据/迭代计划.xlsx"), "xl/workbook.xml", "spreadsheetml.sheet.main",
            $"""<workbook xmlns="http://schemas.openxmlformats.org/spreadsheetml/2006/main" xmlns:r="{Relationships}"><sheets><sheet name="迭代计划" sheetId="1" r:id="rId1"/></sheets></workbook>""",
            "worksheets/sheet1.xml", "spreadsheetml.worksheet", "worksheet",
            $"""<worksheet xmlns="http://schemas.openxmlformats.org/spreadsheetml/2006/main"><sheetData><row r="1"><c r="A1" t="inlineStr"><is><t>文档对比</t></is></c><c r="B1" t="inlineStr"><is><t>{state}</t></is></c></row></sheetData></worksheet>""");
        var pdf = new PdfDocumentBuilder();
        var font = pdf.AddStandard14Font(Standard14Font.Helvetica);
        pdf.AddPage(PageSize.A4, isPortrait: true).AddText(revised ? "Review complete" : "Review pending", 12, new PdfPoint(25, 770), font);
        File.WriteAllBytes(Path.Combine(folder, "评审/技术记录.pdf"), pdf.Build());
    }

    private static void WritePackage(string path, string main, string type, string xml,
        string? part = null, string? partType = null, string? relation = null, string? body = null)
    {
        using var file = File.Create(path);
        using var zip = new ZipArchive(file, ZipArchiveMode.Create);
        void Add(string name, string text)
        {
            using var writer = new StreamWriter(zip.CreateEntry(name).Open());
            writer.Write(text);
        }
        void Link(string name, string kind, string target) =>
            Add(name, $"""<Relationships xmlns="{Package}"><Relationship Id="rId1" Type="{Relationships}/{kind}" Target="{target}"/></Relationships>""");
        static string Override(string name, string mime) => $"""<Override PartName="/{name}" ContentType="{ContentType}{mime}+xml"/>""";
        var parts = Override(main, type);
        Link("_rels/.rels", "officeDocument", main);
        Add(main, xml);
        if (part != null && partType != null && relation != null && body != null)
        {
            var folder = main[..(main.IndexOf('/') + 1)];
            Link(folder + "_rels/" + Path.GetFileName(main) + ".rels", relation, part);
            parts += Override(folder + part, partType);
            Add(folder + part, body);
        }
        Add("[Content_Types].xml", $"""<Types xmlns="http://schemas.openxmlformats.org/package/2006/content-types"><Default Extension="rels" ContentType="application/vnd.openxmlformats-package.relationships+xml"/><Default Extension="xml" ContentType="application/xml"/>{parts}</Types>""");
    }
}
