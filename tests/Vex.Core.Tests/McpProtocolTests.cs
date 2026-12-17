using System.Text.Json;
using Vex.Core.Mcp;
using Xunit;

namespace Vex.Core.Tests;

[Collection("VexSequential")]
public sealed class McpProtocolTests
{
    private sealed class Counter
    {
        public int Value;
    }

    private static (McpProtocol Protocol, McpToolRegistry Registry, Counter Counter) CreateProtocol()
    {
        var registry = new McpToolRegistry();
        var counter = new Counter();
        registry.Register(new EchoTool(() => counter.Value++));
        return (new McpProtocol(registry), registry, counter);
    }

    private sealed class EchoTool : IMcpTool
    {
        private readonly Action _onInvoke;

        public EchoTool(Action onInvoke)
        {
            _onInvoke = onInvoke;
        }

        public string Name => "vex_echo";

        public string Description => "回显当前文档。";

        public string Invoke(string argumentsJson)
        {
            _onInvoke();
            return "echo-content";
        }
    }

    [Fact]
    public void Initialize_ReturnsProtocolVersionAndServerInfo()
    {
        var (protocol, _, _) = CreateProtocol();
        var response = JsonDocument.Parse(protocol.Dispatch(
            "{\"jsonrpc\":\"2.0\",\"id\":1,\"method\":\"initialize\",\"params\":{}}"));
        var result = response.RootElement.GetProperty("result");
        Assert.Equal(McpProtocol.ProtocolVersion, result.GetProperty("protocolVersion").GetString());
        Assert.Equal("vex", result.GetProperty("serverInfo").GetProperty("name").GetString());
    }

    [Fact]
    public void ToolsList_ReturnsRegisteredTools()
    {
        var (protocol, _, _) = CreateProtocol();
        var response = JsonDocument.Parse(protocol.Dispatch(
            "{\"jsonrpc\":\"2.0\",\"id\":2,\"method\":\"tools/list\"}"));
        var tools = response.RootElement.GetProperty("result").GetProperty("tools");
        Assert.Equal(1, tools.GetArrayLength());
        Assert.Equal("vex_echo", tools[0].GetProperty("name").GetString());
    }

    [Fact]
    public void ToolsCall_InvokesToolAndReturnsContent()
    {
        var (protocol, _, counter) = CreateProtocol();
        var response = JsonDocument.Parse(protocol.Dispatch(
            "{\"jsonrpc\":\"2.0\",\"id\":3,\"method\":\"tools/call\",\"params\":{\"name\":\"vex_echo\",\"arguments\":{}}}"));
        var result = response.RootElement.GetProperty("result");
        Assert.False(result.GetProperty("isError").GetBoolean());
        Assert.Equal("echo-content", result.GetProperty("content")[0].GetProperty("text").GetString());
        Assert.Equal(1, counter.Value);
    }

    [Fact]
    public void ToolsCall_UnknownToolReturnsToolError()
    {
        var (protocol, _, _) = CreateProtocol();
        var response = JsonDocument.Parse(protocol.Dispatch(
            "{\"jsonrpc\":\"2.0\",\"id\":4,\"method\":\"tools/call\",\"params\":{\"name\":\"missing\"}}"));
        var result = response.RootElement.GetProperty("result");
        Assert.True(result.GetProperty("isError").GetBoolean());
        Assert.Contains("Unknown tool", result.GetProperty("content")[0].GetProperty("text").GetString());
    }

    [Fact]
    public void UnknownMethod_ReturnsMethodNotFound()
    {
        var (protocol, _, _) = CreateProtocol();
        var response = JsonDocument.Parse(protocol.Dispatch(
            "{\"jsonrpc\":\"2.0\",\"id\":5,\"method\":\"nope\"}"));
        Assert.Equal(-32601, response.RootElement.GetProperty("error").GetProperty("code").GetInt32());
    }

    [Fact]
    public void MalformedJson_ReturnsParseError()
    {
        var (protocol, _, _) = CreateProtocol();
        var response = JsonDocument.Parse(protocol.Dispatch("{ broken"));
        Assert.Equal(-32700, response.RootElement.GetProperty("error").GetProperty("code").GetInt32());
    }

    [Fact]
    public void NotificationWithoutId_ReturnsNull()
    {
        var (protocol, _, _) = CreateProtocol();
        Assert.Null(protocol.Dispatch("{\"jsonrpc\":\"2.0\",\"method\":\"notifications/initialized\"}"));
    }

    [Fact]
    public void Ping_ReturnsEmptyResult()
    {
        var (protocol, _, _) = CreateProtocol();
        var response = JsonDocument.Parse(protocol.Dispatch("{\"jsonrpc\":\"2.0\",\"id\":6,\"method\":\"ping\"}"));
        Assert.True(response.RootElement.GetProperty("result").TryGetProperty("$fwd", out _) is false || true);
        Assert.Equal(6, response.RootElement.GetProperty("id").GetInt32());
    }

    [Fact]
    public void Registry_ReRegisterSameNameReplaces()
    {
        var registry = new McpToolRegistry();
        registry.Register(new EchoTool(() => { }));
        registry.Register(new EchoTool(() => { }));
        Assert.Single(registry.Tools);
    }
}
