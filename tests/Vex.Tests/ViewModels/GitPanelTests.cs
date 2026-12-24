using System.IO;
using Vex.Git;
using Vex.Modules.Workspace.ViewModels;
using Vex.Services;
using Xunit;

namespace Vex.Tests.ViewModels;

[Collection("VexSequential")]
public sealed class GitPanelTests : IDisposable
{
    private readonly string _root;

    public GitPanelTests()
    {
        _root = Path.Combine(Path.GetTempPath(), "vex-gitpanel-tests", Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(_root);
        GitService.InitRepository(_root);
        using var repo = new LibGit2Sharp.Repository(_root);
        repo.Config.Set("user.name", "维刻测试");
        repo.Config.Set("user.email", "test@vex.local");
    }

    public void Dispose()
    {
        TestDirectory.Delete(_root);
    }

    private GitViewModel CreateViewModel() => new(new I18nService());

    private void CommitBaseline()
    {
        File.WriteAllText(Path.Combine(_root, "基线.md"), "# 基线\n");
        using var git = new GitService(_root);
        git.CommitPaths([Path.Combine(_root, "基线.md")], "基线提交");
    }

    [Fact]
    public void Open_OnNonRepositoryCloses()
    {
        var vm = CreateViewModel();
        var plain = Path.Combine(Path.GetTempPath(), "vex-gitpanel-plain", Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(plain);
        try
        {
            vm.Open(plain);
            Assert.False(vm.HasRepo);
        }
        finally
        {
            TestDirectory.Delete(plain);
        }
        vm.Open(_root);
        Assert.True(vm.HasRepo);
        Assert.Equal(Path.GetFileName(_root), vm.RepoName);
        Assert.Equal("main", vm.Branch);
    }

    [Fact]
    public void Refresh_ListsModifiedAndUntracked()
    {
        CommitBaseline();
        File.WriteAllText(Path.Combine(_root, "基线.md"), "# 基线改\n");
        File.WriteAllText(Path.Combine(_root, "草稿.md"), "草稿\n");
        var vm = CreateViewModel();
        vm.Open(_root);
        Assert.Equal(2, vm.Changes.Count);
        var modified = vm.Changes.Single(item => item.Name == "基线.md");
        Assert.Equal("M", modified.KindLabel);
        Assert.True(modified.Checked);
        var untracked = vm.Changes.Single(item => item.Name == "草稿.md");
        Assert.Equal("?", untracked.KindLabel);
        Assert.False(untracked.Checked);
        Assert.Equal(1, vm.CheckedCount);
        Assert.Single(vm.History);
        Assert.Equal("基线提交", vm.History[0].Subject);
    }

    [Fact]
    public void ToggleAndFilter_UpdateCheckedRows()
    {
        CommitBaseline();
        File.WriteAllText(Path.Combine(_root, "甲.md"), "甲\n");
        File.WriteAllText(Path.Combine(_root, "乙.md"), "乙\n");
        var vm = CreateViewModel();
        vm.Open(_root);
        vm.SetFilter("甲");
        Assert.Single(vm.FilteredChanges);
        vm.SetFilter(string.Empty);
        vm.SetAllChecked(true);
        Assert.Equal(2, vm.CheckedCount);
        vm.ToggleChecked("甲.md");
        Assert.Equal(1, vm.CheckedCount);
        Assert.False(vm.Changes.Single(item => item.Path == "甲.md").Checked);
        vm.SetAllChecked(false);
        Assert.Equal(0, vm.CheckedCount);
    }

    [Fact]
    public void Commit_CheckedPathsCreatesCommitAndClearsChecks()
    {
        CommitBaseline();
        File.WriteAllText(Path.Combine(_root, "甲.md"), "甲\n");
        File.WriteAllText(Path.Combine(_root, "乙.md"), "乙\n");
        var vm = CreateViewModel();
        vm.Open(_root);
        vm.SetAllChecked(true);
        vm.ToggleChecked("乙.md");
        Assert.True(vm.TryCommit("只提交甲", "正文说明", out var error));
        Assert.Equal(string.Empty, error);
        Assert.Equal("只提交甲", vm.History[0].Subject);
        Assert.Equal("乙.md", Assert.Single(vm.Changes).Name);
        Assert.False(vm.Changes[0].Checked);
    }

    [Fact]
    public void Commit_BlankSummaryOrNothingCheckedFails()
    {
        CommitBaseline();
        File.WriteAllText(Path.Combine(_root, "甲.md"), "甲\n");
        var vm = CreateViewModel();
        vm.Open(_root);
        Assert.False(vm.TryCommit("", null, out var summaryError));
        Assert.NotEqual(string.Empty, summaryError);
        Assert.False(vm.TryCommit("有摘要", null, out var checkedError));
        Assert.NotEqual(string.Empty, checkedError);
    }

    [Fact]
    public void SelectChange_LoadsWorktreeDiff()
    {
        CommitBaseline();
        File.WriteAllText(Path.Combine(_root, "基线.md"), "# 基线\n\n新增一行。\n");
        var vm = CreateViewModel();
        vm.Open(_root);
        var path = vm.Changes.Single(item => item.Name == "基线.md").Path;
        vm.SelectChange(path);
        Assert.NotNull(vm.CurrentDiff);
        Assert.Equal(path, vm.SelectedChangePath);
        Assert.True(vm.CurrentDiffStats.Added >= 1);
    }

    [Fact]
    public void SelectCommit_LoadsFilesAndTotals()
    {
        CommitBaseline();
        var vm = CreateViewModel();
        vm.Open(_root);
        var sha = vm.History[0].Sha;
        vm.SelectCommit(sha);
        Assert.Equal(sha, vm.SelectedCommitSha);
        Assert.Single(vm.CommitFiles);
        Assert.Equal("基线.md", vm.CommitFiles[0].Path);
        Assert.True(vm.CommitTotals.Added >= 1);
        Assert.Equal("基线.md", vm.SelectedCommitFilePath);
        Assert.NotNull(vm.CurrentDiff);
        Assert.Equal(vm.CommitTotals, vm.CurrentDiffStats);
    }

    [Fact]
    public void RootCommitCountsOnlyTextAndKeepsBinaryFilesSelectable()
    {
        var picture = Path.Combine(_root, "1.png");
        var clip = Path.Combine(_root, "2.mp4");
        var notes = Path.Combine(_root, "3.md");
        File.Copy(Path.Combine(AppContext.BaseDirectory, "UiVerification", "Fixtures", "git-old.png"), picture);
        File.WriteAllBytes(clip, [0, 1, 10, 4, 0]);
        File.WriteAllText(notes, "第一行\n第二行\n");
        using (var git = new GitService(_root))
        {
            git.CommitPaths([picture, clip, notes], "mixed assets");
        }
        var vm = CreateViewModel();
        vm.Open(_root);
        vm.SelectCommit(vm.History[0].Sha);
        Assert.Equal(3, vm.CommitFiles.Count);
        Assert.Equal((2, 0), vm.CommitTotals);
        Assert.Equal("1.png", vm.SelectedCommitFilePath);
        Assert.Null(vm.CurrentDiff);
        vm.SelectCommitFile("3.md");
        Assert.Equal((2, 0), vm.CurrentDiffStats);
        vm.SelectCommitFile("2.mp4");
        Assert.Null(vm.CurrentDiff);
        vm.Close();
    }

    [Fact]
    public void TabsSwitchWithoutReload()
    {
        var vm = CreateViewModel();
        vm.Open(_root);
        Assert.Equal("changes", vm.Tab);
        vm.SetTab("history");
        Assert.Equal("history", vm.Tab);
        vm.SetTab("history");
        Assert.Equal("history", vm.Tab);
    }
}
