using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using AwAUI;
using AwAUI.Headless;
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
public sealed class EditActionDispatchTests : IDisposable
{
    private const string Sample = "# 计划\n\n甲乙丙丁正文段落，足够长以便拖拽选择。\n\n## 背景\n\n戊己庚辛壬癸。\n";

    private sealed class Probe(WorkbenchViewModel vm, DocumentTemplates templates) : Application
    {
        public override void OnFrameworkInitializationCompleted()
        {
            ((SingleViewApplicationLifetime)Lifetime!).MainView = new WorkbenchView { Vm = vm, Templates = templates };
        }
    }

    private readonly string _workspaceRoot;
    private IDisposable? _lifetimeSession;

    public EditActionDispatchTests()
    {
        _workspaceRoot = Path.Combine(Path.GetTempPath(), "vex-edit-dispatch", Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(_workspaceRoot);
    }

    public void Dispose()
    {
        _lifetimeSession?.Dispose();
        _lifetimeSession = null;
        try
        {
            Directory.Delete(_workspaceRoot, recursive: true);
        }
        catch (Exception error)
        {
            CodeWF.Toolkit.Logging.Logger.Warn($"[EditDispatchCleanup] {error}", error);
        }
    }

    private (UIRoot Root, WorkbenchViewModel Vm, HeadlessWindow Window, ManualUIClock Clock, HeadlessPlatform Platform) Mount(string layout = "instant")
    {
        var vm = CreateViewModel();
        vm.I18n.SetCulture("zh-CN");
        vm.ThemeService.Set("light");
        var platform = new HeadlessPlatform { DefaultScale = 1 };
        var window = (HeadlessWindow)platform.CreateWindow(new WindowOptions { Size = new Size(1180, 760) });
        var renderer = new SoftwareRenderBackend();
        var clock = new ManualUIClock();
        var fonts = new FontCollection { SystemFonts = SystemFonts.Default };
        UIRoot? root = null;
        var templates = new DocumentTemplates(Path.Combine(AppContext.BaseDirectory, "Templates"), Path.Combine(_workspaceRoot, "templates"));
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
        _lifetimeSession = lifetime.Attach(new Probe(vm, templates), []);
        vm.SetMarkdown(Sample);
        vm.SetLayout(layout);
        Pump(platform, clock, 12);
        return (root!, vm, window, clock, platform);
    }

    private WorkbenchViewModel CreateViewModel()
    {
        var store = new DocumentStore();
        var files = new FileTreeService(store);
        return new WorkbenchViewModel(
            store,
            files,
            new I18nService(),
            new RecentFilesService(Path.Combine(_workspaceRoot, "recent.json")),
            new AutoSaveDraftService(Path.Combine(_workspaceRoot, "drafts")),
            new ThemeService(),
            new WorkspaceRootsService(files),
            new TypographyService(Path.Combine(AppContext.BaseDirectory, "Styles", "typography-themes.json")),
            new AttachmentService());
    }

    private static void Pump(HeadlessPlatform platform, ManualUIClock clock, int frames)
    {
        for (var i = 0; i < frames; i++)
        {
            clock.Advance(platform.FrameInterval);
            platform.RunFrame();
        }
    }

    private static InputElement? FocusedInput(UIRoot root) => root.FocusManager.FocusedElement as InputElement;

    private static string ClipboardText(UIRoot root) =>
        root.Input.Clipboard?.GetTextAsync().GetAwaiter().GetResult() ?? string.Empty;

    private static List<string> PaletteKeys(WorkbenchViewModel vm) => vm.FilteredCommands.Select(command => command.Key).ToList();

    [Fact]
    public void FocusInInput_RoutesCutCopyPasteSelectAllToThatInput()
    {
        var (root, vm, window, clock, platform) = Mount();
        vm.RunCommand("view.find");
        Pump(platform, clock, 12);
        var input = FocusedInput(root);
        Assert.NotNull(input);

        window.SendText("甲乙丙");
        Pump(platform, clock, 4);
        Assert.Equal("甲乙丙", input!.Value);

        Assert.False(vm.EditActions.CanExecute(EditActionKind.Cut));
        Assert.False(vm.EditActions.CanExecute(EditActionKind.Copy));

        vm.RunCommand("edit.selectall");
        Pump(platform, clock, 2);
        Assert.Equal("甲乙丙", input.SelectedText);
        Assert.True(vm.EditActions.CanExecute(EditActionKind.Cut));
        Assert.True(vm.EditActions.CanExecute(EditActionKind.Copy));

        vm.RunCommand("edit.copy");
        Pump(platform, clock, 4);
        Assert.Equal("甲乙丙", ClipboardText(root));
        Assert.Equal("甲乙丙", input.Value);

        vm.RunCommand("edit.cut");
        Pump(platform, clock, 4);
        Assert.Equal(string.Empty, input.Value);
        Assert.Equal("甲乙丙", ClipboardText(root));

        vm.RunCommand("edit.paste");
        Pump(platform, clock, 4);
        Assert.Equal("甲乙丙", input.Value);
    }

    [Fact]
    public void Palette_OmitsEditCommandsWhenNoEditableFocus()
    {
        var (root, vm, window, clock, platform) = Mount();
        root.FocusManager.ClearFocus();
        Pump(platform, clock, 4);

        vm.OpenPalette();
        vm.UpdatePaletteQuery("剪切");
        Assert.DoesNotContain("edit.cut", PaletteKeys(vm));
        vm.UpdatePaletteQuery("全选");
        Assert.DoesNotContain("edit.selectall", PaletteKeys(vm));

        vm.RunCommand("view.find");
        Pump(platform, clock, 12);
        window.SendText("甲乙丙");
        Pump(platform, clock, 4);
        vm.RunCommand("edit.selectall");
        Pump(platform, clock, 2);

        vm.OpenPalette();
        vm.UpdatePaletteQuery("剪切");
        Assert.Contains("edit.cut", PaletteKeys(vm));
        vm.UpdatePaletteQuery("全选");
        Assert.Contains("edit.selectall", PaletteKeys(vm));
        vm.UpdatePaletteQuery("粘贴");
        Assert.Contains("edit.paste", PaletteKeys(vm));
    }

    [Fact]
    public void SourceEditorFocus_RoutesSelectAllAndCopy()
    {
        var (root, vm, window, clock, platform) = Mount("source");
        Pump(platform, clock, 8);
        var editor = root.RootElement.CollectByClass("source-editor").FirstOrDefault();
        Assert.NotNull(editor);
        editor!.Focus();
        Pump(platform, clock, 8);
        Assert.Equal("arc-code-editor", root.FocusManager.FocusedElement?.GetAttribute("data-slot"));

        Assert.False(vm.EditActions.CanExecute(EditActionKind.Cut));
        vm.RunCommand("edit.selectall");
        Pump(platform, clock, 4);
        var selection = vm.EditorSelection();
        Assert.Equal(vm.Markdown.Length, selection.Length);
        Assert.True(vm.EditActions.CanExecute(EditActionKind.Copy));

        vm.RunCommand("edit.copy");
        Pump(platform, clock, 4);
        Assert.Equal(vm.Markdown, ClipboardText(root));

        window.SendText("替换");
        Pump(platform, clock, 4);
        Assert.StartsWith("替换", vm.Markdown);

        vm.RunCommand("edit.paste");
        Pump(platform, clock, 4);
        Assert.Contains("替换", vm.Markdown);
    }

    [Fact]
    public void ReaderSelection_CopyRoutesToReadingSelection()
    {
        var (root, vm, window, clock, platform) = Mount("read");
        Pump(platform, clock, 16);
        root.FocusManager.ClearFocus();
        Pump(platform, clock, 4);
        Assert.False(vm.EditActions.CanExecute(EditActionKind.Copy));

        window.TypeKey(PhysicalKey.KeyA, KeyModifiers.Control);
        Pump(platform, clock, 8);

        Assert.True(vm.EditActions.CanExecute(EditActionKind.Copy));
        vm.RunCommand("edit.copy");
        Pump(platform, clock, 4);
        Assert.Contains("甲乙丙丁", ClipboardText(root));
        Assert.False(vm.EditActions.CanExecute(EditActionKind.Cut));
        Assert.False(vm.EditActions.CanExecute(EditActionKind.Paste));
        Assert.False(vm.EditActions.CanExecute(EditActionKind.SelectAll));
    }
}
