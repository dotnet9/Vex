using System;
using System.IO;
using System.Linq;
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
public sealed class SettingsStructureTests : IDisposable
{
    private readonly DirectoryInfo _directory;
    private IDisposable? _session;

    public SettingsStructureTests()
    {
        _directory = Directory.CreateTempSubdirectory("vex-settings-structure-");
        ArcTheme.Register();
    }

    public void Dispose()
    {
        _session?.Dispose();
        TestDirectory.Delete(_directory);
    }

    private sealed class Preview(SettingsPane pane) : Application
    {
        public override void OnFrameworkInitializationCompleted()
        {
            ((SingleViewApplicationLifetime)Lifetime!).MainView = pane;
        }
    }

    private (UIRoot Root, WorkbenchViewModel Vm, SettingsPane Pane, ManualUIClock Clock, HeadlessPlatform Platform) Mount()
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
        var pane = new SettingsPane { Vm = vm };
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
                ArcTheme.Attach(host.Root);
            }
        };
        _session = lifetime.Attach(new Preview(pane), []);
        Assert.NotNull(root);
        return (root!, vm, pane, clock, platform);
    }

    private static void Pump(UIRoot root, ManualUIClock clock, HeadlessPlatform platform, int frames = 8)
    {
        for (var i = 0; i < frames; i++)
        {
            clock.Advance(platform.FrameInterval);
            platform.RunFrame();
            root.RunFrame();
        }
    }

    private static void SelectSection(SettingsPane pane, int index)
    {
        typeof(SettingsPane).GetMethod("Select", System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance)!
            .Invoke(pane, new object[] { index });
    }

    private static bool ContainsLiteralText(UIRoot root, string literal)
    {
        return root.RootElement.CollectByClass("pref-page")
            .Any(page => page.TextContent.Contains(literal, StringComparison.Ordinal));
    }

    [Fact]
    public void ImagesSection_ShowsAllImageSettingsWithoutLiteralCode()
    {
        var (root, vm, pane, clock, platform) = Mount();
        SelectSection(pane, 2);
        Pump(root, clock, platform);
        var text = root.RootElement.ByClass("pref-page").TextContent;
        Assert.Contains(vm.T(Lang.SettingsPane.PrefImageFolder), text);
        Assert.Contains(vm.T(Lang.SettingsPane.ImagePasteFile), text);
        Assert.Contains(vm.T(Lang.SettingsStructureTests.PrefImageCopy), text);
        Assert.Contains(vm.T(Lang.SettingsPane.PrefImageRelative), text);
        Assert.Contains(vm.T(Lang.SettingsStructureTests.PrefMediaZoom), text);
        Assert.False(ContainsLiteralText(root, "} else {"), "literal '} else {' rendered in images section");
        Assert.False(ContainsLiteralText(root, "} else"), "literal '} else' rendered in images section");
        Assert.True(!text.Contains(vm.T(Lang.SettingsStructureTests.McpSettingsDescription)), "MCP content leaked into images section");
    }

    [Fact]
    public void ExportSection_HasNoImageSettings()
    {
        var (root, vm, pane, clock, platform) = Mount();
        SelectSection(pane, 4);
        Pump(root, clock, platform);
        var text = root.RootElement.ByClass("pref-page").TextContent;
        Assert.Contains(vm.T(Lang.SettingsStructureTests.PrefPdfSize), text);
        Assert.False(text.Contains(vm.T(Lang.SettingsStructureTests.PrefImageCopy)), "image copy switch leaked into export section");
        Assert.False(text.Contains(vm.T(Lang.SettingsStructureTests.PrefMediaZoom)), "media zoom switch leaked into export section");
        Assert.False(ContainsLiteralText(root, "} else {"), "literal '} else {' rendered in export section");
    }

    [Fact]
    public void McpSection_RendersStandalone()
    {
        var (root, vm, pane, clock, platform) = Mount();
        SelectSection(pane, 6);
        Pump(root, clock, platform);
        var text = root.RootElement.ByClass("pref-page").TextContent;
        Assert.Contains(vm.T(Lang.SettingsStructureTests.McpSettingsDescription), text);
        Assert.Contains(vm.T(Lang.SettingsPane.SettingsMcpGenerateToken), text);
        Assert.False(text.Contains(vm.T(Lang.SettingsStructureTests.PrefPdfSize)), "export content leaked into mcp section");
        Assert.False(ContainsLiteralText(root, "} else {"), "literal '} else {' rendered in mcp section");
    }

    [Fact]
    public void GeneralSection_IsUnaffectedByStructure()
    {
        var (root, vm, pane, clock, platform) = Mount();
        SelectSection(pane, 0);
        Pump(root, clock, platform);
        var text = root.RootElement.ByClass("pref-page").TextContent;
        Assert.Contains(vm.T(Lang.SettingsPane.PrefLanguage), text);
        Assert.False(ContainsLiteralText(root, "} else {"), "literal '} else {' rendered in general section");
    }
}
