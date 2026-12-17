using System.IO;

namespace Vex.Cli;

public sealed record CliExportOptions(string Input, string Format, string Output);

public sealed record CliCommitOptions(string Message, IReadOnlyList<string> Paths);

/// <summary>CLI 参数解析的纯逻辑，便于单测；执行入口见 CliLauncher。</summary>
public static class CliParser
{
    public static string? NormalizeFormat(string? format) => format?.Trim().TrimStart('.').ToLowerInvariant() switch
    {
        "html" or "htm" => "html",
        "pdf" => "pdf",
        "docx" or "word" => "docx",
        "png" => "png",
        _ => null,
    };

    public static CliExportOptions? ParseExport(IReadOnlyList<string> args, out string? error)
    {
        error = null;
        string? input = null;
        string? format = null;
        string? output = null;
        for (var i = 0; i < args.Count; i++)
        {
            var arg = args[i];
            switch (arg)
            {
                case "-f" or "--format" when i + 1 < args.Count:
                    format = args[++i];
                    break;
                case "-o" or "--output" when i + 1 < args.Count:
                    output = args[++i];
                    break;
                default:
                    if (arg.StartsWith('-'))
                    {
                        error = $"未知选项 {arg}";
                        return null;
                    }
                    if (input is not null)
                    {
                        error = "只能指定一个输入文件";
                        return null;
                    }
                    input = arg;
                    break;
            }
        }

        if (string.IsNullOrEmpty(input))
        {
            error = "缺少输入文件，用法: vex export <file.md> [-f html|pdf|docx|png] [-o 输出路径]";
            return null;
        }

        var normalized = NormalizeFormat(format)
            ?? (output is not null ? NormalizeFormat(Path.GetExtension(output)) : null)
            ?? "html";
        if (normalized is null)
        {
            error = $"不支持的格式 {format}";
            return null;
        }

        output ??= Path.ChangeExtension(input, "." + normalized);
        return new CliExportOptions(input, normalized, output);
    }

    public static CliCommitOptions? ParseCommit(IReadOnlyList<string> args, out string? error)
    {
        error = null;
        string? message = null;
        var paths = new List<string>();
        for (var i = 0; i < args.Count; i++)
        {
            var arg = args[i];
            if (arg is "-m" or "--message")
            {
                if (i + 1 >= args.Count)
                {
                    error = "-m 需要提交说明";
                    return null;
                }
                message = args[++i];
            }
            else if (arg.StartsWith('-'))
            {
                error = $"未知选项 {arg}";
                return null;
            }
            else
            {
                paths.Add(arg);
            }
        }

        if (string.IsNullOrWhiteSpace(message))
        {
            error = "缺少提交说明，用法: vex git commit -m <说明> [路径...]";
            return null;
        }

        return new CliCommitOptions(message, paths);
    }

    public static string? FindOptionValue(IReadOnlyList<string> args, string option)
    {
        for (var i = 0; i < args.Count; i++)
        {
            if (string.Equals(args[i], option, StringComparison.Ordinal) && i + 1 < args.Count)
            {
                return args[i + 1];
            }
        }
        return null;
    }

    public static bool HasFlag(IReadOnlyList<string> args, string flag) =>
        args.Any(arg => string.Equals(arg, flag, StringComparison.Ordinal));
}
