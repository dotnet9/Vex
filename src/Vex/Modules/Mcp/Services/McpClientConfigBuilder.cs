using System.Collections.Generic;
using System.Text.Json;

namespace Vex.Modules.Mcp.Services;

public static class McpClientConfigBuilder
{
    private static readonly JsonSerializerOptions JsonOptions = new() { WriteIndented = true };

    public static string BuildHttpConfig(string endpoint, string token)
    {
        return JsonSerializer.Serialize(new
        {
            mcpServers = new
            {
                vex = new
                {
                    url = endpoint,
                    headers = new Dictionary<string, string>
                    {
                        ["Authorization"] = "Bearer " + token,
                    },
                },
            },
        }, JsonOptions);
    }

    public static string BuildStdioConfig(string executable, string token)
    {
        return JsonSerializer.Serialize(new
        {
            mcpServers = new
            {
                vex = new
                {
                    command = executable,
                    args = new[] { "--mcp-bridge" },
                    env = new Dictionary<string, string>
                    {
                        ["VEX_MCP_TOKEN"] = token,
                    },
                },
            },
        }, JsonOptions);
    }

    public static string DefaultExecutable()
    {
        return typeof(McpClientConfigBuilder).Assembly.Location is { Length: > 0 } assemblyPath
            ? System.IO.Path.ChangeExtension(assemblyPath, ".exe")
            : "Vex.exe";
    }
}
