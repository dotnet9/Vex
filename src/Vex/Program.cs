using System;
using System.IO;
using System.Linq;
using AwAUI.Desktop;
using AwAUI.DevTools;
using Vex.Services;

namespace Vex;

public static class Program
{
    public static int Main(string[] args)
    {
        VexApplication.Startup.Begin();
        VexHost.InitializeLogging();
        VexApplication.AttachCrashReporting();
        VexApplication.LaunchArgs = args;
        if (args.Length >= 2 && args[0] == "--mcp-bridge")
        {
            return Vex.Cli.McpBridge.Run(args);
        }
        if (args is ["git" or "convert" or "export" or "wechat" or "--git-run" or "--help" or "-h" or "--version" or "version", ..] or ["new", _])
        {
            Vex.Core.Export.CliExportHooks.EnableHighlighting = VexHost.EnableExportHighlighting;
            Vex.Core.Export.CliExportHooks.ResolveStyle = VexHost.ResolveCliStyle;
            Vex.Core.Export.CliExportHooks.ResolveMarkdownStyle = VexHost.ResolveCliMarkdownStyle;
            Vex.Core.Export.CliExportHooks.ExportCss = VexHost.ResolveExportCss;
            return Vex.Cli.Commands.Run(args);
        }
        if (args is ["--verify-runtime", var runtimeDirectory])
        {
            if (System.Runtime.CompilerServices.RuntimeFeature.IsDynamicCodeSupported)
            {
                throw new InvalidOperationException("Runtime verification requires a NativeAOT executable.");
            }
            foreach (var bundled in new[]
                     {
                         Path.Combine("docs", "更新日志.md"),
                         Path.Combine("docs", "快速开始.md"),
                         Path.Combine("docs", "鸣谢.md"),
                         Path.Combine("Templates", "templates.json"),
                         Path.Combine("Assets", "logo.png"),
                     })
            {
                if (File.Exists(Path.Combine(AppContext.BaseDirectory, bundled)) is false)
                {
                    throw new FileNotFoundException("Published asset missing: " + bundled);
                }
            }
            var i18nRoot = Path.Combine(AppContext.BaseDirectory, "i18n");
            var projects = new[] { "Vex", "Vex.Core", "Vex.Git" };
            var cultures = new[] { "zh-CN", "zh-Hant", "en-US", "ja-JP" };
            var missingLanguages = projects
                .SelectMany(project => cultures.Select(culture => Path.Combine("i18n", $"{project}_{culture}.json")))
                .Where(relative => File.Exists(Path.Combine(AppContext.BaseDirectory, relative)) is false)
                .ToArray();
            if (missingLanguages.Length > 0)
            {
                throw new FileNotFoundException("Published language files missing: " + string.Join(", ", missingLanguages));
            }
            var languageProbe = new I18nService();
            foreach (var culture in cultures)
            {
                languageProbe.SetCulture(culture);
                if (languageProbe.T(Lang.TitleBar.WorkbenchLanguage) == Lang.TitleBar.WorkbenchLanguage)
                {
                    throw new InvalidOperationException("App language resources incomplete for " + culture);
                }
                if (Vex.Core.Lang.T(Vex.Core.Lang.Workspace.Switched) == Vex.Core.Lang.Workspace.Switched)
                {
                    throw new InvalidOperationException("Core language resources incomplete for " + culture);
                }
                if (Vex.Git.Lang.T(Vex.Git.Lang.Errors.NoOriginRemote) == Vex.Git.Lang.Errors.NoOriginRemote)
                {
                    throw new InvalidOperationException("Git language resources incomplete for " + culture);
                }
            }
            Directory.CreateDirectory(runtimeDirectory);
            File.WriteAllText(Path.Combine(runtimeDirectory, "verify-runtime.txt"), "NativeAOT runtime verification passed; languages=" + cultures.Length);
            Console.WriteLine("NativeAOT runtime verification passed; languages=" + cultures.Length);
            return 0;
        }
        var launchCommands = Vex.Core.Services.SingleInstance.ToCommands(args);
        if (args.Contains(Vex.Core.Services.SingleInstance.NewWindowArgument) is false
            && Vex.Core.Services.SingleInstance.TryAcquire(launchCommands, ForwardLaunchCommands) is false)
        {
            return 0;
        }
        if (args.Length > 0 && args[0] == "open")
        {
            VexApplication.LaunchArgs = args.Skip(1).ToArray();
        }
        if (launchCommands.Any(command => command.Verb == Vex.Core.Services.ForwardVerb.NewDocument)
            && VexApplication.LaunchArgs.Contains(Vex.Core.Services.SingleInstance.NewDocumentArgument) is false)
        {
            VexApplication.LaunchArgs = [.. VexApplication.LaunchArgs, Vex.Core.Services.SingleInstance.NewDocumentArgument];
        }
        bool preferGpu = Array.IndexOf(args, "--software") < 0;
        bool openDevTools = Array.IndexOf(args, "--devtools") >= 0;

        VexHost.PrepareFramework();
        return AwAppBuilder.Create()
            .UseGpuRenderer(preferGpu)
            .ConfigureHost((host, ctx) =>
            {
                VexHost.Configure(host);
                if (!AwAUI.Diagnostics.DiagnosticsFeature.IsEnabled) return;
                var panel = DevToolsPanel.Attach(host, ctx.Platform, ctx.Renderer, ctx.TextEngine);
                if (openDevTools) panel.Open();
            })
            .Run<VexApplication>(args);
    }

    private static void ForwardLaunchCommands(Vex.Core.Services.ForwardCommand[] commands)
    {
        void Apply()
        {
            var target = VexApplication.WorkbenchVmRef;
            if (target is null) return;
            foreach (var command in commands)
            {
                switch (command.Verb)
                {
                    case Vex.Core.Services.ForwardVerb.NewDocument:
                        target.RequestOpen(null);
                        break;
                    case Vex.Core.Services.ForwardVerb.OpenFolder:
                        target.RequestFolder(command.FullPath);
                        break;
                    default:
                        target.RequestOpen(command.FullPath);
                        break;
                }
            }
            VexApplication.ActivateMainWindow?.Invoke();
        }
        var post = VexApplication.UiPost;
        if (post is null)
        {
            Apply();
            return;
        }
        post(Apply);
    }
}
