using LibGit2Sharp;

namespace Vex.Git.Tests;

/// <summary>临时 Git 仓库夹具：init + 提交身份，随用随建、测试结束删除（LibGit2Sharp 内存外全程真实仓库）。</summary>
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

    /// <summary>暂存全部改动并提交，返回提交 sha。</summary>
    public string CommitAll()
    {
        using var repo = new Repository(Root);
        Commands.Stage(repo, "*");
        var signature = new Signature("vex-test", "vex-test@local", DateTimeOffset.Now);
        return repo.Commit("test commit", signature, signature).Sha;
    }

    /// <summary>追加仓库级 .git/config 的 diff 驱动配置（textconv 测试用；直接写文件，避免依赖系统 git 写配置）。</summary>
    public void SetTextConvDriver(string driver, string command)
    {
        var configPath = Path.Combine(Root, ".git", "config");
        File.AppendAllText(configPath, $"[diff \"{driver}\"]\n\ttextconv = {command}\n");
    }

    /// <summary>写入仓库根 .gitattributes。</summary>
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
            // 个别文件句柄延迟释放：留给临时目录清理，不影响测试结论
        }
    }
}
