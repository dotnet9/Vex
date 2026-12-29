using System;
using System.IO;
using System.Threading;
using System.Threading.Tasks;
using AwA.Arc;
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
using Vex.Services;
using Vex.Modules.Workspace.ViewModels;
using Vex.Modules.Workspace.Views.Workbench;
using Xunit;

namespace Vex.Tests.UiVerification;

[Collection("VexSequential")]
public sealed class ImageDropUiTests : IDisposable
{
    private readonly DirectoryInfo _directory;
    private IDisposable? _session;

    public ImageDropUiTests()
    {
        _directory = Directory.CreateTempSubdirectory("vex-image-drop-");
        ArcTheme.Register();
    }

    public void Dispose()
    {
        _session?.Dispose();
        TestDirectory.Delete(_directory);
    }

    private sealed class Preview(WorkbenchViewModel vm, DocumentTemplates templates) : Application
    {
        public override void OnFrameworkInitializationCompleted()
        {
            ((SingleViewApplicationLifetime)Lifetime!).MainView = new WorkbenchView { Vm = vm, Templates = templates };
        }
    }

    private async Task<(UIRoot Root, WorkbenchViewModel Vm, HeadlessWindow Window, ManualUIClock Clock, HeadlessPlatform Platform)>
        MountWithDocument(string documentPath)
    {
        var store = new DocumentStore();
        var files = new FileTreeService(store);
        var theme = new ThemeService();
        theme.SetPalette("indigo");
        var vm = new WorkbenchViewModel(store, files, new I18nService(),
            new RecentFilesService(Path.Combine(_directory.FullName, "recent.json")),
            new AutoSaveDraftService(Path.Combine(_directory.FullName, "drafts")),
            theme, new WorkspaceRootsService(files),
            new TypographyService(Path.Combine(AppContext.BaseDirectory, "Styles", "typography-themes.json")),
            new AttachmentService());
        await vm.OpenPathAsync(documentPath);
        var templates = new DocumentTemplates(Path.Combine(AppContext.BaseDirectory, "Templates"), Path.Combine(_directory.FullName, "templates"));
        var platform = new HeadlessPlatform { DefaultScale = 1 };
        var window = (HeadlessWindow)platform.CreateWindow(new WindowOptions { Size = new Size(1440, 900) });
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
                ArcTheme.Attach(host.Root);
            }
        };
        _session = lifetime.Attach(new Preview(vm, templates), []);
        Assert.NotNull(root);
        Pump(root!, clock, platform);
        return (root!, vm, window, clock, platform);
    }

    private static void Pump(UIRoot root, ManualUIClock clock, HeadlessPlatform platform)
    {
        for (var i = 0; i < 12 && root.NeedsFrame; i++)
        {
            clock.Advance(platform.FrameInterval);
            platform.RunFrame();
            root.RunFrame();
        }
    }

    private sealed class StubFile(string name, string path) : StorageFile
    {
        public override string Name => name;
        public override string Path => path;
        public override Task<Stream> OpenReadAsync() => Task.FromResult<Stream>(File.OpenRead(path));
        public override Task<Stream> OpenWriteAsync() => Task.FromResult<Stream>(File.OpenWrite(path));
    }

    [Fact]
    public async Task DropImageOnBlock_InsertsSingleReferenceAndCopiesAsset()
    {
        var documentPath = Path.Combine(_directory.FullName, "doc.md");
        await File.WriteAllTextAsync(documentPath, "第一段\n\n第二段");
        var imagePath = Path.Combine(_directory.FullName, "pic name.png");
        await File.WriteAllBytesAsync(imagePath, [1, 2, 3, 4]);
        var (root, vm, window, clock, platform) = await MountWithDocument(documentPath);
        var blocks = root.RootElement.CollectByClass("instant-block");
        Assert.True(blocks.Count >= 2, "blocks=" + blocks.Count);
        var rect = blocks[1].GetBoundingClientRect();
        var data = new DataTransfer { Files = new StorageFile[] { new StubFile("pic name.png", imagePath) } };
        var effect = window.SendDrop(data, new Point(rect.X + rect.Width / 2, rect.Y + rect.Height / 2));
        Assert.Equal(DragDropEffects.Copy, effect);
        for (var i = 0; i < 200 && !vm.Markdown.Contains("assets/", StringComparison.Ordinal); i++)
        {
            Thread.Sleep(10);
        }
        Assert.Equal("第一段\n\n第二段\n\n![](assets/pic%20name.png)", vm.Markdown);
        Assert.True(File.Exists(Path.Combine(_directory.FullName, "assets", "pic name.png")));
        Assert.Equal(1, vm.Markdown.Split("![](", StringSplitOptions.None).Length - 1);
    }

    [Fact]
    public void DropNonImageFile_DoesNotInsert()
    {
        Assert.True(Vex.Core.Paste.ImageFiles.IsImage("x.PNG"));
        Assert.False(Vex.Core.Paste.ImageFiles.IsImage("x.md"));
    }
}
