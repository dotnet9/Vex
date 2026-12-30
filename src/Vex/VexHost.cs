using System;
using System.IO;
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

    public static void Configure(UIHost host)
    {
        host.UseFluentTheme();
        AwA.Arc.ArcTheme.Attach(host.Root);
        VexApplication.UiPost = action => host.Dispatcher!.Post(action);
    }
}
