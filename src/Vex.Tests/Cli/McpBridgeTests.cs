using System.Net.Http;
using System.Text;
using Vex.Cli;
using Vex.Core.Mcp;
using Vex.Modules.Mcp.Services;
using Xunit;

namespace Vex.Tests.Cli;

[Collection("VexSequential")]
public sealed class McpBridgeTests
{
    private const string Token = "bridge-token";

    private sealed class NoopTool : IMcpTool
    {
        public string Name => "noop";

        public string Description => "does nothing";

        public string InputSchema => "{}";

        public string Invoke(string argumentsJson) => "ok";
    }

    private static (McpHostService Host, int Port) CreateHost()
    {
        var registry = new McpToolRegistry();
        registry.Register(new NoopTool());
        var protocol = new McpProtocol(registry);
        var port = Random.Shared.Next(20000, 40000);
        var host = new McpHostService(protocol, new McpHostOptions
        {
            Port = port,
            Token = Token,
        });
        host.Start();
        return (host, port);
    }

    [Fact]
    public async Task SendAsync_RoundTripsToolCallThroughHost()
    {
        var (host, port) = CreateHost();
        try
        {
            using var client = new HttpClient();
            client.DefaultRequestHeaders.Add("Authorization", "Bearer " + Token);
            var request = "{\"jsonrpc\":\"2.0\",\"id\":1,\"method\":\"tools/call\",\"params\":{\"name\":\"noop\",\"arguments\":{}}}";
            var body = await McpBridge.SendAsync(client, McpBridge.ResolveEndpoint(["--mcp-bridge", port.ToString()]), request);
            Assert.Contains("\"result\"", body);
            Assert.DoesNotContain("\"error\"", body);
        }
        finally
        {
            host.Stop();
        }
    }

    [Fact]
    public async Task SendAsync_BadTokenGetsUnauthorized()
    {
        var (host, port) = CreateHost();
        try
        {
            using var client = new HttpClient();
            client.DefaultRequestHeaders.Add("Authorization", "Bearer wrong-token");
            var request = new HttpRequestMessage(HttpMethod.Post, McpBridge.ResolveEndpoint(["--mcp-bridge", port.ToString()]))
            {
                Content = new StringContent("{}", Encoding.UTF8, "application/json"),
            };
            var response = await client.SendAsync(request);
            Assert.Equal(System.Net.HttpStatusCode.Unauthorized, response.StatusCode);
            Assert.Equal(1, host.RejectedCount);
        }
        finally
        {
            host.Stop();
        }
    }

    [Fact]
    public void ResolveEndpoint_DefaultsToConfiguredPort()
    {
        Assert.Equal("http://127.0.0.1:17891/mcp/", McpBridge.ResolveEndpoint(["--mcp-bridge"]));
        Assert.Equal("http://127.0.0.1:20000/mcp/", McpBridge.ResolveEndpoint(["--mcp-bridge", "20000"]));
    }

    [Fact]
    public void ResolveToken_PrefersArgumentOverEnvironment()
    {
        Assert.Equal("abc", McpBridge.ResolveToken(["--mcp-bridge", "17891", "abc"]));
        Assert.Equal(string.Empty, McpBridge.ResolveToken(["--mcp-bridge"]));
    }
}
