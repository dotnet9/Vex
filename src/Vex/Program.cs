using System;
using System.IO;
using AwAUI;
using AwAUI.Desktop;
using AwAUI.DevTools;
using AwAUI.Platform;
using AwAUI.Themes.Fluent;
using AwAUI.UI;
using Microsoft.Extensions.DependencyInjection;
using Vex.Modules.Workspace.Services;
using Vex.Modules.Workspace.ViewModels;
using Vex.Modules.Workspace.Views.Workbench;
using Vex.Services;

namespace Vex;

public static class Program
{
    public static int Main(string[] args)
    {
        if (args is ["--verify-bus", var busOutputFile])
        {
            return BusVerification.Run(busOutputFile);
        }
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
        var dataRoot = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "VexNext");
        var services = new ServiceCollection();
        services.AddSingleton<I18nService>();
        services.AddSingleton<DocumentStore>();
        services.AddSingleton<FileTreeService>();
        services.AddSingleton(new RecentFilesService(Path.Combine(dataRoot, "recent-files.json")));
        services.AddSingleton(new AutoSaveDraftService(Path.Combine(dataRoot, "Drafts")));
        services.AddSingleton<WorkbenchViewModel>();
        var provider = services.BuildServiceProvider();

        switch (Lifetime)
        {
            case DesktopApplicationLifetime desktop:
                desktop.MainWindow = new Window(new WindowOptions
                {
                    Title = "维刻 Vex",
                    Size = new Size(1180, 760),
                })
                {
                    Content = new WorkbenchView
                    {
                        Vm = provider.GetRequiredService<WorkbenchViewModel>(),
                    },
                };
                break;
            case SingleViewApplicationLifetime singleView:
                singleView.MainView = new WorkbenchView
                {
                    Vm = provider.GetRequiredService<WorkbenchViewModel>(),
                };
                break;
        }
    }
}
