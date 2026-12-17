using System;
using System.IO;
using System.Net.Http;
using System.Text;
using System.Threading.Tasks;

namespace Vex.Cli;

public static class McpBridge
{
    public static int Run(string[] args)
    {
        try
        {
            var endpoint = ResolveEndpoint(args);
            var token = ResolveToken(args);
            RunLoop(endpoint, token).GetAwaiter().GetResult();
            return 0;
        }
        catch (Exception exception)
        {
            CodeWF.Toolkit.Logging.Logger.Warn($"[McpBridge] {exception}", exception);
            Console.Error.WriteLine("MCP-BRIDGE-ERROR " + exception.Message);
            return 1;
        }
    }

    public static string ResolveEndpoint(string[] args)
    {
        var port = args.Length > 1 && int.TryParse(args[1], out var parsed) ? parsed : 17891;
        return "http://127.0.0.1:" + port.ToString(System.Globalization.CultureInfo.InvariantCulture) + "/mcp/";
    }

    public static string ResolveToken(string[] args)
    {
        if (args.Length > 2 && args[2].Length > 0)
        {
            return args[2];
        }
        return Environment.GetEnvironmentVariable("VEX_MCP_TOKEN") ?? string.Empty;
    }

    public static async Task RunLoop(string endpoint, string token)
    {
        using var client = new HttpClient();
        client.DefaultRequestHeaders.Authorization = new System.Net.Http.Headers.AuthenticationHeaderValue("Bearer", token);
        while (Console.In.ReadLine() is { } line)
        {
            if (string.IsNullOrWhiteSpace(line))
            {
                continue;
            }
            var output = await SendAsync(client, endpoint, line);
            Console.Out.WriteLine(output);
            Console.Out.Flush();
        }
    }

    public static async Task<string> SendAsync(HttpClient client, string endpoint, string body)
    {
        using var content = new StringContent(body, Encoding.UTF8, "application/json");
        using var response = await client.PostAsync(endpoint, content);
        return await response.Content.ReadAsStringAsync();
    }
}
