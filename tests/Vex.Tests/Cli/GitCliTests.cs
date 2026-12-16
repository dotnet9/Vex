using System.IO;
using Vex.Cli;
using Vex.Git;
using Xunit;

namespace Vex.Tests.Cli;

[Collection("VexSequential")]
public sealed class GitCliTests : IDisposable
{
    private readonly string _root;

    public GitCliTests()
    {
        _root = Path.Combine(Path.GetTempPath(), "vex-gitcli-tests", Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(_root);
        GitService.InitRepository(_root);
        using var repo = new LibGit2Sharp.Repository(_root);
        repo.Config.Set("user.name", "维刻测试");
        repo.Config.Set("user.email", "test@vex.local");
    }

    public void Dispose()
    {
        try { Directory.Delete(_root, recursive: true); } catch { }
    }

    private static (int Exit, string Output) Run(params string[] args)
    {
        var original = Console.Out;
        var buffer = new StringWriter();
        Console.SetOut(buffer);
        try
        {
            return (GitCli.Run(args), buffer.ToString());
        }
        finally
        {
            Console.SetOut(original);
        }
    }

    private string CommitFile(string name, string content)
    {
        var path = Path.Combine(_root, name);
        File.WriteAllText(path, content);
        return path;
    }

    [Fact]
    public void Status_ReportsBranchAndChanges()
    {
        CommitFile("笔记.md", "# 笔记\n");
        var (exit, output) = Run("--git-run", _root, "status");
        Assert.Equal(0, exit);
        Assert.Contains("GIT-STATUS branch=main", output);
        Assert.Contains("GIT-CHANGE ? 笔记.md", output);
        Assert.Contains("GIT-STATUS PASS", output);
    }

    [Fact]
    public void Commit_WithPathsCreatesCommitAndCleansStatus()
    {
        var path = CommitFile("笔记.md", "# 笔记\n");
        var (exit, output) = Run("--git-run", _root, "commit", "落一笔测试提交", path);
        Assert.Equal(0, exit);
        Assert.Matches("GIT-EXEC committed \\w{7}", output);
        using var git = new GitService(_root);
        var history = git.History(5);
        Assert.Single(history);
        Assert.Equal("落一笔测试提交", history[0].Message);
        Assert.Empty(git.Changes());
    }

    [Fact]
    public void Commit_AllWithoutPathsCommitsEverything()
    {
        CommitFile("甲.md", "甲\n");
        CommitFile("乙.md", "乙\n");
        var (exit, _) = Run("--git-run", _root, "commit", "全量提交一次");
        Assert.Equal(0, exit);
        using var git = new GitService(_root);
        Assert.Empty(git.Changes());
        Assert.Equal("全量提交一次", git.History(1)[0].Message);
    }

    [Fact]
    public void Commit_WithoutChangesFails()
    {
        var (exit, _) = Run("--git-run", _root, "commit", "空仓库提交");
        Assert.Equal(1, exit);
    }

    [Fact]
    public void Commit_BlankMessageFails()
    {
        var path = CommitFile("笔记.md", "# 笔记\n");
        var (exit, _) = Run("--git-run", _root, "commit", "  ", path);
        Assert.Equal(1, exit);
    }

    [Fact]
    public void Log_ListsCommitsNewestFirst()
    {
        CommitFile("甲.md", "甲\n");
        Run("--git-run", _root, "commit", "第一笔");
        CommitFile("乙.md", "乙\n");
        Run("--git-run", _root, "commit", "第二笔");
        var (exit, output) = Run("--git-run", _root, "log", "2");
        Assert.Equal(0, exit);
        Assert.Matches(@"(?s)GIT-COMMIT \w{7} 第二笔.*GIT-COMMIT \w{7} 第一笔.*GIT-LOG PASS", output);
    }

    [Fact]
    public void Tag_NamesHeadCommit()
    {
        CommitFile("甲.md", "甲\n");
        Run("--git-run", _root, "commit", "打标签的提交");
        var (exit, _) = Run("--git-run", _root, "tag", "v0.1");
        Assert.Equal(0, exit);
        using var git = new GitService(_root);
        Assert.Equal("v0.1", git.History(1)[0].Tag);
    }

    [Fact]
    public void Push_WithoutRemoteFails()
    {
        CommitFile("甲.md", "甲\n");
        Run("--git-run", _root, "commit", "先提交");
        var (exit, _) = Run("--git-run", _root, "push");
        Assert.Equal(1, exit);
    }

    [Fact]
    public void UnknownActionFails()
    {
        var (exit, _) = Run("--git-run", _root, "rebase");
        Assert.Equal(1, exit);
    }

    [Fact]
    public void NonRepositoryPathFails()
    {
        var plain = Path.Combine(Path.GetTempPath(), "vex-gitcli-plain", Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(plain);
        try
        {
            var (exit, _) = Run("--git-run", plain, "status");
            Assert.Equal(1, exit);
        }
        finally
        {
            try { Directory.Delete(plain, recursive: true); } catch { }
        }
    }
}
