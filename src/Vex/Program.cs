using System.Text;
using Microsoft.Extensions.Logging;
using Avalonia;
using ReactiveUI.Avalonia;

namespace Vex;

internal sealed class Program
{
    [STAThread]
    public static void Main(string[] args)
    {
        Encoding.RegisterProvider(CodePagesEncodingProvider.Instance);
        Vex.Core.Services.CrashLog.Install();
        // 生产口径 Information：过程调试（SetText 分解/滚动补偿/打开计时）不进文件；
        // 需要诊断时本地临时改 Debug 重跑。文件按天单文件（yyyy-MM-dd.log，Toolkit 1.1.11
        // 起去进程 ID 前缀），100MB 滚动，保留 30 天；模板去掉 (Logger) 类别前缀。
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
                // 文件名业务规则由宿主定义（按天单文件，无进程 ID 前缀）。
                FileNameTemplate = "{Date}.log",
            },
        });
        if (args is ["--verify-ui", var uiDirectory])
        {
            RuntimeVerification.RunUi(uiDirectory);
            return;
        }
        if (args is ["--verify-layout", var layoutDirectory])
        {
            RuntimeVerification.RunLayout(layoutDirectory);
            return;
        }
        if (args is ["--verify-ui", var sampleDirectory, var sampleArticle])
        {
            RuntimeVerification.RunUi(sampleDirectory, sampleArticle);
            return;
        }
        if (args is ["--verify-runtime", var directory])
        {
            RuntimeVerification.Run(directory);
            return;
        }
        if (args is ["--verify-git", var gitRepository])
        {
            RuntimeVerification.RunGit(gitRepository);
            return;
        }
        if (args is ["--git-run", var runRepository, var runAction, var runArgument, var runPaths])
        {
            RuntimeVerification.RunGitExecute(runRepository, runAction, runArgument, runPaths);
            return;
        }
        // 四参形态（repo + 动作 + 参数，无 paths）：tag/push-tag 等需要 argument 的动作。
        // 缺此模式时四参调用两个模式都不匹配，会落到 SingleInstance 直接拉起完整 GUI 干等。
        if (args is ["--git-run", var runRepo4, var runAction4, var runArg4])
        {
            RuntimeVerification.RunGitExecute(runRepo4, runAction4, runArg4);
            return;
        }
        if (args is ["--git-run", var runRepo3, var runAction3])
        {
            RuntimeVerification.RunGitExecute(runRepo3, runAction3, null);
            return;
        }
        if (Core.Services.SingleInstance.TryAcquire(args))
        {
            BuildAvaloniaApp().StartWithClassicDesktopLifetime(args);
        }
    }

    public static AppBuilder BuildAvaloniaApp()
    {
        return AppBuilder.Configure<App>()
            .UsePlatformDetect()
            .With(Core.Services.VexFonts.Options)
            // 长文档预览含大量图片、Mermaid SVG、代码高亮的长文本纹理，
            // 默认 GPU 资源上限（约 100MB）会触发反复丢弃与重建，滚动时表现为掉帧。
            .With(new SkiaOptions { MaxGpuResourceSizeBytes = 512L * 1024 * 1024 })
            .UseReactiveUI(_ => { })
            .LogToTrace();
    }
}
