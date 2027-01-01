using Vex.Core.Services;
using Vex.Modules.Appearance.Services;
using Vex.Modules.Workspace.Services;
using Vex.Modules.Workspace.ViewModels;
using Vex.Services;
using Xunit;

namespace Vex.Tests.Services;

[Collection("VexSequential")]
public sealed class WikiLinkResolverTests : IDisposable
{
    private readonly string _root;

    public WikiLinkResolverTests()
    {
        _root = Path.Combine(Path.GetTempPath(), "vex-wiki-link-tests", Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(_root);
    }

    public void Dispose()
    {
        TestDirectory.Delete(_root);
    }

    [Fact]
    public void Parse_ExtractsTargetAndLabel()
    {
        var links = WikiLinkResolver.Parse("前文 [[目标页]] 中 [[另页|显示名]] 尾 [[ ]]").ToList();
        Assert.Equal(2, links.Count);
        Assert.Equal("目标页", links[0].Target);
        Assert.Equal("目标页", links[0].Label);
        Assert.Equal("另页", links[1].Target);
        Assert.Equal("显示名", links[1].Label);
    }

    [Fact]
    public void Patch_ConvertsToWikiSchemeLinks()
    {
        var patched = WikiLinkResolver.Patch("看 [[设计/首页|返回首页]] 处",
            target => "wiki:" + Uri.EscapeDataString(target));
        Assert.Contains("[返回首页](wiki:%E8%AE%BE%E8%AE%A1%2F%E9%A6%96%E9%A1%B5)", patched, StringComparison.Ordinal);
        Assert.DoesNotContain("[[设计/首页]]", patched, StringComparison.Ordinal);
    }

    [Fact]
    public void Patch_LeavesPlainTextUntouched()
    {
        var markdown = "普通 [链接](https://example.com) 与 [[单括号 无关";
        Assert.Equal(markdown, WikiLinkResolver.Patch(markdown, _ => throw new InvalidOperationException()));
    }

    [Fact]
    public void Resolve_PrefersSiblingThenFallsBackToWorkspaceScan()
    {
        var nested = Directory.CreateDirectory(Path.Combine(_root, "nested")).FullName;
        var current = Path.Combine(nested, "current.md");
        var sibling = Path.Combine(nested, "sibling.md");
        var deep = Path.Combine(_root, "a", "b");
        Directory.CreateDirectory(deep);
        var far = Path.Combine(deep, "far.md");
        File.WriteAllText(current, "x");
        File.WriteAllText(sibling, "s");
        File.WriteAllText(far, "f");

        Assert.Equal(Path.GetFullPath(sibling), WikiLinkResolver.Resolve("sibling", current, [_root]));
        Assert.Equal(Path.GetFullPath(far), WikiLinkResolver.Resolve("far", current, [_root]));
        Assert.Null(WikiLinkResolver.Resolve("不存在", current, [_root]));
    }

    [Fact]
    public void Resolve_AppendsMarkdownExtensionAndMatchesCaseOnWindows()
    {
        var current = Path.Combine(_root, "current.md");
        var target = Path.Combine(_root, "Sibling.md");
        File.WriteAllText(current, "x");
        File.WriteAllText(target, "s");

        var resolved = WikiLinkResolver.Resolve("sibling.md", current, [_root]);
        Assert.NotNull(resolved);
        Assert.Equal(Path.GetFullPath(target), Path.GetFullPath(resolved!), StringComparer.OrdinalIgnoreCase);
        Assert.NotNull(WikiLinkResolver.Resolve("sibling", current, [_root]));
    }

    [Fact]
    public void Resolve_HandlesSubpathTargetsRelativeToCurrentDocument()
    {
        var nested = Directory.CreateDirectory(Path.Combine(_root, "nested")).FullName;
        var current = Path.Combine(_root, "current.md");
        var target = Path.Combine(nested, "page.md");
        File.WriteAllText(current, "x");
        File.WriteAllText(target, "t");

        Assert.Equal(Path.GetFullPath(target), WikiLinkResolver.Resolve("nested/page.md", current, [_root]));
    }

    [Fact]
    public async Task OpenMarkdownLinkWikiSchemeNavigatesToResolvedNote()
    {
        var vm = CreateVm();
        var current = Path.Combine(_root, "current.md");
        var target = Path.Combine(_root, "目标.md");
        await File.WriteAllTextAsync(current, "x", TestContext.Current.CancellationToken);
        await File.WriteAllTextAsync(target, "t", TestContext.Current.CancellationToken);
        await vm.OpenPathAsync(current);

        vm.OpenMarkdownLink("wiki:" + Uri.EscapeDataString("目标"));

        Assert.True(SpinWait.SpinUntil(
            () => string.Equals(vm.FilePath, Path.GetFullPath(target), StringComparison.OrdinalIgnoreCase),
            TimeSpan.FromSeconds(5)), "wiki link did not navigate");
    }

    private WorkbenchViewModel CreateVm()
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
        vm.StopWatching();
        return vm;
    }
}
