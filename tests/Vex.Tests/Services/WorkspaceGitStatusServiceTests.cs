using System;
using System.IO;
using Vex.Git;
using Vex.Modules.Workspace.Services;
using Xunit;

namespace Vex.Tests.Services;

public sealed class WorkspaceGitStatusServiceTests : IDisposable
{
    private readonly string _root;

    public WorkspaceGitStatusServiceTests()
    {
        _root = Path.Combine(Path.GetTempPath(), "vex-gitbadge-" + Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(_root);
    }

    public void Dispose()
    {
        try { Directory.Delete(_root, recursive: true); } catch { }
    }

    private static void Run(params string[] args)
    {
        var startInfo = new System.Diagnostics.ProcessStartInfo("git")
        {
            RedirectStandardOutput = true,
            RedirectStandardError = true,
            UseShellExecute = false,
            CreateNoWindow = true,
        };
        foreach (var argument in args)
        {
            startInfo.ArgumentList.Add(argument);
        }
        using var process = System.Diagnostics.Process.Start(startInfo)!;
        process.WaitForExit(15000);
        if (process.ExitCode != 0)
        {
            throw new InvalidOperationException("git " + string.Join(' ', args) + " failed: " + process.StandardError.ReadToEnd());
        }
    }

    [Fact]
    public void Refresh_NonRepositoryRootYieldsNoBadges()
    {
        var service = new WorkspaceGitStatusService();
        service.Refresh([_root]);
        Assert.Null(service.BadgeFor(Path.Combine(_root, "欢迎.md")));
        Assert.Equal(1, service.Version);
    }

    [Fact]
    public void Refresh_UntrackedFileGetsQuestionMark()
    {
        Run("init", "-q", _root);
        File.WriteAllText(Path.Combine(_root, "欢迎.md"), "# 未跟踪\n");
        var service = new WorkspaceGitStatusService();
        service.Refresh([_root]);
        Assert.Equal("?", service.BadgeFor(Path.Combine(_root, "欢迎.md")));
    }

    [Fact]
    public void Refresh_ModifiedTrackedFileGetsM()
    {
        Run("init", "-q", _root);
        Run("-C", _root, "config", "user.email", "test@example.com");
        Run("-C", _root, "config", "user.name", "Test");
        var file = Path.Combine(_root, "笔记.md");
        File.WriteAllText(file, "# 初稿\n");
        Run("-C", _root, "add", ".");
        Run("-C", _root, "commit", "-q", "-m", "init");
        File.WriteAllText(file, "# 修改后\n");
        var service = new WorkspaceGitStatusService();
        service.Refresh([_root]);
        Assert.Equal("M", service.BadgeFor(file));
    }

    [Fact]
    public void Refresh_StagedNewFileGetsA()
    {
        Run("init", "-q", _root);
        Run("-C", _root, "config", "user.email", "test@example.com");
        Run("-C", _root, "config", "user.name", "Test");
        File.WriteAllText(Path.Combine(_root, "新增.md"), "# 已暂存\n");
        Run("-C", _root, "add", ".");
        var service = new WorkspaceGitStatusService();
        service.Refresh([_root]);
        Assert.Equal("A", service.BadgeFor(Path.Combine(_root, "新增.md")));
    }

    [Fact]
    public void Refresh_AfterCommitClearsBadge()
    {
        Run("init", "-q", _root);
        Run("-C", _root, "config", "user.email", "test@example.com");
        Run("-C", _root, "config", "user.name", "Test");
        var file = Path.Combine(_root, "草稿.md");
        File.WriteAllText(file, "# 一稿\n");
        Run("-C", _root, "add", ".");
        Run("-C", _root, "commit", "-q", "-m", "first");
        var service = new WorkspaceGitStatusService();
        service.Refresh([_root]);
        Assert.Null(service.BadgeFor(file));
        File.WriteAllText(file, "# 二稿\n");
        service.Refresh([_root]);
        Assert.Equal("M", service.BadgeFor(file));
        Run("-C", _root, "add", ".");
        Run("-C", _root, "commit", "-q", "-m", "second");
        service.Refresh([_root]);
        Assert.Null(service.BadgeFor(file));
    }

    [Fact]
    public void Refresh_SubdirectoryFilesAreTracked()
    {
        Run("init", "-q", _root);
        var nested = Path.Combine(_root, "章节", "子");
        Directory.CreateDirectory(nested);
        File.WriteAllText(Path.Combine(nested, "深层.md"), "# 深层\n");
        var service = new WorkspaceGitStatusService();
        service.Refresh([_root]);
        Assert.Equal("?", service.BadgeFor(Path.Combine(nested, "深层.md")));
    }

    [Fact]
    public void Refresh_MissingRootIsIgnored()
    {
        var service = new WorkspaceGitStatusService();
        service.Refresh([Path.Combine(_root, "不存在")]);
        Assert.Equal(1, service.Version);
    }
}
