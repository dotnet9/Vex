using System;
using System.IO;
using System.Net;
using System.Net.Http;
using System.Text;
using System.Threading;
using System.Threading.Tasks;

namespace Vex.Modules.Mcp.Services;

public sealed record McpProbeResult(bool Success, string StatusKey, string Detail = "");

public static class McpConnectionProbe
{
    public static async Task<McpProbeResult> ProbeAsync(string endpoint, string token, CancellationToken cancellation = default)
    {
        if (string.IsNullOrWhiteSpace(endpoint))
        {
            return new McpProbeResult(false, Lang.McpConnectionProbe.McpTestNotRunning);
        }
        return await CallAsync(endpoint, token, "{\"jsonrpc\":\"2.0\",\"id\":1,\"method\":\"initialize\",\"params\":{}}", cancellation)
            .ConfigureAwait(false);
    }

    public static async Task<McpProbeResult> CallToolAsync(string endpoint, string token, string tool, CancellationToken cancellation = default)
    {
        if (string.IsNullOrWhiteSpace(endpoint))
        {
            return new McpProbeResult(false, Lang.McpConnectionProbe.McpServiceRequired);
        }
        var body = "{\"jsonrpc\":\"2.0\",\"id\":2,\"method\":\"tools/call\",\"params\":{\"name\":\"" + tool + "\",\"arguments\":{}}}";
        return await CallAsync(endpoint, token, body, cancellation).ConfigureAwait(false);
    }

    public static async Task<McpProbeResult> CallStdioToolAsync(string executable, string token, string tool,
        CancellationToken cancellation = default)
    {
        try
        {
            using var process = new System.Diagnostics.Process();
            process.StartInfo = new System.Diagnostics.ProcessStartInfo
            {
                FileName = executable,
                Arguments = "--mcp-bridge",
                UseShellExecute = false,
                RedirectStandardInput = true,
                RedirectStandardOutput = true,
                RedirectStandardError = true,
                CreateNoWindow = true,
            };
            if (token.Length > 0) process.StartInfo.Environment["VEX_MCP_TOKEN"] = token;
            if (!process.Start())
            {
                return new McpProbeResult(false, Lang.McpConnectionProbe.McpTestNotRunning);
            }
            try
            {
                using var timeout = CancellationTokenSource.CreateLinkedTokenSource(cancellation);
                timeout.CancelAfter(TimeSpan.FromSeconds(12));
                await process.StandardInput.WriteLineAsync(
                    "{\"jsonrpc\":\"2.0\",\"id\":1,\"method\":\"initialize\",\"params\":{\"protocolVersion\":\"2025-03-26\",\"capabilities\":{},\"clientInfo\":{\"name\":\"vex-probe\",\"version\":\"1\"}}}").ConfigureAwait(false);
                await process.StandardInput.WriteLineAsync("{\"jsonrpc\":\"2.0\",\"method\":\"notifications/initialized\"}").ConfigureAwait(false);
                await process.StandardInput.WriteLineAsync(
                    "{\"jsonrpc\":\"2.0\",\"id\":2,\"method\":\"tools/call\",\"params\":{\"name\":\"" + tool + "\",\"arguments\":{}}}").ConfigureAwait(false);
                await process.StandardInput.FlushAsync().ConfigureAwait(false);
                var response = await ReadResponseAsync(process.StandardOutput, timeout.Token).ConfigureAwait(false);
                if (response is null)
                {
                    return new McpProbeResult(false, Lang.McpConnectionProbe.McpTestTimeout);
                }
                return ExtractError(response) is { Length: > 0 } error
                    ? new McpProbeResult(false, Lang.McpConnectionProbe.McpAuditFailed, error)
                    : new McpProbeResult(true, Lang.McpConnectionProbe.McpTestSuccess);
            }
            finally
            {
                try
                {
                    process.Kill(entireProcessTree: true);
                }
                catch (Exception killError)
                {
                    CodeWF.Toolkit.Logging.Logger.Warn($"[McpProbe.Stdio] {killError.Message}");
                }
            }
        }
        catch (Exception error)
        {
            CodeWF.Toolkit.Logging.Logger.Warn($"[McpProbe.Stdio] {error}", error);
            return new McpProbeResult(false, Lang.McpConnectionProbe.McpTestNotRunning);
        }
    }

    private static async Task<string?> ReadResponseAsync(StreamReader output, CancellationToken cancellation)
    {
        while (await output.ReadLineAsync(cancellation).ConfigureAwait(false) is { } line)
        {
            if (!line.Contains("\"id\":2", StringComparison.Ordinal)) continue;
            return line;
        }
        return null;
    }

    private static async Task<McpProbeResult> CallAsync(string endpoint, string token, string body, CancellationToken cancellation)
    {
        try
        {
            using var http = new HttpClient { Timeout = TimeSpan.FromSeconds(5) };
            using var request = new HttpRequestMessage(HttpMethod.Post, endpoint);
            request.Headers.Add("Authorization", "Bearer " + token);
            request.Content = new StringContent(body, Encoding.UTF8, "application/json");
            using var response = await http.SendAsync(request, cancellation).ConfigureAwait(false);
            var content = await response.Content.ReadAsStringAsync(cancellation).ConfigureAwait(false);
            if (response.StatusCode == HttpStatusCode.Unauthorized)
            {
                return new McpProbeResult(false, Lang.McpConnectionProbe.McpTestUnauthorized);
            }
            if (!response.IsSuccessStatusCode)
            {
                return new McpProbeResult(false, Lang.McpConnectionProbe.McpTestFailedHttp, ((int)response.StatusCode).ToString(System.Globalization.CultureInfo.InvariantCulture));
            }
            if (!content.Contains("protocolVersion") && !content.Contains("content"))
            {
                return new McpProbeResult(false, Lang.McpConnectionProbe.McpTestFailedHttp, "0");
            }
            return ExtractError(content) is { Length: > 0 } error
                ? new McpProbeResult(false, Lang.McpConnectionProbe.McpAuditFailed, error)
                : new McpProbeResult(true, Lang.McpConnectionProbe.McpTestSuccess);
        }
        catch (HttpRequestException)
        {
            return new McpProbeResult(false, Lang.McpConnectionProbe.McpTestNotRunning);
        }
        catch (TaskCanceledException)
        {
            return new McpProbeResult(false, Lang.McpConnectionProbe.McpTestTimeout);
        }
        catch (Exception error)
        {
            CodeWF.Toolkit.Logging.Logger.Warn($"[McpProbe] {error}", error);
            return new McpProbeResult(false, Lang.McpConnectionProbe.McpTestTimeout);
        }
    }

    private static string ExtractError(string content)
    {
        try
        {
            using var document = System.Text.Json.JsonDocument.Parse(content);
            if (document.RootElement.TryGetProperty("result", out var result)
                && result.TryGetProperty("isError", out var isError)
                && isError.ValueKind == System.Text.Json.JsonValueKind.True
                && result.TryGetProperty("content", out var contentArray)
                && contentArray.ValueKind == System.Text.Json.JsonValueKind.Array
                && contentArray.GetArrayLength() > 0
                && contentArray[0].TryGetProperty("text", out var text))
            {
                return text.GetString() ?? string.Empty;
            }
            if (document.RootElement.TryGetProperty("error", out var rpcError)
                && rpcError.TryGetProperty("message", out var message))
            {
                return message.GetString() ?? string.Empty;
            }
        }
        catch (System.Text.Json.JsonException error)
        {
            CodeWF.Toolkit.Logging.Logger.Warn($"[McpProbe.Json] {error.GetType().Name}");
        }
        return string.Empty;
    }
}
