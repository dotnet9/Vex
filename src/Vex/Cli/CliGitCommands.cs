using Vex.Git;

namespace Vex.Cli;

internal static class CliGitCommands
{
    private static string ChangeSymbol(GitChangeKind kind) => kind switch
    {
        GitChangeKind.Modified => "M",
        GitChangeKind.Added => "A",
        GitChangeKind.Deleted => "D",
        GitChangeKind.Renamed => "R",
        GitChangeKind.Untracked => "?",
        GitChangeKind.Conflicted => "!",
        _ => "?",
    };

    public static int Run(string[] args)
    {
        var sub = args.FirstOrDefault();
        if (sub is null or "-h" or "--help")
        {
            Console.Error.WriteLine("用法: vex git <status|log|diff|commit|push|pull|tag|branch> [参数]，vex help 查看详情");
            return CliLauncher.UsageError;
        }

        var rest = args.Skip(1).ToArray();
        return sub switch
        {
            "status" => Status(rest),
            "log" => Log(rest),
            "diff" => Diff(rest),
            "commit" => Commit(rest),
            "push" => Push(rest),
            "pull" => Pull(rest),
            "tag" => Tag(rest),
            "branch" => Branch(rest),
            _ => UnknownSubcommand(sub),
        };
    }

    private static int UnknownSubcommand(string sub)
    {
        Console.Error.WriteLine($"错误: 未知 git 子命令 {sub}，vex help 查看详情");
        return CliLauncher.UsageError;
    }

    private static GitService? ResolveService(string? hint)
    {
        var start = hint;
        if (File.Exists(start)) start = Path.GetDirectoryName(start);
        if (string.IsNullOrWhiteSpace(start) || !Directory.Exists(start)) start = Directory.GetCurrentDirectory();
        var root = GitService.FindRepositoryRoot(start);
        if (root is null)
        {
            Console.Error.WriteLine("错误: 未找到 Git 仓库（可在仓库目录内执行，或传入仓库内路径）。");
            return null;
        }
        return new GitService(root);
    }

    private static string? PositionalPath(string[] args) =>
        args.LastOrDefault(arg => !arg.StartsWith('-'));

    private static string? ResolveStoredPat(GitService service)
    {
        try
        {
            var host = service.RemoteCredentialHost();
            return host is null ? null : CredentialStoreFactory.Create().GetPat(host);
        }
        catch
        {
            return null;
        }
    }

    private static int Status(string[] args)
    {
        if (ResolveService(PositionalPath(args)) is not { } service) return CliLauncher.ExecutionFailure;
        var (branch, ahead, behind) = service.BranchState();
        Console.Out.WriteLine($"分支: {branch}");
        if (ahead is > 0 || behind is > 0)
        {
            Console.Out.WriteLine($"领先 {ahead ?? 0} 个提交，落后 {behind ?? 0} 个提交");
        }
        var remote = service.RemoteRawUrl();
        if (!string.IsNullOrEmpty(remote)) Console.Out.WriteLine($"远端: {remote}");
        var changes = service.Changes();
        if (changes.Count == 0)
        {
            Console.Out.WriteLine("工作区干净，没有变更。");
        }
        else
        {
            Console.Out.WriteLine($"变更 ({changes.Count}):");
            foreach (var change in changes)
            {
                var statistic = change.LinesAdded >= 0 || change.LinesDeleted >= 0
                    ? $" (+{Math.Max(0, change.LinesAdded)}/-{Math.Max(0, change.LinesDeleted)})"
                    : string.Empty;
                Console.Out.WriteLine($"  {ChangeSymbol(change.Kind)}  {change.Path}{statistic}");
            }
        }
        return CliLauncher.Success;
    }

    private static int Log(string[] args)
    {
        var count = 10;
        var index = Array.FindIndex(args, arg => arg is "-n" or "--max-count");
        if (index >= 0 && index + 1 < args.Length && int.TryParse(args[index + 1], out var parsed))
        {
            count = Math.Clamp(parsed, 1, 1000);
        }
        if (ResolveService(PositionalPath(args)) is not { } service) return CliLauncher.ExecutionFailure;
        if (!service.HasCommits())
        {
            Console.Out.WriteLine("仓库还没有提交。");
            return CliLauncher.Success;
        }
        foreach (var commit in service.History(count))
        {
            var subject = commit.Message.Split('\n')[0];
            Console.Out.WriteLine($"{commit.Sha[..7]}  {commit.When:yyyy-MM-dd HH:mm}  {commit.Author}  {subject}");
        }
        return CliLauncher.Success;
    }

    private static int Diff(string[] args)
    {
        if (ResolveService(PositionalPath(args)) is not { } service) return CliLauncher.ExecutionFailure;
        var explicitPath = PositionalPath(args);
        var paths = explicitPath is not null
            ? [explicitPath]
            : service.Changes().Select(change => change.Path).ToList();
        var printed = false;
        foreach (var path in paths)
        {
            if (service.TextDiff(path) is not { } diff) continue;
            if (printed) Console.Out.WriteLine();
            Console.Out.WriteLine($"--- {diff.OldPath}");
            foreach (var hunk in diff.Hunks)
            {
                Console.Out.WriteLine(hunk.Header);
                foreach (var line in hunk.Lines)
                {
                    Console.Out.WriteLine($"{line.Kind} {line.Text}");
                }
            }
            printed = true;
        }
        if (!printed) Console.Out.WriteLine("没有可显示的改动。");
        return CliLauncher.Success;
    }

    private static int Commit(string[] args)
    {
        var options = CliParser.ParseCommit(args, out var error);
        if (options is null)
        {
            Console.Error.WriteLine("错误: " + error);
            return CliLauncher.UsageError;
        }
        if (ResolveService(null) is not { } service) return CliLauncher.ExecutionFailure;
        var paths = options.Paths.Count > 0
            ? options.Paths
            : service.Changes().Select(change => change.Path).ToList();
        if (paths.Count == 0)
        {
            Console.Out.WriteLine("没有可提交的变更。");
            return CliLauncher.Success;
        }
        var commit = service.CommitPaths(paths, options.Message);
        Console.Out.WriteLine($"已提交 {commit.Sha[..7]}: {options.Message.Split('\n')[0]}");
        return CliLauncher.Success;
    }

    private static int Push(string[] args)
    {
        var tag = CliParser.FindOptionValue(args, "--tag");
        if (ResolveService(null) is not { } service) return CliLauncher.ExecutionFailure;
        var pat = ResolveStoredPat(service);
        service.Push(pat ?? string.Empty, tag: tag);
        Console.Out.WriteLine(tag is null ? "已推送分支。" : $"已推送标签 {tag}。");
        return CliLauncher.Success;
    }

    private static int Pull(string[] args)
    {
        if (ResolveService(null) is not { } service) return CliLauncher.ExecutionFailure;
        var pat = ResolveStoredPat(service);
        var count = service.PullFastForward(pat ?? string.Empty);
        Console.Out.WriteLine(count > 0 ? $"已拉取 {count} 个提交并快进合并。" : "已是最新，无需拉取。");
        return CliLauncher.Success;
    }

    private static int Tag(string[] args)
    {
        var positional = args.Where(arg => !arg.StartsWith('-')).ToArray();
        if (positional.Length == 0)
        {
            Console.Error.WriteLine("用法: vex git tag <名称> [--push]");
            return CliLauncher.UsageError;
        }
        if (ResolveService(null) is not { } service) return CliLauncher.ExecutionFailure;
        service.CreateTag(positional[0]);
        Console.Out.WriteLine($"已创建标签 {positional[0]}。");
        if (CliParser.HasFlag(args, "--push"))
        {
            var pat = ResolveStoredPat(service);
            service.Push(pat ?? string.Empty, tag: positional[0]);
            Console.Out.WriteLine($"已推送标签 {positional[0]}。");
        }
        return CliLauncher.Success;
    }

    private static int Branch(string[] args)
    {
        var positional = args.Where(arg => !arg.StartsWith('-')).ToArray();
        if (ResolveService(null) is not { } service) return CliLauncher.ExecutionFailure;
        if (positional.Length == 0)
        {
            foreach (var branch in service.LocalBranches())
            {
                Console.Out.WriteLine($"{(branch.IsCurrent ? "* " : "  ")}{branch.Name}");
            }
            return CliLauncher.Success;
        }
        service.CreateBranch(positional[0]);
        Console.Out.WriteLine($"已创建分支 {positional[0]}。");
        return CliLauncher.Success;
    }
}
