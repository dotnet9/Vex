using System.Reflection;
using Vex.Core.Models;
using Vex.Core.Services;
using Vex.Git;
using Vex.Modules.Workspace.ViewModels;
using Vex.Services;
using Xunit;

namespace Vex.Tests.Services;

[Collection("VexSequential")]
public sealed class GitRecentReposTests : IDisposable
{
    private readonly string _root;

    public GitRecentReposTests()
    {
        _root = Path.Combine(Path.GetTempPath(), "vex-git-recent-" + Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(_root);
    }

    public void Dispose()
    {
        TestDirectory.Delete(_root);
    }

    private sealed class MemorySettings : IAppSettingsStore
    {
        public AppSettings Current { get; private set; } = new();

        public AppSettings Update(Func<AppSettings, AppSettings> update)
        {
            Current = update(Current);
            return Current;
        }
    }

    private string CreateRepo(string name)
    {
        var path = Path.Combine(_root, name);
        Directory.CreateDirectory(path);
        GitService.InitRepository(path);
        return GitService.FindRepositoryRoot(path) ?? path;
    }

    private GitViewModel CreateViewModel(IAppSettingsStore store) =>
        new(new I18nService(), store) { RecentRepoPersistFilter = static _ => true };

    [Fact]
    public void Open_RecordsDeduplicatesReordersAndCapsAtFive()
    {
        var store = new MemorySettings();
        var vm = CreateViewModel(store);
        var repos = new[] { "甲", "乙", "丙", "丁", "戊", "己" }.Select(CreateRepo).ToArray();

        foreach (var repo in repos)
        {
            vm.Open(repo);
            Assert.True(vm.HasRepo);
        }

        Assert.Equal(5, vm.RecentRepos.Count);
        Assert.Equal(repos[5], vm.RecentRepos[0]);
        Assert.Equal(repos[1], vm.RecentRepos[4]);
        Assert.DoesNotContain(repos[0], vm.RecentRepos);
        Assert.Equal(vm.RecentRepos, store.Current.GitRecentRepos);

        vm.Open(repos[3]);

        Assert.Equal(repos[3], vm.RecentRepos[0]);
        Assert.Equal(5, vm.RecentRepos.Count);
        Assert.Equal(1, vm.RecentRepos.Count(item => item == repos[3]));
        Assert.Equal(vm.RecentRepos, store.Current.GitRecentRepos);
    }

    [Fact]
    public void Open_PlainFolderIsNotRecorded()
    {
        var store = new MemorySettings();
        var vm = CreateViewModel(store);
        var plain = Path.Combine(_root, "非仓库");
        Directory.CreateDirectory(plain);

        vm.Open(plain);

        Assert.False(vm.HasRepo);
        Assert.False(vm.HasRecentRepos);
        Assert.Null(store.Current.GitRecentRepos);
    }

    [Fact]
    public void EphemeralRepos_StaysOutOfPersistedSettings()
    {
        var store = new MemorySettings();
        var vm = new GitViewModel(new I18nService(), store);
        var repo = CreateRepo("临时");

        vm.Open(repo);

        Assert.True(vm.HasRecentRepos);
        Assert.Equal(repo, vm.RecentRepos[0]);
        Assert.Null(store.Current.GitRecentRepos);
    }

    [Fact]
    public void Constructor_RestoresPersistedList()
    {
        var seeded = new[] { @"D:\repos\alpha", @"D:\repos\beta" };
        var store = new MemorySettings();
        store.Update(settings => settings with { GitRecentRepos = seeded });

        var vm = new GitViewModel(new I18nService(), store);

        Assert.True(vm.HasRecentRepos);
        Assert.Equal(seeded, vm.RecentRepos);

        var empty = new GitViewModel(new I18nService(), new MemorySettings());
        Assert.False(empty.HasRecentRepos);
    }

    [Fact]
    public void SettingsFile_RoundTripsGitRecentRepos()
    {
        var directory = Path.Combine(_root, "settings-store");
        var file = Path.Combine(directory, "settings.json");
        var previousOverride = AppSettingsStore.ConfigFilePathOverride;
        SetConfigOverride(file);
        try
        {
            var repos = new[] { @"D:\repos\alpha", @"D:\repos\beta", @"D:\repos\gamma" };
            new AppSettingsStore().Update(settings => settings with { GitRecentRepos = repos });

            Assert.True(File.Exists(file));
            var reloaded = new AppSettingsStore();
            Assert.Equal(repos, reloaded.Current.GitRecentRepos);
        }
        finally
        {
            SetConfigOverride(previousOverride);
            AppSettingsStore.ResetForTests();
        }
    }

    [Fact]
    public void Switch_ChangesPanelWorkRootOnly()
    {
        var store = new MemorySettings();
        var vm = CreateViewModel(store);
        var first = CreateRepo("首仓");
        var second = CreateRepo("次仓");

        vm.Open(first);
        Assert.True(vm.HasRepo);
        Assert.Equal(first, vm.RepoRoot);
        Assert.Equal("首仓", vm.RepoName);

        vm.Open(second);
        Assert.True(vm.HasRepo);
        Assert.Equal(second, vm.RepoRoot);
        Assert.Equal("次仓", vm.RepoName);
        Assert.Equal(new[] { second, first }, vm.RecentRepos);
        Assert.Equal(vm.RecentRepos, store.Current.GitRecentRepos);
    }

    private static void SetConfigOverride(string path)
    {
        var property = typeof(AppSettingsStore).GetProperty(
            "ConfigFilePathOverride", BindingFlags.NonPublic | BindingFlags.Static);
        Assert.NotNull(property);
        property!.SetValue(null, path);
    }
}
