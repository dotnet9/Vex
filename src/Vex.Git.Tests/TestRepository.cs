using LibGit2Sharp;

namespace Vex.Git.Tests;

internal sealed class TestRepository : IDisposable
{
    public string Root { get; }
    public GitService Service { get; }

    public TestRepository()
    {
        Root = Path.Combine(Path.GetTempPath(), "vex-git-tests-" + Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(Root);
        Repository.Init(Root);
        using var repo = new Repository(Root);
        repo.Config.Set("user.name", "vex-test");
        repo.Config.Set("user.email", "vex-test@local");
        Service = new GitService(Root);
    }

    public string FullPath(string repoPath) =>
        Path.Combine(Root, repoPath.Replace('/', Path.DirectorySeparatorChar));

    public void Write(string repoPath, byte[] bytes) => File.WriteAllBytes(FullPath(repoPath), bytes);

        public string CommitAll()
    {
        using var repo = new Repository(Root);
        Commands.Stage(repo, "*");
        var signature = new Signature("vex-test", "vex-test@local", DateTimeOffset.Now);
        return repo.Commit("test commit", signature, signature).Sha;
    }

        public void SetTextConvDriver(string driver, string command)
    {
        var configPath = Path.Combine(Root, ".git", "config");
        File.AppendAllText(configPath, $"[diff \"{driver}\"]\n\ttextconv = {command}\n");
    }

        public void SetGitAttributes(string content) =>
        File.WriteAllText(Path.Combine(Root, ".gitattributes"), content);

    public void Dispose()
    {
        Service.Dispose();
        try
        {
            Directory.Delete(Root, recursive: true);
        }
        catch
        {
            
        }
    }
}
