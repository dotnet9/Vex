using System.Net;
using System.Net.Http;
using System.Text;
using Vex.Core.Mcp;
using Vex.Modules.Mcp.Services;
using Xunit;

namespace Vex.Tests.Services;

[Collection("VexSequential")]
public sealed class McpHostServiceTests : IDisposable
{
    private const string Token = "test-token-123";

    private sealed class NoopTool : IMcpTool
    {
        public string Name => "noop";

        public string Description => "Does nothing.";

        public string Invoke(string argumentsJson) => "ok";
    }

    public void Dispose()
    {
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
        return (host, port);
    }

    [Fact]
    public void Start_WithoutTokenThrows()
    {
        var registry = new McpToolRegistry();
        var host = new McpHostService(new McpProtocol(registry), new McpHostOptions { Token = " ", Port = Random.Shared.Next(20000, 40000) });
        Assert.Throws<InvalidOperationException>(() => host.Start());
    }

    [Fact]
    public async Task StartStop_IsRunningTransitions()
    {
        var (host, _) = CreateHost();
        Assert.False(host.IsRunning);
        host.Start();
        Assert.True(host.IsRunning);
        host.Stop();
        Assert.False(host.IsRunning);
    }

    [Fact]
    public async Task Dispatch_RequiresBearerToken()
    {
        var (host, port) = CreateHost();
        host.Start();
        try
        {
            using var client = new HttpClient();
            var request = new HttpRequestMessage(HttpMethod.Post, $"http://127.0.0.1:{port}/mcp/")
            {
                Content = new StringContent("{\"jsonrpc\":\"2.0\",\"id\":1,\"method\":\"ping\"}", Encoding.UTF8, "application/json"),
            };
            var response = await client.SendAsync(request);
            Assert.Equal(HttpStatusCode.Unauthorized, response.StatusCode);
            Assert.Equal(1, host.RejectedCount);
        }
        finally
        {
            host.Stop();
        }
    }

    [Fact]
    public async Task Dispatch_PingWithValidTokenReturnsResult()
    {
        var (host, port) = CreateHost();
        host.Start();
        try
        {
            using var client = new HttpClient();
            client.DefaultRequestHeaders.Add("Authorization", "Bearer " + Token);
            var request = new HttpRequestMessage(HttpMethod.Post, $"http://127.0.0.1:{port}/mcp/")
            {
                Content = new StringContent("{\"jsonrpc\":\"2.0\",\"id\":1,\"method\":\"ping\"}", Encoding.UTF8, "application/json"),
            };
            var response = await client.SendAsync(request);
            Assert.Equal(HttpStatusCode.OK, response.StatusCode);
            var body = await response.Content.ReadAsStringAsync();
            Assert.Contains("\"result\"", body);
            Assert.Equal(1, host.RequestCount);
        }
        finally
        {
            host.Stop();
        }
    }

    [Fact]
    public async Task Dispatch_WrongPathReturns404()
    {
        var (host, port) = CreateHost();
        host.Start();
        try
        {
            using var client = new HttpClient();
            client.DefaultRequestHeaders.Add("Authorization", "Bearer " + Token);
            var response = await client.GetAsync($"http://127.0.0.1:{port}/other/");
            Assert.Equal(HttpStatusCode.NotFound, response.StatusCode);
        }
        finally
        {
            host.Stop();
        }
    }

    [Fact]
    public async Task Dispatch_NotificationReturnsEmpty200()
    {
        var (host, port) = CreateHost();
        host.Start();
        try
        {
            using var client = new HttpClient();
            client.DefaultRequestHeaders.Add("Authorization", "Bearer " + Token);
            var request = new HttpRequestMessage(HttpMethod.Post, $"http://127.0.0.1:{port}/mcp/")
            {
                Content = new StringContent("{\"jsonrpc\":\"2.0\",\"method\":\"notifications/initialized\"}", Encoding.UTF8, "application/json"),
            };
            var response = await client.SendAsync(request);
            Assert.Equal(HttpStatusCode.OK, response.StatusCode);
            Assert.Equal(string.Empty, await response.Content.ReadAsStringAsync());
        }
        finally
        {
            host.Stop();
        }
    }
}
