using System.Text;

namespace Vex.Core.Services;

public static class CrashLog
{
    private static readonly object Gate = new();
    private static bool _installed;

    public static string Directory { get; } = Path.Combine(
        Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "Vex", "crash");

    public static void Install()
    {
        lock (Gate)
        {
            if (_installed) return;
            _installed = true;
        }

        Avalonia.Threading.Dispatcher.UIThread.UnhandledException += (_, args) =>
        {
            args.Handled = true; 
            Write("ui-thread", args.Exception);
        };
        AppDomain.CurrentDomain.UnhandledException += (_, args) =>
            Write(args.IsTerminating ? "terminating" : "background", args.ExceptionObject as Exception
                ?? new Exception(args.ExceptionObject?.ToString() ?? "unknown non-exception failure"));
        TaskScheduler.UnobservedTaskException += (_, args) =>
        {
            Write("unobserved-task", args.Exception);
            args.SetObserved();
        };
    }

    private static void Write(string channel, Exception exception)
    {
        try
        {
            System.IO.Directory.CreateDirectory(Directory);
            var file = Path.Combine(Directory, $"crash-{DateTime.Now:yyyyMMdd-HHmmss-fff}.log");
            var builder = new StringBuilder();
            builder.AppendLine("time: " + DateTime.Now.ToString("yyyy-MM-dd HH:mm:ss.fff"));
            builder.AppendLine("channel: " + channel);
            builder.AppendLine("version: " + (typeof(CrashLog).Assembly.GetName().Version?.ToString() ?? "?"));
            var onUi = false;
            try { onUi = Avalonia.Threading.Dispatcher.UIThread.CheckAccess(); }
            catch {  }
            builder.AppendLine("thread: " + Environment.CurrentManagedThreadId + (onUi ? " (ui)" : " (bg)"));
            for (var ex = (Exception?)exception; ex is not null; ex = ex.InnerException)
            {
                builder.AppendLine();
                builder.AppendLine("[" + ex.GetType().FullName + "] " + ex.Message);
                builder.AppendLine(ex.StackTrace);
                if (ex is AggregateException aggregate)
                {
                    foreach (var inner in aggregate.InnerExceptions) builder.AppendLine("(aggregate) " + inner.GetType().FullName + ": " + inner.Message);
                }
            }
            File.WriteAllText(file, builder.ToString(), Encoding.UTF8);
            PruneOldLogs();
        }
        catch (Exception ex)
        {
            
        }
    }

        private static void PruneOldLogs()
    {
        var files = new DirectoryInfo(Directory).GetFiles("crash-*.log")
            .OrderByDescending(f => f.Name).Skip(10);
        foreach (var file in files)
        {
            try { file.Delete(); }
            catch {  }
        }
    }
}
