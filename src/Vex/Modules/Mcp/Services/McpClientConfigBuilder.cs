using System;
using System.IO;
using System.Text;
using System.Text.Json;

namespace Vex.Modules.Mcp.Services;

public static class McpClientConfigBuilder
{
    public static string BuildHttpConfig(string endpoint, string token)
    {
        using var stream = new MemoryStream();
        using (var writer = new Utf8JsonWriter(stream, new JsonWriterOptions { Indented = true }))
        {
            writer.WriteStartObject();
            writer.WriteStartObject("mcpServers");
            writer.WriteStartObject("vex");
            writer.WriteString("url", endpoint);
            writer.WriteStartObject("headers");
            writer.WriteString("Authorization", "Bearer " + token);
            writer.WriteEndObject();
            writer.WriteEndObject();
            writer.WriteEndObject();
            writer.WriteEndObject();
        }
        return Encoding.UTF8.GetString(stream.ToArray());
    }

    public static string BuildStdioConfig(string executable, string token)
    {
        using var stream = new MemoryStream();
        using (var writer = new Utf8JsonWriter(stream, new JsonWriterOptions { Indented = true }))
        {
            writer.WriteStartObject();
            writer.WriteStartObject("mcpServers");
            writer.WriteStartObject("vex");
            writer.WriteString("command", executable);
            writer.WriteStartArray("args");
            writer.WriteStringValue("--mcp-bridge");
            writer.WriteEndArray();
            writer.WriteStartObject("env");
            writer.WriteString("VEX_MCP_TOKEN", token);
            writer.WriteEndObject();
            writer.WriteEndObject();
            writer.WriteEndObject();
            writer.WriteEndObject();
        }
        return Encoding.UTF8.GetString(stream.ToArray());
    }

    public static string DefaultExecutable()
    {
        return typeof(McpClientConfigBuilder).Assembly.Location is { Length: > 0 } assemblyPath
            ? System.IO.Path.ChangeExtension(assemblyPath, ".exe")
            : "Vex.exe";
    }
}
