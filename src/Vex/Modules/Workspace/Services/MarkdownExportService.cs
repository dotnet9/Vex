using System.Globalization;
using System.Net;
using System.Diagnostics;
using System.Text;
using Avalonia.Controls;
using Avalonia.Controls.ApplicationLifetimes;
using Avalonia.Platform.Storage;
using CodeWF.Avalonia.Markdown;
using CodeWF.Avalonia.Markdown.Themes;
using Markdig;
using Markdig.Syntax;
using Markdig.Syntax.Inlines;
using Vex.Core.Models;
using Vex.Core.Services;

namespace Vex.Modules.Workspace.Services;

public sealed class MarkdownExportService : IMarkdownExportService
{
    private static readonly Encoding Utf8NoBom = new UTF8Encoding(false);
    private readonly IEditorAppearanceState _appearanceState;
    private readonly IAppLocalizer _localizer;
    private readonly EditorPreferences _preferences;

    public MarkdownExportService(IAppLocalizer localizer, IEditorAppearanceState appearanceState, EditorPreferences preferences)
    {
        _localizer = localizer;
        _preferences = preferences;
        _appearanceState = appearanceState;
    }

    public async Task<string?> ExportMarkdownAsync(DocumentSnapshot document)
    {
        var owner = GetMainWindow();
        if (owner is null) return null;
        var file = await owner.StorageProvider.SaveFilePickerAsync(new FilePickerSaveOptions
        {
            Title = "Markdown", SuggestedStartLocation = await ResolveExportFolderAsync(owner, document),
            SuggestedFileName = document.FileName, DefaultExtension = "md",
            FileTypeChoices = [new FilePickerFileType("Markdown") { Patterns = ["*.md"] }]
        });
        var path = file?.TryGetLocalPath();
        if (string.IsNullOrWhiteSpace(path)) return null;
        await File.WriteAllTextAsync(path, document.Markdown, document.Encoding);
        return path;
    }

    public async Task<string?> ExportHtmlAsync(DocumentSnapshot document)
    {
        var owner = GetMainWindow();
        if (owner is null)
        {
            return null;
        }

        var file = await owner.StorageProvider.SaveFilePickerAsync(new FilePickerSaveOptions
        {
            Title = _localizer.Get(VexL.DialogExportHtmlTitle),
            SuggestedStartLocation = await ResolveExportFolderAsync(owner, document),
            SuggestedFileName = Path.ChangeExtension(document.FileName, ".html"),
            DefaultExtension = "html",
            FileTypeChoices = CreateHtmlFileTypes()
        });

        var path = file?.TryGetLocalPath();
        if (string.IsNullOrWhiteSpace(path))
        {
            return null;
        }

        await File.WriteAllTextAsync(path, BuildHtml(document), Utf8NoBom);
        return path;
    }

    public async Task<string?> ExportPdfAsync(DocumentSnapshot document)
    {
        var owner = GetMainWindow();
        if (owner is null)
        {
            return null;
        }

        var file = await owner.StorageProvider.SaveFilePickerAsync(new FilePickerSaveOptions
        {
            Title = _localizer.Get(VexL.DialogExportPdfTitle),
            SuggestedStartLocation = await ResolveExportFolderAsync(owner, document),
            SuggestedFileName = Path.ChangeExtension(document.FileName, ".pdf"),
            DefaultExtension = "pdf",
            FileTypeChoices = CreatePdfFileTypes()
        });

        var path = file?.TryGetLocalPath();
        if (string.IsNullOrWhiteSpace(path))
        {
            return null;
        }

        MarkdownDocumentExporter.Export(
            ToExportDocument(document),
            ExportKind.Pdf,
            path,
            ResolveExportStyle(),
            new MarkdownPdfExportOptions(
                _localizer.Get(VexL.DocumentDefaultHeading),
                _localizer.Get(VexL.DocumentDefaultFileName),
                PageSize: _preferences.PdfSize, MarginMillimeters: _preferences.PdfMargin,
                // 所见即所得：文档开着水印（WatermarkPreview），导出即包含。
                WatermarkText: _preferences.WatermarkPreview ? _preferences.WatermarkText : null,
                WatermarkOpacity: _preferences.WatermarkOpacity / 100,
                SyntaxOptions: _preferences.SyntaxOptions));
        return path;
    }

    public async Task<string?> ExportPngAsync(DocumentSnapshot document)
    {
        var owner = GetMainWindow();
        if (owner is null)
        {
            return null;
        }

        var file = await owner.StorageProvider.SaveFilePickerAsync(new FilePickerSaveOptions
        {
            Title = _localizer.Get(VexL.DialogExportPngTitle),
            SuggestedStartLocation = await ResolveExportFolderAsync(owner, document),
            SuggestedFileName = Path.ChangeExtension(document.FileName, ".png"),
            DefaultExtension = "png",
            FileTypeChoices = CreatePngFileTypes()
        });

        var path = file?.TryGetLocalPath();
        if (string.IsNullOrWhiteSpace(path))
        {
            return null;
        }

        MarkdownDocumentExporter.Export(ToExportDocument(document), ExportKind.Png, path, ResolveExportStyle());
        return path;
    }

    public async Task<string?> ExportWordAsync(DocumentSnapshot document)
    {
        var owner = GetMainWindow();
        if (owner is null)
        {
            return null;
        }

        var file = await owner.StorageProvider.SaveFilePickerAsync(new FilePickerSaveOptions
        {
            Title = _localizer.Get(VexL.ExportWord),
            SuggestedStartLocation = await ResolveExportFolderAsync(owner, document),
            SuggestedFileName = Path.ChangeExtension(document.FileName, ".docx"),
            DefaultExtension = "docx",
            FileTypeChoices = CreateWordFileTypes()
        });

        var path = file?.TryGetLocalPath();
        if (string.IsNullOrWhiteSpace(path))
        {
            return null;
        }

        MarkdownDocumentExporter.Export(ToExportDocument(document), ExportKind.Word, path, ResolveExportStyle());
        return path;
    }

    public async Task<bool> CopyHtmlAsync(DocumentSnapshot document, string? target, WechatCopyOptions? options = null)
    {
        var clipboard = GetMainWindow()?.Clipboard;
        if (clipboard is null)
        {
            return false;
        }

        if (MarkdownSocialCopyProfiles.TryResolve(target, out var profile))
        {
            // 库层选项的组装收口在这一个实现：接口用 Vex.Core 自有记录，不依赖 UI 库。
            // mermaid/公式转图只对公众号目标有意义；知乎/掘金直接复制时保持默认关。
            var libraryOptions = new MarkdownSocialCopyOptions
            {
                SyntaxOptions = _preferences.SyntaxOptions,
                LinkToFootnote = options?.LinkToFootnote ?? false,
                FootnoteSectionTitle = string.IsNullOrWhiteSpace(options?.FootnoteSectionTitle)
                    ? new MarkdownSocialCopyOptions().FootnoteSectionTitle
                    : options.FootnoteSectionTitle,
                MermaidToImage = options?.MermaidToImage ?? false,
                MathToImage = options?.MathToImage ?? false
            };
            var content = MarkdownSocialCopyRenderer.Render(ToExportDocument(document), profile, ResolveExportStyle(), libraryOptions);
            await MarkdownHtmlClipboard.SetHtmlAsync(clipboard, content);
            return true;
        }

        await MarkdownHtmlClipboard.SetHtmlAsync(clipboard, BuildGenericCopyHtml(document, target));
        return true;
    }

    public async Task<string?> OpenHtmlPrintPreviewAsync(DocumentSnapshot document)
    {
        var folder = Path.Combine(Path.GetTempPath(), "Vex", "PrintPreview");
        Directory.CreateDirectory(folder);
        var fileName = CreatePrintPreviewFileName(document.FileName);
        var path = Path.Combine(folder, $"{fileName}-{Guid.NewGuid():N}.html");
        await File.WriteAllTextAsync(path, BuildHtml(document, HtmlDocumentMode.PrintPreview), Utf8NoBom);
        var process = Process.Start(new ProcessStartInfo(path) { UseShellExecute = true });
        if (process is null)
        {
            throw new InvalidOperationException(_localizer.Get(VexL.PrintDetailPreviewOpenFailed));
        }

        return path;
    }

    private static string CreatePrintPreviewFileName(string? fileName)
    {
        const string FallbackName = "VexPrintPreview";
        const int MaxNameLength = 80;

        var stem = string.IsNullOrWhiteSpace(fileName)
            ? FallbackName
            : Path.GetFileNameWithoutExtension(fileName);

        if (string.IsNullOrWhiteSpace(stem))
        {
            return FallbackName;
        }

        var invalidChars = Path.GetInvalidFileNameChars();
        var builder = new StringBuilder(stem.Length);
        foreach (var character in stem.Trim())
        {
            builder.Append(Array.IndexOf(invalidChars, character) >= 0 ? '_' : character);
        }

        var sanitized = builder.ToString().Trim(' ', '.');
        if (string.IsNullOrWhiteSpace(sanitized))
        {
            return FallbackName;
        }

        return sanitized.Length <= MaxNameLength
            ? sanitized
            : sanitized[..MaxNameLength].TrimEnd(' ', '.');
    }

    private string BuildHtml(
        DocumentSnapshot document,
        HtmlDocumentMode mode = HtmlDocumentMode.Export,
        string? target = null,
        bool includeFragmentMarkers = false)
    {
        var title = WebUtility.HtmlEncode(Path.GetFileNameWithoutExtension(document.FileName));
        var body = RenderMarkdownHtml(document);
        var language = WebUtility.HtmlEncode(_localizer.Culture.Name);
        var style = ResolveExportStyle(html: true);
        var cssBodyFont = FormatCssFontFamily(style.BodyFontFamily);
        var cssMonoFont = FormatCssFontFamily(style.MonoFontFamily);
        var bodyFontSize = FormatCssNumber(style.BodyFontSize);
        var lineHeight = FormatCssNumber(style.LineHeightRatio + 0.17d);
        var layout = ResolveSocialLayout(target);
        var targetName = WebUtility.HtmlEncode(layout.TargetName);
        var printToolbar = mode == HtmlDocumentMode.PrintPreview ? BuildPrintPreviewToolbar() : string.Empty;
        var printMetadata = mode == HtmlDocumentMode.PrintPreview ? BuildPrintPreviewMetadata(document) : string.Empty;
        var printStyles = mode == HtmlDocumentMode.PrintPreview ? BuildPrintPreviewStyles(style, cssBodyFont) : string.Empty;
        var printScript = mode == HtmlDocumentMode.PrintPreview ? PrintPreviewScript : string.Empty;
        var startFragment = includeFragmentMarkers ? "              <!--StartFragment-->" : string.Empty;
        var endFragment = includeFragmentMarkers ? "              <!--EndFragment-->" : string.Empty;
        // 排版必须走 Resolver：用户自定义排版只注册在 Resolver，用 Catalog 取会退化成无装饰的默认版式，
        // 导出的 HTML 与预览不一致。尺寸档语义与库的 NormalizeTypographySize 对齐：非正常且非宽松即紧凑。
        var typography = ArticleTypographyResolver.Find(_preferences.HtmlStyle ? _appearanceState.TypographyTheme : "Simple");
        var isCompactTypography = !string.Equals(_appearanceState.TypographySize, MarkdownTypographySizes.Normal, StringComparison.OrdinalIgnoreCase)
            && !string.Equals(_appearanceState.TypographySize, MarkdownTypographySizes.Relaxed, StringComparison.OrdinalIgnoreCase);
        var typographyCss = typography is null ? "" : (isCompactTypography
            ? typography.CompactExportCss : typography.ExportCss).Replace("body", "article");
        return $$"""
            <!doctype html>
            <html lang="{{language}}">
            <head>
              <meta charset="utf-8">
              <meta name="viewport" content="width=device-width, initial-scale=1">
              <meta name="vex-copy-target" content="{{targetName}}">
              <title>{{title}}</title>
              <style>
                body { margin: 0; color: {{style.BodyColor}}; background: {{style.PageBackgroundColor}}; font-family: {{cssBodyFont}}; font-size: {{bodyFontSize}}px; line-height: {{lineHeight}}; }
                article { max-width: {{layout.MaxWidth}}px; margin: 0 auto; padding: {{layout.PaddingTop}}px {{layout.PaddingX}}px {{layout.PaddingBottom}}px; }
                h1, h2, h3, h4, h5, h6 { color: {{style.HeadingColor}}; line-height: 1.28; margin: 1.35em 0 .55em; }
                h1 { font-size: {{FormatCssNumber(style.Heading1FontSize)}}px; }
                h2 { font-size: {{FormatCssNumber(style.Heading2FontSize)}}px; border-bottom: 1px solid {{style.BorderColor}}; padding-bottom: .25em; }
                h3 { font-size: {{FormatCssNumber(style.Heading3FontSize)}}px; }
                h4 { font-size: {{FormatCssNumber(style.Heading4FontSize)}}px; }
                h5 { font-size: {{FormatCssNumber(style.Heading5FontSize)}}px; }
                h6 { font-size: {{FormatCssNumber(style.Heading6FontSize)}}px; }
                p, ul, ol, blockquote, pre, table { margin: 0 0 1em; }
                code { background: {{style.InlineCodeBackgroundColor}}; color: {{style.InlineCodeForegroundColor}}; border-radius: 4px; padding: .12em .32em; font-family: {{cssMonoFont}}; font-size: {{FormatCssNumber(style.CodeFontSize)}}px; }
                pre { overflow: auto; background: {{style.CodeBackgroundColor}}; color: {{style.CodeForegroundColor}}; border-radius: 8px; padding: 16px; }
                pre code { background: transparent; color: inherit; padding: 0; white-space: {{(_preferences.CodeWrap ? "pre-wrap" : "pre")}}; overflow-wrap: {{(_preferences.CodeWrap ? "anywhere" : "normal")}}; }
                blockquote { border-left: 4px solid {{style.QuoteBorderColor}}; color: {{style.MutedColor}}; padding-left: 16px; }
                table { border-collapse: collapse; width: max-content; max-width: 100%; display: block; overflow-x: auto; }
                th, td { border: 1px solid {{style.BorderColor}}; padding: 8px 10px; }
                th { background: {{style.TableHeaderBackgroundColor}}; }
                a { color: {{style.LinkColor}}; }
                img { max-width: 100%; }
                {{typographyCss}}
                {{printStyles}}
                {{(!includeFragmentMarkers ? BuildWatermarkCss() : "")}}
              </style>
              {{printScript}}
            </head>
            <body>
            {{printToolbar}}
            {{printMetadata}}
            {{startFragment}}
              <article data-vex-copy-target="{{targetName}}" style="max-width: {{layout.MaxWidth}}px; margin: 0 auto; padding: {{layout.PaddingTop}}px {{layout.PaddingX}}px {{layout.PaddingBottom}}px;">
            {{body}}
              </article>
            {{endFragment}}
            </body>
            </html>
            """;
    }

    private MarkdownHtmlCopyContent BuildGenericCopyHtml(DocumentSnapshot document, string? target)
    {
        var html = BuildHtml(document, HtmlDocumentMode.Export, target, includeFragmentMarkers: true);
        return new MarkdownHtmlCopyContent(html, html);
    }

    private string BuildWatermarkCss()
    {
        if (!_preferences.WatermarkPreview || string.IsNullOrWhiteSpace(_preferences.WatermarkText)) return "";
        var text = System.Security.SecurityElement.Escape(_preferences.WatermarkText);
        var color = System.Text.RegularExpressions.Regex.IsMatch(_preferences.WatermarkColor, "^#[0-9a-fA-F]{6}$")
            ? _preferences.WatermarkColor.ToLowerInvariant() : "#24766b";
        var weight = _preferences.WatermarkWeight switch { 300 => "300", 700 => "700", _ => "400" };
        var size = FormatCssNumber(Math.Clamp(_preferences.WatermarkFontSize, 12, 36));
        var svg = $"<svg xmlns='http://www.w3.org/2000/svg' width='280' height='180'><text x='20' y='100' transform='rotate(-25 140 90)' font-family='sans-serif' font-size='{size}' font-weight='{weight}' fill='{color}'>{text}</text></svg>";
        var encoded = Convert.ToBase64String(Encoding.UTF8.GetBytes(svg));
        return $"article {{ position: relative; }} article::after {{ content: ''; position: absolute; inset: 0; pointer-events: none; opacity: {FormatCssNumber(_preferences.WatermarkOpacity / 100)}; background-image: url('data:image/svg+xml;base64,{encoded}'); }}";
    }

    private MarkdownExportStyle ResolveExportStyle(bool html = false)
    {
        return MarkdownThemes.CreateExportStyle(html && !_preferences.HtmlStyle ? "Simple" : _appearanceState.TypographyTheme, _appearanceState.TypographySize);
    }

    private static MarkdownExportDocument ToExportDocument(DocumentSnapshot document)
    {
        return new MarkdownExportDocument(document.Markdown, document.FilePath, document.FileName);
    }

    private static string FormatCssNumber(double value)
    {
        return value.ToString("0.##", CultureInfo.InvariantCulture);
    }

    private static string FormatCssFontFamily(string fontFamily)
    {
        var families = fontFamily.Split(',', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries)
            .Select(FormatCssFontName);
        return string.Join(", ", families);
    }

    private static string FormatCssFontName(string fontName)
    {
        if (fontName.Contains('\'') || fontName.Contains('"'))
        {
            return fontName;
        }

        return fontName.Any(char.IsWhiteSpace)
            ? $"'{fontName}'"
            : fontName;
    }

    private string BuildPrintPreviewToolbar()
    {
        var paperLabel = WebUtility.HtmlEncode(_localizer.Get(VexL.PrintPaper));
        var marginLabel = WebUtility.HtmlEncode(_localizer.Get(VexL.PrintMargin));
        var headerFooterLabel = WebUtility.HtmlEncode(_localizer.Get(VexL.PrintHeaderFooter));
        var normalMarginLabel = WebUtility.HtmlEncode(_localizer.Get(VexL.PrintMarginNormal));
        var narrowMarginLabel = WebUtility.HtmlEncode(_localizer.Get(VexL.PrintMarginNarrow));
        var wideMarginLabel = WebUtility.HtmlEncode(_localizer.Get(VexL.PrintMarginWide));
        var printLabel = WebUtility.HtmlEncode(_localizer.Get(VexL.Print));
        var closeLabel = WebUtility.HtmlEncode(_localizer.Get(VexL.Close));
        return $$"""
              <div class="vex-print-toolbar">
                <label>
                  <span>{{paperLabel}}</span>
                  <select id="vexPrintPaper" onchange="vexApplyPrintSettings()">
                    <option value="a4" selected>A4</option>
                    <option value="letter">Letter</option>
                  </select>
                </label>
                <label>
                  <span>{{marginLabel}}</span>
                  <select id="vexPrintMargin" onchange="vexApplyPrintSettings()">
                    <option value="normal" selected>{{normalMarginLabel}}</option>
                    <option value="narrow">{{narrowMarginLabel}}</option>
                    <option value="wide">{{wideMarginLabel}}</option>
                  </select>
                </label>
                <label class="vex-print-checkbox">
                  <input id="vexPrintMetadata" type="checkbox" checked onchange="vexApplyPrintSettings()">
                  <span>{{headerFooterLabel}}</span>
                </label>
                <button type="button" onclick="vexPrint()">{{printLabel}}</button>
                <button type="button" onclick="vexClose()">{{closeLabel}}</button>
              </div>
            """;
    }

    private string BuildPrintPreviewMetadata(DocumentSnapshot document)
    {
        var title = WebUtility.HtmlEncode(ResolvePrintTitle(document));
        var footer = WebUtility.HtmlEncode(ResolvePrintFooter(document));
        return $$"""
              <div class="vex-print-page-header">{{title}}</div>
              <div class="vex-print-page-footer">{{footer}}</div>
            """;
    }

    private string ResolvePrintTitle(DocumentSnapshot document)
    {
        // 首标题改走库端提取（含退化扫描），遗留的 MarkdownHeadingScanner 已删除。
        return CodeWF.Avalonia.Markdown.Shared.Rendering.MarkdownOutlineExtractor
                   .ExtractFromText(document.Markdown, _preferences.SyntaxOptions.CreatePipeline())
                   .FirstOrDefault()?.Title
               ?? Path.GetFileNameWithoutExtension(document.FileName)
               ?? document.FileName
               ?? _localizer.Get(VexL.DocumentDefaultHeading);
    }

    private string ResolvePrintFooter(DocumentSnapshot document)
    {
        if (!string.IsNullOrWhiteSpace(document.FilePath))
        {
            return document.FilePath;
        }

        return string.IsNullOrWhiteSpace(document.FileName)
            ? _localizer.Get(VexL.DocumentDefaultFileName)
            : document.FileName;
    }

    private static string BuildPrintPreviewStyles(MarkdownExportStyle style, string cssBodyFont)
    {
        return $$"""
                .vex-print-toolbar {
                  position: sticky;
                  top: 0;
                  z-index: 20;
                  box-sizing: border-box;
                  display: flex;
                  flex-wrap: wrap;
                  justify-content: center;
                  align-items: center;
                  gap: 10px;
                  padding: 10px 16px;
                  border-bottom: 1px solid {{style.BorderColor}};
                  background: {{style.PageBackgroundColor}};
                  backdrop-filter: blur(8px);
                }
                .vex-print-toolbar label {
                  display: flex;
                  align-items: center;
                  gap: 6px;
                  min-height: 32px;
                  color: {{style.BodyColor}};
                  font: 13px/1.2 {{cssBodyFont}};
                }
                .vex-print-toolbar select {
                  min-height: 32px;
                  border: 1px solid {{style.BorderColor}};
                  border-radius: 6px;
                  color: {{style.BodyColor}};
                  background: {{style.InlineCodeBackgroundColor}};
                  font: 13px/1.2 {{cssBodyFont}};
                }
                .vex-print-checkbox input {
                  width: 16px;
                  height: 16px;
                  margin: 0;
                  accent-color: {{style.LinkColor}};
                }
                .vex-print-toolbar button {
                  min-width: 88px;
                  min-height: 32px;
                  border: 1px solid {{style.BorderColor}};
                  border-radius: 6px;
                  color: {{style.BodyColor}};
                  background: {{style.InlineCodeBackgroundColor}};
                  font: 13px/1.2 {{cssBodyFont}};
                  cursor: pointer;
                }
                .vex-print-toolbar button:hover { background: {{style.TableHeaderBackgroundColor}}; }
                .vex-print-page-header,
                .vex-print-page-footer {
                  display: none;
                }
                @page { size: A4 portrait; margin: 16mm 18mm; }
                @media print {
                  .vex-print-toolbar { display: none !important; }
                  .vex-print-page-header,
                  .vex-print-page-footer {
                    display: block;
                    position: fixed;
                    left: 0;
                    right: 0;
                    z-index: 10;
                    color: {{style.MutedColor}};
                    background: {{style.PageBackgroundColor}};
                    font: 9pt/1.3 {{cssBodyFont}};
                  }
                  .vex-print-page-header {
                    top: 0;
                    padding-bottom: 4mm;
                    border-bottom: 1px solid {{style.BorderColor}};
                  }
                  .vex-print-page-footer {
                    bottom: 0;
                    padding-top: 4mm;
                    border-top: 1px solid {{style.BorderColor}};
                    white-space: nowrap;
                    overflow: hidden;
                    text-overflow: ellipsis;
                  }
                  body.vex-print-metadata-off .vex-print-page-header,
                  body.vex-print-metadata-off .vex-print-page-footer { display: none !important; }
                  html, body { background: {{style.PageBackgroundColor}}; }
                  body { -webkit-print-color-adjust: exact; print-color-adjust: exact; }
                  article {
                    max-width: none !important;
                    padding: 14mm 0 12mm !important;
                    color: {{style.BodyColor}} !important;
                    background: {{style.PageBackgroundColor}} !important;
                  }
                  body.vex-print-metadata-off article { padding: 0 !important; }
                  h1, h2, h3, h4, h5, h6 { break-after: avoid; page-break-after: avoid; }
                  pre, blockquote, figure, img, li { break-inside: avoid; page-break-inside: avoid; }
                  table, thead, tbody, tr { page-break-inside: avoid; }
                  table { page-break-inside: auto; }
                  thead { display: table-header-group; }
                  tr { break-inside: avoid; page-break-inside: avoid; }
                  a { color: {{style.LinkColor}}; text-decoration: underline; }
                }
            """;
    }

    private const string PrintPreviewScript = """
              <script>
                const vexPrintPapers = {
                  a4: "A4 portrait",
                  letter: "Letter portrait"
                };
                const vexPrintMargins = {
                  normal: "16mm 18mm",
                  narrow: "10mm 12mm",
                  wide: "24mm 26mm"
                };
                function vexApplyPrintSettings() {
                  const paper = document.getElementById("vexPrintPaper")?.value ?? "a4";
                  const margin = document.getElementById("vexPrintMargin")?.value ?? "normal";
                  const metadata = document.getElementById("vexPrintMetadata")?.checked ?? true;
                  let style = document.getElementById("vex-print-page-style");
                  if (!style) {
                    style = document.createElement("style");
                    style.id = "vex-print-page-style";
                    document.head.appendChild(style);
                  }

                  style.textContent = `@page { size: ${vexPrintPapers[paper] ?? vexPrintPapers.a4}; margin: ${vexPrintMargins[margin] ?? vexPrintMargins.normal}; }`;
                  document.body.classList.toggle("vex-print-metadata-off", !metadata);
                }
                function vexPrint() { window.print(); }
                function vexClose() { window.close(); }
                window.addEventListener("load", () => {
                  vexApplyPrintSettings();
                  window.setTimeout(vexPrint, 250);
                });
              </script>
    """;

    private async Task<IStorageFolder?> ResolveExportFolderAsync(Window owner, DocumentSnapshot document)
    {
        var folder = string.IsNullOrWhiteSpace(_preferences.ExportFolder)
            ? Path.GetDirectoryName(document.FilePath) : _preferences.ExportFolder;
        return !string.IsNullOrWhiteSpace(folder) && Path.IsPathFullyQualified(folder) && Directory.Exists(folder)
            ? await owner.StorageProvider.TryGetFolderFromPathAsync(folder) : null;
    }

    private string RenderMarkdownHtml(DocumentSnapshot document)
    {
        var pipeline = _preferences.SyntaxOptions.CreatePipeline();
        var parsed = Markdig.Markdown.Parse(document.Markdown ?? string.Empty, pipeline);
        EmbedLocalImages(parsed, document.FilePath);
        return Markdig.Markdown.ToHtml(parsed, pipeline);
    }

    private static void EmbedLocalImages(ContainerBlock container, string? documentPath)
    {
        foreach (var block in container)
        {
            if (block is LeafBlock { Inline: { } inline })
            {
                EmbedLocalImages(inline, documentPath);
            }

            if (block is ContainerBlock childContainer)
            {
                EmbedLocalImages(childContainer, documentPath);
            }
        }
    }

    private static void EmbedLocalImages(ContainerInline container, string? documentPath)
    {
        foreach (var inline in container)
        {
            if (inline is LinkInline { IsImage: true } image
                && TryCreateImageDataUri(image.Url, documentPath, out var dataUri))
            {
                image.Url = dataUri;
            }

            if (inline is ContainerInline childContainer)
            {
                EmbedLocalImages(childContainer, documentPath);
            }
        }
    }

    private static bool TryCreateImageDataUri(string? url, string? documentPath, out string dataUri)
    {
        dataUri = string.Empty;
        if (!TryResolveLocalImagePath(url, documentPath, out var path))
        {
            return false;
        }

        try
        {
            var bytes = File.ReadAllBytes(path);
            dataUri = $"data:{ResolveImageMediaType(path)};base64,{Convert.ToBase64String(bytes)}";
            return true;
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or ArgumentException or NotSupportedException or PathTooLongException)
        {
            return false;
        }
    }

    private static bool TryResolveLocalImagePath(string? url, string? documentPath, out string path)
    {
        path = string.Empty;
        if (string.IsNullOrWhiteSpace(url)
            || url.StartsWith("data:", StringComparison.OrdinalIgnoreCase))
        {
            return false;
        }

        if (Uri.TryCreate(url, UriKind.Absolute, out var uri))
        {
            if (!uri.IsFile)
            {
                return false;
            }

            path = uri.LocalPath;
            return File.Exists(path);
        }

        foreach (var candidate in EnumerateLocalImagePathCandidates(url))
        {
            if (Path.IsPathRooted(candidate))
            {
                path = candidate;
                if (File.Exists(path))
                {
                    return true;
                }
            }
        }

        var baseDirectory = string.IsNullOrWhiteSpace(documentPath) ? null : Path.GetDirectoryName(documentPath);
        if (string.IsNullOrWhiteSpace(baseDirectory))
        {
            return false;
        }

        foreach (var candidate in EnumerateLocalImagePathCandidates(url))
        {
            path = Path.GetFullPath(Path.Combine(baseDirectory, candidate));
            if (File.Exists(path))
            {
                return true;
            }
        }

        path = string.Empty;
        return false;
    }

    private static IEnumerable<string> EnumerateLocalImagePathCandidates(string url)
    {
        var normalized = url.Replace('/', Path.DirectorySeparatorChar);
        yield return normalized;

        var decoded = DecodeLocalImageUrl(normalized);
        if (!string.Equals(decoded, normalized, StringComparison.Ordinal))
        {
            yield return decoded;
        }
    }

    private static string DecodeLocalImageUrl(string url)
    {
        try
        {
            return Uri.UnescapeDataString(url);
        }
        catch (UriFormatException ex)
        {
            CodeWF.Toolkit.Logging.Logger.Debug($"[MarkdownExportService] {ex}");
            return url;
        }
    }

    private static string ResolveImageMediaType(string path)
    {
        return Path.GetExtension(path).ToLowerInvariant() switch
        {
            ".svg" => "image/svg+xml",
            ".gif" => "image/gif",
            ".png" => "image/png",
            ".jpg" or ".jpeg" => "image/jpeg",
            ".webp" => "image/webp",
            ".bmp" => "image/bmp",
            ".avif" => "image/avif",
            _ => "application/octet-stream"
        };
    }

    private static SocialCopyLayout ResolveSocialLayout(string? target)
    {
        return target?.Trim().ToLowerInvariant() switch
        {
            "wechat" or "weixin" => new("wechat", 760, 40, 28, 64),
            "zhihu" => new("zhihu", 740, 40, 28, 64),
            "juejin" => new("juejin", 820, 44, 32, 68),
            _ => new("document", 860, 48, 32, 72)
        };
    }

    private sealed record SocialCopyLayout(string TargetName, int MaxWidth, int PaddingTop, int PaddingX, int PaddingBottom);

    private enum HtmlDocumentMode
    {
        Export,
        PrintPreview
    }

    private IReadOnlyList<FilePickerFileType> CreateHtmlFileTypes()
    {
        return
        [
            new(_localizer.Get(VexL.FileTypeHtml))
            {
                Patterns = ["*.html", "*.htm"]
            },
            FilePickerFileTypes.All
        ];
    }

    private IReadOnlyList<FilePickerFileType> CreatePdfFileTypes()
    {
        return
        [
            new(_localizer.Get(VexL.FileTypePdf))
            {
                Patterns = ["*.pdf"]
            },
            FilePickerFileTypes.All
        ];
    }

    private IReadOnlyList<FilePickerFileType> CreatePngFileTypes()
    {
        return
        [
            new(_localizer.Get(VexL.FileTypePng))
            {
                Patterns = ["*.png"]
            },
            FilePickerFileTypes.All
        ];
    }

    private IReadOnlyList<FilePickerFileType> CreateWordFileTypes()
    {
        return
        [
            new(_localizer.Get(VexL.ExportWord))
            {
                Patterns = ["*.docx"]
            },
            FilePickerFileTypes.All
        ];
    }

    private static Window? GetMainWindow()
    {
        return Avalonia.Application.Current?.ApplicationLifetime is IClassicDesktopStyleApplicationLifetime desktop
            ? desktop.MainWindow
            : null;
    }
}
