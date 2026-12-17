using System.IO;
using Avalonia;
using Avalonia.Headless;
using CodeWF.Avalonia.Markdown;

namespace Vex.Cli;

internal static class CliExportCommands
{
    private static bool _headlessReady;

    /// <summary>PNG 导出依赖 Avalonia 视觉树，无 GUI 环境先初始化无头平台。</summary>
    private static void EnsureHeadless()
    {
        if (_headlessReady) return;
        AppBuilder.Configure<Application>()
            .UseSkia()
            .UseHeadless(new AvaloniaHeadlessPlatformOptions { UseHeadlessDrawing = false })
            .SetupWithoutStarting();
        _headlessReady = true;
    }

    public static int RunExport(string[] args)
    {
        var options = CliParser.ParseExport(args, out var error);
        if (options is null)
        {
            Console.Error.WriteLine("错误: " + error);
            return CliLauncher.UsageError;
        }
        if (!File.Exists(options.Input))
        {
            Console.Error.WriteLine($"错误: 文件不存在 {options.Input}");
            return CliLauncher.ExecutionFailure;
        }

        var kind = options.Format switch
        {
            "html" => ExportKind.Html,
            "pdf" => ExportKind.Pdf,
            "docx" => ExportKind.Word,
            "png" => ExportKind.Png,
            _ => ExportKind.Html,
        };
        if (kind == ExportKind.Png) EnsureHeadless();
        MarkdownDocumentExporter.ExportFile(options.Input, kind, options.Output);
        Console.Out.WriteLine($"已导出: {options.Output}");
        return CliLauncher.Success;
    }

    public static int RunWechat(string[] args)
    {
        var input = args.FirstOrDefault(arg => !arg.StartsWith('-'));
        if (string.IsNullOrEmpty(input))
        {
            Console.Error.WriteLine("用法: vex wechat <file.md> [-o 输出路径]");
            return CliLauncher.UsageError;
        }
        if (!File.Exists(input))
        {
            Console.Error.WriteLine($"错误: 文件不存在 {input}");
            return CliLauncher.ExecutionFailure;
        }
        var output = CliParser.FindOptionValue(args, "-o") ?? CliParser.FindOptionValue(args, "--output")
            ?? Path.ChangeExtension(input, ".wechat.html");
        var markdown = File.ReadAllText(input);
        if (!MarkdownSocialCopyProfiles.TryResolve("wechat", out var profile))
        {
            Console.Error.WriteLine("错误: 无法解析公众号排版配置。");
            return CliLauncher.ExecutionFailure;
        }
        var content = MarkdownSocialCopyRenderer.RenderMarkdown(
            markdown,
            profile,
            documentPath: Path.GetFullPath(input),
            fileName: Path.GetFileName(input));
        File.WriteAllText(output, content.Html);
        Console.Out.WriteLine($"已生成: {output}");
        return CliLauncher.Success;
    }
}
