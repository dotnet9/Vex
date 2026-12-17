using System.IO;
using System.IO.Pipes;
using System.Text;

namespace Vex.Core.Services;

public static class SingleInstance
{
    private const string MutexName = "Vex.SingleInstance.Mutex";
    private const string PipeName = "Vex.SingleInstance.Pipe";

    public const string NewWindowArgument = "--new-window";

    public static bool IsNewWindowRequest(string?[] args) =>
        args.Any(argument => string.Equals(argument, NewWindowArgument, StringComparison.Ordinal));

    public static string[] StripNewWindowArgument(string?[] args) =>
        args.Where(argument => !string.Equals(argument, NewWindowArgument, StringComparison.Ordinal))
            .OfType<string>()
            .ToArray();

        public static bool TryAcquire(string[] args)
    {
        if (TryForwardToPrimary(args))
        {
            return false;
        }
        _ = StartListener();
        return true;
    }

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
        catch (TimeoutException ex)
        {
            
            CodeWF.Toolkit.Logging.Logger.Debug($"[SingleInstance] no running instance: {ex.Message}");
            return false;
        }
        catch (IOException ex)
        {
            CodeWF.Toolkit.Logging.Logger.Warn($"[SingleInstance] {ex}", ex);
            return false;
        }
    }

    private static async Task StartListener()
    {
        while (true)
        {
            try
            {
                await using var server = new NamedPipeServerStream(PipeName, PipeDirection.In);
                await server.WaitForConnectionAsync();
                using var reader = new StreamReader(server, Encoding.UTF8);
                var payload = await reader.ReadToEndAsync();
                var paths = payload.Split('\n', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries)
                    .Where(path => File.Exists(path) || Directory.Exists(path)).ToArray();
                
                
                Avalonia.Threading.Dispatcher.UIThread.Post(() =>
                    CodeWF.Toolkit.EventBus.EventBus.Default.Publish(
                        new Vex.Core.Messaging.ShellStartupArgumentsCommand(paths)));
            }
            catch (Exception ex)
            {
                CodeWF.Toolkit.Logging.Logger.Warn($"[SingleInstance] {ex}", ex);
                
            }
        }
    }
}
