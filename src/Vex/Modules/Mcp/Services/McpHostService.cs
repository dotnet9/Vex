using System;
using System.IO;
using System.Net;
using System.Text;
using System.Threading;
using System.Threading.Tasks;
using Vex.Core.Mcp;

namespace Vex.Modules.Mcp.Services;

public sealed class McpHostOptions
{
    public string BoundAddress { get; init; } = "127.0.0.1";
    public int Port { get; init; } = 17891;
    public string Token { get; init; } = string.Empty;
    public int MaxBodyBytes { get; init; } = 1 << 20;
}

public sealed class McpHostService : IDisposable
{
    private readonly McpProtocol _protocol;
    private readonly McpHostOptions _options;
    private readonly object _gate = new();
    private HttpListener? _listener;
    private CancellationTokenSource? _cts;
    private long _requestCount;
    private long _rejectedCount;

    public McpHostService(McpProtocol protocol, McpHostOptions options)
    {
        _protocol = protocol;
        _options = options;
    }

    public bool IsRunning { get; private set; }

    public long RequestCount => Interlocked.Read(ref _requestCount);

    public long RejectedCount => Interlocked.Read(ref _rejectedCount);

    public string Endpoint => $"http://{_options.BoundAddress}:{_options.Port}/mcp/";

    public event Action<string>? Audited;

    public void Start()
    {
        lock (_gate)
        {
            if (IsRunning)
            {
                return;
            }
            if (string.IsNullOrWhiteSpace(_options.Token))
            {
                throw new InvalidOperationException("Token is required before starting the MCP host.");
            }
            _listener = new HttpListener();
            _listener.Prefixes.Add(Endpoint);
            _listener.Start();
            _cts = new CancellationTokenSource();
            IsRunning = true;
            _ = Task.Run(() => AcceptLoopAsync(_cts.Token));
        }
    }

    public void Stop()
    {
        lock (_gate)
        {
            if (IsRunning is false)
            {
                return;
            }
            IsRunning = false;
            _cts?.Cancel();
            try
            {
                _listener?.Stop();
                _listener?.Close();
            }
            catch (ObjectDisposedException error)
            {
                CodeWF.Toolkit.Logging.Logger.Warn($"[McpHost.Stop] {error.Message}", error);
            }
            _listener = null;
            _cts = null;
        }
    }

    private async Task AcceptLoopAsync(CancellationToken token)
    {
        while (token.IsCancellationRequested is false)
        {
            HttpListenerContext context;
            try
            {
                context = await _listener!.GetContextAsync().WaitAsync(token);
            }
            catch (OperationCanceledException)
            {
                return;
            }
            catch (HttpListenerException)
            {
                return;
            }
            _ = Task.Run(() => HandleAsync(context), token);
        }
    }

    private async Task HandleAsync(HttpListenerContext context)
    {
        Interlocked.Increment(ref _requestCount);
        var response = context.Response;
        try
        {
            if (context.Request.Url?.AbsolutePath != "/mcp/")
            {
                await WriteAsync(response, 404, "{\"error\":\"not found\"}");
                return;
            }
            var auth = context.Request.Headers["Authorization"];
            if (auth != "Bearer " + _options.Token)
            {
                Interlocked.Increment(ref _rejectedCount);
                Audited?.Invoke("rejected: bad token");
                await WriteAsync(response, 401, "{\"error\":\"unauthorized\"}");
                return;
            }
            using var reader = new StreamReader(context.Request.InputStream, Encoding.UTF8);
            var body = await reader.ReadToEndAsync();
            if (body.Length > _options.MaxBodyBytes)
            {
                await WriteAsync(response, 413, "{\"error\":\"payload too large\"}");
                return;
            }
            var payload = _protocol.Dispatch(body) ?? string.Empty;
            Audited?.Invoke("dispatch: " + Math.Min(body.Length, 64) + " bytes");
            await WriteAsync(response, 200, payload);
        }
        catch (Exception error)
        {
            CodeWF.Toolkit.Logging.Logger.Warn($"[Mcp.Request] {error.Message}", error);
            try
            {
                await WriteAsync(response, 500, "{\"error\":\"internal\"}");
            }
            catch (Exception writeError)
            {
                CodeWF.Toolkit.Logging.Logger.Warn($"[Mcp.Response] {writeError.Message}", writeError);
            }
        }
        finally
        {
            response.Close();
        }
    }

    private static async Task WriteAsync(HttpListenerResponse response, int status, string body)
    {
        response.StatusCode = status;
        response.ContentType = "application/json";
        var bytes = Encoding.UTF8.GetBytes(body);
        response.ContentLength64 = bytes.Length;
        await response.OutputStream.WriteAsync(bytes);
        await response.OutputStream.FlushAsync();
    }

    public void Dispose()
    {
        Stop();
    }
}
