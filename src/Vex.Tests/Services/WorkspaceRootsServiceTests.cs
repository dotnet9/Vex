using Vex.Modules.Workspace.Services;
using Xunit;

namespace Vex.Tests.Services;

[Collection("VexSequential")]
public sealed class WorkspaceRootsServiceTests : IDisposable
{
    private readonly string _rootA;
    private readonly string _rootB;

    [Fact]
    public void NewRootsOpenWithoutReopeningPreviouslyCollapsedRoots()
    {
        var state = WorkspaceRootsService.RestoreExpansion([_rootA, _rootB], [_rootA], []);
        Assert.DoesNotContain(_rootA, state);
        Assert.Contains(_rootB, state);
    }

    public WorkspaceRootsServiceTests()
    {
        _rootA = Path.Combine(Path.GetTempPath(), "vex-roots-a", Guid.NewGuid().ToString("N"));
        _rootB = Path.Combine(Path.GetTempPath(), "vex-roots-b", Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(_rootA);
        Directory.CreateDirectory(_rootB);
        File.WriteAllText(Path.Combine(_rootA, "a.md"), "# 甲根");
        File.WriteAllText(Path.Combine(_rootB, "b.md"), "# 乙根");
        File.WriteAllText(Path.Combine(_rootB, "维刻.md"), "乙根中的维刻。");
    }

    public void Dispose()
    {
        Directory.Delete(_rootA, recursive: true);
        Directory.Delete(_rootB, recursive: true);
    }

    [Fact]
    public void EachRootKeepsItsOwnOrderWhenReloaded()
    {
        File.WriteAllText(Path.Combine(_rootA, "z.md"), "z");
        File.WriteAllText(Path.Combine(_rootB, "a.md"), "a");
        var service = CreateService();
        service.Mount(_rootA);
        service.Mount(_rootB);
        service.SetSort(_rootA, "alpha-desc");
        service.SetSort(_rootB, "alpha-asc");
        service.ReloadTree(_rootA);
        Assert.Equal("z.md", service.WorkspaceTrees()[0].Tree[0].Name);
        Assert.Equal("a.md", service.WorkspaceTrees()[1].Tree[0].Name);
    }

    private WorkspaceRootsService CreateService()
    {
        return new WorkspaceRootsService(new FileTreeService(new DocumentStore()));
    }

    [Fact]
    public void Mount_AddsRootWithTreeAndSetsActive()
    {
        var service = CreateService();
        var root = service.Mount(_rootA);
        Assert.Single(service.Roots);
        Assert.Equal(_rootA, service.ActiveRootPath);
        Assert.Contains("a.md", root.Tree.Select(c => c.Name));
    }

    [Fact]
    public void Mount_SamePathTwiceReturnsExisting()
    {
        var service = CreateService();
        service.Mount(_rootA);
        var again = service.Mount(_rootA);
        Assert.Single(service.Roots);
        Assert.Equal(service.Roots[0], again);
    }

    [Fact]
    public void Mount_MissingDirectoryThrows()
    {
        Assert.Throws<DirectoryNotFoundException>(() => CreateService().Mount(Path.Combine(_rootA, "不存在")));
    }

    [Fact]
    public void Remove_DropsRootAndReassignsActive()
    {
        var service = CreateService();
        service.Mount(_rootA);
        service.Mount(_rootB);

        service.Remove(_rootB);

        Assert.Single(service.Roots);
        Assert.Equal(_rootA, service.ActiveRootPath);
    }

    [Fact]
    public void Remove_LastRootClearsActive()
    {
        var service = CreateService();
        service.Mount(_rootA);
        service.Remove(_rootA);
        Assert.Empty(service.Roots);
        Assert.Null(service.ActiveRootPath);
    }

    [Fact]
    public void SetActive_RequiresMountedRoot()
    {
        var service = CreateService();
        service.Mount(_rootA);
        service.SetActive(_rootB);
        Assert.Equal(_rootA, service.ActiveRootPath);
        service.SetActive(_rootA);
        Assert.Equal(_rootA, service.ActiveRootPath);
    }

    [Fact]
    public void SearchAll_CrossesAllRoots()
    {
        var service = CreateService();
        service.Mount(_rootA);
        service.Mount(_rootB);

        var results = service.SearchAll("维刻", caseSensitive: false, maxHitsPerFile: 3);

        Assert.Single(results);
        Assert.Contains("维刻.md", results[0].FileName);
    }

    [Fact]
    public void Mount_DuplicateNameRootsCoexist()
    {
        var service = CreateService();
        var dirC = Path.Combine(_rootA, "同名");
        Directory.CreateDirectory(dirC);
        File.WriteAllText(Path.Combine(dirC, "c.md"), "# 丙");
        service.Mount(_rootA);
        service.Mount(dirC);
        Assert.Equal(2, service.Roots.Count);
        Assert.Equal("同名", service.Roots[1].Name);
    }

    [Fact]
    public void Mount_SlashAndBackslashPathsDedupe()
    {
        var service = CreateService();
        var slashPath = _rootB.Replace("\\", "/");
        service.Mount(_rootB);
        service.Mount(slashPath);
        Assert.Single(service.Roots);
        Assert.Equal(WorkspaceRootsService.Normalize(_rootB), service.Roots[0].Path);
    }

    [Fact]
    public void ReloadTrees_RestoresChildrenAndNormalizesPath()
    {
        var service = CreateService();
        var slashPath = _rootB.Replace("\\", "/");
        service.Mount(slashPath);
        service.ReloadTrees();

        Assert.Single(service.Roots);
        Assert.Equal(WorkspaceRootsService.Normalize(_rootB), service.Roots[0].Path);
        Assert.NotEmpty(service.Roots[0].Tree);
    }
}
