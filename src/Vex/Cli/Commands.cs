using System;
using System.IO;
using Vex.Core.Export;
using Vex.Core.Paste;
using Vex.Export;

namespace Vex.Cli;

public static class Commands
{
    private const string Usage = """
        vex --help | --version
        vex git [-C <repo>] status | log [1..500] | diff <path>
        vex git [-C <repo>] commit -m <message> (--all | -- <path>...)
        vex git [-C <repo>] push [branch] | pull | branch [<name>]
        vex git [-C <repo>] tag <name> | push-tag <name>
        vex convert <input.md|.markdown|.mdown|.txt> <output.html|.docx|.png|.pdf> [--force]
        vex convert <input.html|.htm> <output.md|.markdown> [--force]
        vex wechat <input.md> <output.html>
        vex open <path> | new
        """;

    public static int Run(string[] args)
    {
        try
        {
            if (args is [] or ["help" or "--help" or "-h"] or ["git" or "convert", "--help" or "-h"])
            {
                Console.WriteLine(Usage);
                return 0;
            }
            if (args is ["--version"])
            {
                Console.WriteLine(typeof(Commands).Assembly.GetName().Version);
                return 0;
            }
            if (args is ["--git-run", ..]) return GitCli.Run(args);
            if (args is ["git", .. var git]) return RunGit(git);
            if (args is ["convert", _, _] or ["convert", _, _, "--force"])
                return ConvertFile(args[1], args[2], args.Length == 4);
            if (args is ["wechat", _, _]) return ExportWechat(args[1], args[2]);
            return Invalid();
        }
        catch (Exception error)
        {
            CodeWF.Toolkit.Logging.Logger.Warn($"[CLI] {error}", error);
            Console.Error.WriteLine("VEX-ERROR " + error.Message);
            return 1;
        }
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

    private static int ExportWechat(string input, string output)
    {
        input = Path.GetFullPath(input);
        output = Path.GetFullPath(output);
        if (!File.Exists(input)) throw new FileNotFoundException(null, input);
        if (Path.GetExtension(output).ToLowerInvariant() is not ".html" and not ".htm") return Invalid();
        var directory = Path.GetDirectoryName(output)!;
        Directory.CreateDirectory(directory);
        var html = PlatformCopyService.BuildHtml(File.ReadAllText(input), SocialCopyProfiles.Wechat);
        File.WriteAllText(output, html, new System.Text.UTF8Encoding(false));
        Console.WriteLine("VEX-OUTPUT " + output);
        return 0;
    }

    private static int ConvertFile(string input, string output, bool overwrite)
    {
        input = Path.GetFullPath(input);
        output = Path.GetFullPath(output);
        var from = Path.GetExtension(input).ToLowerInvariant();
        var to = Path.GetExtension(output).ToLowerInvariant();
        if ((from, to) is not ((".md" or ".markdown" or ".mdown" or ".txt", ".html" or ".htm" or ".png" or ".docx" or ".pdf") or
            (".html" or ".htm", ".md" or ".markdown"))) return Invalid();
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
                case ".md":
                case ".markdown":
                    File.WriteAllText(temp, new HtmlPasteConverter().Convert(File.ReadAllText(input)));
                    break;
                default:
                    var document = new MarkdownExportDocument(File.ReadAllText(input), input);
                    ExportService.ExportAsync(document, to[1..], temp).GetAwaiter().GetResult();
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
