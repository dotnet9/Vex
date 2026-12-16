using Vex.Modules.Appearance.Services;
using Vex.Modules.Workspace.Services;
using Vex.Modules.Workspace.ViewModels;
using Vex.Services;
using Xunit;

namespace Vex.Tests.ViewModels;

[Collection("VexSequential")]
public sealed class TaskToggleTests : IDisposable
{
    private readonly string _root;

    public TaskToggleTests()
    {
        _root = Path.Combine(Path.GetTempPath(), "vex-task-toggle-tests", Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(_root);
    }

    public void Dispose()
    {
        try { Directory.Delete(_root, recursive: true); } catch { }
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

    private static WorkbenchViewModel Load(WorkbenchViewModel vm, string markdown)
    {
        vm.NewDocument();
        vm.Markdown = markdown;
        return vm;
    }

    private static int OffsetOf(WorkbenchViewModel vm, string needle)
    {
        return vm.Markdown.IndexOf(needle, StringComparison.Ordinal);
    }

    [Fact]
    public void ToggleTask_UncheckedBecomesChecked()
    {
        var vm = Load(CreateViewModel(), "- [ ] 待办项\n");
        var offset = OffsetOf(vm, "[ ]");

        Assert.True(vm.ToggleTask(offset));
        Assert.Equal("- [x] 待办项\n", vm.Markdown);
    }

    [Fact]
    public void ToggleTask_CheckedBecomesUnchecked()
    {
        var vm = Load(CreateViewModel(), "- [x] 已完成\n");
        var offset = OffsetOf(vm, "[x]");

        Assert.True(vm.ToggleTask(offset));
        Assert.Equal("- [ ] 已完成\n", vm.Markdown);
    }

    [Fact]
    public void ToggleTask_PreservesOtherLines()
    {
        var vm = Load(CreateViewModel(), "# 列表\n\n- [ ] 甲\n- [x] 乙\n- [ ] 丙\n");
        var offset = OffsetOf(vm, "[ ] 甲");

        vm.ToggleTask(offset);

        Assert.Equal("# 列表\n\n- [x] 甲\n- [x] 乙\n- [ ] 丙\n", vm.Markdown);
    }

    [Fact]
    public void ToggleTask_OnPlainTextReturnsFalse()
    {
        var vm = Load(CreateViewModel(), "普通段落，没有复选框。\n");
        var offset = OffsetOf(vm, "普通段落");

        Assert.False(vm.ToggleTask(offset));
        Assert.Equal("普通段落，没有复选框。\n", vm.Markdown);
    }

    [Fact]
    public void ToggleTask_OutOfRangeReturnsFalse()
    {
        var vm = Load(CreateViewModel(), "- [ ] 甲\n");

        Assert.False(vm.ToggleTask(-1));
        Assert.False(vm.ToggleTask(9999));
        Assert.Equal("- [ ] 甲\n", vm.Markdown);
    }

    [Fact]
    public void ToggleTask_MarksDirty()
    {
        var vm = Load(CreateViewModel(), "- [ ] 甲\n");
        var offset = OffsetOf(vm, "[ ]");

        vm.ToggleTask(offset);

        Assert.True(vm.IsDirty);
    }

    [Fact]
    public void ToggleTask_OffsetPointsAtDashWorks()
    {
        var vm = Load(CreateViewModel(), "- [ ] 甲\n");
        var offset = vm.Markdown.IndexOf("- [ ]", StringComparison.Ordinal);

        Assert.True(vm.ToggleTask(offset));
        Assert.Equal("- [x] 甲\n", vm.Markdown);
    }
}
