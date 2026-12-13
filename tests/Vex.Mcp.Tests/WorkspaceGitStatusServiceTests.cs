using Vex.Core.Models;
using Vex.Git;
using Vex.Modules.Shell.Services;

using Xunit;

namespace Vex.Mcp.Tests;

public sealed class WorkspaceGitStatusServiceTests : IDisposable
{
    private readonly string _root;
    private readonly WorkspaceGitStatusService _service;
    private readonly List<DocumentFileNode> _roots;
    private readonly DocumentFileNode _readme;
    private readonly DocumentFileNode _draft;
    private readonly DocumentFileNode _ignored;

    public WorkspaceGitStatusServiceTests()
    {
        _root = Path.Combine(Path.GetTempPath(), "vex-git-badge-tests", Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(_root);
        GitService.InitRepository(_root);
        File.WriteAllText(Path.Combine(_root, "README.md"), "# hello\n");
        using var git = new GitService(_root);
        git.CommitAll("init");

        _readme = new DocumentFileNode("README.md", Path.Combine(_root, "README.md"), isFolder: false);
        _draft = new DocumentFileNode("draft.md", Path.Combine(_root, "draft.md"), isFolder: false);
        _ignored = new DocumentFileNode("ignored.log", Path.Combine(_root, "ignored.log"), isFolder: false);
        var folder = new DocumentFileNode("ws", _root, isFolder: true, children: [_readme, _draft, _ignored]);
        _roots = [folder];
        _service = new WorkspaceGitStatusService(uiMarshal: action => action());
        _service.Bind(() => _roots);
    }

    [Fact]
    public async Task Refresh_MapsWorkingTreeStates()
    {
        
        
        File.WriteAllText(Path.Combine(_root, "README.md"), "# hello\n\ntail\n");
        File.WriteAllText(Path.Combine(_root, "draft.md"), "new\n");
        _service.SetWorkspace(_root);
        await _service.RefreshNowAsync();

        Assert.Equal(WorkspaceGitStatus.Modified, _readme.GitStatus);
        Assert.Equal(WorkspaceGitStatus.None, _draft.GitStatus); 
        Assert.Equal(WorkspaceGitStatus.Modified, _roots[0].GitStatus); 
    }

    [Fact]
    public async Task Refresh_CommittedFilesBecomeClean()
    {
        File.WriteAllText(Path.Combine(_root, "draft.md"), "new\n");
        _service.SetWorkspace(_root);
        await _service.RefreshNowAsync();
        Assert.Equal(WorkspaceGitStatus.None, _draft.GitStatus); 

        using (var git = new GitService(_root))
        {
            git.CommitAll("add draft");
        }

        
        await _service.RefreshNowAsync();
        Assert.Equal(WorkspaceGitStatus.TrackedClean, _draft.GitStatus);
        Assert.Equal(WorkspaceGitStatus.TrackedClean, _readme.GitStatus);
        Assert.Equal(WorkspaceGitStatus.None, _roots[0].GitStatus); 
    }

    [Fact]
    public async Task NonRepositoryWorkspace_ClearsAllBadges()
    {
        File.WriteAllText(Path.Combine(_root, "draft.md"), "new\n");
        _service.SetWorkspace(_root);
        await _service.RefreshNowAsync();
        Assert.Equal(WorkspaceGitStatus.None, _draft.GitStatus); 

        var plain = Path.Combine(Path.GetTempPath(), "vex-git-badge-tests", "plain-" + Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(plain);
        try
        {
            _service.SetWorkspace(plain);
            await _service.RefreshNowAsync();
            Assert.Equal(WorkspaceGitStatus.None, _draft.GitStatus);
            Assert.Equal(WorkspaceGitStatus.None, _roots[0].GitStatus);
        }
        finally
        {
            Directory.Delete(plain, recursive: true);
        }
    }

    public void Dispose()
    {
        _service.Dispose();
        try
        {
            Directory.Delete(_root, recursive: true);
        }
        catch (Exception) when (OperatingSystem.IsWindows())
        {
            
            GC.Collect();
            GC.WaitForPendingFinalizers();
            try { Directory.Delete(_root, recursive: true); }
            catch
            {
                
            }
        }
    }

    private static async Task WaitForAsync(Func<bool> condition, string message, int timeoutMs = 5000)
    {
        var deadline = DateTime.UtcNow.AddMilliseconds(timeoutMs);
        while (!condition() && DateTime.UtcNow < deadline)
        {
            await Task.Delay(10);
        }

        Assert.True(condition(), message + "（超时未收敛）");
    }

    
    

    [Fact]
    public async Task RequestRefresh_WorkerPath_LockToModifiedToLock()
    {
        
        _service.SetWorkspace(_root);
        await WaitForAsync(() => _readme.GitStatus == WorkspaceGitStatus.TrackedClean, "初始挂锁");

        
        File.AppendAllText(Path.Combine(_root, "README.md"), "more\n");
        _service.RequestRefresh();
        await WaitForAsync(() => _readme.GitStatus == WorkspaceGitStatus.Modified, "修改态");
        Assert.Equal(WorkspaceGitStatus.Modified, _roots[0].GitStatus);

        
        using (var git = new GitService(_root))
        {
            git.CommitAll("more");
        }

        _service.RequestRefresh();
        await WaitForAsync(() => _readme.GitStatus == WorkspaceGitStatus.TrackedClean, "提交后回到挂锁");
        Assert.Equal(WorkspaceGitStatus.None, _roots[0].GitStatus);
    }

    [Fact]
    public async Task RequestRefresh_BurstTriggers_ConvergeToLatest()
    {
        _service.SetWorkspace(_root);
        await WaitForAsync(() => _readme.GitStatus == WorkspaceGitStatus.TrackedClean, "基线挂锁");

        
        for (var round = 0; round < 5; round++)
        {
            File.AppendAllText(Path.Combine(_root, "README.md"), "round " + round + "\n");
            for (var burst = 0; burst < 8; burst++)
            {
                _service.RequestRefresh();
            }

            await WaitForAsync(() => _readme.GitStatus == WorkspaceGitStatus.Modified, "第 " + round + " 轮修改态");

            using (var git = new GitService(_root))
            {
                git.CommitAll("round " + round);
            }

            _service.RequestRefresh();
            await WaitForAsync(() => _readme.GitStatus == WorkspaceGitStatus.TrackedClean, "第 " + round + " 轮回锁");
        }
    }

    [Fact]
    public async Task SetWorkspace_SwitchWhileWorkerActive_ClearsStaleStatesAndRebinds()
    {
        
        File.AppendAllText(Path.Combine(_root, "README.md"), "dirty\n");
        _service.SetWorkspace(_root);
        await WaitForAsync(() => _readme.GitStatus == WorkspaceGitStatus.Modified, "工作区 A 修改态");

        var plain = Path.Combine(Path.GetTempPath(), "vex-git-badge-tests", "switch-" + Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(plain);
        try
        {
            _service.SetWorkspace(plain);
            await WaitForAsync(() => _readme.GitStatus == WorkspaceGitStatus.None, "切走后清零");

            
            _service.SetWorkspace(_root);
            await WaitForAsync(() => _readme.GitStatus == WorkspaceGitStatus.Modified, "切回恢复修改态");
        }
        finally
        {
            Directory.Delete(plain, recursive: true);
        }
    }

    [Fact]
    public async Task SubDirectoryOfWorkspace_StillDetectsRepository()
    {
        
        
        
        var sub = Path.Combine(_root, "sub");
        Directory.CreateDirectory(sub);
        var tracked = new DocumentFileNode("a.md", Path.Combine(sub, "a.md"), isFolder: false);
        var subFolder = new DocumentFileNode("sub", sub, isFolder: true, children: [tracked]);
        _roots.Clear();
        _roots.Add(subFolder);

        File.WriteAllText(Path.Combine(sub, "a.md"), "first\n");
        using (var git = new GitService(_root))
        {
            git.CommitAll("track sub file");
        }

        File.AppendAllText(Path.Combine(sub, "a.md"), "second\n");
        _service.SetWorkspace(sub);
        await _service.RefreshNowAsync();

        Assert.Equal(WorkspaceGitStatus.Modified, tracked.GitStatus);
        Assert.Equal(WorkspaceGitStatus.Modified, subFolder.GitStatus);
    }

    [Fact]
    public async Task RequestRefresh_IgnoredFilesStayNone()
    {
        
        File.WriteAllText(Path.Combine(_root, ".gitignore"), "ignored.log\n");
        File.WriteAllText(Path.Combine(_root, "ignored.log"), "noise\n");
        _service.SetWorkspace(_root);
        await WaitForAsync(() => _readme.GitStatus == WorkspaceGitStatus.TrackedClean, "基线挂锁");

        
        Assert.Equal(WorkspaceGitStatus.None, _ignored.GitStatus);
        await _service.RefreshNowAsync();
        Assert.Equal(WorkspaceGitStatus.None, _ignored.GitStatus);
    }
}
