using Vex.Modules.Workspace.Services;
using Xunit;

namespace Vex.Tests.Services;

[Collection("VexSequential")]
public sealed class RecentFilesServiceTests : IDisposable
{
    private readonly string _storePath;

    public RecentFilesServiceTests()
    {
        _storePath = Path.Combine(Path.GetTempPath(), "vex-recent-tests", Guid.NewGuid().ToString("N"), "recent.json");
    }

    public void Dispose()
    {
        try { Directory.Delete(Path.GetDirectoryName(_storePath)!, recursive: true); } catch { }
    }

    private RecentFilesService CreateService()
    {
        return new RecentFilesService(_storePath);
    }

    [Fact]
    public void GetRecent_EmptyStoreReturnsEmpty()
    {
        Assert.Empty(CreateService().GetRecent());
    }

    [Fact]
    public void Record_PutsNewestFirstAndDeduplicates()
    {
        var service = CreateService();
        service.Record(@"C:\docs\a.md");
        service.Record(@"C:\docs\b.md");
        service.Record(@"C:\docs\a.md");

        var recent = service.GetRecent();
        Assert.Equal(2, recent.Count);
        Assert.Equal(@"C:\docs\a.md", recent[0]);
        Assert.Equal(@"C:\docs\b.md", recent[1]);
    }

    [Fact]
    public void Record_PersistsAcrossInstances()
    {
        CreateService().Record(@"C:\docs\keep.md");

        Assert.Contains(@"C:\docs\keep.md", CreateService().GetRecent());
    }

    [Fact]
    public void Record_IgnoresBlankPaths()
    {
        var service = CreateService();
        service.Record("");
        service.Record("   ");
        Assert.Empty(service.GetRecent());
    }

    [Fact]
    public void Remove_DeletesEntry()
    {
        var service = CreateService();
        service.Record(@"C:\docs\gone.md");
        service.Record(@"C:\docs\stay.md");

        service.Remove(@"C:\docs\gone.md");

        var recent = service.GetRecent();
        Assert.Equal(1, recent.Count);
        Assert.Equal(@"C:\docs\stay.md", recent[0]);
    }

    [Fact]
    public void Record_CapsAtTwentyEntries()
    {
        var service = CreateService();
        for (var index = 0; index < 25; index++)
        {
            service.Record(@"C:\docs\" + index + ".md");
        }

        Assert.Equal(20, service.GetRecent().Count);
    }
}
