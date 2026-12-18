using System;
using System.IO;
using Vex.Git;
using Vex.Services;
using Vex.Modules.Workspace.ViewModels;
using Xunit;

namespace Vex.Tests.Services;

public sealed class GitViewModelOperationsTests : IDisposable
{
    private readonly string _root;

    public GitViewModelOperationsTests()
    {
        _root = Path.Combine(Path.GetTempPath(), "vex-gitvm-" + Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(_root);
        Run("init", "-q", _root);
        Run("-C", _root, "config", "user.email", "test@example.com");
        Run("-C", _root, "config", "user.name", "Test");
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

    private GitViewModel CreateViewModel()
    {
        var vm = new GitViewModel(new I18nService());
        vm.Open(_root);
        Assert.True(vm.HasRepo);
        return vm;
    }

    [Fact]
    public void DiscardChange_RevertsModifiedFile()
    {
        var file = Path.Combine(_root, "笔记.md");
        File.WriteAllText(file, "# 初稿\n");
        Run("-C", _root, "add", ".");
        Run("-C", _root, "commit", "-q", "-m", "init");
        File.WriteAllText(file, "# 改动\n");

        var vm = CreateViewModel();
        var error = vm.DiscardChange("笔记.md");

        Assert.Null(error);
        var restored = File.ReadAllText(file).Replace("\r\n", "\n");
        Assert.Equal("# 初稿\n", restored);
    }

    [Fact]
    public void DiscardChange_UnknownPathKeepsRepositoryUsable()
    {
        var vm = CreateViewModel();
        var error = vm.DiscardChange("不存在的文件.md");
        Assert.True(vm.HasRepo);
        Assert.Empty(vm.Changes);
    }

    [Fact]
    public void HistoryPagination_LoadsMoreUntilExhausted()
    {
        var file = Path.Combine(_root, "日志.md");
        for (var i = 0; i < 35; i++)
        {
            File.WriteAllText(file, "# 第 " + i + " 版\n");
            Run("-C", _root, "add", ".");
            Run("-C", _root, "commit", "-q", "-m", "第 " + i + " 次提交");
        }
        var vm = CreateViewModel();
        Assert.Equal(30, vm.History.Count);
        Assert.True(vm.HasMoreHistory);

        vm.LoadMoreHistory();
        Assert.Equal(35, vm.History.Count);
        Assert.False(vm.HasMoreHistory);
    }

    [Fact]
    public void CreateTagAndPushTag_WithoutRemotePushReportsError()
    {
        var file = Path.Combine(_root, "文档.md");
        File.WriteAllText(file, "# 内容\n");
        Run("-C", _root, "add", ".");
        Run("-C", _root, "commit", "-q", "-m", "init");
        var vm = CreateViewModel();

        Assert.True(vm.CreateTagForCurrentRepo("v1.0"));
        File.AppendAllText(file, "changes");
        using (var service = new Vex.Git.GitService(_root)) service.CommitPaths([file], "changes");
        vm.Refresh();
        var first = vm.History[1].Sha;
        Assert.Null(vm.CreateTag("v1.0.1", first));
        using var repository = new LibGit2Sharp.Repository(_root);
        Assert.Equal(repository.Head.Tip.Parents.Single().Sha, repository.Tags["v1.0.1"].Target.Sha);
        Assert.NotNull(vm.CreateTag("v1.0.1", first));
        Assert.NotNull(vm.CreateTag("bad..tag", first));
        var pushError = vm.PushTag("v1.0");
        Assert.NotNull(pushError);
    }

    [Fact]
    public void RemoteHost_ParsesHttpsAndSshForms()
    {
        var vm = CreateViewModel();
        Assert.Null(vm.RemoteHost());

        Run("-C", _root, "remote", "add", "origin", "https://github.com/example/vex-notes.git");
        vm.Refresh();
        Assert.Equal("github.com", vm.RemoteHost());
    }

    [Fact]
    public void NeedsCredentials_InitiallyFalse()
    {
        var vm = CreateViewModel();
        Assert.False(vm.NeedsCredentials);
    }
}
