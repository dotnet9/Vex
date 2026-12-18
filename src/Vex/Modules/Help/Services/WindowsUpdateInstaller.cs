using System;
using System.Diagnostics;
using System.IO;
using System.Threading;
using System.Threading.Tasks;

namespace Vex.Modules.Help.Services;

public enum UpdateInstallKind
{
    Launched,
    Manual,
}

public sealed record UpdateInstallResult(UpdateInstallKind Kind, string Message)
{
    public bool ShouldExitApplication => Kind == UpdateInstallKind.Launched;
}

public sealed class WindowsUpdateInstaller
{
    private readonly TimeSpan _timeout;

    public WindowsUpdateInstaller() : this(TimeSpan.FromSeconds(60))
    {
    }

    public WindowsUpdateInstaller(TimeSpan timeout)
    {
        _timeout = timeout;
    }

    public async Task<UpdateInstallResult> InstallAsync(string filePath)
    {
        if (!File.Exists(filePath) || !Path.GetExtension(filePath).Equals(".exe", StringComparison.OrdinalIgnoreCase))
        {
            return new UpdateInstallResult(UpdateInstallKind.Manual, filePath);
        }
        var eventName = @"Local\Vex.Update." + Guid.NewGuid().ToString("N");
        using var ready = new EventWaitHandle(false, EventResetMode.ManualReset, eventName);
        var start = new ProcessStartInfo(Path.GetFullPath(filePath))
        {
            UseShellExecute = true,
            WorkingDirectory = Path.GetDirectoryName(Path.GetFullPath(filePath))!,
        };
        start.ArgumentList.Add("/VEXUPDATEREADY=" + eventName);
        start.ArgumentList.Add("/LOG=" + Path.GetFullPath(filePath) + ".install.log");
        try
        {
            using var process = Process.Start(start);
            if (process is null)
            {
                return new UpdateInstallResult(UpdateInstallKind.Manual, filePath);
            }
            var timer = Stopwatch.StartNew();
            while (timer.Elapsed < _timeout)
            {
                if (ready.WaitOne(0))
                {
                    return new UpdateInstallResult(UpdateInstallKind.Launched, string.Empty);
                }
                await Task.Delay(100);
            }
        }
        catch (Exception error)
        {
            CodeWF.Toolkit.Logging.Logger.Warn($"[UpdateInstall] {error}", error);
            return new UpdateInstallResult(UpdateInstallKind.Manual, error.Message);
        }
        return new UpdateInstallResult(UpdateInstallKind.Manual, filePath);
    }
}
