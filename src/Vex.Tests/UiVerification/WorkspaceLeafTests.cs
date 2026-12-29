using System;
using System.IO;
using System.Security.Cryptography;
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

[Collection("VexSequential")]
public sealed class WorkspaceLeafTests
{
    private const int SettleFrameCount = 30;
    private sealed class Probe(WorkbenchViewModel vm, DocumentTemplates templates) : Application
    {
        public override void OnFrameworkInitializationCompleted()
        {
            ((SingleViewApplicationLifetime)Lifetime!).MainView = new WorkbenchView { Vm = vm, Templates = templates };
        }
    }

    private static WorkbenchViewModel CreateViewModel(string root)
    {
        var store = new DocumentStore();
        var files = new FileTreeService(store);
        return new WorkbenchViewModel(
            store,
            files,
            new I18nService(),
            new RecentFilesService(Path.Combine(root, "recent.json")),
            new AutoSaveDraftService(Path.Combine(root, "drafts")),
            new ThemeService(),
            new WorkspaceRootsService(files),
            new TypographyService(Path.Combine(AppContext.BaseDirectory, "Styles", "typography-themes.json")),
            new AttachmentService());
    }

    private static string RunLeafWindowHash(string rootDirectory)
    {
        var platform = new HeadlessPlatform { DefaultScale = 1 };
        var window = (HeadlessWindow)platform.CreateWindow(new WindowOptions { Size = new Size(1440, 900) });
        using var renderer = new SoftwareRenderBackend();
        var clock = new ManualUIClock();
        var fonts = new FontCollection { SystemFonts = SystemFonts.Default };
        var vm = CreateViewModel(rootDirectory);
        vm.MountRoot(Path.Combine(rootDirectory, "proj-a"));
        var lifetime = new SingleViewApplicationLifetime(window, platform, renderer, new DefaultTextEngine(fonts))
        {
            HostConfiguring = host =>
            {
                host.Root.Clock = clock;
                host.UseFluentTheme();
                AwA.Arc.ArcTheme.Attach(host.Root);
            }
        };
        var templates = new DocumentTemplates(Path.Combine(AppContext.BaseDirectory, "Templates"), Path.Combine(rootDirectory, "templates"));
        using var session = lifetime.Attach(new Probe(vm, templates), []);
        Assert.True(SpinWait.SpinUntil(() =>
        {
            clock.Advance(platform.FrameInterval);
            platform.RunFrame();
            return lifetime.Host!.Root.RootElement.CollectByClass("sage-leaf").FirstOrDefault() is ImageElement { LoadState: ImageLoadState.Ready };
        }, TimeSpan.FromSeconds(15)), "sage leaf should decode");
        for (var i = 0; i < SettleFrameCount; i++)
        {
            clock.Advance(platform.FrameInterval);
            platform.RunFrame();
        }
        Assert.NotNull(window.Framebuffer);
        if (Environment.GetEnvironmentVariable("VEX_LEAF_DUMP") is { } dumpDir)
            PngCodec.Save(window.Framebuffer, Path.Combine(dumpDir, $"leaf-{Guid.NewGuid():N}.png"));
        using var ms = new MemoryStream();
        for (var y = 620; y < 840; y++)
        {
            var row = window.Framebuffer!.GetRow(y);
            ms.Write(row.Slice(80, 480));
        }
        return Convert.ToHexString(MD5.HashData(ms.ToArray()));
    }

    [Fact]
    public void LeafPaintsInConsecutiveWindows()
    {
        var directory = Directory.CreateTempSubdirectory("vex-leaf-");
        try
        {
            var root = directory.CreateSubdirectory("proj-a");
            File.WriteAllText(Path.Combine(root.FullName, "甲.md"), "# 甲标题\n正文");

            var first = RunLeafWindowHash(directory.FullName);
            for (var i = 2; i <= 3; i++)
            {
                var hash = RunLeafWindowHash(directory.FullName);
                Assert.Equal(first, hash);
            }
        }
        finally
        {
            directory.Delete(true);
        }
    }
}
