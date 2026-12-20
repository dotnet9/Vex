using Vex.Modules.Help.Services;
using Xunit;

namespace Vex.Tests.Services;

public sealed class UpdateSourceTests
{
    [Fact]
    public void TemplateMatchesBridgeInstallerAssetName()
    {
        var asset = "Vex-v3.0.0.7-win-x64-setup.exe";
        Assert.True(UpdateCheckService.AssetMatches(
            UpdateCheckService.UpdateAssetTemplate, asset, "2.4.2.1"));
    }

    [Fact]
    public void TemplateIgnoresCurrentVersionAsset()
    {
        var asset = "Vex-v3.0.0.7-win-x64-setup.exe";
        Assert.False(UpdateCheckService.AssetMatches(
            UpdateCheckService.UpdateAssetTemplate, asset, "3.0.0.7"));
    }

    [Fact]
    public void TemplateMatchesLegacyUpdaterAssetPattern()
    {
        var asset = "Vex-v3.0.1.0-win-x64-setup.exe";
        Assert.True(UpdateCheckService.AssetMatches(
            UpdateCheckService.UpdateAssetTemplate, asset, "3.0.0.7"));
    }

    [Fact]
    public void BridgeVersionIsNewerThanReleasedAvaloniaVersion()
    {
        Assert.True(UpdateCheckService.CompareVersions("3.0.0.7", "2.4.2.1") > 0);
        Assert.True(UpdateCheckService.CompareVersions("2.4.2.1", "3.0.0.7") < 0);
        Assert.Equal(0, UpdateCheckService.CompareVersions("3.0.0.7", "3.0.0.7"));
    }

    [Fact]
    public void UpdateRepositoryPointsToMergedIdentity()
    {
        Assert.Equal("dotnet9", UpdateCheckService.UpdateOwner);
        Assert.Equal("Vex", UpdateCheckService.UpdateRepository);
    }
}
