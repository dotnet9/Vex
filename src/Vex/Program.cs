using System;
using System.Collections.Generic;
using System.Globalization;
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
                    Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "Vex", "logs"),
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
                if (languageProbe.T("Vex.L.TitleBar.WorkbenchLanguage") == "Vex.L.TitleBar.WorkbenchLanguage")
                {
                    throw new InvalidOperationException("App language resources incomplete for " + culture);
                }
                if (Vex.Core.Lang.T("Vex.Core.Lang.Workspace.Switched") == "Vex.Core.Lang.Workspace.Switched")
                {
                    throw new InvalidOperationException("Core language resources incomplete for " + culture);
                }
                if (Vex.Git.Lang.T("Vex.Git.Lang.Errors.NoOriginRemote") == "Vex.Git.Lang.Errors.NoOriginRemote")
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

        AwA.Arc.ArcTheme.Register();
        AwA.Arc.ArcHighlighting.Enable();
        _ = AwA.Arc.ArcHighlighting.PrewarmAsync(
            ["csharp", "javascript", "typescript", "json", "xml", "html", "css", "bash", "powershell", "yaml", "markdown", "python", "sql", "diff"]);
        return AwAppBuilder.Create()
            .UsePlatformDetect()
            .UseGpuRenderer(preferGpu)
            .UseDefaultTextEngine()
            .ConfigureHost((host, ctx) =>
            {
                host.UseFluentTheme();
                AwA.Arc.ArcTheme.Attach(host.Root);
                Program.UiPost = action => host.Dispatcher!.Post(action);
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

    private static void RegisterLanguageEngine()
    {
        try
        {
            var plugin = new CodeWF.Toolkit.Lang.Json.JsonLangPlugin();
            CodeWF.Toolkit.Lang.I18nManager.Instance.Register(plugin, new CultureInfo("zh-CN"), out var registerError);
            if (registerError is not null)
            {
                CodeWF.Toolkit.Logging.Logger.Error("I18n language plugin registration failed.", new InvalidOperationException(registerError));
            }
        }
        catch (Exception error)
        {
            CodeWF.Toolkit.Logging.Logger.Error("I18n engine setup failed.", error);
        }
    }

    public override void OnFrameworkInitializationCompleted()
    {
        var dataRoot = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "Vex");
        RegisterLanguageEngine();
        var services = new ServiceCollection();
        services.AddSingleton<I18nService>();
        services.AddSingleton<DocumentStore>();
        services.AddSingleton<FileTreeService>();
        services.AddSingleton<WorkspaceRootsService>();
        services.AddSingleton(new TypographyService(Path.Combine(AppContext.BaseDirectory, "Styles", "typography-themes.json")));
        services.AddSingleton<AttachmentService>();
        services.AddSingleton<ThemeService>();
        services.AddSingleton<Vex.Core.Services.IAppSettingsStore>(Vex.Core.Services.AppSettingsStore.Shared);
        services.AddSingleton(new RecentFilesService(Path.Combine(dataRoot, "recent-files.json")));
        services.AddSingleton(new AutoSaveDraftService(Path.Combine(dataRoot, "Drafts")));
        services.AddSingleton<WorkbenchViewModel>();
        var provider = services.BuildServiceProvider();
        var themeService = provider.GetRequiredService<ThemeService>();
        var appSettings = Vex.Core.Services.AppSettingsStore.Shared;
        var savedSettings = appSettings.Current;
        themeService.Set(savedSettings.ThemeKey is "light" or "dark" or "system" ? savedSettings.ThemeKey : "light");
        themeService.SetDensity(savedSettings.UiDensity ?? (savedSettings.IsCompactLayout == true ? "compact" : "normal"));
        themeService.SetMarkdownDensity(savedSettings.MdSize ?? "normal");
        themeService.LoadCustomPalettes(savedSettings.CustomPalettes);
        themeService.SetPalette(savedSettings.PaletteKey ?? "teal");
        var themeIndex = Array.IndexOf(LaunchArgs, "--theme");
        if (themeIndex >= 0 && themeIndex + 1 < LaunchArgs.Length)
        {
            var requestedTheme = LaunchArgs[themeIndex + 1];
            if (requestedTheme is "light" or "dark")
            {
                themeService.Set(requestedTheme);
            }
        }
        themeService.ThemeChanged += () => appSettings.Update(s => s with
        {
            ThemeKey = themeService.Mode,
            UiDensity = themeService.Density,
            MdSize = themeService.MarkdownDensity,
            PaletteKey = themeService.Palette,
            CustomPalettes = themeService.CustomPalettesBlob,
        });
        LanguagePreferences.Apply(provider.GetRequiredService<I18nService>(), appSettings);
        LegacyRecentImporter.Import(
            provider.GetRequiredService<RecentFilesService>(),
            new Vex.Core.Services.RecentFolderStore());

        var workbenchVm = provider.GetRequiredService<WorkbenchViewModel>();
        Program.WorkbenchVmRef = workbenchVm;
        var i18n = provider.GetRequiredService<I18nService>();
        StreamMark.AwAUI.Rendering.FrontMatterBlockView.TitleProvider = () => i18n.T(Lang.InstantPane.FrontMatterTitle);
        workbenchVm.SetLayout(savedSettings.WorkbenchLayout ?? (savedSettings.IsSourceMode == true
            ? savedSettings.IsPreviewVisible == true ? "source-render" : "source"
            : savedSettings.IsPreviewVisible == true ? "read" : "instant"));
        workbenchVm.RestoreOutline(SplitCollapsedSections(savedSettings.CollapsedOutlineSections));
        workbenchVm.SetFileSort(savedSettings.FileSortKey);
        workbenchVm.SetEditorPreferences(savedSettings.BodyFontSize ?? 15, savedSettings.EditorFontFamily ?? string.Empty);
        workbenchVm.SetFileListFontSize(savedSettings.FileListFontSize ?? 13);
        workbenchVm.ConfigureWriting(WritingPreferences.From(savedSettings));
        provider.GetRequiredService<TypographyService>().LoadCustomBlob(savedSettings.CustomTypographies);
        workbenchVm.SetTypography(savedSettings.TypographyKey ?? "Simple");
        workbenchVm.SetAutoSave(savedSettings.AutoSave ?? false, savedSettings.AutoSaveDelay ?? 2000);
        workbenchVm.SetMcpRequireConfirmation(savedSettings.McpRequireConfirmation ?? true);
        workbenchVm.SetMcpAccess(savedSettings.McpAccessScope ?? "CurrentDocument", savedSettings.McpAllowedWorkspacePath);
        workbenchVm.SetMapDisplay(
            savedSettings.MindMapSummaryLength,
            savedSettings.MindMapShowParagraphs,
            savedSettings.MindMapShowLists,
            savedSettings.MindMapShowBlocks);
        if (savedSettings.MindMapLayout is { } layoutMode) workbenchVm.SetMapLayout(layoutMode);
        if (savedSettings.MindMapStyle is { } mapStyle)
        {
            workbenchVm.SetMapStyle(mapStyle);
        }
        workbenchVm.SetAlwaysOnTop(savedSettings.IsAlwaysOnTop ?? false);
        workbenchVm.RegisterCommand("view.always-on-top", Lang.TitleBar.AlwaysOnTop, workbenchVm.ToggleAlwaysOnTop);
        workbenchVm.Git.SetAutoCommitSettings(
            savedSettings.GitAutoCommit ?? false,
            savedSettings.GitAutoCommitInterval ?? 10,
            savedSettings.GitAutoCommitMessage ?? "chore: auto commit {date}");
        workbenchVm.SetRestoreWorkspace(savedSettings.RestoreWorkspace ?? true);
        workbenchVm.SetRecoveryDrafts(savedSettings.RecoveryDrafts ?? true);
        workbenchVm.SetDocumentDefaults(savedSettings.DefaultEncoding ?? "utf-8", savedSettings.DefaultNewline ?? "system");
        workbenchVm.SetExportDefaults(
            ExportFormatFrom(savedSettings.ExportFormat),
            savedSettings.ExportFolder ?? string.Empty,
            savedSettings.ExportOpen ?? false);
        workbenchVm.SetPdfPage(savedSettings.PdfSize ?? "A4", savedSettings.PdfMargin ?? 10);
        workbenchVm.SetImagePasteMode(savedSettings.ImagePasteMode ?? "file");
        if (savedSettings.IsFocusMode == true)
        {
            workbenchVm.ToggleFocusMode();
        }
        if (savedSettings.IsTypewriterMode == true)
        {
            workbenchVm.ToggleTypewriterMode();
        }
        workbenchVm.RegisterCommand("view.theme", Lang.TitleBar.MenuTheme, themeService.Toggle);
        workbenchVm.RegisterCommand("view.palette-cycle", Lang.TitleBar.WorkbenchPalette, themeService.CyclePalette);
        workbenchVm.RegisterCommand("view.language-cycle", Lang.TitleBar.WorkbenchLanguage, workbenchVm.CycleLanguage);
        workbenchVm.RegisterCommand("view.layout-cycle", Lang.WorkbenchView.WSLayout, () =>
        {
            var index = Array.IndexOf(WorkbenchViewModel.LayoutKeys, workbenchVm.Layout);
            workbenchVm.SetLayout(WorkbenchViewModel.LayoutKeys[(index + 1) % WorkbenchViewModel.LayoutKeys.Length]);
        });
        workbenchVm.RegisterCommand("view.preview-toggle", Lang.TitleBar.PreviewPaneTitle, workbenchVm.TogglePreview);
        workbenchVm.RegisterCommand("help.quickstart", Lang.TitleBar.HelpQuickStart, () => workbenchVm.OpenBundledDocument("快速开始.md"));
        workbenchVm.RegisterCommand("help.changelog", Lang.TitleBar.HelpChangelog, () => workbenchVm.OpenBundledDocument("更新日志.md"));
        workbenchVm.RegisterCommand("help.credits", Lang.TitleBar.HelpCredits, () => workbenchVm.OpenBundledDocument("鸣谢.md"));
        if (savedSettings.RestoreWorkspace != false)
        {
            foreach (var rootPath in savedSettings.WorkspaceRoots ?? [])
            {
                if (Directory.Exists(rootPath)) workbenchVm.MountRoot(rootPath);
            }
            workbenchVm.RestoreSorts(DeserializeAssignments(savedSettings.WorkspaceSorts));
            workbenchVm.RestoreAssignments(DeserializeAssignments(savedSettings.WorkspaceAssignments));
            if (savedSettings.LastWorkspaceFolderPath is { } active && Directory.Exists(active))
                workbenchVm.OpenFolder(active);
        }
        var folderArgument = LaunchArgs.FirstOrDefault(arg => !arg.StartsWith("--") && Directory.Exists(arg));
        if (folderArgument is not null)
        {
            workbenchVm.ReplaceWorkspace(Path.GetFullPath(folderArgument));
        }
        if (savedSettings.McpAccessScope == "SelectedRoots")
            workbenchVm.SetMcpRoots(DeserializeAssignments(savedSettings.McpAllowedRoots).Where(pair => pair.Value == "allow").Select(pair => pair.Key));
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
        else if (fileArgument is null && folderArgument is null)
        {
            workbenchVm.ShowWelcome();
        }
        workbenchVm.PropertyChanged += (_, e) =>
        {
            if (workbenchVm.IsGuiding) return;
            if (e.PropertyName == nameof(WorkbenchViewModel.RestoreWorkspace))
                appSettings.Update(s => s with { RestoreWorkspace = workbenchVm.RestoreWorkspace });
            if (e.PropertyName == nameof(WorkbenchViewModel.RecoveryDrafts))
                appSettings.Update(s => s with { RecoveryDrafts = workbenchVm.RecoveryDrafts });
            if (e.PropertyName == nameof(WorkbenchViewModel.Layout))
            {
                appSettings.Update(s => s with { WorkbenchLayout = workbenchVm.Layout });
            }
            if (e.PropertyName == nameof(WorkbenchViewModel.EditorPrefsVersion))
            {
                appSettings.Update(s => workbenchVm.Writing.Apply(s with
                {
                    BodyFontSize = workbenchVm.EditorFontSize,
                    EditorFontFamily = workbenchVm.EditorFontFamily,
                }));
            }
            if (e.PropertyName == nameof(WorkbenchViewModel.AutoSaveDelayMilliseconds))
            {
                appSettings.Update(s => s with
                {
                    AutoSave = workbenchVm.AutoSaveEnabled,
                    AutoSaveDelay = workbenchVm.AutoSaveDelayMilliseconds,
                });
            }
            if (e.PropertyName == nameof(WorkbenchViewModel.McpAccessScope))
            {
                appSettings.Update(s => s with
                {
                    McpAccessScope = workbenchVm.McpAccessScope,
                    McpAllowedWorkspacePath = workbenchVm.McpAllowedWorkspacePath,
                    McpAllowedRoots = SerializeAssignments(workbenchVm.McpAllowedRoots.ToDictionary(path => path, _ => "allow")),
                });
            }
            if (e.PropertyName == nameof(WorkbenchViewModel.McpRequireConfirmation))
            {
                appSettings.Update(s => s with { McpRequireConfirmation = workbenchVm.McpRequireConfirmation });
            }
            if (e.PropertyName == nameof(WorkbenchViewModel.GitSettingsVersion))
            {
                appSettings.Update(s => s with
                {
                    GitAutoCommit = workbenchVm.Git.AutoCommitEnabled,
                    GitAutoCommitInterval = workbenchVm.Git.AutoCommitIntervalMinutes,
                    GitAutoCommitMessage = workbenchVm.Git.AutoCommitMessage,
                });
            }
            if (e.PropertyName == nameof(WorkbenchViewModel.PreferencesVersion))
            {
                appSettings.Update(s => s with
                {
                    DefaultEncoding = workbenchVm.DefaultEncoding,
                    DefaultNewline = workbenchVm.DefaultNewline,
                    ExportFormat = ExportFormatTo(workbenchVm.DefaultExportFormat),
                    ExportFolder = workbenchVm.DefaultExportDirectory,
                    ExportOpen = workbenchVm.ExportOpenAfter,
                    PdfSize = workbenchVm.PdfSize,
                    PdfMargin = workbenchVm.PdfMargin,
                    ImagePasteMode = workbenchVm.ImagePasteMode,
                });
            }
            if (e.PropertyName == nameof(WorkbenchViewModel.TypographyKey))
                appSettings.Update(s => s with { TypographyKey = workbenchVm.TypographyKey });
            if (e.PropertyName is nameof(WorkbenchViewModel.RootsVersion) or nameof(WorkbenchViewModel.WorkspaceAssignments)
                or nameof(WorkbenchViewModel.RootPath) or nameof(WorkbenchViewModel.WorkspaceSorts))
            {
                appSettings.Update(s => s with
                {
                    WorkspaceRoots = workbenchVm.MountedRootPaths.ToList(),
                    WorkspaceAssignments = SerializeAssignments(workbenchVm.WorkspaceAssignments),
                    WorkspaceSorts = SerializeAssignments(workbenchVm.WorkspaceSorts),
                    LastWorkspaceFolderPath = workbenchVm.RootPath,
                });
            }
            if (e.PropertyName == nameof(WorkbenchViewModel.MapLayout))
                appSettings.Update(s => s with { MindMapLayout = workbenchVm.MapLayout });
            if (e.PropertyName == nameof(WorkbenchViewModel.MapSettingsVersion))
            {
                appSettings.Update(s => s with
                {
                    MindMapSummaryLength = workbenchVm.MapSummaryLength,
                    MindMapShowParagraphs = workbenchVm.MapShowParagraphs,
                    MindMapShowLists = workbenchVm.MapShowLists,
                    MindMapShowBlocks = workbenchVm.MapShowBlocks,
                    MindMapStyle = workbenchVm.MapStyle,
                });
            }
            if (e.PropertyName == nameof(WorkbenchViewModel.FocusVersion))
            {
                appSettings.Update(s => s with
                {
                    IsFocusMode = workbenchVm.IsFocusMode,
                    IsTypewriterMode = workbenchVm.IsTypewriterMode,
                });
            }
        };

        switch (Lifetime)
        {
            case DesktopApplicationLifetime desktop:
                var workbench = provider.GetRequiredService<WorkbenchViewModel>();
                desktop.MainWindow = new Window(AppWindowFactory.CreateMainOptions(workbench.T(Lang.WorkbenchView.AppTitle)))
                {
                    Content = new WorkbenchView
                    {
                        Vm = workbench,
                    },
                };
                var mainWindow = desktop.MainWindow;
                AppWindowFactory.AttachWindowChrome(mainWindow);
                if (savedSettings.WindowWidth is > 0 and < 100000 and var w && savedSettings.WindowHeight is > 0 and < 100000 and var h)
                {
                    mainWindow.Resize(new Size((float)w, (float)h));
                }
                if (savedSettings.WindowX is > -100000 and < 100000 and var x && savedSettings.WindowY is > -100000 and < 100000 and var y)
                {
                    mainWindow.ApplyPlacement(new WindowPlacement(new Point((float)x, (float)y), mainWindow.ClientSize, WindowState.Normal));
                    mainWindow.Opened += window => window.EnsureOnScreen();
                }
                if (savedSettings.IsWindowMaximized == true)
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
                        appSettings.Update(s => s with { IsAlwaysOnTop = workbenchVm.IsAlwaysOnTop });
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
            var placement = window.GetPlacement();
            if (placement.State == WindowState.Minimized || placement.Size.Width <= 0 || placement.Size.Height <= 0) return;
            Vex.Core.Services.AppSettingsStore.Shared.Update(settings => settings with
            {
                WindowX = placement.Position.X,
                WindowY = placement.Position.Y,
                WindowWidth = placement.Size.Width,
                WindowHeight = placement.Size.Height,
                IsWindowMaximized = placement.State == WindowState.Maximized,
            });
        }
        catch (Exception error)
        {
            CodeWF.Toolkit.Logging.Logger.Warn($"[WindowBounds] {error}", error);
        }
    }

    private static string ExportFormatFrom(string? format) => format switch
    {
        "PDF" => "pdf",
        "PNG" => "png",
        "Markdown" => "md",
        "Word" => "docx",
        "HTML" => "html",
        _ => "html",
    };

    private static string ExportFormatTo(string format) => format switch
    {
        "pdf" => "PDF",
        "png" => "PNG",
        "md" => "Markdown",
        "docx" => "Word",
        _ => "HTML",
    };

    private static System.Collections.Generic.Dictionary<string, string> DeserializeAssignments(string? json)
    {
        if (string.IsNullOrWhiteSpace(json)) return [];
        try
        {
            return System.Text.Json.JsonSerializer.Deserialize(json, Vex.Serialization.VexJsonContext.Default.DictionaryStringString)
                ?? [];
        }
        catch (System.Text.Json.JsonException error)
        {
            CodeWF.Toolkit.Logging.Logger.Warn($"[Assignments] {error}", error);
            return [];
        }
    }

    private static string SerializeAssignments(IReadOnlyDictionary<string, string> assignments) =>
        System.Text.Json.JsonSerializer.Serialize(assignments, Vex.Serialization.VexJsonContext.Default.DictionaryStringString);

    private static System.Collections.Generic.List<string> SplitCollapsedSections(string? persisted) =>
        [.. (persisted ?? string.Empty).Split('\n', StringSplitOptions.RemoveEmptyEntries)];
}


public static class AppWindowFactory
{
    public static WindowOptions CreateMainOptions(string title) => new()
    {
        Title = title,
        Size = new AwAUI.Size(1180, 760),
        Decorations = WindowDecorations.ExtendClientArea,
        Icon = AppIcon.TryLoad(),
    };

    public static WindowOptions CreateWorkbenchOptions(string title) => new()
    {
        Title = title,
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
