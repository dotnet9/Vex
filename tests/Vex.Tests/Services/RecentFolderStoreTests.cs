using System;
using System.IO;
using Vex.Core.Services;
using Xunit;

namespace Vex.Tests.Services;

[Collection("VexSequential")]
public sealed class RecentFolderStoreTests : IDisposable
{
    private readonly string _storePath;

    public RecentFolderStoreTests()
    {
        _storePath = Path.Combine(Path.GetTempPath(), "vex-recent-folder-tests", Guid.NewGuid().ToString("N"), "recent-folders.json");
    }

    public void Dispose()
    {
        try { Directory.Delete(Path.GetDirectoryName(_storePath)!, recursive: true); } catch { }
    }

    private RecentFolderStore CreateService()
    {
        return new RecentFolderStore(_storePath);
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
        service.Record(@"C:\work\alpha");
        service.Record(@"C:\work\beta");
        service.Record(@"C:\work\alpha");

        var recent = service.GetRecent();
        Assert.Equal(2, recent.Count);
        Assert.Equal(@"C:\work\alpha", recent[0]);
        Assert.Equal(@"C:\work\beta", recent[1]);
    }

    [Fact]
    public void Record_DeduplicatesCaseInsensitively()
    {
        var service = CreateService();
        service.Record(@"C:\Work\Alpha");
        service.Record(@"C:\work\alpha");

        var recent = service.GetRecent();
        Assert.Equal(1, recent.Count);
        Assert.Equal(@"C:\work\alpha", recent[0]);
    }

    [Fact]
    public void Record_CapsAtFiveEntries()
    {
        var service = CreateService();
        service.Record(@"C:\work\one");
        service.Record(@"C:\work\two");
        service.Record(@"C:\work\three");
        service.Record(@"C:\work\four");
        service.Record(@"C:\work\five");
        service.Record(@"C:\work\six");
        service.Record(@"C:\work\seven");

        var recent = service.GetRecent();
        Assert.Equal(RecentFolderStore.MaxEntries, recent.Count);
        Assert.Equal(@"C:\work\seven", recent[0]);
        Assert.Equal(@"C:\work\six", recent[1]);
        Assert.DoesNotContain(@"C:\work\one", recent);
        Assert.DoesNotContain(@"C:\work\two", recent);
    }

    [Fact]
    public void Record_PersistsAcrossInstances()
    {
        CreateService().Record(@"C:\work\keep");

        Assert.Contains(@"C:\work\keep", CreateService().GetRecent());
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
    public void Record_KeepsPathWithoutDirectoryExisting()
    {
        var missing = Path.Combine(Path.GetTempPath(), "vex-recent-folder-tests", Guid.NewGuid().ToString("N"), "gone");
        var service = CreateService();
        service.Record(missing);

        Assert.Equal(new[] { missing }, service.GetRecent());
    }

    [Fact]
    public void Remove_DeletesStaleEntry()
    {
        var service = CreateService();
        service.Record(@"C:\work\gone");
        service.Record(@"C:\work\stay");

        Assert.True(service.Remove(@"C:\work\gone"));

        var recent = service.GetRecent();
        Assert.Equal(1, recent.Count);
        Assert.Equal(@"C:\work\stay", recent[0]);
    }

    [Fact]
    public void Remove_ReturnsFalseForUnknownPath()
    {
        var service = CreateService();
        service.Record(@"C:\work\stay");

        Assert.False(service.Remove(@"C:\work\never-recorded"));
        Assert.Equal(new[] { @"C:\work\stay" }, service.GetRecent());
    }
}
