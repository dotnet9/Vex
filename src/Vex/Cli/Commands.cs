using System;
using System.IO;
using System.Linq;
using Vex.Core.Export;
using Vex.Core.Paste;
using Vex.Export;

namespace Vex.Cli;

public static class Commands
{
    private const string Usage = """
        vex --help | version | --version
        vex git [-C <repo>] status | log [-n] [1..500] | diff [path]
        vex git [-C <repo>] commit -m <message> (--all | -- <path>...)
        vex git [-C <repo>] push [branch] | pull | branch [<name>]
        vex git [-C <repo>] tag <name> | push-tag <name> | push --tag <name>
        vex convert <input.md|.markdown|.mdown|.txt> <output.html|.docx|.png|.pdf|.pptx|.epub> [--force]
        vex convert <input.html|.htm> <output.md|.markdown> [--force]
        vex export <input.md> [-f html|pdf|docx|png|pptx|epub] [-o path] [--pptx-mode image|text] [--theme <typography-key>] [--force]
        vex wechat <input.md> [output.html | -o output.html] [--target wechat|zhihu|juejin] [--theme <typography-key>]
        vex open <path> | new [file.md]
        """;

    public static int Run(string[] args)
    {
        try
        {
            if (args is [] or ["help" or "--help" or "-h"] or ["git" or "convert" or "export" or "wechat" or "open" or "new", "--help" or "-h"])
            {
                Console.WriteLine(Usage);
                return 0;
            }
            if (args is ["--version" or "version"])
            {
                Console.WriteLine(typeof(Commands).Assembly.GetName().Version);
                return 0;
            }
            if (args is ["--git-run", ..]) return GitCli.Run(args);
            if (args is ["git", .. var git]) return RunGit(git);
            if (args is ["convert", _, _] or ["convert", _, _, "--force"])
            {
                Vex.Core.Export.CliExportHooks.EnableHighlighting?.Invoke();
                var to = Path.GetExtension(args[2]).TrimStart('.').ToLowerInvariant();
                var css = to is "html" or "htm" ? Vex.Core.Export.CliExportHooks.ExportCss?.Invoke(null, false) : null;
                var style = Vex.Core.Export.CliExportHooks.ResolveStyle?.Invoke(null);
                var markdownStyle = Vex.Core.Export.CliExportHooks.ResolveMarkdownStyle?.Invoke(null);
                return ConvertFile(args[1], args[2], args.Length == 4, style: style, markdownStyle: markdownStyle, css: css);
            }
            if (args is ["export", var input, .. var options]) return ExportWithHighlighting(input, options, Export);
            if (args is ["wechat", var article, .. var wechatOptions]) return ExportWithHighlighting(article, wechatOptions, ExportWechat);
            if (args is ["new", var name])
            {
                if (Path.GetExtension(name).ToLowerInvariant() is not (".md" or ".markdown" or ".mdown" or ".txt")) return Invalid();
                var path = Path.GetFullPath(name);
                Directory.CreateDirectory(Path.GetDirectoryName(path)!);
                using var created = File.Open(path, FileMode.CreateNew, FileAccess.Write);
                Console.WriteLine("VEX-OUTPUT " + path);
                return 0;
            }
            if (args is ["open", _] or ["new"]) return Launch(args);
            return Invalid();
        }
        catch (Exception error)
        {
            CodeWF.Toolkit.Logging.Logger.Warn($"[CLI] {error}", error);
            Console.Error.WriteLine("VEX-ERROR " + error.Message);
            return 1;
        }
    }

    private static int Launch(string[] args)
    {
        var target = args.Length == 1 ? Vex.Core.Services.SingleInstance.NewDocumentArgument : Path.GetFullPath(args[1]);
        if (args.Length > 1 && !File.Exists(target)) throw new FileNotFoundException(null, target);
        var command = args.Length == 1
            ? new Vex.Core.Services.ForwardCommand(Vex.Core.Services.ForwardVerb.NewDocument, target)
            : new Vex.Core.Services.ForwardCommand(Vex.Core.Services.ForwardVerb.Open, target);
        if (Vex.Core.Services.SingleInstance.TryForward([command])) return 0;
        var desktop = Path.GetFullPath(Path.Combine(AppContext.BaseDirectory, "..", OperatingSystem.IsWindows() ? "Vex.exe" : "Vex"));
        if (!File.Exists(desktop)) throw new FileNotFoundException(null, desktop);
        var start = new System.Diagnostics.ProcessStartInfo(desktop) { UseShellExecute = false };
        start.ArgumentList.Add(args[0]);
        if (args.Length > 1) start.ArgumentList.Add(target);
        using var app = System.Diagnostics.Process.Start(start);
        return app is null ? 1 : 0;
    }

    private static int Export(string input, string[] options)
    {
        string? format = null, output = null, pptxMode = null, theme = null;
        var overwrite = false;
        for (var i = 0; i < options.Length; i++)
        {
            var option = options[i];
            if (option == "--force" && !overwrite)
            {
                overwrite = true;
                continue;
            }
            if (i + 1 >= options.Length || options[i + 1].StartsWith('-') || string.IsNullOrWhiteSpace(options[i + 1])) return Invalid();
            var value = options[++i];
            if (option is "-f" or "--format" && format is null) format = value.ToLowerInvariant();
            else if (option is "-o" or "--output" && output is null) output = value;
            else if (option is "--pptx-mode" && pptxMode is null) pptxMode = value.ToLowerInvariant();
            else if (option is "--theme" && theme is null) theme = value.Trim();
            else return Invalid();
        }
        format ??= output is null ? "html" : Path.GetExtension(output).TrimStart('.').ToLowerInvariant();
        if (format is not ("html" or "pdf" or "docx" or "png" or "pptx" or "epub")) return Invalid();
        if (pptxMode is not null && pptxMode is not ("image" or "text")) return Invalid();
        output ??= Path.ChangeExtension(input, format);
        if (!string.Equals("." + format, Path.GetExtension(output), StringComparison.OrdinalIgnoreCase)) return Invalid();
        var style = Vex.Core.Export.CliExportHooks.ResolveStyle?.Invoke(theme);
        var markdownStyle = Vex.Core.Export.CliExportHooks.ResolveMarkdownStyle?.Invoke(theme);
        var css = format is "html" or "htm" ? Vex.Core.Export.CliExportHooks.ExportCss?.Invoke(theme, false) : null;
        return ConvertFile(input, output, overwrite, pptxMode == "text" ? Vex.Export.PptxExportMode.Text : Vex.Export.PptxExportMode.Image, style, markdownStyle, css);
    }

    private static int Invalid()
    {
        Console.Error.WriteLine(Usage);
        return 2;
    }

    private static int RunGit(string[] args)
    {
        var root = Environment.CurrentDirectory;
        if (args is ["-C", var path, .. var rest])
        {
            root = Path.GetFullPath(path);
            args = rest;
        }
        if (args is ["log", "-n", var countValue]) args = ["log", countValue];
        if (args is ["diff"]) return GitCli.Run(["--git-run", root, "diff"]);
        if (args is ["push", "--tag", var tag]) args = ["push-tag", tag];
        if (args is ["commit", "-m", var message, "--", _, ..])
            return GitCli.Run(["--git-run", root, "commit", message], args[4..]);
        if (args is ["commit", "-m", var title, "--all"])
            return GitCli.Run(["--git-run", root, "commit", title]);
        if (args is ["log", var count] && (!int.TryParse(count, out var n) || n is < 1 or > 500))
            return Invalid();
        if (args is ["status" or "log" or "push" or "pull" or "branch"] or ["log" or "diff" or "push" or "tag" or "push-tag" or "branch", _])
            return GitCli.Run(["--git-run", root, .. args]);
        return Invalid();
    }

    private static int ExportWithHighlighting(string input, string[] options, Func<string, string[], int> exporter)
    {
        Vex.Core.Export.CliExportHooks.EnableHighlighting?.Invoke();
        return exporter(input, options);
    }

    private static int ExportWechat(string input, string[] options)
    {
        string? output = null;
        string? target = null;
        string? theme = null;
        for (var i = 0; i < options.Length; i++)
        {
            var option = options[i];
            if (option is "--target" or "--theme")
            {
                if (i + 1 >= options.Length || options[i + 1].StartsWith('-')) return Invalid();
                if (option == "--target" ? target is not null : theme is not null) return Invalid();
                if (option == "--target") target = options[++i].Trim().ToLowerInvariant();
                else theme = options[++i].Trim();
                continue;
            }
            if (option is "-o" or "--output")
            {
                if (i + 1 >= options.Length || output is not null) return Invalid();
                output = options[++i];
                continue;
            }
            if (output is null && !option.StartsWith('-'))
            {
                output = option;
                continue;
            }
            return Invalid();
        }
        if (target is not null && !SocialCopyProfiles.TryResolve(target, out _)) return Invalid();
        output ??= Path.ChangeExtension(input, "wechat.html");
        input = Path.GetFullPath(input);
        output = Path.GetFullPath(output);
        if (!File.Exists(input)) throw new FileNotFoundException(null, input);
        if (Path.GetExtension(output).ToLowerInvariant() is not ".html" and not ".htm") return Invalid();
        var directory = Path.GetDirectoryName(output)!;
        Directory.CreateDirectory(directory);
        var profile = SocialCopyProfiles.Resolve(target);
        var style = ResolveCliExportStyle(theme);
        var html = PlatformCopyService.BuildHtml(File.ReadAllText(input), profile, style: style);
        File.WriteAllText(output, html, new System.Text.UTF8Encoding(false));
        Console.WriteLine("VEX-OUTPUT " + output);
        return 0;
    }

    private static MarkdownExportStyle? ResolveCliExportStyle(string? variant) =>
        Vex.Core.Export.CliExportHooks.ResolveStyle?.Invoke(variant)
            ?? (variant is null ? null : MarkdownExportStyle.Resolve(variant, null));

    private static int ConvertFile(string input, string output, bool overwrite,
        Vex.Export.PptxExportMode pptxMode = Vex.Export.PptxExportMode.Image,
        MarkdownExportStyle? style = null,
        object? markdownStyle = null,
        string? css = null)
    {
        input = Path.GetFullPath(input);
        output = Path.GetFullPath(output);
        var from = Path.GetExtension(input).ToLowerInvariant();
        var to = Path.GetExtension(output).ToLowerInvariant();
        if ((from, to) is not ((".md" or ".markdown" or ".mdown" or ".txt", ".html" or ".htm" or ".png" or ".docx" or ".pdf" or ".pptx" or ".epub") or
            (".html" or ".htm", ".md" or ".markdown") or
            (".docx", ".md" or ".markdown"))) return Invalid();
        if (!File.Exists(input)) throw new FileNotFoundException(null, input);
        if (File.Exists(output) && !overwrite)
        {
            Console.Error.WriteLine("VEX-EXISTS " + output + " (--force)");
            return 1;
        }
        var directory = Path.GetDirectoryName(output)!;
        Directory.CreateDirectory(directory);
        var temp = Path.Combine(directory, "." + Guid.NewGuid().ToString("N") + to);
        try
        {
            switch (to)
            {
                case ".md" or ".markdown" when from is ".docx":
                    {
                        var preview = Vex.Core.Import.ImportService.Analyze(input);
                        var imagePaths = new System.Collections.Generic.Dictionary<int, string>();
                        foreach (var image in preview.Images)
                        {
                            var assetsDirectory = Path.Combine(directory, "assets");
                            Directory.CreateDirectory(assetsDirectory);
                            var assetPath = Path.Combine(assetsDirectory, image.FileName);
                            File.WriteAllBytes(assetPath, image.Bytes);
                            imagePaths[image.Index] = "assets/" + image.FileName;
                        }
                        File.WriteAllText(temp, Vex.Core.Import.ImportService.MergeImages(preview.Markdown, imagePaths), new System.Text.UTF8Encoding(false));
                        break;
                    }
                case ".md":
                case ".markdown":
                    File.WriteAllText(temp, new HtmlPasteConverter().Convert(File.ReadAllText(input)));
                    break;
                default:
                    var document = new MarkdownExportDocument(File.ReadAllText(input), input, Path.GetFileName(input));
                    ExportService.ExportAsync(document, to[1..], temp, css: css, style: style, watermark: null, pptxMode: pptxMode,
                        markdownStyle: markdownStyle).GetAwaiter().GetResult();
                    break;
            }
            File.Move(temp, output, overwrite);
            Console.WriteLine("VEX-OUTPUT " + output);
            return 0;
        }
        finally
        {
            if (File.Exists(temp)) File.Delete(temp);
        }
    }
}
