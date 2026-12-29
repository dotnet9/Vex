using System;
using System.Threading;
using System.Threading.Tasks;
using Vex.Core.Mcp;
using Vex.Modules.Mcp.Services;
using Xunit;

namespace Vex.Tests.Services;

public sealed class McpConnectionProbeTests
{
    private static (McpHostService Host, int Port) CreateHost()
    {
        var port = Random.Shared.Next(21000, 39000);
        var registry = new McpToolRegistry();
        registry.Register(new PingTool());
        var host = new McpHostService(new McpProtocol(registry), new McpHostOptions
        {
            Port = port,
            Token = "probe-token-123",
        });
        host.Start();
        return (host, port);
    }

    private sealed class PingTool : IMcpTool
    {
        public string Name => "vex_ping";

        public string Description => "ping";

        public string Invoke(string argumentsJson) => "pong";
    }

    [Fact]
    public async Task ProbeAsync_EmptyEndpointReportsNotRunning()
    {
        var result = await McpConnectionProbe.ProbeAsync(string.Empty, "t");
        Assert.False(result.Success);
        Assert.Equal(Lang.McpConnectionProbe.McpTestNotRunning, result.StatusKey);
    }

    [Fact]
    public async Task ProbeAsync_RunningServiceSucceeds()
    {
        var (host, port) = CreateHost();
        try
        {
            var result = await McpConnectionProbe.ProbeAsync("http://127.0.0.1:" + port.ToString() + "/mcp/", "probe-token-123");
            Assert.True(result.Success, result.StatusKey);
            Assert.Equal(Lang.McpConnectionProbe.McpTestSuccess, result.StatusKey);
        }
        finally
        {
            host.Dispose();
        }
    }

    [Fact]
    public async Task ProbeAsync_BadTokenReportsUnauthorized()
    {
        var (host, port) = CreateHost();
        try
        {
            var result = await McpConnectionProbe.ProbeAsync("http://127.0.0.1:" + port.ToString() + "/mcp/", "wrong-token");
            Assert.False(result.Success);
            Assert.Equal(Lang.McpConnectionProbe.McpTestUnauthorized, result.StatusKey);
        }
        finally
        {
            host.Dispose();
        }
    }

    [Fact]
    public async Task ProbeAsync_ClosedPortReportsNotRunning()
    {
        var port = Random.Shared.Next(21000, 39000);
        var result = await McpConnectionProbe.ProbeAsync("http://127.0.0.1:" + port.ToString() + "/mcp/", "t");
        Assert.False(result.Success);
        Assert.Equal(Lang.McpConnectionProbe.McpTestNotRunning, result.StatusKey);
    }

    [Fact]
    public async Task CallToolAsync_UnknownToolSurfacesError()
    {
        var (host, port) = CreateHost();
        try
        {
            var result = await McpConnectionProbe.CallToolAsync("http://127.0.0.1:" + port.ToString() + "/mcp/", "probe-token-123", "vex_missing");
            Assert.False(result.Success);
            Assert.Equal(Lang.McpConnectionProbe.McpAuditFailed, result.StatusKey);
            Assert.Contains("Unknown tool", result.Detail);
        }
        finally
        {
            host.Dispose();
        }
    }

    [Fact]
    public async Task CallToolAsync_EmptyEndpointReportsServiceRequired()
    {
        var result = await McpConnectionProbe.CallToolAsync(string.Empty, "t", "vex_ping", CancellationToken.None);
        Assert.Equal(Lang.McpConnectionProbe.McpServiceRequired, result.StatusKey);
    }
}
