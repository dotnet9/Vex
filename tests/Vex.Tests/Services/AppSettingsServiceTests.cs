using Vex.Modules.Appearance.Services;
using Xunit;

namespace Vex.Tests.Services;

[Collection("VexSequential")]
public sealed class AppSettingsServiceTests : IDisposable
{
    private readonly string _storePath;

    public AppSettingsServiceTests()
    {
        _storePath = Path.Combine(Path.GetTempPath(), "vex-settings-tests", Guid.NewGuid().ToString("N"), "settings.json");
    }

    public void Dispose()
    {
        try { Directory.Delete(Path.GetDirectoryName(_storePath)!, recursive: true); } catch { }
    }

    [Fact]
    public void Load_MissingFileReturnsDefaults()
    {
        var settings = new AppSettingsService(_storePath).Load();
        Assert.Equal("light", settings.Theme);
        Assert.Equal("graphite", settings.Palette);
        Assert.False(settings.WindowMaximized);
    }

    [Fact]
    public void SaveThenLoad_RoundTrips()
    {
        var service = new AppSettingsService(_storePath);
        service.Save(new AppSettings
        {
            Theme = "dark",
            Palette = "indigo",
            WindowWidth = 1400,
            WindowHeight = 900,
            WindowMaximized = true,
        });

        var loaded = new AppSettingsService(_storePath).Load();
        Assert.Equal("dark", loaded.Theme);
        Assert.Equal("indigo", loaded.Palette);
        Assert.Equal(1400, loaded.WindowWidth);
        Assert.Equal(900, loaded.WindowHeight);
        Assert.True(loaded.WindowMaximized);
    }

    [Fact]
    public void Update_MergesPartialChanges()
    {
        var service = new AppSettingsService(_storePath);
        service.Save(new AppSettings { Theme = "dark", Palette = "teal" });

        service.Update(s => s.Palette = "pine");

        var loaded = service.Load();
        Assert.Equal("dark", loaded.Theme);
        Assert.Equal("pine", loaded.Palette);
    }

    [Fact]
    public void Load_CorruptFileReturnsDefaults()
    {
        Directory.CreateDirectory(Path.GetDirectoryName(_storePath)!);
        File.WriteAllText(_storePath, "{ 不是 JSON");
        var settings = new AppSettingsService(_storePath).Load();
        Assert.Equal("light", settings.Theme);
    }

    [Fact]
    public void Update_PersistsExpandedFoldersRoundtrip()
    {
        var service = new AppSettingsService(_storePath);
        service.Update(settings => settings.ExpandedFolders = ["D:\\笔记\\章节", "D:\\笔记\\草稿"]);

        var reloaded = new AppSettingsService(_storePath).Load();

        Assert.Equal(2, reloaded.ExpandedFolders.Count);
        Assert.Contains("D:\\笔记\\章节", reloaded.ExpandedFolders);
    }
}
