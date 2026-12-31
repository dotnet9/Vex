using System;
using System.IO;
using System.Linq;
using System.Threading.Tasks;
using AwAUI;
using AwAUI.Graphics;
using AwAUI.Themes.Fluent;
using AwAUI.UI;
using StreamMark.AwAUI.Extensions;

namespace Vex;

public static class VexHost
{
    private const string DefaultTypographyTheme = "Simple";

    private static readonly string[] HighlightLanguages =
    [
        "csharp", "javascript", "typescript", "json", "xml", "html", "css",
        "bash", "powershell", "yaml", "markdown", "python", "sql", "diff",
    ];

    private static Task? _highlightPrewarm;

    public static void InitializeLogging()
    {
        System.Text.Encoding.RegisterProvider(System.Text.CodePagesEncodingProvider.Instance);
        Vex.Core.Services.CrashLog.Install();
        CodeWF.Toolkit.Logging.Logger.Initialize(new CodeWF.Toolkit.Logging.LoggerOptions
        {
            MinimumLevel = Microsoft.Extensions.Logging.LogLevel.Information,
            EnableConsole = false,
            File = new CodeWF.Toolkit.Logging.FileLogOptions
            {
                DirectoryPath = Path.Combine(
                    Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "Vex", "logs"),
                RetentionDays = 30,
                MaxFileSizeBytes = 100L * 1024 * 1024,
                FileNameTemplate = "{Date}.log",
            },
        });
    }

    public static void PrepareFramework()
    {
        AwA.Arc.ArcTheme.Register();
        AwA.Arc.ArcHighlighting.Enable();
        InstallExportHooks();
        StartHighlightPrewarm();
    }

    public static void EnableExportHighlighting()
    {
        AwA.Arc.ArcHighlighting.Enable();
        InstallExportHooks();
        StartHighlightPrewarm();
        try
        {
            _highlightPrewarm?.Wait(TimeSpan.FromSeconds(10));
        }
        catch (Exception error)
        {
            CodeWF.Toolkit.Logging.Logger.Warn($"[VexHost] highlight prewarm: {error.Message}", error);
        }
    }

    private static void InstallExportHooks()
    {
        Vex.Core.Export.ExportService.CodeHighlighter = Vex.Services.CodeHighlightHtmlExporter.Highlight;
        Vex.Core.Export.ExportService.MermaidSvgResolver = ResolveMermaidSvg;
        Vex.Export.MarkdownDocumentExporter.DiagramPlugins = ResolveDiagramPlugins;
        Vex.Export.MarkdownDocumentExporter.MermaidImageProvider = Vex.Services.SocialImageRaster.MermaidToPng;
    }

    private static void StartHighlightPrewarm()
    {
        _highlightPrewarm ??= AwA.Arc.ArcHighlighting.PrewarmAsync(HighlightLanguages);
    }

    public static Vex.Export.MarkdownExportStyle? ResolveCliStyle(string? variant)
    {
        var catalogPath = Path.Combine(AppContext.BaseDirectory, "Styles", "typography-themes.json");
        if (!File.Exists(catalogPath)) return variant is null ? null : Vex.Export.MarkdownExportStyle.Resolve(variant, null);
        var typography = new Vex.Modules.Appearance.Services.TypographyService(catalogPath);
        var key = ResolveThemeKey(typography, variant);
        return key is null
            ? variant is null ? null : Vex.Export.MarkdownExportStyle.Resolve(variant, null)
            : typography.BuildPlatformExportStyle(key, "normal");
    }

    public static string? ResolveExportCss(string? variant, bool dark)
    {
        var catalogPath = Path.Combine(AppContext.BaseDirectory, "Styles", "typography-themes.json");
        if (!File.Exists(catalogPath)) return null;
        var typography = new Vex.Modules.Appearance.Services.TypographyService(catalogPath);
        var key = ResolveThemeKey(typography, variant);
        return key is null ? null : typography.BuildExportCss(key, dark);
    }

    public static StreamMark.AwAUI.Rendering.MarkdownStyle? ResolveCliMarkdownStyle(string? variant)
    {
        var catalogPath = Path.Combine(AppContext.BaseDirectory, "Styles", "typography-themes.json");
        if (!File.Exists(catalogPath)) return null;
        var typography = new Vex.Modules.Appearance.Services.TypographyService(catalogPath);
        var key = ResolveThemeKey(typography, variant);
        if (key is null) return null;
        var (size, leading) = typography.ReadingMetrics(key, "normal");
        return typography.BuildMarkdownStyle(key, dark: false, size, leading);
    }

    private static string? ResolveThemeKey(Vex.Modules.Appearance.Services.TypographyService typography, string? variant)
    {
        if (variant is not null)
        {
            var found = typography.Themes.FirstOrDefault(item =>
                string.Equals(item.Key, variant, StringComparison.OrdinalIgnoreCase))?.Key;
            if (found is not null) return found;
        }
        return typography.Find(DefaultTypographyTheme)?.Key
            ?? typography.Themes.FirstOrDefault()?.Key;
    }

    private static string? ResolveMermaidSvg(string code)
    {
        try
        {
            var context = new DiagramRenderContext(false,
                Color.Parse("#27272A"), Color.Parse("#FFFFFF"), Color.Parse("#24766B"), null, 14);
            using var result = Vex.Modules.Workspace.Services.VexMermaidDiagramRenderer.Shared.Render(code, context);
            return Vex.Modules.Workspace.Services.VexMermaidDiagramRenderer.ExtractSvg(result);
        }
        catch (Exception error)
        {
            CodeWF.Toolkit.Logging.Logger.Warn($"[VexHost] mermaid svg: {error.Message}", error);
            return null;
        }
    }

    private static StreamMark.AwAUI.Plugins.IMarkdownPlugin[] ResolveDiagramPlugins() =>
        [new Vex.Modules.Workspace.Services.VexMermaidPlugin(Vex.Modules.Workspace.Services.VexMermaidDiagramRenderer.Shared, null, showActions: false)];

    public static void Configure(UIHost host)
    {
        host.UseFluentTheme();
        AwA.Arc.ArcTheme.Attach(host.Root);
        VexApplication.UiPost = action => host.Dispatcher!.Post(action);
    }
}
