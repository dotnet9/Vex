using System;
using Vex.Modules.Workspace.Services;
using Xunit;

namespace Vex.Tests.Services;

[Collection("VexSequential")]
public sealed class SplitRatioServiceTests
{
    [Theory]
    [InlineData("source-render=0.52;three=0.478", "source-render", 0.52)]
    [InlineData("three=0.478", "source-render", null)]
    [InlineData("source-render=abc;three=0.478", "source-render", null)]
    [InlineData("", "source-render", null)]
    [InlineData(null, "source-render", null)]
    [InlineData("source-render=0.05", "source-render", 0.22)]
    [InlineData("source-render=0.99", "source-render", 0.78)]
    public void ReadRatio_ParsesClampsAndMissesGracefully(string? blob, string key, double? expected)
    {
        Assert.Equal(expected, SplitRatioService.ReadRatio(blob, key));
    }

    [Fact]
    public void WriteRatio_ReplacesKeyAndKeepsOthers()
    {
        Assert.Equal("source-render=0.52;three=0.6",
            SplitRatioService.WriteRatio("source-render=0.52;three=0.478", "three", 0.6));
        Assert.Equal("k=0.3", SplitRatioService.WriteRatio(null, "k", 0.3));
        Assert.Equal("k=0.3", SplitRatioService.WriteRatio("k=old", "k", 0.3));
    }

    [Fact]
    public void SaveFlush_RoundTripsThroughSettings()
    {
        var service = new SplitRatioService();
        Assert.Equal(0.5, service.InitialFor("split-test", 0.5));

        service.Save("split-test", 0.61);
        Assert.Equal(0.5, service.InitialFor("split-test", 0.5));
        service.Flush();
        Assert.Equal(0.61, service.InitialFor("split-test", 0.5), 5);
    }
}
