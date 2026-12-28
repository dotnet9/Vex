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
    private IDisposable? _secondarySession;

    public SettingsStructureTests()
    {
        _directory = Directory.CreateTempSubdirectory("vex-settings-structure-");
        ArcTheme.Register();
        SettingsIsolation.Begin();
    }

    public void Dispose()
    {
        _session?.Dispose();
        _secondarySession?.Dispose();
        SettingsIsolation.End();
        TestDirectory.Delete(_directory);
    }

    private sealed class Preview(AwAUI.UI.Node pane) : Application
    {
        public override void OnFrameworkInitializationCompleted()
        {
            ((SingleViewApplicationLifetime)Lifetime!).MainView = pane;
        }
    }

    private (UIRoot Root, WorkbenchViewModel Vm, SettingsPane Pane, ManualUIClock Clock, HeadlessPlatform Platform, HeadlessWindow Window) Mount(Vex.Core.Services.IExternalEditorDetector? editorDetector = null)
    {
        var store = new DocumentStore();
        var files = new FileTreeService(store);
        var theme = new ThemeService();
        theme.SetPalette("indigo");
        theme.Set(Environment.GetEnvironmentVariable("VEX_SETTINGS_THEME") ?? "light");
        var vm = new WorkbenchViewModel(store, files, new I18nService(),
            new RecentFilesService(Path.Combine(_directory.FullName, "recent.json")),
            new AutoSaveDraftService(Path.Combine(_directory.FullName, "drafts")),
            theme, new WorkspaceRootsService(files),
            new TypographyService(Path.Combine(AppContext.BaseDirectory, "Styles", "typography-themes.json")),
            new AttachmentService());
        var pane = new SettingsPane { Vm = vm, EditorDetector = editorDetector ?? new Vex.Core.Services.UnknownExternalEditorDetector() };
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
        return (root!, vm, pane, clock, platform, window);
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
        var (root, vm, pane, clock, platform, window) = Mount();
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
        var (root, vm, pane, clock, platform, window) = Mount();
        SelectSection(pane, 4);
        Pump(root, clock, platform);
        var text = root.RootElement.ByClass("pref-page").TextContent;
        Assert.Contains(vm.T(Lang.SettingsStructureTests.PrefPdfSize), text);
        Assert.DoesNotContain(vm.T(Lang.SettingsPane.WorkbenchExportHtml), text);
        Assert.DoesNotContain(vm.T(Lang.SettingsPane.WorkbenchExportMd), text);
        Assert.False(text.Contains(vm.T(Lang.SettingsStructureTests.PrefImageCopy)), "image copy switch leaked into export section");
        Assert.False(text.Contains(vm.T(Lang.SettingsStructureTests.PrefMediaZoom)), "media zoom switch leaked into export section");
        Assert.False(ContainsLiteralText(root, "} else {"), "literal '} else {' rendered in export section");
    }

    [Fact]
    public void McpSection_RendersStandalone()
    {
        var (root, vm, pane, clock, platform, window) = Mount();
        SelectSection(pane, 6);
        Pump(root, clock, platform);
        var text = root.RootElement.ByClass("pref-page").TextContent;
        Assert.Contains(vm.T(Lang.SettingsStructureTests.McpSettingsDescription), text);
        Assert.Contains(vm.T(Lang.SettingsPane.McpAuthorizationToken), text);
        Assert.Contains(vm.T(Lang.SettingsPane.McpServerEnabled), text);
        var enableSwitch = Assert.Single(root.RootElement.CollectByClass("switch-McpRunning"));
        Assert.Equal("switch-knob", enableSwitch.ElementChildren[0].GetAttribute("class"));
        Assert.Single(root.RootElement.CollectByClass("mcp-scope-actions"));
        var status = Assert.Single(root.RootElement.CollectByClass("mcp-status"));
        Assert.Equal("stopped", status.GetAttribute("data-state"));
        Assert.False(text.Contains(vm.T(Lang.SettingsPane.SettingsMcpGenerateToken)), "standalone generate button should be replaced by the token field");
        Assert.False(text.Contains(vm.T(Lang.SettingsStructureTests.PrefPdfSize)), "export content leaked into mcp section");
        Assert.False(ContainsLiteralText(root, "} else {"), "literal '} else {' rendered in mcp section");
    }

    [Fact]
    public void McpClientsSection_HighlightsJsonConfig()
    {
        var (root, vm, pane, clock, platform, window) = Mount();
        SelectSection(pane, 6);
        Pump(root, clock, platform);
        typeof(SettingsPane).GetMethod("SelectMcpTab", System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance)!
            .Invoke(pane, new object[] { 1 });
        Pump(root, clock, platform);
        Assert.NotEmpty(root.RootElement.CollectByClass("jx-key"));
        Assert.NotEmpty(root.RootElement.CollectByClass("jx-string"));
        Assert.Single(root.RootElement.CollectByClass("vex-code-frame"));
        Assert.Single(root.RootElement.CollectByClass("md-code-header"));
        Assert.Single(root.RootElement.CollectByClass("md-code-language"));
        Assert.Equal(3, root.RootElement.CollectByClass("md-code-tool").Count);
    }

    [Fact]
    public void McpSection_CustomScope_ShowsFolderInput()
    {
        var (root, vm, pane, clock, platform, window) = Mount();
        SelectSection(pane, 6);
        Pump(root, clock, platform);
        Assert.Empty(root.RootElement.CollectByClass("mcp-folder-input"));
        vm.SetMcpAccess("CustomFolder", _directory.FullName);
        Pump(root, clock, platform);
        Assert.Single(root.RootElement.CollectByClass("mcp-folder-input"));
        Assert.DoesNotContain(vm.T(Lang.SettingsPane.McpErrorFolderAbsolute), root.RootElement.ByClass("pref-page").TextContent);
        vm.SetMcpAccess("CurrentDocument");
        Pump(root, clock, platform);
        Assert.Empty(root.RootElement.CollectByClass("mcp-folder-input"));
    }

    [Fact]
    public void GeneralSection_IsUnaffectedByStructure()
    {
        var (root, vm, pane, clock, platform, window) = Mount();
        SelectSection(pane, 0);
        Pump(root, clock, platform);
        var text = root.RootElement.ByClass("pref-page").TextContent;
        Assert.Contains(vm.T(Lang.SettingsPane.PrefLinkOpenMode), text);
        Assert.DoesNotContain(vm.T(Lang.SettingsPane.DraftsSectionTitle), text);
        Assert.False(ContainsLiteralText(root, "} else {"), "literal '} else {' rendered in general section");
    }

    [Fact]
    public void McpToken_IsMaskedByDefault_AndRevealTogglesInput()
    {
        var (root, vm, pane, clock, platform, window) = Mount();
        Assert.True(Vex.Modules.Mcp.Services.McpTokenService.TrySave("vex-test-mcp-token-0123456789abcdef"));
        SelectSection(pane, 6);
        Pump(root, clock, platform);
        Assert.Equal("password", TokenInput(root).GetAttribute("type"));
        ClickElement(root, window, clock, platform, "mcp-token-action");
        Assert.Equal("text", TokenInput(root).GetAttribute("type"));
        Assert.Contains("on", root.RootElement.CollectByClass("mcp-token-action").First().GetAttribute("class")!.Split(' '));
        ClickElement(root, window, clock, platform, "mcp-token-action");
        Assert.Equal("password", TokenInput(root).GetAttribute("type"));
        Assert.DoesNotContain("on", root.RootElement.CollectByClass("mcp-token-action").First().GetAttribute("class")!.Split(' '));
    }

    [Fact]
    public void McpToken_Regenerate_ReplacesStoredToken()
    {
        var (root, vm, pane, clock, platform, window) = Mount();
        Assert.True(Vex.Modules.Mcp.Services.McpTokenService.TrySave("vex-test-mcp-token-0123456789abcdef"));
        SelectSection(pane, 6);
        Pump(root, clock, platform);
        var stale = Vex.Modules.Mcp.Services.McpTokenService.Current;
        ClickElement(root, window, clock, platform, "mcp-token-regen");
        var fresh = Vex.Modules.Mcp.Services.McpTokenService.Current;
        Assert.NotEqual(stale, fresh);
        Assert.True(Vex.Modules.Mcp.Services.McpTokenService.IsValid(fresh));
        Assert.Equal("password", TokenInput(root).GetAttribute("type"));
    }

    [Fact]
    public void McpToken_ShortEdit_ShowsErrorAndKeepsStoredToken()
    {
        var (root, vm, pane, clock, platform, window) = Mount();
        Assert.True(Vex.Modules.Mcp.Services.McpTokenService.TrySave("vex-test-mcp-token-0123456789abcdef"));
        SelectSection(pane, 6);
        Pump(root, clock, platform);
        var input = TokenInput(root);
        var rect = input.GetBoundingClientRect();
        var point = new AwAUI.Point(rect.X + rect.Width / 2, rect.Y + rect.Height / 2);
        window.SendPointer(new RawPointerEvent(RawPointerEventType.Down, PointerType.Mouse, 1, point, PointerButtons.Left, PointerButtons.Left, KeyModifiers.None, TimeSpan.Zero));
        window.SendPointer(new RawPointerEvent(RawPointerEventType.Up, PointerType.Mouse, 1, point, PointerButtons.Left, PointerButtons.None, KeyModifiers.None, TimeSpan.Zero));
        Pump(root, clock, platform);
        window.TypeText("short-token");
        Pump(root, clock, platform);
        Assert.False(Vex.Modules.Mcp.Services.McpTokenService.IsValid("short-token"));
        Assert.Equal("vex-test-mcp-token-0123456789abcdef", Vex.Modules.Mcp.Services.McpTokenService.Current);
        Assert.Contains(vm.T(Lang.SettingsPane.McpErrorTokenShort), root.RootElement.ByClass("pref-page").TextContent);
    }

    [Fact]
    public void GeneralSection_OpenDataFolder_InvokesPlatformLauncher()
    {
        var (root, vm, pane, clock, platform, window) = Mount();
        var launched = new List<string>();
        pane.FolderLauncher = new FakeFolderLauncher(path => { launched.Add(path); return true; });
        SelectSection(pane, 0);
        Pump(root, clock, platform);
        Assert.Contains(vm.T(Lang.SettingsPane.PrefOpenDataFolder), root.RootElement.ByClass("pref-page").TextContent);
        ClickElement(root, window, clock, platform, "pref-data-folder");
        Assert.Single(launched);
        Assert.Equal(Path.GetDirectoryName(SettingsIsolation.StorePath), launched[0]);
    }

    [Fact]
    public void GeneralSection_OpenDataFolder_FailureSetsStatus()
    {
        var (root, vm, pane, clock, platform, window) = Mount();
        pane.FolderLauncher = new FakeFolderLauncher(_ => false);
        SelectSection(pane, 0);
        Pump(root, clock, platform);
        ClickElement(root, window, clock, platform, "pref-data-folder");
        Assert.Equal(vm.T(Lang.GitViewModel.ErrorMessageCannotOpenFolder), vm.StatusText);
    }

    private sealed class FakeFolderLauncher(Func<string, bool> open) : Vex.Core.Shell.IFolderLauncher
    {
        public bool Open(string path) => open(path);
    }

    private sealed class FakeEditorDetector(params string[] names) : Vex.Core.Services.IExternalEditorDetector
    {
        public string Platform => "fake";

        public IReadOnlyList<Vex.Core.Services.ExternalEditorInfo> Detect() =>
            names.Select((name, index) => new Vex.Core.Services.ExternalEditorInfo(name, "X:\\fake\\" + index + "\\edit.exe")).ToArray();
    }

    [Fact]
    public void GeneralSection_ExternalEditorDropdown_PrefillsDetectedEditors()
    {
        var detector = new FakeEditorDetector("Fake Editor", "Second Editor");
        var (root, vm, pane, clock, platform, window) = Mount(detector);
        SelectSection(pane, 0);
        Pump(root, clock, platform);
        var names = ((State<string[]>)typeof(SettingsPane).GetField("_editorNames", System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance)!.GetValue(pane)!).Peek();
        Assert.Contains("Fake Editor", names);
        Assert.Contains("Second Editor", names);
    }

    private static int? ProbeInt(string name) =>
        int.TryParse(Environment.GetEnvironmentVariable(name), out var value) ? value : null;

    private static Element TokenInput(UIRoot root)
    {
        var box = root.RootElement.CollectByClass("mcp-token-input").First();
        return box.ElementChildren[0];
    }

    [Fact]
    public void DumpSettingsGeometry()
    {
        var output = Environment.GetEnvironmentVariable("VEX_PROBE_OUTPUT");
        if (string.IsNullOrWhiteSpace(output)) return;
        var (root, vm, pane, clock, platform, window) = Mount();
        SelectSection(pane, ProbeInt("VEX_PROBE_SECTION") ?? 3);
        Pump(root, clock, platform);
        var depth = ProbeInt("VEX_PROBE_DEPTH") ?? 6;
        var lines = new List<string>();
        void Dump(AwAUI.UI.Element element, int level)
        {
            var rect = element.GetBoundingClientRect();
            var css = element.ComputedStyle;
            var text = element.ElementChildren.Count == 0 ? element.TextContent : string.Empty;
            var own = text.Length > 0 ? $" \"{text[..Math.Min(text.Length, 20)]}\"" : string.Empty;
            lines.Add(string.Create(System.Globalization.CultureInfo.InvariantCulture, $"{new string(' ', level * 2)}{element.GetType().Name.Replace("Element", string.Empty)} [{string.Join(" ", element.Classes)}] x={rect.X:F2} y={rect.Y:F2} w={rect.Width:F2} h={rect.Height:F2} fs={css?.FontSize} lh={css?.LineHeight} fw={css?.FontWeight} color={css?.Color} bg={css?.BackgroundColor} mt={css?.MarginTop} ml={css?.MarginLeft} mb={css?.MarginBottom} pt={css?.PaddingTop} pl={css?.PaddingLeft} pb={css?.PaddingBottom} bw={css?.BorderTopWidth} align={css?.AlignItems} justify={css?.JustifyContent} shadow={css?.BoxShadow}{own}"));
            if (level >= depth) return;
            foreach (var child in element.ElementChildren) Dump(child, level + 1);
        }
        Dump(root.RootElement.ByClass("settings-root"), 0);
        File.WriteAllLines(output, lines);
    }

    [Fact]
    public void ImagePasteSection_SingleHeadingKnobSwitchesAndWideGroup()
    {
        var (root, vm, pane, clock, platform, window) = Mount();
        SelectSection(pane, 2);
        Pump(root, clock, platform);
        var page = root.RootElement.ByClass("pref-page");
        var heading = vm.T(Lang.SettingsPane.ImagePasteHeading);
        Assert.Equal(1, page.TextContent.Split(heading).Length - 1);
        Assert.DoesNotContain(vm.T(Lang.GitPane.SettingsOn), page.TextContent, StringComparison.Ordinal);
        Assert.DoesNotContain(vm.T(Lang.GitPane.SettingsOff), page.TextContent, StringComparison.Ordinal);
        foreach (var className in new[] { "switch-ImageCopy", "switch-ImageRelative", "switch-MediaZoom" })
        {
            var toggle = root.RootElement.CollectByClass(className).First();
            Assert.Equal("switch-knob", toggle.ElementChildren[0].GetAttribute("class"));
            Assert.Equal(34, toggle.GetBoundingClientRect().Width);
            Assert.Equal(20, toggle.GetBoundingClientRect().Height);
        }
        var wide = root.RootElement.CollectByClass("pref-group").First(node => (node.GetAttribute("class") ?? string.Empty).Contains("wide", StringComparison.Ordinal));
        Assert.True(wide.GetBoundingClientRect().Width > 200, $"image paste group should size to content, was {wide.GetBoundingClientRect().Width}");
        var browse = root.RootElement.CollectByClass("pref-browse-folder").First();
        Assert.Equal(34, browse.GetBoundingClientRect().Width);
        Assert.Equal(36, browse.GetBoundingClientRect().Height);
    }

    [Fact]
    public void LanguageManagerPane_ReusesSettingsHeadChrome()
    {
        var (root, clock, platform) = MountLanguageManager();
        Pump(root, clock, platform);
        var head = root.RootElement.ByClass("settings-head");
        Assert.Equal(36, head.GetBoundingClientRect().Height);
        var close = root.RootElement.ByClass("settings-close");
        Assert.Equal(46, close.GetBoundingClientRect().Width);
        Assert.Equal(32, close.GetBoundingClientRect().Height);
        Assert.Single(root.RootElement.CollectByClass("settings-close-icon"));
    }

    private (UIRoot Root, ManualUIClock Clock, HeadlessPlatform Platform) MountLanguageManager()
    {
        var store = new DocumentStore();
        var files = new FileTreeService(store);
        var theme = new ThemeService();
        theme.SetPalette("indigo");
        theme.Set(Environment.GetEnvironmentVariable("VEX_SETTINGS_THEME") ?? "light");
        var vm = new WorkbenchViewModel(store, files, new I18nService(),
            new RecentFilesService(Path.Combine(_directory.FullName, "recent-lm.json")),
            new AutoSaveDraftService(Path.Combine(_directory.FullName, "drafts-lm")),
            theme, new WorkspaceRootsService(files),
            new TypographyService(Path.Combine(AppContext.BaseDirectory, "Styles", "typography-themes.json")),
            new AttachmentService());
        var pane = new LanguageManagerPane { Vm = vm };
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
        _secondarySession = lifetime.Attach(new Preview(pane), []);
        Assert.NotNull(root);
        return (root!, clock, platform);
    }

    [Fact]
    public void EditorSection_BodyFontChoice_AppliesAndPersists()
    {
        var (root, vm, pane, clock, platform, window) = Mount();
        SelectSection(pane, 1);
        Pump(root, clock, platform);
        var text = root.RootElement.ByClass("pref-page").TextContent;
        Assert.Contains(vm.T(Lang.SettingsPane.PrefBodyFont), text);
        Assert.Contains(vm.T(Lang.SettingsPane.PrefSystemFont), text);
        Assert.Contains(vm.T(Lang.SettingsPane.PrefSerifFont), text);
        Assert.Contains(vm.T(Lang.SettingsPane.PrefMonoFont), text);
        Assert.Equal("pref-choice on", root.RootElement.ByClass("body-font-group").ElementChildren[0].GetAttribute("class"));
        ClickElement(root, window, clock, platform, root.RootElement.ByClass("body-font-group").ElementChildren[1]);
        Assert.Equal("serif", Vex.Core.Services.AppSettingsStore.Shared.Current.BodyFont);
        Assert.Equal(Vex.Modules.Appearance.Services.TypographyService.EditorFontStack("serif"), vm.EditorFontFamily);
        var group = root.RootElement.ByClass("body-font-group");
        Assert.Contains("on", group.ElementChildren[1].GetAttribute("class")!.Split(' '));
        Assert.DoesNotContain("on", group.ElementChildren[0].GetAttribute("class")!.Split(' '));
    }

    [Fact]
    public void EditorSection_BodyFontChoice_RestoresPersistedValue()
    {
        Vex.Core.Services.AppSettingsStore.Shared.Update(settings => settings with { BodyFont = "mono" });
        var (root, vm, pane, clock, platform, window) = Mount();
        SelectSection(pane, 1);
        Pump(root, clock, platform);
        var group = root.RootElement.ByClass("body-font-group");
        Assert.Contains("on", group.ElementChildren[2].GetAttribute("class")!.Split(' '));
        Assert.DoesNotContain("on", group.ElementChildren[0].GetAttribute("class")!.Split(' '));
    }

    private static Element ClickElement(UIRoot root, HeadlessWindow window, ManualUIClock clock, HeadlessPlatform platform, Element element)
    {
        var rect = element.GetBoundingClientRect();
        var point = new AwAUI.Point(rect.X + rect.Width / 2, rect.Y + rect.Height / 2);
        window.SendPointer(new RawPointerEvent(RawPointerEventType.Down, PointerType.Mouse, 1, point, PointerButtons.Left, PointerButtons.Left, KeyModifiers.None, TimeSpan.Zero));
        window.SendPointer(new RawPointerEvent(RawPointerEventType.Up, PointerType.Mouse, 1, point, PointerButtons.Left, PointerButtons.None, KeyModifiers.None, TimeSpan.Zero));
        Pump(root, clock, platform);
        return element;
    }

    private static Element ClickElement(UIRoot root, HeadlessWindow window, ManualUIClock clock, HeadlessPlatform platform, string className)
    {
        var element = root.RootElement.CollectByClass(className).First();
        const float windowBottom = 760f;
        var bounds = element.GetBoundingClientRect();
        if (bounds.Y < 0 || bounds.Bottom > windowBottom || bounds.Height <= 0)
        {
            var page = root.RootElement.ByClass("pref-page");
            page.ScrollController.JumpTo(0, page.ScrollController.MaxOffset.Y);
            Pump(root, clock, platform);
        }
        var rect = element.GetBoundingClientRect();
        var point = new AwAUI.Point(rect.X + rect.Width / 2, rect.Y + rect.Height / 2);
        window.SendPointer(new RawPointerEvent(RawPointerEventType.Down, PointerType.Mouse, 1, point, PointerButtons.Left, PointerButtons.Left, KeyModifiers.None, TimeSpan.Zero));
        window.SendPointer(new RawPointerEvent(RawPointerEventType.Up, PointerType.Mouse, 1, point, PointerButtons.Left, PointerButtons.None, KeyModifiers.None, TimeSpan.Zero));
        Pump(root, clock, platform);
        return element;
    }
}
