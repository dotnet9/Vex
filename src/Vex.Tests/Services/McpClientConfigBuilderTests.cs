using System;
using System.IO;
using System.Text.Json;
using Vex.Modules.Mcp.Services;
using Xunit;

namespace Vex.Tests.Services;

public sealed class McpClientConfigBuilderTests
{
    [Fact]
    public void BuildHttpConfig_EmitsEndpointAndBearerHeader()
    {
        var json = McpClientConfigBuilder.BuildHttpConfig("http://127.0.0.1:17891/mcp/", "token-123");
        using var document = JsonDocument.Parse(json);
        var vex = document.RootElement.GetProperty("mcpServers").GetProperty("vex");
        Assert.Equal("http://127.0.0.1:17891/mcp/", vex.GetProperty("url").GetString());
        Assert.Equal("Bearer token-123", vex.GetProperty("headers").GetProperty("Authorization").GetString());
    }

    [Fact]
    public void BuildStdioConfig_EmitsBridgeCommandAndTokenEnv()
    {
        var json = McpClientConfigBuilder.BuildStdioConfig(@"C:\Apps\Vex\Vex.exe", "token-456");
        using var document = JsonDocument.Parse(json);
        var vex = document.RootElement.GetProperty("mcpServers").GetProperty("vex");
        Assert.Equal(@"C:\Apps\Vex\Vex.exe", vex.GetProperty("command").GetString());
        Assert.Equal("--mcp-bridge", vex.GetProperty("args")[0].GetString());
        Assert.Equal("token-456", vex.GetProperty("env").GetProperty("VEX_MCP_TOKEN").GetString());
    }

    [Fact]
    public void BuildHttpConfig_IsIndentedValidJson()
    {
        var json = McpClientConfigBuilder.BuildHttpConfig("http://127.0.0.1:17891/mcp/", "t");
        Assert.Contains("\n", json);
        JsonDocument.Parse(json);
    }

    [Fact]
    public void DefaultExecutable_IsFullyQualifiedHostPath()
    {
        Assert.True(Path.IsPathFullyQualified(McpClientConfigBuilder.DefaultExecutable()));
    }

    [Theory]
    [InlineData("windows", "Vex.exe")]
    [InlineData("macos", "Vex")]
    [InlineData("linux", "Vex")]
    public void ExecutableName_FollowsPlatform(string platform, string expected)
    {
        Assert.Equal(expected, McpExecutableLocator.ExecutableNameFor(platform));
    }

    [Fact]
    public void Locator_FallsBackToPlatformNameUnderBaseDirectory()
    {
        var locator = new McpExecutableLocator(McpExecutableStrategyFactory.Create("linux"));
        var executable = locator.FallbackPath();
        Assert.EndsWith(Path.DirectorySeparatorChar + "Vex", executable, StringComparison.Ordinal);
        Assert.StartsWith(AppContext.BaseDirectory, executable, StringComparison.Ordinal);
    }

    [Fact]
    public void Factory_MapsPlatformToStrategy()
    {
        Assert.Equal("windows", McpExecutableStrategyFactory.Create("windows").Platform);
        Assert.Equal("Vex.exe", McpExecutableStrategyFactory.Create("windows").ExecutableName);
        Assert.Equal("macos", McpExecutableStrategyFactory.Create("macos").Platform);
        Assert.Equal("Vex", McpExecutableStrategyFactory.Create("macos").ExecutableName);
        Assert.Equal("Vex", McpExecutableStrategyFactory.Create("unknown").ExecutableName);
    }
}
