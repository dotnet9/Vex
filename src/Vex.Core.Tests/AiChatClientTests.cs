using System.Net;
using System.Net.Http;
using System.Text;
using System.Text.Json;
using Vex.Core.Ai;
using Xunit;

namespace Vex.Core.Tests;

public sealed class AiChatClientTests
{
    private static readonly AiEndpointConfig Config = new("https://provider.example/v1", "test-key", "demo-model", 0.7);

    private static HttpResponseMessage Sse(string body)
    {
        return new HttpResponseMessage(HttpStatusCode.OK) { Content = new StringContent(body, Encoding.UTF8, "text/event-stream") };
    }

    private static HttpResponseMessage Json(string body, HttpStatusCode code = HttpStatusCode.OK)
    {
        return new HttpResponseMessage(code) { Content = new StringContent(body, Encoding.UTF8, "application/json") };
    }

    private static async Task<List<string>> CollectAsync(IAsyncEnumerable<string> source)
    {
        var items = new List<string>();
        await foreach (var item in source) items.Add(item);
        return items;
    }

    private sealed class StubHandler : HttpMessageHandler
    {
        private readonly Func<HttpRequestMessage, HttpResponseMessage> _respond;

        public StubHandler(Func<HttpRequestMessage, HttpResponseMessage> respond)
        {
            _respond = respond;
        }

        public List<HttpRequestMessage> Requests { get; } = [];

        public List<string> Bodies { get; } = [];

        protected override async Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
        {
            Requests.Add(request);
            if (request.Content is not null) Bodies.Add(await request.Content.ReadAsStringAsync(cancellationToken));
            return _respond(request);
        }
    }

    private sealed class InterruptedStream : Stream
    {
        private bool _first = true;

        public override bool CanRead => true;
        public override bool CanSeek => false;
        public override bool CanWrite => false;
        public override long Length => 64;
        public override long Position { get => 0; set => throw new NotSupportedException(); }

        public override int Read(byte[] buffer, int offset, int count)
        {
            if (_first)
            {
                _first = false;
                var payload = Encoding.UTF8.GetBytes("data: {\"choices\":[{\"delta\":{\"content\":\"你\"}}]}\n\n");
                Array.Copy(payload, 0, buffer, offset, Math.Min(payload.Length, count));
                return Math.Min(payload.Length, count);
            }
            throw new IOException("connection reset");
        }

        public override void Flush() { }
        public override long Seek(long offset, SeekOrigin origin) => throw new NotSupportedException();
        public override void SetLength(long value) => throw new NotSupportedException();
        public override void Write(byte[] buffer, int offset, int count) => throw new NotSupportedException();
    }

    private sealed class ThrowingHandler : HttpMessageHandler
    {
        private readonly Exception _error;

        public ThrowingHandler(Exception error)
        {
            _error = error;
        }

        protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
        {
            return Task.FromException<HttpResponseMessage>(_error);
        }
    }

    [Fact]
    public async Task StreamChatAsyncYieldsDeltasUntilDone()
    {
        var handler = new StubHandler(_ => Sse("data: {\"choices\":[{\"delta\":{\"content\":\"你\"}}]}\n\ndata: {\"choices\":[{\"delta\":{\"content\":\"好\"}}]}\n\ndata: [DONE]\n\n"));
        using var client = new OpenAiCompatibleChatClient(handler);
        var deltas = await CollectAsync(client.StreamChatAsync(Config, [new AiChatMessage("user", "hi")]));
        Assert.Equal(new[] { "你", "好" }, deltas);
        Assert.True(handler.Bodies[0].Contains("\"stream\":true"), handler.Bodies[0]);
        Assert.Contains("\"temperature\":0.7", handler.Bodies[0]);
        Assert.Contains("demo-model", handler.Bodies[0]);
        Assert.Equal("Bearer test-key", handler.Requests[0].Headers.TryGetValues("Authorization", out var values) ? values.First() : "");
    }

    [Fact]
    public async Task MalformedChunksAreSkippedButValidOnesFlow()
    {
        var handler = new StubHandler(_ => Sse("data: {broken\n\ndata: {\"choices\":[{\"delta\":{\"content\":\"ok\"}}]}\n\ndata: [DONE]\n\n"));
        using var client = new OpenAiCompatibleChatClient(handler);
        Assert.Equal(new[] { "ok" }, await CollectAsync(client.StreamChatAsync(Config, [new AiChatMessage("user", "hi")])));
    }

    [Fact]
    public async Task ChatAsyncReturnsMessageContent()
    {
        var handler = new StubHandler(_ => Json("{\"choices\":[{\"message\":{\"role\":\"assistant\",\"content\":\"答案\"},\"finish_reason\":\"stop\"}]}"));
        using var client = new OpenAiCompatibleChatClient(handler);
        Assert.Equal("答案", await client.ChatAsync(Config, [new AiChatMessage("user", "hi")]));
        Assert.False(handler.Bodies[0].Contains("\"stream\":true"));
    }

    [Fact]
    public async Task UnauthorizedMapsToAuthWithProviderDetail()
    {
        var handler = new StubHandler(_ => Json("{\"error\":{\"message\":\"Invalid API key\",\"type\":\"invalid_request_error\"}}", HttpStatusCode.Unauthorized));
        using var client = new OpenAiCompatibleChatClient(handler);
        var error = await Assert.ThrowsAsync<AiChatException>(() => client.ChatAsync(Config, [new AiChatMessage("user", "hi")]));
        Assert.Equal(AiChatFailureKind.Auth, error.Kind);
        Assert.Contains("Invalid API key", error.Message);
    }

    [Fact]
    public async Task PlainTextErrorFallsBackToRawBody()
    {
        var handler = new StubHandler(_ => new HttpResponseMessage(HttpStatusCode.BadGateway) { Content = new StringContent("upstream boom") });
        using var client = new OpenAiCompatibleChatClient(handler);
        var error = await Assert.ThrowsAsync<AiChatException>(() => client.ChatAsync(Config, [new AiChatMessage("user", "hi")]));
        Assert.Equal(AiChatFailureKind.Rejected, error.Kind);
        Assert.Contains("upstream boom", error.Message);
    }

    [Fact]
    public async Task ConnectionFailureMapsToNetwork()
    {
        using var client = new OpenAiCompatibleChatClient(new ThrowingHandler(new HttpRequestException("boom")));
        var error = await Assert.ThrowsAsync<AiChatException>(() => client.ChatAsync(Config, [new AiChatMessage("user", "hi")]));
        Assert.Equal(AiChatFailureKind.Network, error.Kind);
    }

    [Fact]
    public async Task UncancelledTimeoutMapsToTimeout()
    {
        using var client = new OpenAiCompatibleChatClient(new ThrowingHandler(new TaskCanceledException()));
        var error = await Assert.ThrowsAsync<AiChatException>(() => client.ChatAsync(Config, [new AiChatMessage("user", "hi")]));
        Assert.Equal(AiChatFailureKind.Timeout, error.Kind);
    }

    [Fact]
    public async Task CallerCancellationPropagatesAsCanceled()
    {
        var handler = new StubHandler(_ => Sse("data: {\"choices\":[{\"delta\":{\"content\":\"x\"}}]}\n\n"));
        using var client = new OpenAiCompatibleChatClient(handler);
        using var cts = new CancellationTokenSource();
        var stream = client.StreamChatAsync(Config, [new AiChatMessage("user", "hi")], cts.Token);
        var enumerator = stream.GetAsyncEnumerator(cts.Token);
        Assert.True(await enumerator.MoveNextAsync());
        await cts.CancelAsync();
        await Assert.ThrowsAnyAsync<OperationCanceledException>(() => enumerator.MoveNextAsync().AsTask());
    }

    [Theory]
    [InlineData("https://provider.example/v1", "https://provider.example/v1/chat/completions")]
    [InlineData("https://provider.example/v1/", "https://provider.example/v1/chat/completions")]
    [InlineData("https://provider.example/v1/chat/completions", "https://provider.example/v1/chat/completions")]
    [InlineData("https://provider.example", "https://provider.example/chat/completions")]
    public async Task CompletionsUrlIsNormalized(string baseUrl, string expected)
    {
        var handler = new StubHandler(_ => Json("{\"choices\":[{\"message\":{\"content\":\"x\"}}]}"));
        using var client = new OpenAiCompatibleChatClient(handler);
        await client.ChatAsync(new AiEndpointConfig(baseUrl, "k", "m"), [new AiChatMessage("user", "hi")]);
        Assert.Equal(expected, handler.Requests[0].RequestUri?.ToString());
    }

    [Fact]
    public async Task ProbeReportsSuccessWithModelName()
    {
        var handler = new StubHandler(_ => Json("{\"choices\":[{\"message\":{\"content\":\"pong\"}}]}"));
        using var client = new OpenAiCompatibleChatClient(handler);
        var probe = await client.ProbeAsync(Config);
        Assert.True(probe.Ok);
        Assert.Equal("demo-model", probe.Detail);
    }

    [Fact]
    public async Task ProbeReportsFailureDetailOnAuth()
    {
        var handler = new StubHandler(_ => Json("{\"error\":{\"message\":\"Invalid API key\"}}", HttpStatusCode.Unauthorized));
        using var client = new OpenAiCompatibleChatClient(handler);
        var probe = await client.ProbeAsync(Config);
        Assert.False(probe.Ok);
        Assert.Contains("Invalid API key", probe.Detail);
    }

    [Theory]
    [InlineData("https://provider.example/v1", "https://provider.example/v1/models")]
    [InlineData("https://provider.example", "https://provider.example/models")]
    [InlineData("https://provider.example/v1/chat/completions", "https://provider.example/v1/models")]
    public async Task ModelsUrlIsNormalized(string baseUrl, string expected)
    {
        var handler = new StubHandler(_ => Json("{\"data\":[]}"));
        using var client = new OpenAiCompatibleChatClient(handler);
        await client.ListModelsAsync(new AiEndpointConfig(baseUrl, "k", "m"));
        Assert.Equal(expected, handler.Requests[0].RequestUri?.ToString());
    }

    [Fact]
    public async Task ListModelsParsesModelIds()
    {
        var handler = new StubHandler(_ => Json("{\"data\":[{\"id\":\"m-a\"},{\"id\":\"m-b\"},{\"broken\":true}]}"));
        using var client = new OpenAiCompatibleChatClient(handler);
        var models = await client.ListModelsAsync(Config);
        Assert.Equal(new[] { "m-a", "m-b" }, models);
    }

    [Fact]
    public async Task ListModelsProtocolErrorThrows()
    {
        var handler = new StubHandler(_ => Json("not-json"));
        using var client = new OpenAiCompatibleChatClient(handler);
        await Assert.ThrowsAsync<AiChatException>(() => client.ListModelsAsync(Config));
    }

    [Fact]
    public async Task StreamWithoutDoneTokenStillYieldsBufferedTail()
    {
        var handler = new StubHandler(_ => Sse("data: {\"choices\":[{\"delta\":{\"content\":\"尾\"}}]}\n"));
        using var client = new OpenAiCompatibleChatClient(handler);
        var deltas = await CollectAsync(client.StreamChatAsync(Config, [new AiChatMessage("user", "hi")]));
        Assert.Equal(new[] { "尾" }, deltas);
    }

    [Fact]
    public async Task StreamReadInterruptionMapsToNetwork()
    {
        var handler = new StubHandler(_ => new HttpResponseMessage(HttpStatusCode.OK)
        {
            Content = new StreamContent(new InterruptedStream()),
        });
        using var client = new OpenAiCompatibleChatClient(handler);
        var error = await Assert.ThrowsAsync<AiChatException>(async () =>
        {
            await foreach (var _ in client.StreamChatAsync(Config, [new AiChatMessage("user", "hi")]))
            {
            }
        });
        Assert.Equal(AiChatFailureKind.Network, error.Kind);
    }

    [Fact]
    public async Task TemperatureOmittedFromWireRequestWhenNull()
    {
        var handler = new StubHandler(_ => Json("{\"choices\":[{\"message\":{\"content\":\"x\"}}]}"));
        using var client = new OpenAiCompatibleChatClient(handler);
        await client.ChatAsync(new AiEndpointConfig(Config.BaseUrl, Config.ApiKey, Config.Model), [new AiChatMessage("user", "hi")]);
        Assert.DoesNotContain("temperature", handler.Bodies[0]);
    }

    [Fact]
    public async Task WireRequestSerializesSnakeCaseFieldNames()
    {
        var handler = new StubHandler(_ => Json("{\"choices\":[{\"message\":{\"content\":\"x\"}}]}"));
        using var client = new OpenAiCompatibleChatClient(handler);
        await client.ChatAsync(Config, [new AiChatMessage("system", "sys"), new AiChatMessage("user", "hi")]);
        var body = handler.Bodies[0];
        var parsed = JsonSerializer.Deserialize<JsonElement>(body);
        Assert.True(parsed.TryGetProperty("model", out _));
        Assert.True(parsed.TryGetProperty("messages", out _));
        Assert.True(parsed.TryGetProperty("stream", out _));
        Assert.True(parsed.TryGetProperty("temperature", out _));
    }
}
