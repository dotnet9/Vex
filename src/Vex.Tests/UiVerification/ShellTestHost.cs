using AwAUI;
using AwAUI.Headless;
using AwAUI.Imaging;
using AwAUI.Platform;
using AwAUI.Render;
using AwAUI.Text;
using AwAUI.Themes.Fluent;
using AwAUI.UI;
using Vex.Modules.Appearance.Services;
using Vex.Modules.Workspace.Services;
using Vex.Modules.Workspace.ViewModels;
using Vex.Modules.Workspace.Views.Workbench;
using Vex.Services;
using Xunit;

namespace Vex.Tests.UiVerification;

internal sealed class ShellTestHost : IDisposable
{
    private readonly DirectoryInfo _directory;
    private readonly SoftwareRenderBackend _renderer;
    private readonly IDisposable _session;

    public UIRoot Root { get; }
    public HeadlessWindow Window { get; }
    public HeadlessPlatform Platform { get; }
    public ManualUIClock Clock { get; }
    public WorkbenchViewModel Vm { get; }

    private ShellTestHost(DirectoryInfo directory, UIRoot root, HeadlessWindow window, HeadlessPlatform platform, ManualUIClock clock, WorkbenchViewModel vm, SoftwareRenderBackend renderer, IDisposable session)
    {
        _directory = directory;
        Root = root;
        Window = window;
        Platform = platform;
        Clock = clock;
        Vm = vm;
        _renderer = renderer;
        _session = session;
    }

    public static ShellTestHost Create(int width, int height, double scale = 1, string theme = "light", string layout = "instant", bool gitMode = false, int pumpFrames = 12)
    {
        var directory = Directory.CreateTempSubdirectory("vex-shell-host-");
        AwA.Arc.ArcTheme.Register();
        TitleBar.WindowsChromeOverride = true;
        var store = new DocumentStore();
        var files = new FileTreeService(store);
        var themeService = new ThemeService();
        var drafts = new AutoSaveDraftService(Path.Combine(directory.FullName, "drafts"));
        themeService.SetPalette("indigo");
        themeService.Set(theme);
        var language = new I18nService();
        language.SetCulture("zh-CN");
        var recent = new RecentFilesService(Path.Combine(directory.FullName, "recent.json"));
        var vm = new WorkbenchViewModel(store, files, language, recent, drafts, themeService,
            new WorkspaceRootsService(files),
            new TypographyService(Path.Combine(AppContext.BaseDirectory, "Styles", "typography-themes.json")),
            new AttachmentService());
        var folder = directory.CreateSubdirectory("samples");
        foreach (var filename in new[] { "排版与写作", "数学与化学" })
            File.WriteAllText(Path.Combine(folder.FullName, filename + ".md"), string.Empty);
        vm.MountRoot(folder.FullName);
        var sample = File.ReadAllText(Path.Combine(AppContext.BaseDirectory, "parity-sample.md"));
        var filePath = Path.Combine(folder.FullName, "排版与写作.md");
        store.SaveAsync(filePath, sample).GetAwaiter().GetResult();
        store.RestoreSession(store.CaptureSession() with { Baseline = string.Empty, SavedAt = DateTime.MinValue });
        vm.SetStatus(vm.T(Lang.WorkbenchViewModel.WorkbenchReady));
        vm.SetLayout(layout);
        vm.SetTypography("Simple");
        var platform = new HeadlessPlatform { DefaultScale = scale };
        var window = (HeadlessWindow)platform.CreateWindow(new WindowOptions { Size = new Size(width, height) });
        var renderer = new SoftwareRenderBackend();
        var clock = new ManualUIClock();
        var fonts = new FontCollection { SystemFonts = SystemFonts.Default };
        UIRoot? root = null;
        var lifetime = new SingleViewApplicationLifetime(window, platform, renderer, new DefaultTextEngine(fonts))
        {
            HostConfiguring = host =>
            {
                root = host.Root;
                root.Clock = clock;
                host.UseFluentTheme();
                AwA.Arc.ArcTheme.Attach(host.Root);
            }
        };
        var templates = new DocumentTemplates(Path.Combine(AppContext.BaseDirectory, "Templates"), Path.Combine(directory.FullName, "templates"));
        var session = lifetime.Attach(new ShellApplication(vm, templates), []);
        Assert.NotNull(root);
        Pump(platform, clock, pumpFrames);
        if (gitMode)
        {
            vm.RunCommand("mode-git");
            Pump(platform, clock, pumpFrames);
        }
        return new ShellTestHost(directory, root!, window, platform, clock, vm, renderer, session);
    }

    public void Pump(int frames = 6) => Pump(Platform, Clock, frames);

    public static void Pump(HeadlessPlatform platform, ManualUIClock clock, int frames)
    {
        for (var i = 0; i < frames; i++)
        {
            clock.Advance(platform.FrameInterval);
            platform.RunFrame();
        }
    }

    public void Dispose()
    {
        _session.Dispose();
        _renderer.Dispose();
        TestDirectory.Delete(_directory);
    }

    private sealed class ShellApplication(WorkbenchViewModel vm, DocumentTemplates templates) : Application
    {
        public override void OnFrameworkInitializationCompleted()
        {
            ((SingleViewApplicationLifetime)Lifetime!).MainView = new WorkbenchView { Vm = vm, Templates = templates };
        }
    }
}
