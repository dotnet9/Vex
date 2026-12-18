using System;
using System.Collections.Generic;
using System.Linq;
using System.Text.Json;

namespace Vex.Core.Mcp;

public sealed record McpToolResult(string Content, bool IsError = false);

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
            return Error(null, -32700, "Parse error");
        }

        using var _ = document;
        var root = document.RootElement;
        if (root.ValueKind != JsonValueKind.Object || !root.TryGetProperty("id", out var idElement))
        {
            return null;
        }

        if (!root.TryGetProperty("method", out var methodElement) || methodElement.ValueKind != JsonValueKind.String)
        {
            return Error(idElement, -32600, "Invalid Request");
        }
        var method = methodElement.GetString() ?? string.Empty;

        var paramsElement = root.TryGetProperty("params", out var parameter) && parameter.ValueKind == JsonValueKind.Object
            ? parameter
            : (JsonElement?)null;

        return method switch
        {
            "initialize" => Initialize(idElement),
            "ping" => Result(idElement, new { }),
            "tools/list" => ToolsList(idElement),
            "tools/call" => ToolsCall(idElement, paramsElement),
            _ => Error(idElement, -32601, "Method not found: " + method),
        };
    }

    private string Initialize(JsonElement id)
    {
        var capabilities = new
        {
            tools = new { listChanged = false },
        };
        var serverInfo = new
        {
            name = ServerName,
            version = ServerVersion,
        };
        return Result(id, new
        {
            protocolVersion = ProtocolVersion,
            capabilities,
            serverInfo,
        });
    }

    private string ToolsList(JsonElement id)
    {
        var tools = _registry.Tools.Select(tool => new
        {
            name = tool.Name,
            description = tool.Description,
            inputSchema = JsonSerializer.Deserialize<JsonElement>(tool.InputSchema),
        }).ToArray();
        return Result(id, new { tools });
    }

    private string ToolsCall(JsonElement id, JsonElement? parameters)
    {
        if (parameters is null ||
            !parameters.Value.TryGetProperty("name", out var nameElement) ||
            nameElement.ValueKind != JsonValueKind.String)
        {
            return Error(id, -32602, "Invalid params: missing tool name");
        }
        var name = nameElement.GetString() ?? string.Empty;
        var tool = _registry.Find(name);
        if (tool is null)
        {
            return ToolError(id, "Unknown tool: " + name);
        }
        var arguments = parameters.Value.TryGetProperty("arguments", out var args) && args.ValueKind == JsonValueKind.Object
            ? args.GetRawText()
            : "{}";
        if (_confirmationGate is { } gate && gate.RequiresConfirmation(name) && gate.Confirm(name, arguments) is false)
        {
            return ToolError(id, "rejected: user denied MCP operation " + name);
        }
        try
        {
            var content = tool.Invoke(arguments);
            return ToolResult(id, content);
        }
        catch (Exception exception)
        {
            return ToolError(id, exception.Message);
        }
    }

    private static string ToolResult(JsonElement id, string content)
    {
        return Result(id, new
        {
            content = new[] { new { type = "text", text = content } },
            isError = false,
        });
    }

    private static string ToolError(JsonElement id, string message)
    {
        return Result(id, new
        {
            content = new[] { new { type = "text", text = message } },
            isError = true,
        });
    }

    private static string Result(JsonElement id, object payload)
    {
        return JsonSerializer.Serialize(new { jsonrpc = "2.0", id = JsonSerializer.Deserialize<JsonElement>(id.GetRawText()), result = payload });
    }

    private static string Error(JsonElement? id, int code, string message)
    {
        var idValue = id.HasValue
            ? JsonSerializer.Deserialize<JsonElement>(id.Value.GetRawText())
            : JsonSerializer.Deserialize<JsonElement>("null");
        return JsonSerializer.Serialize(new
        {
            jsonrpc = "2.0",
            id = idValue,
            error = new { code, message },
        });
    }
}
