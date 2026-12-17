using Vex.Modules.Appearance.Services;
using Vex.Modules.Workspace.Services;
using Vex.Modules.Workspace.ViewModels;
using Vex.Services;
using Xunit;

namespace Vex.Tests.ViewModels;

[Collection("VexSequential")]
public sealed class InstantEditingTests : IDisposable
{
    private readonly string _root;

    public InstantEditingTests()
    {
        _root = Path.Combine(Path.GetTempPath(), "vex-instant-tests", Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(_root);
    }

    public void Dispose()
    {
        try { Directory.Delete(_root, recursive: true); } catch { }
    }

    private WorkbenchViewModel CreateViewModel(string markdown)
    {
        var vm = new WorkbenchViewModel(
            new DocumentStore(),
            new FileTreeService(new DocumentStore()),
            new I18nService(),
            new RecentFilesService(Path.Combine(_root, "recent.json")),
            new AutoSaveDraftService(Path.Combine(_root, "Drafts")),
            new ThemeService(),
            new WorkspaceRootsService(new FileTreeService(new DocumentStore())),
            new TypographyService(Path.Combine(AppContext.BaseDirectory, "Styles", "typography-themes.json")),
            new AttachmentService());
        vm.SetMarkdown(markdown);
        return vm;
    }

    private const string Sample = "# 标题\n\n首段。\n\n## 小节\n\n- 甲\n- 乙\n\n```text\n代码\n```\n";

    [Fact]
    public void Slice_CoversDocumentWithExactRanges()
    {
        var blocks = InstantEditing.Slice(Sample);
        Assert.True(blocks.Count >= 5);
        foreach (var block in blocks)
        {
            Assert.Equal(block.Raw, Sample[block.Start..block.End].TrimEnd('\r', '\n'));
        }
        Assert.Equal("标题", blocks[0].Plain);
        Assert.Equal("heading", blocks[0].Kind);
        Assert.Contains(blocks, item => item.Kind == "list");
        Assert.Contains(blocks, item => item.Kind == "code");
    }

    [Fact]
    public void MultilineBlocksPreserveClosingLinesAndSeparators()
    {
        const string markdown = "> 完整的引用。\r\n\r\n| 甲 | 乙 |\r\n| --- | --- |\r\n| 末行 | 2 |\r\n\r\n```cs\r\n42\r\n```";
        var blocks = InstantEditing.Slice(markdown);
        Assert.Equal("> 完整的引用。", blocks[0].Raw);
        Assert.EndsWith("| 末行 | 2 |", blocks[1].Raw);
        Assert.EndsWith("42\r\n```", blocks[2].Raw);
        foreach (var block in blocks)
        {
            Assert.Equal(markdown, InstantEditing.Commit(markdown, block.Start, block.End, block.Raw));
        }
    }

    [Fact]
    public void Commit_ReplacesBlockRangeOnly()
    {
        var blocks = InstantEditing.Slice(Sample);
        var paragraph = blocks.First(item => item.Kind == "paragraph");
        var updated = InstantEditing.Commit(Sample, paragraph.Start, paragraph.End, "改写后的段落。");
        Assert.Contains("改写后的段落。", updated);
        Assert.DoesNotContain("首段。", updated);
        Assert.Contains("# 标题", updated);
        Assert.Contains("- 乙", updated);
    }

    [Fact]
    public void Commit_ClampsOutOfRangeIndices()
    {
        var updated = InstantEditing.Commit(Sample, -5, 99999, "替换全文");
        Assert.Equal("替换全文", updated);
    }

    [Fact]
    public void Commit_TrimsTrailingNewlines()
    {
        var blocks = InstantEditing.Slice(Sample);
        var paragraph = blocks.First(item => item.Kind == "paragraph");
        var updated = InstantEditing.Commit(Sample, paragraph.Start, paragraph.End, "带尾部换行。\n\n\n");
        Assert.DoesNotContain("带尾部换行。\n\n\n", updated);
        Assert.Contains("带尾部换行。", updated);
    }

    [Fact]
    public void CommitInstantBlock_UpdatesStoreAndStatus()
    {
        var vm = CreateViewModel(Sample);
        var paragraph = vm.InstantBlocks().First(item => item.Kind == "paragraph");
        vm.CommitInstantBlock(paragraph.Start, paragraph.End, "即时编辑后的段落。");
        Assert.Contains("即时编辑后的段落。", vm.Markdown);
        Assert.Contains("本块已同步", vm.StatusText);
        Assert.True(vm.IsDirty);
    }

    [Fact]
    public void CommitInstantBlock_UnchangedTextIsNoop()
    {
        var vm = CreateViewModel(Sample);
        var paragraph = vm.InstantBlocks().First(item => item.Kind == "paragraph");
        vm.CommitInstantBlock(paragraph.Start, paragraph.End, paragraph.Raw);
        Assert.Equal(Sample, vm.Markdown);
    }

    [Fact]
    public void InstantBlocks_AfterCommitReflectNewText()
    {
        var vm = CreateViewModel(Sample);
        var paragraph = vm.InstantBlocks().First(item => item.Kind == "paragraph");
        vm.CommitInstantBlock(paragraph.Start, paragraph.End, "第二次编辑。");
        var refreshed = vm.InstantBlocks().First(item => item.Kind == "paragraph");
        Assert.Equal("第二次编辑。", refreshed.Raw);
    }
}
