using System.IO;
using System.IO.Pipes;
using System.Text;

namespace Vex.Core.Services;

public static class SingleInstance
{
    private const string MutexName = "VexNext.SingleInstance.Mutex";
    private const string PipeName = "VexNext.SingleInstance.Pipe";

    public const string NewWindowArgument = "--new-window";
    public const string NewDocumentArgument = "--new-document";

    public static bool IsNewWindowRequest(string?[] args) =>
        args.Any(argument => string.Equals(argument, NewWindowArgument, StringComparison.Ordinal));

    public static string[] StripNewWindowArgument(string?[] args) =>
        args.Where(argument => !string.Equals(argument, NewWindowArgument, StringComparison.Ordinal))
            .OfType<string>()
            .ToArray();

    public static bool TryAcquire(string[] args, Action<string[]> onForwarded)
    {
        if (TryForwardToPrimary(args) && PrimaryMutexExists())
        {
            return false;
        }
        _ = StartListener(onForwarded);
        return true;
    }

    private static bool PrimaryMutexExists()
    {
        Mutex? mutex = null;
        try
        {
            return Mutex.TryOpenExisting(MutexName, out mutex);
        }
        catch (Exception exception)
        {
            CodeWF.Toolkit.Logging.Logger.Warn($"[SingleInstance] mutex probe failed: {exception.Message}");
            return false;
        }
        finally
        {
            mutex?.Dispose();
        }
    }

    public static bool TryForward(string[] args) => TryForwardToPrimary(args);

    private static bool TryForwardToPrimary(string[] args)
    {
        try
        {
            using var client = new NamedPipeClientStream(".", PipeName, PipeDirection.Out);
            client.Connect(timeout: 400);
            using var writer = new StreamWriter(client, Encoding.UTF8) { AutoFlush = true };
            writer.WriteLine(string.Join('\n', args));
            return true;
        }
        catch (TimeoutException exception)
        {
            CodeWF.Toolkit.Logging.Logger.Debug($"[SingleInstance] no running instance: {exception.Message}");
            return false;
        }
        catch (IOException exception)
        {
            CodeWF.Toolkit.Logging.Logger.Warn("[SingleInstance] " + exception.GetType().Name + " " + exception.Message);
            return false;
        }
    }

    private static async Task StartListener(Action<string[]> onForwarded)
    {
        await Task.Yield();
        while (true)
        {
            try
            {
                await using var server = new NamedPipeServerStream(PipeName, PipeDirection.In);
                await server.WaitForConnectionAsync();
                using var reader = new StreamReader(server, Encoding.UTF8);
                var payload = await reader.ReadToEndAsync();
                var entries = payload.Split('\n', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries)
                    ;
                onForwarded(entries);
            }
            catch (Exception exception)
            {
                CodeWF.Toolkit.Logging.Logger.Warn("[SingleInstance] " + exception.GetType().Name + " " + exception.Message);
                await Task.Delay(500);
            }
        }
    }
}
