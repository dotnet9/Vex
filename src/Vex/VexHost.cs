using System;
using System.IO;
using System.Linq;
using AwAUI.Themes.Fluent;
using AwAUI.UI;

namespace Vex;

public static class VexHost
{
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
        Vex.Core.Export.ExportService.CodeHighlighter = Vex.Services.CodeHighlightHtmlExporter.Highlight;
        _ = AwA.Arc.ArcHighlighting.PrewarmAsync(
            ["csharp", "javascript", "typescript", "json", "xml", "html", "css", "bash", "powershell", "yaml", "markdown", "python", "sql", "diff"]);
    }

    public static void EnableExportHighlighting()
    {
        AwA.Arc.ArcHighlighting.Enable();
        Vex.Core.Export.ExportService.CodeHighlighter = Vex.Services.CodeHighlightHtmlExporter.Highlight;
    }

    public static Vex.Export.MarkdownExportStyle? ResolveCliStyle(string? variant)
    {
        var catalogPath = Path.Combine(AppContext.BaseDirectory, "Styles", "typography-themes.json");
        if (!File.Exists(catalogPath)) return variant is null ? null : Vex.Export.MarkdownExportStyle.Resolve(variant, null);
        var typography = new Vex.Modules.Appearance.Services.TypographyService(catalogPath);
        var key = variant is null
            ? typography.Themes.FirstOrDefault()?.Key
            : typography.Themes.FirstOrDefault(item =>
                string.Equals(item.Key, variant, StringComparison.OrdinalIgnoreCase))?.Key;
        return key is null
            ? variant is null ? null : Vex.Export.MarkdownExportStyle.Resolve(variant, null)
            : typography.BuildPlatformExportStyle(key, "normal");
    }

    public static StreamMark.AwAUI.Rendering.MarkdownStyle? ResolveCliMarkdownStyle(string? variant)
    {
        var catalogPath = Path.Combine(AppContext.BaseDirectory, "Styles", "typography-themes.json");
        if (!File.Exists(catalogPath)) return null;
        var typography = new Vex.Modules.Appearance.Services.TypographyService(catalogPath);
        var key = variant is null
            ? typography.Themes.FirstOrDefault()?.Key
            : typography.Themes.FirstOrDefault(item =>
                string.Equals(item.Key, variant, StringComparison.OrdinalIgnoreCase))?.Key;
        if (key is null) return null;
        var (size, leading) = typography.ReadingMetrics(key, "normal");
        return typography.BuildMarkdownStyle(key, dark: false, size, leading);
    }

    public static void Configure(UIHost host)
    {
        host.UseFluentTheme();
        AwA.Arc.ArcTheme.Attach(host.Root);
        VexApplication.UiPost = action => host.Dispatcher!.Post(action);
    }
}
