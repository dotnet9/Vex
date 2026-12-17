using System.Text;
using Microsoft.Extensions.Logging;
using Avalonia;
using ReactiveUI.Avalonia;

namespace Vex;

internal sealed class Program
{
    [STAThread]
    public static int Main(string[] args)
    {
        Encoding.RegisterProvider(CodePagesEncodingProvider.Instance);
        Vex.Core.Services.CrashLog.Install();
        
        
        
        CodeWF.Toolkit.Logging.Logger.Initialize(new CodeWF.Toolkit.Logging.LoggerOptions
        {
            MinimumLevel = LogLevel.Information,
            EnableConsole = false,
            File = new CodeWF.Toolkit.Logging.FileLogOptions
            {
                DirectoryPath = System.IO.Path.Combine(
                    Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "Vex", "logs"),
                RetentionDays = 30,
                MaxFileSizeBytes = 100L * 1024 * 1024,
                OutputTemplate = "{Timestamp:yyyy-MM-dd HH:mm:ss.fff} 【{Level:zh}】 {Message}{NewLine}{Exception}",
                
                FileNameTemplate = "{Date}.log",
            },
        });
        if (args is ["--verify-ui", var uiDirectory])
        {
            RuntimeVerification.RunUi(uiDirectory);
            return 0;
        }
        if (args is ["--verify-layout", var layoutDirectory])
        {
            RuntimeVerification.RunLayout(layoutDirectory);
            return 0;
        }
        if (args is ["--verify-ui", var sampleDirectory, var sampleArticle])
        {
            RuntimeVerification.RunUi(sampleDirectory, sampleArticle);
            return 0;
        }
        if (args is ["--verify-runtime", var directory])
        {
            RuntimeVerification.Run(directory);
            return 0;
        }
        if (args is ["--verify-git", var gitRepository])
        {
            RuntimeVerification.RunGit(gitRepository);
            return 0;
        }
        if (args is ["--git-run", var runRepository, var runAction, var runArgument, var runPaths])
        {
            RuntimeVerification.RunGitExecute(runRepository, runAction, runArgument, runPaths);
            return 0;
        }
        
        
        if (args is ["--git-run", var runRepo4, var runAction4, var runArg4])
        {
            RuntimeVerification.RunGitExecute(runRepo4, runAction4, runArg4);
            return 0;
        }
        if (args is ["--git-run", var runRepo3, var runAction3])
        {
            RuntimeVerification.RunGitExecute(runRepo3, runAction3, null);
            return 0;
        }
        if (args is ["open", ..])
        {
            if (args.Length == 1)
            {
                Vex.Cli.CliConsole.Attach();
                Console.Error.WriteLine("用法: vex open <文件路径>");
                return 1;
            }
            args = args[1..];
        }
        if (Vex.Cli.CliLauncher.TryHandle(args))
        {
            return Vex.Cli.CliLauncher.ExitCode;
        }
        if (Core.Services.SingleInstance.IsNewWindowRequest(args))
        {
            BuildAvaloniaApp().StartWithClassicDesktopLifetime(Core.Services.SingleInstance.StripNewWindowArgument(args));
            return 0;
        }
        if (Core.Services.SingleInstance.TryAcquire(args))
        {
            BuildAvaloniaApp().StartWithClassicDesktopLifetime(args);
        }
        return 0;
    }

    public static AppBuilder BuildAvaloniaApp()
    {
        return AppBuilder.Configure<App>()
            .UsePlatformDetect()
            .With(Core.Services.VexFonts.Options)
            
            
            .With(new SkiaOptions { MaxGpuResourceSizeBytes = 512L * 1024 * 1024 })
            .UseReactiveUI(_ => { })
            .LogToTrace();
    }
}
