using System;
using System.Linq;
using System.IO;
using AwAUI;
using AwAUI.Desktop;
using AwAUI.DevTools;
using AwAUI.Platform;
using AwAUI.Themes.Fluent;
using AwAUI.UI;
using Microsoft.Extensions.DependencyInjection;
using Vex.Modules.Appearance.Services;
using Vex.Modules.Workspace.Services;
using Vex.Modules.Workspace.ViewModels;
using Vex.Modules.Workspace.Views.Workbench;
using Vex.Services;

namespace Vex;

public static class Program
{
    internal static WorkbenchViewModel? WorkbenchVmRef;
    internal static Action<Action>? UiPost;
    internal static Action? ActivateMainWindow;

    public static int Main(string[] args)
    {
        System.Text.Encoding.RegisterProvider(System.Text.CodePagesEncodingProvider.Instance);
        Vex.Core.Services.CrashLog.Install();
        VexApplication.LaunchArgs = args;
        CodeWF.Toolkit.Logging.Logger.Initialize(new CodeWF.Toolkit.Logging.LoggerOptions
        {
            MinimumLevel = Microsoft.Extensions.Logging.LogLevel.Information,
            EnableConsole = false,
            File = new CodeWF.Toolkit.Logging.FileLogOptions
            {
                DirectoryPath = Path.Combine(
                    Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "Vex.Next", "logs"),
                RetentionDays = 30,
                MaxFileSizeBytes = 100L * 1024 * 1024,
                FileNameTemplate = "{Date}.log",
            },
        });
        if (args.Length >= 2 && args[0] == "--mcp-bridge")
        {
            return Vex.Cli.McpBridge.Run(args);
        }
        if (args is ["git" or "convert" or "export" or "wechat" or "--git-run" or "--help" or "-h" or "--version" or "version", ..] or ["new", _])
        {
            return Vex.Cli.Commands.Run(args);
        }
        if (args is ["--verify-bus", var busOutputFile])
        {
            return BusVerification.Run(busOutputFile);
        }
        if (args is ["--verify-ui", var uiDirectory])
        {
            Vex.RuntimeVerification.RunUi(uiDirectory);
            return 0;
        }
        if (args is ["--verify-layout", var layoutDirectory])
        {
            Vex.RuntimeVerification.RunLayout(layoutDirectory);
            return 0;
        }
        if (args is ["--verify-git", var gitRepository])
        {
            Vex.RuntimeVerification.RunGit(gitRepository);
            return 0;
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
            Directory.CreateDirectory(runtimeDirectory);
            File.WriteAllText(Path.Combine(runtimeDirectory, "verify-runtime.txt"), "NativeAOT runtime verification passed;");
            Console.WriteLine("NativeAOT runtime verification passed;");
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

        AwA.Arc.ArcTheme.Register();
        return AwAppBuilder.Create()
            .UsePlatformDetect()
            .UseGpuRenderer(preferGpu)
            .UseDefaultTextEngine()
            .ConfigureHost((host, ctx) =>
            {
                host.UseFluentTheme();
                AwA.Arc.ArcTheme.Attach(host.Root);
                Program.UiPost = action => host.Dispatcher.Post(action);
                var panel = DevToolsPanel.Attach(host, ctx.Platform, ctx.Renderer, ctx.TextEngine);
                if (openDevTools) panel.Open();
            })
            .Run<VexApplication>(args);
    }

    private static void ForwardLaunchCommands(Vex.Core.Services.ForwardCommand[] commands)
    {
        void Apply()
        {
            var target = WorkbenchVmRef;
            if (target is null) return;
            foreach (var command in commands)
            {
                switch (command.Verb)
                {
                    case Vex.Core.Services.ForwardVerb.NewDocument:
                        target.NewDocument();
                        break;
                    case Vex.Core.Services.ForwardVerb.OpenFolder:
                        target.OpenFolder(command.FullPath);
                        break;
                    default:
                        _ = target.OpenPathAsync(command.FullPath);
                        break;
                }
            }
            ActivateMainWindow?.Invoke();
        }
        var post = UiPost;
        if (post is null)
        {
            Apply();
            return;
        }
        post(Apply);
    }
}

public sealed class VexApplication : Application
{
    internal static string[] LaunchArgs = Array.Empty<string>();

    public override void OnFrameworkInitializationCompleted()
    {
        var dataRoot = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "VexNext");
        var services = new ServiceCollection();
        services.AddSingleton<I18nService>();
        services.AddSingleton<DocumentStore>();
        services.AddSingleton<FileTreeService>();
        services.AddSingleton<WorkspaceRootsService>();
        services.AddSingleton(new TypographyService(Path.Combine(AppContext.BaseDirectory, "Styles", "typography-themes.json")));
        services.AddSingleton<AttachmentService>();
        services.AddSingleton<ThemeService>();
        services.AddSingleton(new AppSettingsService(Path.Combine(dataRoot, "settings.json")));
        services.AddSingleton(new RecentFilesService(Path.Combine(dataRoot, "recent-files.json")));
        services.AddSingleton(new AutoSaveDraftService(Path.Combine(dataRoot, "Drafts")));
        services.AddSingleton<WorkbenchViewModel>();
        var provider = services.BuildServiceProvider();
        var themeService = provider.GetRequiredService<ThemeService>();
        var appSettings = provider.GetRequiredService<AppSettingsService>();
        var savedSettings = appSettings.Load();
        themeService.Set(savedSettings.Theme);
        themeService.SetDensity(savedSettings.Density);
        themeService.RestorePalettes(savedSettings.CustomPalettes);
        themeService.SetPalette(savedSettings.Palette);
        var themeIndex = Array.IndexOf(LaunchArgs, "--theme");
        if (themeIndex >= 0 && themeIndex + 1 < LaunchArgs.Length)
        {
            var requestedTheme = LaunchArgs[themeIndex + 1];
            if (requestedTheme is "light" or "dark")
            {
                themeService.Set(requestedTheme);
            }
        }
        themeService.ThemeChanged += () => appSettings.Update(s =>
        {
            s.Theme = themeService.Mode;
            s.Density = themeService.Density;
            s.Palette = themeService.Palette;
            s.CustomPalettes = themeService.CustomPalettes;
        });
        LanguagePreferences.Apply(provider.GetRequiredService<I18nService>(), appSettings);

        var workbenchVm = provider.GetRequiredService<WorkbenchViewModel>();
        Program.WorkbenchVmRef = workbenchVm;
        workbenchVm.SetLayout(savedSettings.Layout);
        workbenchVm.RestoreOutline(savedSettings.CollapsedOutlineSections);
        workbenchVm.SetFileSort(savedSettings.FileSortKey);
        workbenchVm.SetEditorPreferences(savedSettings.EditorFontSize, savedSettings.EditorFontFamily);
        workbenchVm.ConfigureWriting(savedSettings.Writing ?? new WritingPreferences());
        provider.GetRequiredService<TypographyService>().RestoreCustom(savedSettings.CustomTypographies.Select(s => s.ToSpec()));
        workbenchVm.SetTypography(savedSettings.Typography);
        workbenchVm.SetAutoSave(savedSettings.AutoSave, savedSettings.AutoSaveDelayMilliseconds);
        workbenchVm.SetMcpRequireConfirmation(savedSettings.McpRequireConfirmation);
        workbenchVm.SetMcpAccess(savedSettings.McpAccessScope, savedSettings.McpAllowedWorkspacePath);
        workbenchVm.SetMapDisplay(
            savedSettings.MindMapSummaryLength,
            savedSettings.MindMapShowParagraphs,
            savedSettings.MindMapShowLists,
            savedSettings.MindMapShowBlocks);
        if (savedSettings.MapLayout is { } layoutMode) workbenchVm.SetMapLayout(layoutMode);
        if (savedSettings.MapStyle is { } mapStyle)
        {
            workbenchVm.SetMapStyle(mapStyle);
        }
        workbenchVm.SetAlwaysOnTop(savedSettings.AlwaysOnTop);
        workbenchVm.RegisterCommand("view.always-on-top", VexL.AlwaysOnTop, workbenchVm.ToggleAlwaysOnTop);
        workbenchVm.Git.SetAutoCommitSettings(
            savedSettings.GitAutoCommit,
            savedSettings.GitAutoCommitIntervalMinutes,
            savedSettings.GitAutoCommitMessage);
        workbenchVm.SetDocumentDefaults(savedSettings.DefaultEncoding, savedSettings.DefaultNewline);
        workbenchVm.SetExportDefaults(
            savedSettings.DefaultExportFormat,
            savedSettings.DefaultExportDirectory ?? string.Empty,
            savedSettings.ExportOpenAfter);
        workbenchVm.SetPdfPage(savedSettings.PdfSize, savedSettings.PdfMargin);
        workbenchVm.SetImagePasteMode(savedSettings.ImagePasteMode);
        if (savedSettings.IsFocusMode)
        {
            workbenchVm.ToggleFocusMode();
        }
        if (savedSettings.IsTypewriterMode)
        {
            workbenchVm.ToggleTypewriterMode();
        }
        workbenchVm.RegisterCommand("view.theme", VexL.MenuTheme, themeService.Toggle);
        workbenchVm.RegisterCommand("view.palette-cycle", VexL.WorkbenchPalette, themeService.CyclePalette);
        workbenchVm.RegisterCommand("view.language-cycle", VexL.WorkbenchLanguage, workbenchVm.CycleLanguage);
        workbenchVm.RegisterCommand("view.layout-cycle", VexL.WorkbenchLayout, () =>
        {
            var index = Array.IndexOf(WorkbenchViewModel.LayoutKeys, workbenchVm.Layout);
            workbenchVm.SetLayout(WorkbenchViewModel.LayoutKeys[(index + 1) % WorkbenchViewModel.LayoutKeys.Length]);
        });
        workbenchVm.RegisterCommand("view.preview-toggle", VexL.PreviewPaneTitle, workbenchVm.TogglePreview);
        workbenchVm.RegisterCommand("help.quickstart", VexL.HelpQuickStart, () => workbenchVm.OpenBundledDocument("快速开始.md"));
        workbenchVm.RegisterCommand("help.changelog", VexL.HelpChangelog, () => workbenchVm.OpenBundledDocument("更新日志.md"));
        workbenchVm.RegisterCommand("help.credits", VexL.HelpCredits, () => workbenchVm.OpenBundledDocument("鸣谢.md"));
        foreach (var rootPath in savedSettings.WorkspaceRoots)
        {
            if (Directory.Exists(rootPath))
            {
                workbenchVm.MountRoot(rootPath);
            }
        }
        workbenchVm.RestoreAssignments(savedSettings.WorkspaceAssignments);
        if (savedSettings.ActiveWorkspaceRoot is { } active && Directory.Exists(active))
        {
            workbenchVm.OpenFolder(active);
        }
        var folderArgument = LaunchArgs.FirstOrDefault(arg => !arg.StartsWith("--") && Directory.Exists(arg));
        if (folderArgument is not null)
        {
            workbenchVm.OpenFolder(Path.GetFullPath(folderArgument));
        }
        var fileIndex = Array.IndexOf(LaunchArgs, "--file");
        var fileArgument = fileIndex >= 0 && fileIndex + 1 < LaunchArgs.Length
            ? LaunchArgs[fileIndex + 1] : LaunchArgs.FirstOrDefault(arg => !arg.StartsWith("--") && File.Exists(arg) && DocumentStore.IsMarkdownFile(arg));
        if (fileArgument is not null && File.Exists(fileArgument))
        {
            _ = workbenchVm.OpenPathAsync(Path.GetFullPath(fileArgument));
        }
        if (folderArgument is null && fileArgument is null && new Vex.Core.Services.UpdateResumeMarker().TryConsume())
        {
            var recent = provider.GetRequiredService<RecentFilesService>().GetRecent().FirstOrDefault(File.Exists);
            if (recent is not null)
            {
                _ = workbenchVm.OpenPathAsync(Path.GetFullPath(recent));
            }
        }
        _ = workbenchVm.CheckForUpdateSilentlyAsync();
        if (LaunchArgs.Contains(Vex.Core.Services.SingleInstance.NewDocumentArgument))
        {
            workbenchVm.NewDocument();
        }
        workbenchVm.PropertyChanged += (_, e) =>
        {
            if (e.PropertyName == nameof(WorkbenchViewModel.Layout))
            {
                appSettings.Update(s => s.Layout = workbenchVm.Layout);
            }
            if (e.PropertyName == nameof(WorkbenchViewModel.EditorPrefsVersion))
            {
                appSettings.Update(s =>
                {
                    s.EditorFontSize = workbenchVm.EditorFontSize;
                    s.EditorFontFamily = workbenchVm.EditorFontFamily;
                    s.Writing = workbenchVm.Writing;
                });
            }
            if (e.PropertyName == nameof(WorkbenchViewModel.AutoSaveDelayMilliseconds))
            {
                appSettings.Update(s =>
                {
                    s.AutoSave = workbenchVm.AutoSaveEnabled;
                    s.AutoSaveDelayMilliseconds = workbenchVm.AutoSaveDelayMilliseconds;
                });
            }
            if (e.PropertyName == nameof(WorkbenchViewModel.McpAccessScope))
            {
                appSettings.Update(s =>
                {
                    s.McpAccessScope = workbenchVm.McpAccessScope;
                    s.McpAllowedWorkspacePath = workbenchVm.McpAllowedWorkspacePath;
                });
            }
            if (e.PropertyName == nameof(WorkbenchViewModel.McpRequireConfirmation))
            {
                appSettings.Update(s => s.McpRequireConfirmation = workbenchVm.McpRequireConfirmation);
            }
            if (e.PropertyName == nameof(WorkbenchViewModel.GitSettingsVersion))
            {
                appSettings.Update(s =>
                {
                    s.GitAutoCommit = workbenchVm.Git.AutoCommitEnabled;
                    s.GitAutoCommitIntervalMinutes = workbenchVm.Git.AutoCommitIntervalMinutes;
                    s.GitAutoCommitMessage = workbenchVm.Git.AutoCommitMessage;
                });
            }
            if (e.PropertyName == nameof(WorkbenchViewModel.PreferencesVersion))
            {
                appSettings.Update(s =>
                {
                    s.DefaultEncoding = workbenchVm.DefaultEncoding;
                    s.DefaultNewline = workbenchVm.DefaultNewline;
                    s.DefaultExportFormat = workbenchVm.DefaultExportFormat;
                    s.DefaultExportDirectory = workbenchVm.DefaultExportDirectory;
                    s.ExportOpenAfter = workbenchVm.ExportOpenAfter;
                    s.PdfSize = workbenchVm.PdfSize;
                    s.PdfMargin = workbenchVm.PdfMargin;
                    s.ImagePasteMode = workbenchVm.ImagePasteMode;
                });
            }
            if (e.PropertyName == nameof(WorkbenchViewModel.TypographyKey))
                appSettings.Update(s => s.Typography = workbenchVm.TypographyKey);
            if (e.PropertyName is nameof(WorkbenchViewModel.RootsVersion) or nameof(WorkbenchViewModel.WorkspaceAssignments) or nameof(WorkbenchViewModel.RootPath))
            {
                appSettings.Update(s =>
                {
                    s.WorkspaceRoots = workbenchVm.MountedRootPaths.ToList();
                    s.WorkspaceAssignments = workbenchVm.WorkspaceAssignments;
                    s.ActiveWorkspaceRoot = workbenchVm.RootPath;
                });
            }
            if (e.PropertyName == nameof(WorkbenchViewModel.MapLayout))
                appSettings.Update(s => s.MapLayout = workbenchVm.MapLayout);
            if (e.PropertyName == nameof(WorkbenchViewModel.MapSettingsVersion))
            {
                appSettings.Update(s =>
                {
                    s.MindMapSummaryLength = workbenchVm.MapSummaryLength;
                    s.MindMapShowParagraphs = workbenchVm.MapShowParagraphs;
                    s.MindMapShowLists = workbenchVm.MapShowLists;
                    s.MindMapShowBlocks = workbenchVm.MapShowBlocks;
                    s.MapStyle = workbenchVm.MapStyle;
                });
            }
            if (e.PropertyName == nameof(WorkbenchViewModel.FocusVersion))
            {
                appSettings.Update(s =>
                {
                    s.IsFocusMode = workbenchVm.IsFocusMode;
                    s.IsTypewriterMode = workbenchVm.IsTypewriterMode;
                });
            }
        };

        switch (Lifetime)
        {
            case DesktopApplicationLifetime desktop:
                desktop.MainWindow = new Window(AppWindowFactory.CreateMainOptions())
                {
                    Content = new WorkbenchView
                    {
                        Vm = provider.GetRequiredService<WorkbenchViewModel>(),
                    },
                };
                var mainWindow = desktop.MainWindow;
                AppWindowFactory.AttachWindowChrome(mainWindow);
                if (savedSettings.WindowWidth is { } w && savedSettings.WindowHeight is { } h && w > 0 && h > 0)
                {
                    mainWindow.Resize(new Size((float)w, (float)h));
                }
                if (savedSettings.WindowMaximized)
                {
                    mainWindow.WindowState = WindowState.Maximized;
                }
                mainWindow.Topmost = workbenchVm.IsAlwaysOnTop;
                Program.ActivateMainWindow = () =>
                {
                    if (mainWindow.WindowState == WindowState.Minimized)
                    {
                        mainWindow.WindowState = WindowState.Normal;
                    }
                    mainWindow.BringToFront();
                };
                mainWindow.PositionChanged += SaveWindowBounds;
                mainWindow.StateChanged += SaveWindowBounds;
                mainWindow.Closed += SaveWindowBounds;
                workbenchVm.PropertyChanged += (_, e) =>
                {
                    if (e.PropertyName == nameof(WorkbenchViewModel.IsAlwaysOnTop))
                    {
                        mainWindow.Topmost = workbenchVm.IsAlwaysOnTop;
                        appSettings.Update(s => s.AlwaysOnTop = workbenchVm.IsAlwaysOnTop);
                    }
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

    private static void SaveWindowBounds(Window window)
    {
        try
        {
            AppSettingsService.CreateDefault().Update(settings =>
            {
                settings.WindowLeft = window.Position.X;
                settings.WindowTop = window.Position.Y;
                settings.WindowWidth = window.ClientSize.Width;
                settings.WindowHeight = window.ClientSize.Height;
                settings.WindowMaximized = window.WindowState == WindowState.Maximized;
            });
        }
        catch (Exception)
        {
        }
    }
}


public static class AppWindowFactory
{
    public static WindowOptions CreateMainOptions() => new()
    {
        Title = "维刻 Vex",
        Size = new AwAUI.Size(1180, 760),
        Decorations = WindowDecorations.ExtendClientArea,
        Icon = AppIcon.TryLoad(),
    };

    public static WindowOptions CreateWorkbenchOptions() => new()
    {
        Title = "维刻 Vex",
        Size = new AwAUI.Size(1180, 760),
        Decorations = WindowDecorations.ExtendClientArea,
        Icon = AppIcon.TryLoad(),
    };

    public static void AttachWindowChrome(Window window)
    {
        window.NonClientHitTest = point =>
            Vex.Services.CornerHitResolver.Resolve(
                point.X, point.Y, window.ClientSize.Width, window.ClientSize.Height);
    }
}
