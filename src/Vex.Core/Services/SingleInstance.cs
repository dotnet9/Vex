using System.IO.Pipes;
using System.Text;
using CodeWF.Toolkit.Logging;

namespace Vex.Core.Services;

public static class SingleInstance
{
    private const string DefaultMutexName = @"Local\VexNext.SingleInstance.Mutex.2";
    private const string DefaultPipeName = "VexNext.SingleInstance.Pipe.2";
    private const int ForwardConnectTimeoutMilliseconds = 400;
    private const int AcknowledgementTimeoutMilliseconds = 2000;
    private const int OwnershipWaitTimeoutMilliseconds = 2000;
    private const int ListenerBackoffMilliseconds = 500;
    private const string NewVerb = "new";
    private const string OpenVerb = "open";

    private static readonly UTF8Encoding PayloadEncoding = new(encoderShouldEmitUTF8Identifier: false);
    private static readonly object ListenerGate = new();
    private static Mutex? _ownershipGuard;
    private static string? _listenerPipeName;
    private static CancellationTokenSource? _listenerLifetime;

    public static string MutexName { get; set; } = DefaultMutexName;
    public static string PipeName { get; set; } = DefaultPipeName;

    public const string NewWindowArgument = "--new-window";
    public const string NewDocumentArgument = "--new-document";

    public static bool IsNewWindowRequest(string?[] args) =>
        args.Any(argument => string.Equals(argument, NewWindowArgument, StringComparison.Ordinal));

    public static string[] StripNewWindowArgument(string?[] args) =>
        args.Where(argument => !string.Equals(argument, NewWindowArgument, StringComparison.Ordinal))
            .OfType<string>()
            .ToArray();

    public static ForwardCommand[] ToCommands(string[] args)
    {
        var commands = new List<ForwardCommand>();
        var skipNext = false;
        foreach (var argument in args)
        {
            if (argument is null) continue;
            if (skipNext)
            {
                skipNext = false;
                continue;
            }
            if (string.Equals(argument, NewDocumentArgument, StringComparison.Ordinal))
            {
                commands.Add(new ForwardCommand(ForwardVerb.NewDocument, argument));
                continue;
            }
            if (string.Equals(argument, NewWindowArgument, StringComparison.Ordinal)) continue;
            if (argument.StartsWith("--", StringComparison.Ordinal))
            {
                skipNext = true;
                continue;
            }
            if (string.Equals(argument, NewVerb, StringComparison.Ordinal))
            {
                commands.Add(new ForwardCommand(ForwardVerb.NewDocument, argument));
                continue;
            }
            if (string.Equals(argument, OpenVerb, StringComparison.Ordinal)) continue;
            var fullPath = ResolvePath(argument);
            var verb = File.Exists(fullPath)
                ? ForwardVerb.Open
                : Directory.Exists(fullPath)
                    ? ForwardVerb.OpenFolder
                    : ForwardVerb.Open;
            commands.Add(new ForwardCommand(verb, fullPath));
        }
        return commands.ToArray();
    }

    public static bool TryAcquire(ForwardCommand[] commands, Action<ForwardCommand[]> onForwarded)
    {
        if (TryForward(commands)) return false;
        return TryTakeOwnership(commands, onForwarded);
    }

    public static bool TryForward(ForwardCommand[] commands)
    {
        try
        {
            using var client = new NamedPipeClientStream(".", PipeName, PipeDirection.InOut);
            client.Connect(ForwardConnectTimeoutMilliseconds);
            return SendCommandsAndAwaitAcknowledgement(client, commands);
        }
        catch (OperationCanceledException exception)
        {
            Logger.Debug($"[SingleInstance] acknowledgement timed out: {exception.Message}");
            return false;
        }
        catch (TimeoutException exception)
        {
            Logger.Debug($"[SingleInstance] no running instance: {exception.Message}");
            return false;
        }
        catch (Exception exception)
        {
            Logger.Warn($"[SingleInstance] forward failed: {exception}", exception);
            return false;
        }
    }

    private static bool SendCommandsAndAwaitAcknowledgement(NamedPipeClientStream client, ForwardCommand[] commands)
    {
        using var reader = new StreamReader(client, PayloadEncoding);
        using var writer = new StreamWriter(client, PayloadEncoding) { AutoFlush = true };
        foreach (var command in commands)
        {
            writer.WriteLine(SingleInstanceProtocol.Encode(command));
        }
        writer.WriteLine(SingleInstanceProtocol.EndLine);
        using var acknowledgementTimeout =
            new CancellationTokenSource(TimeSpan.FromMilliseconds(AcknowledgementTimeoutMilliseconds));
        try
        {
            var acknowledgement =
                reader.ReadLineAsync(acknowledgementTimeout.Token).GetAwaiter().GetResult();
            return string.Equals(acknowledgement, SingleInstanceProtocol.AcknowledgementLine, StringComparison.Ordinal);
        }
        catch (OperationCanceledException)
        {
            return false;
        }
    }

    private static bool TryTakeOwnership(ForwardCommand[] commands, Action<ForwardCommand[]> onForwarded)
    {
        try
        {
            if (Mutex.TryOpenExisting(MutexName, out Mutex? existing))
            {
                if (TryOwnExisting(existing))
                {
                    _ownershipGuard = existing;
                }
                else
                {
                    existing.Dispose();
                    Logger.Warn($"[SingleInstance] mutex {MutexName} still held while pipe is unreachable; starting secondary listener");
                }
                StartListener(onForwarded);
                return true;
            }
            var created = new Mutex(initiallyOwned: true, MutexName, out var createdNew);
            if (createdNew is false)
            {
                created.Dispose();
                return TryForward(commands);
            }
            _ownershipGuard = created;
            StartListener(onForwarded);
            return true;
        }
        catch (Exception exception)
        {
            Logger.Warn($"[SingleInstance] mutex ownership failed: {exception}", exception);
            return false;
        }
    }

    private static bool TryOwnExisting(Mutex existing)
    {
        try
        {
            return existing.WaitOne(OwnershipWaitTimeoutMilliseconds);
        }
        catch (AbandonedMutexException exception)
        {
            Logger.Warn($"[SingleInstance] recovered abandoned mutex: {exception.Message}");
            return true;
        }
    }

    private static void StartListener(Action<ForwardCommand[]> onForwarded)
    {
        var pipeName = PipeName;
        lock (ListenerGate)
        {
            if (_listenerLifetime is not null
                && string.Equals(_listenerPipeName, pipeName, StringComparison.Ordinal))
            {
                return;
            }
            _listenerLifetime?.Cancel();
            _listenerLifetime = new CancellationTokenSource();
            _listenerPipeName = pipeName;
            var lifetime = _listenerLifetime.Token;
            var initial = new NamedPipeServerStream(
                pipeName,
                PipeDirection.InOut,
                NamedPipeServerStream.MaxAllowedServerInstances);
            _ = Task.Run(() => ListenLoop(onForwarded, pipeName, lifetime, initial));
        }
    }

    private static async Task ListenLoop(
        Action<ForwardCommand[]> onForwarded,
        string pipeName,
        CancellationToken lifetime,
        NamedPipeServerStream? server)
    {
        while (lifetime.IsCancellationRequested is false)
        {
            try
            {
                server ??= new NamedPipeServerStream(
                    pipeName,
                    PipeDirection.InOut,
                    NamedPipeServerStream.MaxAllowedServerInstances);
                await server.WaitForConnectionAsync(lifetime);
                await HandleConnection(server, onForwarded);
                server = null;
            }
            catch (OperationCanceledException)
            {
                server?.Dispose();
                return;
            }
            catch (Exception exception)
            {
                server?.Dispose();
                server = null;
                Logger.Warn($"[SingleInstance] listener: {exception}", exception);
                try
                {
                    await Task.Delay(ListenerBackoffMilliseconds, lifetime);
                }
                catch (OperationCanceledException)
                {
                    return;
                }
            }
        }
    }

    private static async Task HandleConnection(NamedPipeServerStream server, Action<ForwardCommand[]> onForwarded)
    {
        using var reader = new StreamReader(server, PayloadEncoding);
        using var writer = new StreamWriter(server, PayloadEncoding) { AutoFlush = true };
        var commands = new List<ForwardCommand>();
        var completed = false;
        while (completed is false)
        {
            var line = await reader.ReadLineAsync();
            if (line is null) break;
            if (string.Equals(line, SingleInstanceProtocol.EndLine, StringComparison.Ordinal))
            {
                completed = true;
                break;
            }
            if (SingleInstanceProtocol.Decode(line) is { } command)
            {
                commands.Add(command);
            }
        }
        if (completed is false) return;
        await writer.WriteLineAsync(SingleInstanceProtocol.AcknowledgementLine);
        onForwarded(commands.ToArray());
    }

    private static string ResolvePath(string argument)
    {
        try
        {
            return Path.GetFullPath(argument);
        }
        catch (Exception exception)
        {
            Logger.Warn($"[SingleInstance] path resolution failed for {argument}: {exception.Message}");
            return argument;
        }
    }
}
