using System;
using System.IO;
using System.Linq;
using Vex.Git;
using Vex.Modules.Appearance.Services;
using Vex.Modules.Workspace.Services;
using Vex.Modules.Workspace.ViewModels;
using Vex.Services;
using Xunit;

namespace Vex.Tests.Services;

[Collection("VexSequential")]
public sealed class GitBranchManagementTests : IDisposable
{
    private readonly string _root;

    public GitBranchManagementTests()
    {
        _root = Path.Combine(Path.GetTempPath(), "vex-git-branch-tests", Guid.NewGuid().ToString("N"));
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

    private (GitViewModel Vm, string RepoRoot) CreateViewModel()
    {
        var vm = new GitViewModel(
            new I18nService());
        vm.Open(_root);
        return (vm, _root);
    }

    private string CommitSeed()
    {
        var path = Path.Combine(_root, "种子.md");
        File.WriteAllText(path, "# 种子");
        using var repo = new LibGit2Sharp.Repository(_root);
        LibGit2Sharp.Commands.Stage(repo, path);
        var author = new LibGit2Sharp.Signature("维刻测试", "test@vex.local", DateTimeOffset.Now);
        repo.Commit("种子提交", author, author, new LibGit2Sharp.CommitOptions());
        return path;
    }

    [Fact]
    public void CreateBranch_CreatesAndChecksOut()
    {
        CommitSeed();
        var (vm, _) = CreateViewModel();

        var error = vm.CreateBranch("feature-x");

        Assert.Null(error);
        var branches = vm.LocalBranches().ToList();
        Assert.Contains(branches, b => b.Name == "feature-x" && b.IsCurrent);
    }

    [Fact]
    public void CreateBranch_EmptyNameReturnsError()
    {
        CommitSeed();
        var (vm, _) = CreateViewModel();

        Assert.NotNull(vm.CreateBranch("  "));
    }

    [Fact]
    public void CheckoutBranch_SwitchesBackToMain()
    {
        CommitSeed();
        var (vm, _) = CreateViewModel();
        Assert.Null(vm.CreateBranch("临时"));

        var error = vm.CheckoutBranch("main");
        if (error is not null) Console.WriteLine("[CHECKOUT-ERR] " + error);

        Assert.Null(error);
        Assert.Contains(vm.LocalBranches(), b => b.Name == "main" && b.IsCurrent);
    }

    [Fact]
    public void DeleteBranch_RefusesCurrent()
    {
        CommitSeed();
        var (vm, _) = CreateViewModel();
        var current = vm.LocalBranches().First(b => b.IsCurrent).Name;

        Assert.NotNull(vm.DeleteBranch(current));
    }

    [Fact]
    public void RenameBranch_RenamesInList()
    {
        CommitSeed();
        var (vm, _) = CreateViewModel();
        Assert.Null(vm.CreateBranch("旧名"));
        vm.CheckoutBranch("main");

        var error = vm.RenameBranch("旧名", "新名");

        Assert.Null(error);
        var names = vm.LocalBranches().Select(b => b.Name).ToList();
        Assert.Contains("新名", names);
        Assert.DoesNotContain("旧名", names);
    }

    [Fact]
    public void MergeBranchInto_FastForwardMerge()
    {
        CommitSeed();
        var (vm, _) = CreateViewModel();
        Assert.Null(vm.CreateBranch("feature"));
        Assert.Null(vm.CheckoutBranch("feature"));
        var extra = Path.Combine(_root, "额外.md");
        File.WriteAllText(extra, "额外内容");
        using (var repo = new LibGit2Sharp.Repository(_root))
        {
            LibGit2Sharp.Commands.Stage(repo, extra);
            var author = new LibGit2Sharp.Signature("维刻测试", "test@vex.local", DateTimeOffset.Now);
            repo.Commit("额外提交", author, author, new LibGit2Sharp.CommitOptions());
        }
        Assert.Null(vm.CheckoutBranch("main"));

        var error = vm.MergeBranchInto("feature");

        Assert.Null(error);
        Assert.True(File.Exists(extra));
    }
}
