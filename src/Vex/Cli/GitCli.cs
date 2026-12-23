using System;
using System.Globalization;
using System.IO;
using System.Linq;
using Vex.Git;

namespace Vex.Cli;

public static class GitCli
{
    private const string PatEnvironmentVariable = "VEX_GIT_PAT";

    private static string T(string key, string fallback)
    {
        var text = Vex.Git.Lang.T(key);
        return text == key ? fallback : text;
    }

    public static int Run(string[] args, string[]? selectedPaths = null)
    {
        try
        {
            ApplySettingsCulture();
            Execute(args, selectedPaths);
            return 0;
        }
        catch (Exception exception)
        {
            CodeWF.Toolkit.Logging.Logger.Warn($"[GitCli] {exception}", exception);
            Console.Error.WriteLine("GIT-ERROR " + exception.Message);
            return 1;
        }
    }

    private static void ApplySettingsCulture()
    {
        try
        {
            var cultureName = Vex.Core.Services.AppSettingsStore.Shared.Current.CultureName;
            if (!string.IsNullOrWhiteSpace(cultureName))
            {
                CodeWF.Toolkit.Lang.I18nManager.Instance.Culture = new CultureInfo(cultureName);
            }
        }
        catch (Exception error)
        {
            CodeWF.Toolkit.Logging.Logger.Warn($"[GitCli] culture load failed: {error.Message}", error);
        }
    }

    private static void Execute(string[] args, string[]? selectedPaths)
    {
        var repository = args.Length > 1 ? args[1] : throw new ArgumentException(T("Lang.Cli.RepositoryPathRequired", "git-run 需要仓库路径。"));
        var action = args.Length > 2 ? args[2] : throw new ArgumentException(T("Lang.Cli.ActionRequired", "git-run 需要动作。"));
        var argument = args.Length > 3 ? args[3] : null;
        var pathsCsv = args.Length > 4 ? args[4] : null;
        var root = ResolveRepository(repository);
        using var git = new GitService(root);
        switch (action)
        {
            case "status":
                RunStatus(git);
                break;
            case "commit":
                RunCommit(git, argument, pathsCsv, selectedPaths?.Select(p => RelativePath(root, p)).ToArray());
                break;
            case "diff":
                var paths = argument is null ? git.Changes().Select(change => change.Path) : [RelativePath(root, argument)];
                foreach (var path in paths)
                {
                    if (argument is null) Console.WriteLine("GIT-DIFF " + path);
                    if (git.TextDiff(path) is not { } diff) continue;
                    foreach (var hunk in diff.Hunks)
                    {
                        Console.WriteLine(hunk.Header);
                        foreach (var line in hunk.Lines) Console.WriteLine(line.Kind + line.Text);
                    }
                }
                break;
            case "push":
                git.Push(Environment.GetEnvironmentVariable(PatEnvironmentVariable) ?? string.Empty,
                    branch: argument);
                Console.WriteLine("GIT-EXEC pushed");
                break;
            case "pull":
                git.PullFastForward(Environment.GetEnvironmentVariable(PatEnvironmentVariable) ?? string.Empty);
                Console.WriteLine("GIT-EXEC pulled");
                break;
            case "branch":
                if (argument is null)
                {
                    foreach (var branch in git.LocalBranches())
                    {
                        Console.WriteLine("GIT-BRANCH " + (branch.IsCurrent ? "* " : "  ") + branch.Name);
                    }
                    Console.WriteLine("GIT-BRANCH PASS");
                }
                else
                {
                    git.CreateBranch(argument);
                    Console.WriteLine("GIT-EXEC branched " + argument);
                }
                break;
            case "tag":
                git.CreateTag(argument ?? throw new ArgumentException(T("Lang.Cli.TagNameRequired", "tag 需要名称。")));
                Console.WriteLine("GIT-EXEC tagged " + argument);
                break;
            case "push-tag":
                git.Push(Environment.GetEnvironmentVariable(PatEnvironmentVariable) ?? string.Empty,
                    tag: argument ?? throw new ArgumentException(T("Lang.Cli.PushTagNameRequired", "push-tag 需要名称。")));
                Console.WriteLine("GIT-EXEC pushed-tag " + argument);
                break;
            case "log":
                RunLog(git, argument);
                break;
            default:
                throw new ArgumentException(T("Lang.Cli.UnknownActionFormat", "未知 git 动作：{0}").Replace("{0}", action));
        }
    }

    private static string ResolveRepository(string path)
    {
        var root = GitService.FindRepositoryRoot(path);
        if (root is not null)
        {
            return root;
        }
        if (GitService.IsRepository(path))
        {
            return Path.GetFullPath(path);
        }
        throw new ArgumentException(T("Lang.Cli.NotARepositoryFormat", "路径不是 Git 仓库：{0}").Replace("{0}", path));
    }

    private static void RunStatus(GitService git)
    {
        var (branch, aheadBy, behindBy) = git.BranchState();
        Console.WriteLine("GIT-STATUS branch=" + branch
            + " ahead=" + (aheadBy?.ToString() ?? "0")
            + " behind=" + (behindBy?.ToString() ?? "0"));
        foreach (var change in git.Changes())
        {
            Console.WriteLine("GIT-CHANGE " + change.KindLabel + " " + change.Path);
        }
        Console.WriteLine("GIT-STATUS PASS");
    }

    private static string RelativePath(string root, string path)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(path);
        var relative = Path.GetRelativePath(root, Path.GetFullPath(path, root)).Replace('\\', '/');
        if (relative is "." or ".." || relative.StartsWith("../", StringComparison.Ordinal) || Path.IsPathRooted(relative))
            throw new ArgumentException(path);
        return relative;
    }

    private static void RunCommit(GitService git, string? message, string? pathsCsv, string[]? selectedPaths)
    {
        if (string.IsNullOrWhiteSpace(message))
        {
            throw new ArgumentException(T("Lang.Cli.CommitMessageRequired", "commit 需要提交信息。"));
        }
        var paths = selectedPaths ?? (pathsCsv is { Length: > 0 }
            ? pathsCsv.Split(',').Select(item => item.Trim().Replace('/', Path.DirectorySeparatorChar)).ToArray()
            : null);
        var commit = paths is { Length: > 0 } ? git.CommitPaths(paths, message) : git.CommitAll(message)
            ?? throw new ArgumentException(T("Lang.Cli.NoChangesToCommit", "没有可提交的变更。"));
        Console.WriteLine("GIT-EXEC committed " + commit.Sha[..7]);
    }

    private static void RunLog(GitService git, string? countArgument)
    {
        var count = int.TryParse(countArgument, out var parsed) ? Math.Clamp(parsed, 1, 500) : 30;
        foreach (var commit in git.History(count))
        {
            Console.WriteLine("GIT-COMMIT " + commit.Sha + " " + commit.Message.Split('\n')[0]);
        }
        Console.WriteLine("GIT-LOG PASS");
    }
}
