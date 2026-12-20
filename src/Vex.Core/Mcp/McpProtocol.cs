using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using System.Text.Json;

namespace Vex.Core.Mcp;

public interface IMcpConfirmationGate
{
    bool RequiresConfirmation(string toolName);

    bool Confirm(string toolName, string argumentsJson);
}

public interface IMcpTool
{
    string Name { get; }

    string Description { get; }

    string InputSchema => "{\"type\":\"object\",\"properties\":{},\"required\":[]}";

    string Invoke(string argumentsJson);
}

public sealed class McpToolRegistry
{
    private readonly Dictionary<string, IMcpTool> _tools = new(StringComparer.Ordinal);

    public void Register(IMcpTool tool)
    {
        if (string.IsNullOrWhiteSpace(tool.Name))
        {
            throw new ArgumentException("工具名不能为空。", nameof(tool));
        }
        _tools[tool.Name] = tool;
    }

    public IReadOnlyList<IMcpTool> Tools => _tools.Values.ToList();

    public IMcpTool? Find(string name) =>
        _tools.TryGetValue(name, out var tool) ? tool : null;
}

public sealed class McpProtocol
{
    public const string ProtocolVersion = "2025-06-18";
    private const string ServerName = "vex";
    private const string ServerVersion = "0.1.0";

    private readonly McpToolRegistry _registry;
    private readonly IMcpConfirmationGate? _confirmationGate;

    public McpProtocol(McpToolRegistry registry, IMcpConfirmationGate? confirmationGate = null)
    {
        _registry = registry;
        _confirmationGate = confirmationGate;
    }

    public string? Dispatch(string requestJson)
    {
        JsonDocument document;
        try
        {
            document = JsonDocument.Parse(requestJson);
        }
        catch (JsonException)
        {
            return ErrorRaw("null", -32700, "Parse error");
        }

        using var _ = document;
        var root = document.RootElement;
        if (root.ValueKind != JsonValueKind.Object || !root.TryGetProperty("id", out var idElement))
        {
            return null;
        }
        var idRaw = idElement.GetRawText();

        if (!root.TryGetProperty("method", out var methodElement) || methodElement.ValueKind != JsonValueKind.String)
        {
            return ErrorRaw(idRaw, -32600, "Invalid Request");
        }
        var method = methodElement.GetString() ?? string.Empty;

        var paramsElement = root.TryGetProperty("params", out var parameter) && parameter.ValueKind == JsonValueKind.Object
            ? parameter
            : (JsonElement?)null;

        return method switch
        {
            "initialize" => InitializeRaw(idRaw),
            "ping" => ResultRaw(idRaw, "{}"),
            "tools/list" => ToolsListRaw(idRaw),
            "tools/call" => ToolsCall(idRaw, paramsElement),
            _ => ErrorRaw(idRaw, -32601, "Method not found: " + method),
        };
    }

    private string InitializeRaw(string idRaw)
    {
        var capabilities = "{\"tools\":{\"listChanged\":false}}";
        var serverInfo = "{\"name\":\"" + ServerName + "\",\"version\":\"" + ServerVersion + "\"}";
        return ResultRaw(idRaw, "{\"protocolVersion\":\"" + ProtocolVersion + "\",\"capabilities\":" + capabilities + ",\"serverInfo\":" + serverInfo + "}");
    }

    private string ToolsListRaw(string idRaw)
    {
        var builder = new StringBuilder("{\"tools\":[");
        var first = true;
        foreach (var tool in _registry.Tools)
        {
            if (!first)
            {
                builder.Append(',');
            }
            first = false;
            builder.Append("{\"name\":").Append(JsonEncodedString(tool.Name));
            builder.Append(",\"description\":").Append(JsonEncodedString(tool.Description));
            builder.Append(",\"inputSchema\":").Append(string.IsNullOrWhiteSpace(tool.InputSchema) ? "{}" : tool.InputSchema);
            builder.Append('}');
        }
        builder.Append("]}");
        return ResultRaw(idRaw, builder.ToString());
    }

    private string ToolsCall(string idRaw, JsonElement? parameters)
    {
        if (parameters is null ||
            !parameters.Value.TryGetProperty("name", out var nameElement) ||
            nameElement.ValueKind != JsonValueKind.String)
        {
            return ErrorRaw(idRaw, -32602, "Invalid params: missing tool name");
        }
        var name = nameElement.GetString() ?? string.Empty;
        var tool = _registry.Find(name);
        if (tool is null)
        {
            return ToolErrorRaw(idRaw, "Unknown tool: " + name);
        }
        var arguments = parameters.Value.TryGetProperty("arguments", out var args) && args.ValueKind == JsonValueKind.Object
            ? args.GetRawText()
            : "{}";
        if (_confirmationGate is { } gate && gate.RequiresConfirmation(name) && gate.Confirm(name, arguments) is false)
        {
            return ToolErrorRaw(idRaw, "rejected: user denied MCP operation " + name);
        }
        try
        {
            var content = tool.Invoke(arguments);
            return ToolResultRaw(idRaw, content);
        }
        catch (Exception exception)
        {
            CodeWF.Toolkit.Logging.Logger.Warn($"[Mcp.Tool] {name}: {exception.GetType().Name}", exception);
            return ToolErrorRaw(idRaw, exception.Message);
        }
    }

    private static string ToolResultRaw(string idRaw, string content)
    {
        return ResultRaw(idRaw, "{\"content\":[{\"type\":\"text\",\"text\":" + JsonEncodedString(content) + "}],\"isError\":false}");
    }

    private static string ToolErrorRaw(string idRaw, string message)
    {
        return ResultRaw(idRaw, "{\"content\":[{\"type\":\"text\",\"text\":" + JsonEncodedString(message) + "}],\"isError\":true}");
    }

    private static string ResultRaw(string idRaw, string resultJson)
    {
        return "{\"jsonrpc\":\"2.0\",\"id\":" + idRaw + ",\"result\":" + resultJson + "}";
    }

    private static string ErrorRaw(string idRaw, int code, string message)
    {
        return "{\"jsonrpc\":\"2.0\",\"id\":" + idRaw + ",\"error\":{\"code\":" + code.ToString(System.Globalization.CultureInfo.InvariantCulture) + ",\"message\":" + JsonEncodedString(message) + "}}";
    }

    private static string JsonEncodedString(string value)
    {
        var encoded = System.Text.Encodings.Web.JavaScriptEncoder.Default.Encode(value);
        return "\"" + encoded + "\"";
    }
}
