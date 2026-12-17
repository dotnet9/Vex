using System.Reflection;

namespace Vex.Cli;

public static class CliLauncher
{
    public const int Success = 0;
    public const int UsageError = 1;
    public const int ExecutionFailure = 2;

    private static readonly HashSet<string> Commands = new(StringComparer.Ordinal)
    { "help", "--help", "-h", "version", "--version", "git", "export", "wechat", "new" };

    public static int ExitCode { get; private set; }

    /// <summary>首词命中已知命令才进入 CLI 模式；其余（如双击文件路径）落回 GUI 启动。</summary>
    public static bool IsCliCommand(string[] args) =>
        args.Length > 0 && !string.IsNullOrEmpty(args[0]) && Commands.Contains(args[0]);

    public static bool TryHandle(string[] args)
    {
        if (!IsCliCommand(args)) return false;
        CliConsole.Attach();
        try
        {
            ExitCode = Dispatch(args);
        }
        catch (Exception exception)
        {
            Console.Error.WriteLine("错误: " + exception.Message);
            ExitCode = ExecutionFailure;
        }
        return true;
    }

    private static int Dispatch(string[] args) => args[0] switch
    {
        "git" => CliGitCommands.Run(args.Skip(1).ToArray()),
        "export" => CliExportCommands.RunExport(args.Skip(1).ToArray()),
        "wechat" => CliExportCommands.RunWechat(args.Skip(1).ToArray()),
        "new" => CliDocumentCommands.RunNew(args.Skip(1).ToArray()),
        "version" or "--version" => PrintVersion(),
        _ => PrintHelp(),
    };

    private static int PrintHelp()
    {
        Console.Out.WriteLine(HelpText());
        return Success;
    }

    public static string HelpText() =>
        """
        Vex 命令行工具

        用法:
          vex <命令> [参数]

        命令:
          help                     显示本帮助
          version                  显示版本号
          git status [路径]         显示分支、领先/落后与变更列表
          git log [-n 数量] [路径]  显示提交历史（默认 10 条）
          git diff [路径]           显示工作区改动补丁
          git commit -m <说明> [路径...]
                                   提交指定路径（缺省为全部变更）
          git push [--tag <名称>]   推送分支或标签
          git pull                 拉取并快进合并
          git tag <名称> [--push]   创建标签
          git branch [名称]         列出分支；带名称时创建分支
          export <file.md> [-f html|pdf|docx|png] [-o 输出路径]
                                   导出 Markdown 为其它格式
          wechat <file.md> [-o 输出路径]
                                   生成公众号排版 HTML 文件
          new <file.md>            新建空白文档
          open <file>              在 Vex 窗口中打开文件（无运行实例时启动）

        说明:
          git 命令的“路径”可以是仓库内任意目录，缺省为当前目录。
          export 支持 html/pdf/docx 直接导出，png 需初始化无头渲染。
        """;

    public static string VersionText()
    {
        var version = typeof(CliLauncher).Assembly.GetName().Version;
        return "Vex " + (version?.ToString() ?? "unknown");
    }

    private static int PrintVersion()
    {
        Console.Out.WriteLine(VersionText());
        return Success;
    }
}
