using Vex.Git;
using Xunit;

namespace Vex.Tests.Services;

public sealed class GitPathResolutionTests
{
    private static void SeedIdentity(string root)
    {
        using var repo = new LibGit2Sharp.Repository(root);
        repo.Config.Set("user.name", "维刻测试");
        repo.Config.Set("user.email", "test@vex.local");
    }

    [Fact]
    public void CommitAndDiscardWithAbsolutePathsSucceedUnderAliasedRepositoryRoot()
    {
        var root = Directory.CreateTempSubdirectory("vex-gitpath-");
        try
        {
            GitService.InitRepository(root.FullName);
            SeedIdentity(root.FullName);
            var file = Path.Combine(root.FullName, "baseline.md");
            File.WriteAllText(file, "# baseline" + Environment.NewLine);
            using var git = new GitService(root.FullName);
            var commit = git.CommitPaths([file], "init");
            Assert.NotNull(commit);
            Assert.DoesNotContain(git.Changes(), change => change.Path == "baseline.md");
            File.WriteAllText(file, "# changed" + Environment.NewLine);
            git.Discard(file);
            Assert.Equal("# baseline" + Environment.NewLine, File.ReadAllText(file));
        }
        finally
        {
            try
            {
                Directory.Delete(root.FullName, recursive: true);
            }
            catch (Exception error)
            {
                CodeWF.Toolkit.Logging.Logger.Warn($"[GitPathResolutionTests] cleanup failed: {error.Message}", error);
            }
        }
    }

    [Fact]
    public void CommitPathsStagesDeletedFileUnderAliasedRepositoryRoot()
    {
        var root = Directory.CreateTempSubdirectory("vex-gitpath-del-");
        try
        {
            GitService.InitRepository(root.FullName);
            SeedIdentity(root.FullName);
            var file = Path.Combine(root.FullName, "图片.png");
            File.WriteAllBytes(file, [1, 2, 3]);
            using var git = new GitService(root.FullName);
            git.CommitPaths([file], "add picture");
            File.Delete(file);
            git.CommitPaths([file], "delete picture");
            Assert.DoesNotContain(git.Changes(), change => change.Path == "图片.png");
        }
        finally
        {
            try
            {
                Directory.Delete(root.FullName, recursive: true);
            }
            catch (Exception error)
            {
                CodeWF.Toolkit.Logging.Logger.Warn($"[GitPathResolutionTests] cleanup failed: {error.Message}", error);
            }
        }
    }
}
