using System.Net;
using System.Net.Http;
using System.Runtime.CompilerServices;
using System.Text;
using System.Text.Json;
using System.Threading;

namespace Vex.Core.Ai;

public interface IAiChatClient
{
    IAsyncEnumerable<string> StreamChatAsync(AiEndpointConfig config, IReadOnlyList<AiChatMessage> messages, CancellationToken cancellationToken = default);
    Task<string> ChatAsync(AiEndpointConfig config, IReadOnlyList<AiChatMessage> messages, CancellationToken cancellationToken = default);
    Task<AiEndpointProbeResult> ProbeAsync(AiEndpointConfig config, CancellationToken cancellationToken = default);
    Task<IReadOnlyList<string>> ListModelsAsync(AiEndpointConfig config, CancellationToken cancellationToken = default);
}

public sealed class OpenAiCompatibleChatClient : IAiChatClient, IDisposable
{
    private const int FirstChunkTimeoutSeconds = 45;
    private const int ProbeTimeoutSeconds = 20;
    private const string DoneToken = "[DONE]";
    private readonly HttpClient _client;

    public OpenAiCompatibleChatClient() : this(null)
    {
    }

    public OpenAiCompatibleChatClient(HttpMessageHandler? handler)
    {
        _client = new HttpClient(handler ?? new SocketsHttpHandler())
        {
            Timeout = Timeout.InfiniteTimeSpan
        };
    }

    public void Dispose()
    {
        _client.Dispose();
    }

    public async IAsyncEnumerable<string> StreamChatAsync(AiEndpointConfig config, IReadOnlyList<AiChatMessage> messages, [EnumeratorCancellation] CancellationToken cancellationToken = default)
    {
        var request = CreateRequest(config, BuildBody(config, messages, stream: true), eventStream: true);
        using var response = await SendCoreAsync(request, cancellationToken).ConfigureAwait(false);
        await EnsureSuccessAsync(response, cancellationToken).ConfigureAwait(false);
        Stream stream;
        try
        {
            stream = await response.Content.ReadAsStreamAsync(cancellationToken).ConfigureAwait(false);
        }
        catch (Exception error) when (error is HttpRequestException or IOException)
        {
            CodeWF.Toolkit.Logging.Logger.Warn($"[AiChatClient] stream open: {error.Message}", error);
            throw new AiChatException(AiChatFailureKind.Network, "stream open failed");
        }
        using var reader = new StreamReader(stream, Encoding.UTF8);
        var parser = new SseParser();
        var buffer = new char[2048];
        var readCts = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);
        var done = false;
        try
        {
            var first = true;
            while (!done)
            {
                int read;
                try
                {
                    if (first) readCts.CancelAfter(TimeSpan.FromSeconds(FirstChunkTimeoutSeconds));
                    read = await reader.ReadAsync(buffer.AsMemory(), readCts.Token).ConfigureAwait(false);
                    if (first)
                    {
                        readCts.CancelAfter(Timeout.InfiniteTimeSpan);
                        first = false;
                    }
                }
                catch (OperationCanceledException error) when (!cancellationToken.IsCancellationRequested)
                {
                    CodeWF.Toolkit.Logging.Logger.Warn($"[AiChatClient] first chunk timeout: {error.Message}", error);
                    throw new AiChatException(AiChatFailureKind.Timeout, "first chunk timeout");
                }
                catch (Exception error) when (error is HttpRequestException or IOException)
                {
                    CodeWF.Toolkit.Logging.Logger.Warn($"[AiChatClient] stream read: {error.Message}", error);
                    throw new AiChatException(AiChatFailureKind.Network, "stream interrupted");
                }
                if (read == 0) break;
                string text;
                try
                {
                    text = new string(buffer, 0, read);
                }
                catch (Exception error) when (error is HttpRequestException or IOException)
                {
                    CodeWF.Toolkit.Logging.Logger.Warn($"[AiChatClient] stream read: {error.Message}", error);
                    throw new AiChatException(AiChatFailureKind.Network, "stream interrupted");
                }
                foreach (var payload in parser.Feed(text))
                {
                    if (payload == DoneToken)
                    {
                        done = true;
                        break;
                    }
                    var delta = ExtractDelta(payload);
                    if (!string.IsNullOrEmpty(delta)) yield return delta;
                }
            }
            if (!done)
            {
                foreach (var payload in parser.Flush())
                {
                    if (payload == DoneToken) break;
                    var delta = ExtractDelta(payload);
                    if (!string.IsNullOrEmpty(delta)) yield return delta;
                }
            }
        }
        finally
        {
            readCts.Dispose();
        }
    }

    public async Task<string> ChatAsync(AiEndpointConfig config, IReadOnlyList<AiChatMessage> messages, CancellationToken cancellationToken = default)
    {
        var request = CreateRequest(config, BuildBody(config, messages, stream: false), eventStream: false);
        using var response = await SendCoreAsync(request, cancellationToken).ConfigureAwait(false);
        await EnsureSuccessAsync(response, cancellationToken).ConfigureAwait(false);
        var body = await response.Content.ReadAsStringAsync(cancellationToken).ConfigureAwait(false);
        var content = ParseMessageContent(body);
        if (string.IsNullOrEmpty(content)) throw new AiChatException(AiChatFailureKind.Protocol, "empty response");
        return content;
    }

    public async Task<IReadOnlyList<string>> ListModelsAsync(AiEndpointConfig config, CancellationToken cancellationToken = default)
    {
        var request = new HttpRequestMessage(HttpMethod.Get, new Uri(BuildModelsUrl(config.BaseUrl)));
        request.Headers.TryAddWithoutValidation("Authorization", "Bearer " + config.ApiKey);
        using var response = await SendCoreAsync(request, cancellationToken).ConfigureAwait(false);
        await EnsureSuccessAsync(response, cancellationToken).ConfigureAwait(false);
        var body = await response.Content.ReadAsStringAsync(cancellationToken).ConfigureAwait(false);
        return ParseModelIds(body);
    }

    internal static string BuildModelsUrl(string baseUrl)
    {
        var trimmed = baseUrl.Trim().TrimEnd('/');
        return trimmed.EndsWith("/chat/completions", StringComparison.Ordinal)
            ? trimmed[..^"/chat/completions".Length] + "/models"
            : trimmed + "/models";
    }

    private static IReadOnlyList<string> ParseModelIds(string body)
    {
        try
        {
            using var document = JsonDocument.Parse(body);
            if (!document.RootElement.TryGetProperty("data", out var data) || data.ValueKind != JsonValueKind.Array) return [];
            return data.EnumerateArray()
                .Select(item => item.TryGetProperty("id", out var id) ? id.GetString() : null)
                .Where(id => !string.IsNullOrEmpty(id))
                .Cast<string>()
                .ToList();
        }
        catch (JsonException error)
        {
            CodeWF.Toolkit.Logging.Logger.Debug($"[AiChatClient] models parse: {error.Message}");
            throw new AiChatException(AiChatFailureKind.Protocol, "models parse failed");
        }
    }

    public async Task<AiEndpointProbeResult> ProbeAsync(AiEndpointConfig config, CancellationToken cancellationToken = default)
    {
        try
        {
            using var probeCts = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);
            probeCts.CancelAfter(TimeSpan.FromSeconds(ProbeTimeoutSeconds));
            await ChatAsync(config, [new AiChatMessage("user", "ping")], probeCts.Token).ConfigureAwait(false);
            return new AiEndpointProbeResult(true, config.Model);
        }
        catch (AiChatException error)
        {
            CodeWF.Toolkit.Logging.Logger.Warn($"[AiChatClient] probe failed: {error.Message}", error);
            return new AiEndpointProbeResult(false, error.Message, error.Kind);
        }
        catch (OperationCanceledException error) when (!cancellationToken.IsCancellationRequested)
        {
            CodeWF.Toolkit.Logging.Logger.Warn($"[AiChatClient] probe timeout: {error.Message}", error);
            return new AiEndpointProbeResult(false, "timeout", AiChatFailureKind.Timeout);
        }
    }

    internal static string BuildCompletionsUrl(string baseUrl)
    {
        var trimmed = baseUrl.Trim().TrimEnd('/');
        return trimmed.EndsWith("/chat/completions", StringComparison.Ordinal) ? trimmed : trimmed + "/chat/completions";
    }

    private static string BuildBody(AiEndpointConfig config, IReadOnlyList<AiChatMessage> messages, bool stream)
    {
        var wire = new AiChatWireRequest(
            config.Model,
            messages.Select(message => new AiChatWireMessage(message.Role, message.Content)).ToList(),
            stream,
            config.Temperature);
        return JsonSerializer.Serialize(wire, AiJsonContext.Default.AiChatWireRequest);
    }

    private static HttpRequestMessage CreateRequest(AiEndpointConfig config, string body, bool eventStream)
    {
        var request = new HttpRequestMessage(HttpMethod.Post, new Uri(BuildCompletionsUrl(config.BaseUrl)));
        request.Headers.TryAddWithoutValidation("Authorization", "Bearer " + config.ApiKey);
        if (eventStream) request.Headers.Accept.Add(new System.Net.Http.Headers.MediaTypeWithQualityHeaderValue("text/event-stream"));
        request.Content = new StringContent(body, Encoding.UTF8, "application/json");
        return request;
    }

    private async Task<HttpResponseMessage> SendCoreAsync(HttpRequestMessage request, CancellationToken cancellationToken)
    {
        try
        {
            return await _client.SendAsync(request, HttpCompletionOption.ResponseHeadersRead, cancellationToken).ConfigureAwait(false);
        }
        catch (HttpRequestException error)
        {
            CodeWF.Toolkit.Logging.Logger.Warn($"[AiChatClient] {error.Message}", error);
            throw new AiChatException(AiChatFailureKind.Network, $"connect failed: {error.Message}");
        }
        catch (OperationCanceledException error) when (!cancellationToken.IsCancellationRequested)
        {
            CodeWF.Toolkit.Logging.Logger.Warn($"[AiChatClient] {error.Message}", error);
            throw new AiChatException(AiChatFailureKind.Timeout, "connect timeout");
        }
    }

    private async Task EnsureSuccessAsync(HttpResponseMessage response, CancellationToken cancellationToken)
    {
        if (response.IsSuccessStatusCode) return;
        var body = await response.Content.ReadAsStringAsync(cancellationToken).ConfigureAwait(false);
        var message = body;
        try
        {
            message = JsonSerializer.Deserialize(body, AiJsonContext.Default.AiChatWireError)?.Error?.Message ?? body;
        }
        catch (JsonException error)
        {
            CodeWF.Toolkit.Logging.Logger.Debug($"[AiChatClient] {error.Message}");
        }
        if (message.Length > 300) message = message[..300];
        var kind = response.StatusCode is HttpStatusCode.Unauthorized or HttpStatusCode.Forbidden ? AiChatFailureKind.Auth : AiChatFailureKind.Rejected;
        CodeWF.Toolkit.Logging.Logger.Warn($"[AiChatClient] HTTP {(int)response.StatusCode} {message}");
        throw new AiChatException(kind, $"HTTP {(int)response.StatusCode} {message}");
    }

    private static string? ExtractDelta(string payload)
    {
        try
        {
            var chunk = JsonSerializer.Deserialize(payload, AiJsonContext.Default.AiChatWireChunk);
            if (chunk?.Choices is not { Count: > 0 } choices) return null;
            return choices[0].Delta?.Content ?? choices[0].Message?.Content;
        }
        catch (JsonException error)
        {
            CodeWF.Toolkit.Logging.Logger.Debug($"[AiChatClient] {error.Message}");
            return null;
        }
    }

    private static string? ParseMessageContent(string body)
    {
        try
        {
            var chunk = JsonSerializer.Deserialize(body, AiJsonContext.Default.AiChatWireChunk);
            if (chunk?.Choices is not { Count: > 0 } choices) return null;
            return choices[0].Message?.Content ?? choices[0].Delta?.Content;
        }
        catch (JsonException error)
        {
            CodeWF.Toolkit.Logging.Logger.Debug($"[AiChatClient] {error.Message}");
            throw new AiChatException(AiChatFailureKind.Protocol, "invalid response format");
        }
    }
}
