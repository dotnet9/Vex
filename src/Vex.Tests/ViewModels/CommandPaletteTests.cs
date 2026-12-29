using Vex.Modules.Appearance.Services;
using Vex.Modules.Workspace.Services;
using Vex.Modules.Workspace.ViewModels;
using Vex.Services;
using Xunit;

namespace Vex.Tests.ViewModels;

[Collection("VexSequential")]
public sealed class CommandPaletteTests : IDisposable
{
    private readonly string _root;

    public CommandPaletteTests()
    {
        _root = Path.Combine(Path.GetTempPath(), "vex-palette-tests", Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(_root);
    }

    public void Dispose()
    {
        TestDirectory.Delete(_root);
    }

    private WorkbenchViewModel CreateViewModel()
    {
        return new WorkbenchViewModel(
            new DocumentStore(),
            new FileTreeService(new DocumentStore()),
            new I18nService(),
            new RecentFilesService(Path.Combine(_root, "recent.json")),
            new AutoSaveDraftService(Path.Combine(_root, "Drafts")),
            new ThemeService(),
            new WorkspaceRootsService(new FileTreeService(new DocumentStore())),
            new TypographyService(Path.Combine(AppContext.BaseDirectory, "Styles", "typography-themes.json")),
            new AttachmentService());
    }

    [Fact]
    public void RegisterCommand_DeduplicatesByKey()
    {
        var vm = CreateViewModel();
        var runs = 0;
        vm.RegisterCommand("test.cmd", "测试命令", () => runs++);
        vm.RegisterCommand("test.cmd", "测试命令", () => runs++);

        vm.RunCommand("test.cmd");

        Assert.Equal(1, runs);
    }

    [Fact]
    public void UpdatePaletteQuery_FiltersByTitle()
    {
        var vm = CreateViewModel();
        vm.RegisterCommand("a.save", "保存文档", () => { });
        vm.RegisterCommand("a.theme", "切换主题", () => { });

        vm.UpdatePaletteQuery("主题");

        Assert.Single(vm.FilteredCommands);
        Assert.Equal("a.theme", vm.FilteredCommands[0].Key);
    }

    [Fact]
    public void PaletteGroupsFollowLanguageWithoutMenuMnemonics()
    {
        var vm = CreateViewModel();
        vm.I18n.SetCulture("zh-CN");
        vm.RegisterCommand("file.save", "Save", () => { });
        vm.OpenPalette();
        Assert.Equal("文件", Assert.Single(vm.FilteredCommands).Group);
        vm.I18n.SetCulture("en-US");
        vm.UpdatePaletteQuery("save");
        Assert.Equal("File", Assert.Single(vm.FilteredCommands).Group);
    }

    [Fact]
    public void UpdatePaletteQuery_EmptyReturnsAll()
    {
        var vm = CreateViewModel();
        vm.RegisterCommand("a.save", "保存文档", () => { });
        vm.RegisterCommand("a.theme", "切换主题", () => { });
        vm.UpdatePaletteQuery("主题");
        vm.UpdatePaletteQuery("");

        Assert.Equal(2, vm.FilteredCommands.Count);
    }

    [Fact]
    public void RunCommand_UnknownKeyIsNoOp()
    {
        var vm = CreateViewModel();
        vm.RunCommand("never.registered");
        Assert.True(true);
    }

    [Fact]
    public void TogglePreview_TogglesBetweenInstantAndSourceRender()
    {
        var vm = CreateViewModel();
        vm.SetLayout("instant");

        vm.TogglePreview();
        Assert.Equal("source-render", vm.Layout);

        vm.TogglePreview();
        Assert.Equal("instant", vm.Layout);
    }
}
