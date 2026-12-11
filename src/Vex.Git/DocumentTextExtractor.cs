using System.IO.Compression;
using System.Text;
using System.Text.RegularExpressions;
using System.Xml.Linq;

namespace Vex.Git;

/// <summary>
/// 二进制办公文档 → 纯文本提取：docx/xlsx/pptx 解 OPC 包（zip + XML，XLinq 按本地名取节点以兼容各产商命名空间），
/// pdf 走 PdfPig 按页抽文本（与 Workspace 的 DocumentImportService.FromPdf 同风格）。
/// 供 Git 面板内容对比使用：提取失败（损坏/缺部件/不支持）返回 null，由调用方回落"解析失败占位"。
/// 输出确定性文本（段落顺序、末尾统一 \n），保证同一文件多次提取 diff 稳定。
/// </summary>
public static class DocumentTextExtractor
{
    /// <summary>可内置转换的办公文档扩展名（docx/xlsx/pptx/pdf）。</summary>
    public static bool IsConvertiblePath(string path)
    {
        var ext = System.IO.Path.GetExtension(path).ToLowerInvariant();
        return ext is ".docx" or ".xlsx" or ".pptx" or ".pdf";
    }

    /// <summary>按扩展名提取文本；失败返回 null（区分"空文档"返回空串）。</summary>
    public static string? TryExtract(Stream content, string path)
    {
        var ext = System.IO.Path.GetExtension(path).ToLowerInvariant();
        try
        {
            // ZipArchive/PdfPig 都要求可 Seek 流：不可 Seek 先缓冲（调用方多为 blob 流/文件流，体积可控）。
            if (!content.CanSeek)
            {
                var buffered = new MemoryStream();
                content.CopyTo(buffered);
                content.Dispose();
                content = buffered;
            }
            content.Seek(0, SeekOrigin.Begin);
            return ext switch
            {
                ".docx" => ExtractDocx(content),
                ".xlsx" => ExtractXlsx(content),
                ".pptx" => ExtractPptx(content),
                ".pdf" => ExtractPdf(content),
                _ => null,
            };
        }
        catch (Exception ex)
        {
            CodeWF.Toolkit.Logging.Logger.Warn($"[DocumentTextExtractor] {ex}", ex);
            // 损坏包/加密文档/缺部件：不阻断面板，回落占位。
            return null;
        }
    }

    // ===== docx：按文档顺序遍历 w:p（含表格内段落），拼接 w:t；Heading1-6 样式映射 # 前缀 =====

    private static string? ExtractDocx(Stream content)
    {
        using var archive = OpenZip(content);
        var entry = archive.GetEntry("word/document.xml");
        if (entry is null) return null;
        XDocument document;
        using (var reader = new StreamReader(entry.Open(), Encoding.UTF8))
        {
            document = XDocument.Load(reader);
        }

        var lines = new List<string>();
        foreach (var paragraph in document.Descendants().Where(e => e.Name.LocalName == "p"))
        {
            var text = string.Concat(paragraph.Descendants().Where(e => e.Name.LocalName == "t").Select(t => t.Value));
            if (string.IsNullOrWhiteSpace(text))
            {
                if (lines.Count > 0 && lines[^1].Length > 0) lines.Add(string.Empty);
                continue;
            }
            var style = paragraph.Descendants().FirstOrDefault(e => e.Name.LocalName == "pStyle")
                ?.Attributes().FirstOrDefault(a => a.Name.LocalName == "val")?.Value;
            lines.Add(HeadingPrefix(style) + text.Trim());
        }
        return Normalize(lines);
    }

    /// <summary>Heading1-6（不区分大小写）→ markdown 级标题前缀；其余样式不加前缀。</summary>
    private static string HeadingPrefix(string? style)
    {
        if (string.IsNullOrEmpty(style)) return string.Empty;
        return Regex.Match(style, "^Heading([1-6])$", RegexOptions.IgnoreCase) is { Success: true } level
            ? new string('#', int.Parse(level.Groups[1].Value)) + " "
            : string.Empty;
    }

    // ===== xlsx：workbook.xml 定 sheet 顺序与名称，sharedStrings 建串表，逐行 Tab 分隔（按列引用补空列）=====

    private static string? ExtractXlsx(Stream content)
    {
        using var archive = OpenZip(content);
        var workbook = LoadEntryXml(archive, "xl/workbook.xml");
        if (workbook is null) return null;
        var rels = LoadEntryXml(archive, "xl/_rels/workbook.xml.rels");
        if (rels is null) return null;

        // rId → 目标部件路径（Target 相对 xl/，绝对路径去掉开头的 /）
        var relTargets = rels.Descendants().Where(e => e.Name.LocalName == "Relationship")
            .Select(e => (Id: Attr(e, "Id"), Target: Attr(e, "Target")))
            .Where(r => r.Id is not null && r.Target is not null)
            .ToDictionary(r => r.Id!, r => r.Target!.TrimStart('/'));

        var sharedStrings = LoadSharedStrings(archive);

        var lines = new List<string>();
        foreach (var sheet in workbook.Descendants().Where(e => e.Name.LocalName == "sheet"))
        {
            var name = Attr(sheet, "name");
            var relId = Attr(sheet, "id") ?? Attr(sheet, "relationship");
            if (name is null || relId is null || !relTargets.TryGetValue(relId, out var target)) continue;
            var sheetXml = LoadEntryXml(archive, "xl/" + target);
            if (sheetXml is null) continue;

            lines.Add("# " + name);
            foreach (var row in sheetXml.Descendants().Where(e => e.Name.LocalName == "row"))
            {
                var cells = new List<string>();
                var lastColumn = 0;
                foreach (var cell in row.Elements().Where(e => e.Name.LocalName == "c"))
                {
                    // 列引用字母（A1 → 1，C3 → 3）：跳过的空列补空串，保持行内列对齐
                    var column = ColumnIndex(Attr(cell, "r"));
                    while (lastColumn < column - 1)
                    {
                        cells.Add(string.Empty);
                        lastColumn++;
                    }
                    lastColumn = Math.Max(lastColumn, column);
                    var value = CellValue(cell, sharedStrings);
                    if (value.Length > 0) cells.Add(value);
                }
                var rowText = string.Join("\t", cells).TrimEnd('\t');
                if (rowText.Length > 0) lines.Add(rowText);
            }
            lines.Add(string.Empty);
        }
        return lines.Count > 0 ? Normalize(lines) : null;
    }

    /// <summary>单元格取值：t="s" 共享串下标 / t="inlineStr" 内联串 / 其余读 v（含公式串 t="str"）。</summary>
    private static string CellValue(XElement cell, IReadOnlyList<string> sharedStrings)
    {
        var type = Attr(cell, "t");
        if (type == "inlineStr")
        {
            return string.Concat(cell.Descendants().Where(e => e.Name.LocalName == "t").Select(t => t.Value));
        }
        var value = cell.Descendants().FirstOrDefault(e => e.Name.LocalName == "v")?.Value;
        if (string.IsNullOrEmpty(value)) return string.Empty;
        return type == "s" && int.TryParse(value, out var index) && index >= 0 && index < sharedStrings.Count
            ? sharedStrings[index]
            : value;
    }

    private static IReadOnlyList<string> LoadSharedStrings(ZipArchive archive)
    {
        var xml = LoadEntryXml(archive, "xl/sharedStrings.xml");
        if (xml is null) return [];
        return [.. xml.Descendants().Where(e => e.Name.LocalName == "si")
            .Select(si => string.Concat(si.Descendants().Where(e => e.Name.LocalName == "t").Select(t => t.Value)))];
    }

    /// <summary>列引用字母 → 序号（A=1，B=2 …；非字母开头视为 0，缺失引用不补位）。</summary>
    private static int ColumnIndex(string? reference)
    {
        if (string.IsNullOrEmpty(reference)) return 0;
        var column = 0;
        foreach (var ch in reference)
        {
            if (!char.IsAsciiLetter(ch)) break;
            column = column * 26 + (char.ToUpperInvariant(ch) - 'A' + 1);
        }
        return column;
    }

    // ===== pptx：slide 按序号排序，a:p 分组拼接 a:t，输出 "## Slide N" =====

    private static string? ExtractPptx(Stream content)
    {
        using var archive = OpenZip(content);
        var slides = archive.Entries
            .Select(e => (Entry: e, Number: SlideNumber(e.FullName)))
            .Where(s => s.Number > 0)
            .OrderBy(s => s.Number)
            .ToList();
        if (slides.Count == 0) return null;

        var lines = new List<string>();
        foreach (var (entry, number) in slides)
        {
            XDocument document;
            using (var reader = new StreamReader(entry.Open(), Encoding.UTF8))
            {
                document = XDocument.Load(reader);
            }
            lines.Add("## Slide " + number);
            foreach (var paragraph in document.Descendants().Where(e => e.Name.LocalName == "p"))
            {
                var text = string.Concat(paragraph.Descendants().Where(e => e.Name.LocalName == "t").Select(t => t.Value)).Trim();
                if (text.Length > 0) lines.Add(text);
            }
            lines.Add(string.Empty);
        }
        return Normalize(lines);
    }

    /// <summary>ppt/slides/slide12.xml → 12；非幻灯片部件返回 0。</summary>
    private static int SlideNumber(string entryName) =>
        Regex.Match(entryName.Replace('\\', '/'), "(^|/)ppt/slides/slide([0-9]+)\\.xml$") is { Success: true } match
            && int.TryParse(match.Groups[2].Value, out var number) ? number : 0;

    // ===== pdf：PdfPig 按页抽文本 =====

    private static string? ExtractPdf(Stream content)
    {
        var lines = new List<string>();
        using var document = UglyToad.PdfPig.PdfDocument.Open(content);
        foreach (var page in document.GetPages())
        {
            var text = page.Text;
            if (string.IsNullOrWhiteSpace(text)) continue;
            lines.Add(text.Replace("\r\n", "\n").Trim());
            lines.Add(string.Empty);
        }
        return lines.Count > 0 ? Normalize(lines) : string.Empty;
    }

    // ===== 公共小件 =====

    private static ZipArchive OpenZip(Stream content) => new(content, ZipArchiveMode.Read, leaveOpen: true);

    private static XDocument? LoadEntryXml(ZipArchive archive, string entryName)
    {
        var entry = archive.GetEntry(entryName);
        if (entry is null) return null;
        using var reader = new StreamReader(entry.Open(), Encoding.UTF8);
        return XDocument.Load(reader);
    }

    private static string? Attr(XElement element, string localName) =>
        element.Attributes().FirstOrDefault(a => a.Name.LocalName == localName)?.Value;

    /// <summary>统一 \n、去尾部空行、以 \n 结尾（diff 稳定口径）。</summary>
    private static string Normalize(List<string> lines)
    {
        while (lines.Count > 0 && lines[^1].Length == 0) lines.RemoveAt(lines.Count - 1);
        return string.Join("\n", lines) + "\n";
    }
}
