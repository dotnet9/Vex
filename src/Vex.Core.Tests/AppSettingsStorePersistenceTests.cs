using Vex.Core.Models;
using Vex.Core.Services;

using Xunit;

namespace Vex.Core.Tests;

public sealed class AppSettingsStorePersistenceTests
{
    private sealed class Redirected : IDisposable
    {
        public string Directory { get; } = System.IO.Path.Combine(
            System.IO.Path.GetTempPath(), "vex-settings-tests", Guid.NewGuid().ToString("N"));
        public string FilePath => System.IO.Path.Combine(Directory, "settings.json");

        public Redirected() => AppSettingsStore.ConfigFilePathOverride = FilePath;
        public void Dispose() => AppSettingsStore.ConfigFilePathOverride = string.Empty;
    }

    [Fact]
    public void MissingFile_FallsBackToDefaults()
    {
        using var redirect = new Redirected();
        var store = new AppSettingsStore();
        Assert.False(File.Exists(redirect.FilePath), "load must not create the file");
    }

    [Fact]
    public void Update_WritesUserDirectoryJson_AndRoundTrips()
    {
        using var redirect = new Redirected();
        var store = new AppSettingsStore();
        store.Update(settings => settings with
        {
            SidebarWidth = 271.5,
            ContentZoom = 130,
            BodyFont = "serif",
        });

        Assert.True(File.Exists(redirect.FilePath));
        var payload = File.ReadAllText(redirect.FilePath);
        
        Assert.DoesNotContain("\"ReadingVirtualization\"", payload);
        Assert.DoesNotContain("271,5", payload, StringComparison.Ordinal);

        
        var reopened = new AppSettingsStore();
        Assert.Equal(271.5, reopened.Current.SidebarWidth);
        Assert.Equal(130, reopened.Current.ContentZoom);
        Assert.Equal("serif", reopened.Current.BodyFont);
    }

    [Fact]
    public void ExplicitLanguageSelectionMarker_RoundTripsAcrossSettingsStores()
    {
        using var redirect = new Redirected();
        var store = new AppSettingsStore();
        store.Update(settings => settings with
        {
            CultureName = "ja-JP",
            HasExplicitLanguageSelection = true
        });

        var reopened = new AppSettingsStore();
        Assert.Equal("ja-JP", reopened.Current.CultureName);
        Assert.Equal(true, reopened.Current.HasExplicitLanguageSelection);
    }

    [Fact]
    public void LegacyLanguageSetting_DoesNotClaimExplicitUserSelection()
    {
        using var redirect = new Redirected();
        Directory.CreateDirectory(redirect.Directory);
        File.WriteAllText(redirect.FilePath, """{"CultureName":"ja-JP"}""");

        var settings = new AppSettingsStore().Current;
        Assert.Equal("ja-JP", settings.CultureName);
        Assert.Null(settings.HasExplicitLanguageSelection);
    }

    [Fact]
    public void CorruptedFile_FallsBackToDefaults_InsteadOfThrowing()
    {
        using var redirect = new Redirected();
        Directory.CreateDirectory(redirect.Directory);
        File.WriteAllText(redirect.FilePath, "{ not valid json !!");

        var store = new AppSettingsStore();
        Assert.NotNull(store.Current);
    }

    [Fact]
    public void CorruptedFile_IsReplacedByNextSave()
    {
        using var redirect = new Redirected();
        Directory.CreateDirectory(redirect.Directory);
        File.WriteAllText(redirect.FilePath, "{ not valid json !!");

        var store = new AppSettingsStore();
        store.Update(settings => settings with { RecoveryDrafts = false });

        Assert.False(new AppSettingsStore().Current.RecoveryDrafts);
    }
}
