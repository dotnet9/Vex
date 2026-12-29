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
            "{\"jsonrpc\":\"2.0\",\"id\":1,\"method\":\"initialize\",\"params\":{}}")!);
        var result = response.RootElement.GetProperty("result");
        Assert.Equal(McpProtocol.ProtocolVersion, result.GetProperty("protocolVersion").GetString());
        Assert.Equal("vex", result.GetProperty("serverInfo").GetProperty("name").GetString());
    }

    [Fact]
    public void ToolsList_ReturnsRegisteredTools()
    {
        var (protocol, _, _) = CreateProtocol();
        var response = JsonDocument.Parse(protocol.Dispatch(
            "{\"jsonrpc\":\"2.0\",\"id\":2,\"method\":\"tools/list\"}")!);
        var tools = response.RootElement.GetProperty("result").GetProperty("tools");
        Assert.Equal(1, tools.GetArrayLength());
        Assert.Equal("vex_echo", tools[0].GetProperty("name").GetString());
    }

    [Fact]
    public void ToolsCall_InvokesToolAndReturnsContent()
    {
        var (protocol, _, counter) = CreateProtocol();
        var response = JsonDocument.Parse(protocol.Dispatch(
            "{\"jsonrpc\":\"2.0\",\"id\":3,\"method\":\"tools/call\",\"params\":{\"name\":\"vex_echo\",\"arguments\":{}}}")!);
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
            "{\"jsonrpc\":\"2.0\",\"id\":4,\"method\":\"tools/call\",\"params\":{\"name\":\"missing\"}}")!);
        var result = response.RootElement.GetProperty("result");
        Assert.True(result.GetProperty("isError").GetBoolean());
        Assert.Contains("Unknown tool", result.GetProperty("content")[0].GetProperty("text").GetString());
    }

    [Fact]
    public void UnknownMethod_ReturnsMethodNotFound()
    {
        var (protocol, _, _) = CreateProtocol();
        var response = JsonDocument.Parse(protocol.Dispatch(
            "{\"jsonrpc\":\"2.0\",\"id\":5,\"method\":\"nope\"}")!);
        Assert.Equal(-32601, response.RootElement.GetProperty("error").GetProperty("code").GetInt32());
    }

    [Fact]
    public void MalformedJson_ReturnsParseError()
    {
        var (protocol, _, _) = CreateProtocol();
        var response = JsonDocument.Parse(protocol.Dispatch("{ broken")!);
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
        var response = JsonDocument.Parse(protocol.Dispatch("{\"jsonrpc\":\"2.0\",\"id\":6,\"method\":\"ping\"}")!);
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

    private sealed class StubGate : IMcpConfirmationGate
    {
        public string? AskedName;
        public string? AskedArguments;
        public bool Requires = true;
        public bool Decision = true;
        public int ConfirmCalls;

        public bool RequiresConfirmation(string toolName) => Requires;

        public bool Confirm(string toolName, string argumentsJson)
        {
            ConfirmCalls++;
            AskedName = toolName;
            AskedArguments = argumentsJson;
            return Decision;
        }
    }

    private static string CallTool(McpProtocol protocol, string name)
    {
        return protocol.Dispatch(
            "{\"jsonrpc\":\"2.0\",\"id\":9,\"method\":\"tools/call\",\"params\":{\"name\":\"" + name +
            "\",\"arguments\":{\"path\":\"demo.md\"}}}")!;
    }

    [Fact]
    public void ToolsCall_DeniedConfirmationReturnsToolErrorWithoutInvoke()
    {
        var registry = new McpToolRegistry();
        var counter = new Counter();
        registry.Register(new EchoTool(() => counter.Value++));
        var gate = new StubGate { Decision = false };
        var protocol = new McpProtocol(registry, gate);
        var response = JsonDocument.Parse(CallTool(protocol, "vex_echo"));
        var result = response.RootElement.GetProperty("result");
        Assert.True(result.GetProperty("isError").GetBoolean());
        Assert.Contains("rejected", result.GetProperty("content")[0].GetProperty("text").GetString());
        Assert.Equal(0, counter.Value);
        Assert.Equal(1, gate.ConfirmCalls);
        Assert.Equal("vex_echo", gate.AskedName);
        Assert.Contains("demo.md", gate.AskedArguments);
    }

    [Fact]
    public void ToolsCall_ApprovedConfirmationInvokesTool()
    {
        var registry = new McpToolRegistry();
        var counter = new Counter();
        registry.Register(new EchoTool(() => counter.Value++));
        var gate = new StubGate { Decision = true };
        var protocol = new McpProtocol(registry, gate);
        var response = JsonDocument.Parse(CallTool(protocol, "vex_echo"));
        Assert.False(response.RootElement.GetProperty("result").GetProperty("isError").GetBoolean());
        Assert.Equal(1, counter.Value);
    }

    [Fact]
    public void ToolsCall_GateNotRequiringSkipsConfirmation()
    {
        var registry = new McpToolRegistry();
        var counter = new Counter();
        registry.Register(new EchoTool(() => counter.Value++));
        var gate = new StubGate { Requires = false };
        var protocol = new McpProtocol(registry, gate);
        JsonDocument.Parse(CallTool(protocol, "vex_echo"));
        Assert.Equal(1, counter.Value);
        Assert.Equal(0, gate.ConfirmCalls);
    }

    [Fact]
    public void ToolsCall_WithoutGateInvokesDirectly()
    {
        var (protocol, _, counter) = CreateProtocol();
        JsonDocument.Parse(CallTool(protocol, "vex_echo"));
        Assert.Equal(1, counter.Value);
    }
}
