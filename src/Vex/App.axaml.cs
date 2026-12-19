using System.Globalization;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Controls.ApplicationLifetimes;
using Avalonia.Markup.Xaml;
using Avalonia.Threading;
using CodeWF.Toolkit.Lang;
using CodeWF.Toolkit.Lang.Json;
using CodeWF.Toolkit.Core.UpdateChecking;
using Microsoft.Extensions.DependencyInjection;
using Vex.Core.Services;
using Vex.Core.Theme;
using Vex.Modules.Appearance.Services;
using Vex.Modules.Help.Services;
using Vex.Modules.Mcp.Services;
using Vex.Modules.Shell.Services;
using Vex.Modules.Shell.ViewModels;
using Vex.Modules.Shell.Views;
using Vex.Modules.Workspace.Services;
using Vex.Modules.Workspace.ViewModels;

namespace Vex;

public partial class App : Application
{
    public static App Instance { get; protected set; } = null!;

        public static IServiceProvider Services { get; private set; } = null!;

    public override void Initialize()
    {
        DefaultFileOpeningService.Configure();
        CodeWF.Avalonia.Markdown.Highlighting.CodeWFMarkdownHighlightingExtensions.UseHighlighting(
            "csharp", "json", "xml", "bash", "powershell", "typescript", "markdown", "yaml");
        Modules.Workspace.Views.VexMarkdownRendering.Register();
        
        
        CodeWF.Avalonia.Markdown.MathRendering.CodeWFMarkdownMathExtensions.UseMath();
        CodeWF.Avalonia.Markdown.Mermaid.CodeWFMarkdownMermaidExtensions.EnsureRegistered();
        CodeWF.Avalonia.Markdown.CodeWFMarkdownHtmlExtensions.UseHtmlTables();
        AvaloniaXamlLoader.Load(this);
        var langPlugin = new JsonLangPlugin();
        I18nManager.Instance.Register(langPlugin, new CultureInfo("zh-CN"), out var registerError);
        if (registerError is not null)
        {
            
            CodeWF.Toolkit.Logging.Logger.Error("I18n language plugin registration failed.", new InvalidOperationException(registerError));
        }
        
        
        
        try
        {
            I18nManager.Instance.AddResource(typeof(App).Assembly, typeof(Vex.Core.Messaging.ShellActionKind).Assembly,
                typeof(CodeWF.Avalonia.Markdown.MarkdownLocalization).Assembly);
        }
        catch (Exception ex)
        {
            
            CodeWF.Toolkit.Logging.Logger.Error("I18n embedded resource merge failed.", ex);
        }
        I18nManager.Instance.CultureChanged += OnCultureChanged;
        ApplyControlCulture();

        var services = new ServiceCollection();
        ConfigureServices(services);
        OnConfigureServices(services);
        Services = services.BuildServiceProvider();
    }

        protected virtual void OnConfigureServices(IServiceCollection services)
    {
    }

    private static void ConfigureServices(IServiceCollection services)
    {
        
        services.AddSingleton<IUpdateService, VexUpdateService>();
        services.AddSingleton<IAppSettingsStore, AppSettingsStore>();
        services.AddSingleton<EditorPreferences>();
        services.AddSingleton<ExternalEditorDetector>();
        services.AddSingleton<ShellPreferencesViewModel>();
        services.AddSingleton<IAppLocalizer, AppLocalizer>();
        services.AddSingleton<IDocumentFileFactory, DocumentFileFactory>();
        services.AddSingleton<IWorkspaceFileService, WorkspaceFileService>();
        services.AddSingleton<IDocumentService, DocumentService>();
        services.AddSingleton<IEditorAppearanceState, EditorAppearanceState>();
        services.AddSingleton<IWorkspaceDocumentState, WorkspaceDocumentState>();
        services.AddSingleton<IMarkdownExportService, MarkdownExportService>();
        
        services.AddSingleton<CodeWF.Avalonia.Markdown.Editor.Services.IMarkdownEditorLocalizer, CodeWF.Avalonia.Markdown.Editor.Services.MarkdownEditorLocalizer>();
        services.AddSingleton<CodeWF.Avalonia.Markdown.Editor.Services.IMarkdownHtmlPasteConverter, VexMarkdownHtmlPasteConverter>();
        services.AddSingleton<IMarkdownOutlineService, MarkdownOutlineService>();
        services.AddSingleton<IMarkdownStatisticsService, MarkdownStatisticsService>();
        services.AddSingleton<IThemeService, ThemeService>();
        services.AddSingleton<IHelpService, HelpService>();
        services.AddSingleton<IDocumentWindowLauncher, ShellProcessLauncher>();
        services.AddSingleton<IRecentDocumentStore, RecentDocumentStore>();
        services.AddSingleton<IRecentFolderStore, RecentFolderStore>();
        services.AddSingleton<IShellStatusPublisher, ShellStatusPublisher>();
        services.AddSingleton<IShellOverlayService, ShellOverlayService>();
        services.AddSingleton<IShellToastPublisher, ShellToastPublisher>();
        services.AddSingleton<IShellDocumentWorkflowText, ShellDocumentWorkflowText>();
        services.AddSingleton<IEditorDisplayState, EditorDisplayState>();
        services.AddSingleton<IShellUnsavedChangesGuard, ShellUnsavedChangesGuard>();
        services.AddSingleton<IShellDocumentUtilityActions, ShellDocumentUtilityActions>();
        services.AddSingleton<IShellExternalPathResolver, ShellExternalPathResolver>();
        services.AddSingleton<IAutoSaveDraftService, AutoSaveDraftService>();
        services.AddSingleton<IShellDroppedPathReader, ShellDroppedPathReader>();
        services.AddSingleton<IShellDropTargetHandler, ShellDropTargetHandler>();
        services.AddSingleton<IShellStartupArgumentPublisher, ShellStartupArgumentPublisher>();
        
        services.AddSingleton<Vex.Git.ICredentialStore>(_ => Vex.Git.CredentialStoreFactory.Create());
        services.AddSingleton<Vex.Modules.Git.ViewModels.ShellGitViewModel>();
        
        services.AddSingleton<Vex.Modules.Shell.Services.WorkspaceGitStatusService>();
        services.AddSingleton<IMcpToolDispatcher, McpToolDispatcher>();
        services.AddSingleton<IMcpOperationConfirmationService, McpOperationConfirmationService>();
        services.AddSingleton<IMcpOperationAuditService, McpOperationAuditService>();
        services.AddSingleton<IMcpServerHost, McpServerHost>();

        
        services.AddSingleton<ShellAppearanceViewModel>();
        services.AddSingleton<ShellDocumentInfoViewModel>();
        services.AddSingleton<ShellDialogsViewModel>();
        services.AddSingleton<ShellEditorActionsViewModel>();
        services.AddSingleton<ShellEditorDisplayViewModel>();
        services.AddSingleton<ShellFilesViewModel>();
        services.AddSingleton<ShellFindBarViewModel>();
        services.AddSingleton<ShellHelpViewModel>();
        services.AddSingleton<ShellKeyboardShortcutViewModel>();
        services.AddSingleton<ShellNavigationViewModel>();
        services.AddSingleton(sp => new ShellOutlineViewModel(sp.GetRequiredService<IShellStatusPublisher>(), sp.GetRequiredService<ShellWindowLayoutViewModel>(), sp.GetRequiredService<IAppSettingsStore>(), sp.GetRequiredService<IWorkspaceDocumentState>()));
        services.AddSingleton<ShellRecentDocumentsViewModel>();
        services.AddSingleton<ShellDocumentToolsViewModel>();
        services.AddSingleton<ShellTitleMenuViewModel>();
        services.AddSingleton(sp => new Vex.Modules.Templates.Services.TemplateCatalog(
            Vex.Modules.Templates.Services.TemplateCatalog.ResolveBuiltinRoot(),
            () => sp.GetRequiredService<Vex.Core.Services.IAppSettingsStore>().Current.TemplatesPath));
        services.AddSingleton<ShellWindowLayoutViewModel>();
        services.AddSingleton<ShellWorkbenchViewModel>();
        services.AddSingleton<McpSettingsViewModel>();
        services.AddSingleton<MarkdownEditorViewModel>();
        services.AddSingleton<MarkdownPreviewViewModel>();
        services.AddSingleton<MarkdownLinkService>();
        services.AddSingleton<ShellActionCoordinator>();
        services.AddSingleton<MainWindowViewModel>();

        
        services.AddSingleton<MainWindow>();
    }

    public override void OnFrameworkInitializationCompleted()
    {
        if (ApplicationLifetime is IClassicDesktopStyleApplicationLifetime desktop)
        {
            Instance = this;
            
            CodeWF.Avalonia.Markdown.Controls.MarkdownImage.DimensionCachePathResolver = () =>
                Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
                    "Vex", "image-dimensions.tsv");
            
            CodeWF.Avalonia.Markdown.MarkdownImageDiskCache.CacheDirectory = Path.Combine(
                Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "Vex", "image-cache");
            ApplyInitialTheme();
            desktop.MainWindow = Services.GetRequiredService<MainWindow>();
            desktop.MainWindow.Show();
        }
        base.OnFrameworkInitializationCompleted();
    }

        protected static void ApplyInitialTheme()
    {
        var settings = Services.GetRequiredService<IAppSettingsStore>().Current;
        var themeService = Services.GetRequiredService<IThemeService>();
        if (themeService is Vex.Modules.Appearance.Services.ThemeService concrete) concrete.LoadCustomPalettes(settings.CustomPalettes);
        Services.GetRequiredService<ShellAppearanceViewModel>().LoadCustomTypographies(settings.CustomTypographies);
        var options = themeService.GetThemeOptions();
        var option = options.FirstOrDefault(item => item.Key.Equals(settings.ThemeKey, StringComparison.OrdinalIgnoreCase))
                     ?? options.First(item => item.Key.Equals("system", StringComparison.OrdinalIgnoreCase));
        var palette = themeService.GetPaletteOptions().FirstOrDefault(item =>
            item.Key.Equals(settings.PaletteKey ?? settings.ThemeKey, StringComparison.OrdinalIgnoreCase))
            
            ?? themeService.GetPaletteOptions().FirstOrDefault(item => item.Key == "teal")
            ?? themeService.GetPaletteOptions()[0];
        themeService.ApplyTheme(option, palette);
    }

    private static void OnCultureChanged(object? sender, EventArgs args)
    {
        if (Dispatcher.UIThread.CheckAccess()) ApplyControlCulture();
        else Dispatcher.UIThread.Post(ApplyControlCulture);
    }

        private static void ApplyControlCulture()
    {
        if (Application.Current is not { } application || I18nManager.Instance.Culture is not { } culture) return;
        
        var traditionalChinese = culture.Name.StartsWith("zh-Hant", StringComparison.OrdinalIgnoreCase);
        var semiCulture = traditionalChinese ? CultureInfo.GetCultureInfo("zh-TW") : culture;
        var ursaCulture = traditionalChinese ? CultureInfo.GetCultureInfo("zh-CN")
            : culture.TwoLetterISOLanguageName == "ja" ? CultureInfo.GetCultureInfo("en-US") : culture;
        foreach (var theme in application.Styles.OfType<Semi.Avalonia.SemiTheme>()) theme.Locale = semiCulture;
        foreach (var theme in application.Styles.OfType<Ursa.Themes.Semi.UrsaSemiTheme>()) theme.Locale = ursaCulture;
    }
}
