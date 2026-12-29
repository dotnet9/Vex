using System;
using System.IO;
using AwAUI;
using AwAUI.Headless;
using AwAUI.Platform;
using AwAUI.Render;
using AwAUI.Text;
using AwAUI.Themes.Fluent;
using AwAUI.UI;
using Vex;
using Vex.Modules.Appearance.Services;
using Vex.Modules.Workspace.Services;
using Vex.Modules.Workspace.ViewModels;
using Vex.Modules.Workspace.Views.Workbench;
using Vex.Services;
using Xunit;

namespace Vex.Tests.UiVerification;

[Collection("VexSequential")]
public sealed class SampleDocumentFlowTests : IDisposable
{
    private readonly DirectoryInfo _directory;
    private IDisposable? _session;

    public SampleDocumentFlowTests()
    {
        _directory = Directory.CreateTempSubdirectory("vex-sample-flow-");
        SettingsIsolation.Begin();
    }

    public void Dispose()
    {
        _session?.Dispose();
        SettingsIsolation.End();
        Vex.Core.Services.BundledDocuments.FolderOverride = string.Empty;
        TestDirectory.Delete(_directory);
    }

    private sealed class Preview(WorkbenchViewModel vm) : Application
    {
        public override void OnFrameworkInitializationCompleted()
        {
            ((SingleViewApplicationLifetime)Lifetime!).MainView = new WorkbenchView { Vm = vm };
        }
    }

    private (UIRoot Root, WorkbenchViewModel Vm, HeadlessPlatform Platform, ManualUIClock Clock) Mount()
    {
        var store = new DocumentStore();
        var files = new FileTreeService(store);
        var vm = new WorkbenchViewModel(store, files, new I18nService(),
            new RecentFilesService(Path.Combine(_directory.FullName, "recent.json")),
            new AutoSaveDraftService(Path.Combine(_directory.FullName, "drafts")),
            new ThemeService(),
            new WorkspaceRootsService(files),
            new TypographyService(Path.Combine(AppContext.BaseDirectory, "Styles", "typography-themes.json")),
            new AttachmentService());
        var platform = new HeadlessPlatform { DefaultScale = 1 };
        var window = (HeadlessWindow)platform.CreateWindow(new WindowOptions { Size = new Size(1180, 760) });
        using var renderer = new SoftwareRenderBackend();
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
        _session = lifetime.Attach(new Preview(vm), []);
        Assert.NotNull(root);
        return (root!, vm, platform, clock);
    }

    private static void Pump(UIRoot root, ManualUIClock clock, HeadlessPlatform platform, int frames)
    {
        for (var i = 0; i < frames; i++)
        {
            clock.Advance(platform.FrameInterval);
            platform.RunFrame();
            root.RunFrame();
        }
    }

    [Fact]
    public void OpenSamplesCommand_LoadsFirstSampleInApp()
    {
        var docs = _directory.CreateSubdirectory("docs");
        var samples = docs.CreateSubdirectory("samples");
        File.WriteAllText(Path.Combine(samples.FullName, "b-样例.md"), "# 乙");
        File.WriteAllText(Path.Combine(samples.FullName, "a-样例.md"), "# 甲样例正文");
        Vex.Core.Services.BundledDocuments.FolderOverride = docs.FullName;
        var (root, vm, platform, clock) = Mount();
        Pump(root, clock, platform, 10);
        vm.RunCommand("file.open-samples");
        Assert.True(SpinWait.SpinUntil(() => vm.FilePath == Path.Combine(samples.FullName, "a-样例.md"), TimeSpan.FromSeconds(7)),
            "sample document should open in app, got " + vm.FilePath);
        Pump(root, clock, platform, 10);
        Assert.Equal("# 甲样例正文", vm.Markdown);
    }

    [Fact]
    public void OpenSamplesCommand_MissingSamples_ShowsNotFoundStatus()
    {
        Vex.Core.Services.BundledDocuments.FolderOverride = Path.Combine(_directory.FullName, "missing");
        var (root, vm, platform, clock) = Mount();
        Pump(root, clock, platform, 10);
        vm.RunCommand("file.open-samples");
        Pump(root, clock, platform, 10);
        Assert.Equal(vm.T(Lang.WorkbenchView.HelpDetailDocumentNotFound), vm.StatusText);
        Assert.Null(vm.FilePath);
    }
}
