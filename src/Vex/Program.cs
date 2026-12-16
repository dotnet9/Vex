using System;
using AwAUI;
using AwAUI.Desktop;
using AwAUI.DevTools;
using AwAUI.Platform;
using AwAUI.Themes.Fluent;
using AwAUI.UI;

namespace Vex;

public static class Program
{
    public static int Main(string[] args)
    {
        bool preferGpu = Array.IndexOf(args, "--software") < 0;
        bool openDevTools = Array.IndexOf(args, "--devtools") >= 0;

        return AwAppBuilder.Create()
            .UsePlatformDetect()
            .UseGpuRenderer(preferGpu)
            .UseDefaultTextEngine()
            .ConfigureHost((host, ctx) =>
            {
                host.UseFluentTheme();
                var panel = DevToolsPanel.Attach(host, ctx.Platform, ctx.Renderer, ctx.TextEngine);
                if (openDevTools) panel.Open();
            })
            .Run<VexApplication>(args);
    }
}

public sealed class VexApplication : Application
{
    public override void OnFrameworkInitializationCompleted()
    {
        switch (Lifetime)
        {
            case DesktopApplicationLifetime desktop:
                desktop.MainWindow = new Window(new WindowOptions
                {
                    Title = "维刻 Vex",
                    Size = new Size(1180, 760),
                })
                {
                    Content = new App(),
                };
                break;
            case SingleViewApplicationLifetime singleView:
                singleView.MainView = new App();
                break;
        }
    }
}
