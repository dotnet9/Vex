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
    public void Patch_LeavesFencedCodeBlocksUntouched()
    {
        var markdown = "前 [[页面]]\n\n```csharp\n[[nodiscard]] 用法\n```\n\n尾 [[另页]]";
        var patched = WikiLinkResolver.Patch(markdown, target => "wiki:" + Uri.EscapeDataString(target));
        Assert.Contains("[[nodiscard]]", patched, StringComparison.Ordinal);
        Assert.Contains("[页面](wiki:", patched, StringComparison.Ordinal);
        Assert.Contains("[另页](wiki:", patched, StringComparison.Ordinal);
    }

    [Fact]
    public void Patch_LeavesInlineCodeUntouched()
    {
        var markdown = "矩阵 `[[1 2];[3 4]]` 与 [[页面]]";
        var patched = WikiLinkResolver.Patch(markdown, target => "wiki:" + Uri.EscapeDataString(target));
        Assert.Contains("`[[1 2];[3 4]]`", patched, StringComparison.Ordinal);
        Assert.Contains("[页面](wiki:", patched, StringComparison.Ordinal);
    }

    [Fact]
    public void Patch_LeavesEscapedBracketsUntouched()
    {
        var markdown = "转义 \\[[不转换]] 与 [[转换]]";
        var patched = WikiLinkResolver.Patch(markdown, target => "wiki:" + Uri.EscapeDataString(target));
        Assert.Contains("\\[[不转换]]", patched, StringComparison.Ordinal);
        Assert.Contains("[转换](wiki:", patched, StringComparison.Ordinal);
    }

    [Fact]
    public void Patch_PreservesCrLfLineEndings()
    {
        var markdown = "a [[x]]\r\n```js\n[[keep]]\r\n```\r\nb";
        var patched = WikiLinkResolver.Patch(markdown, _ => "wiki:x");
        Assert.Contains("\r\n", patched, StringComparison.Ordinal);
        Assert.Contains("[[keep]]", patched, StringComparison.Ordinal);
        Assert.Contains("[x](wiki:x)", patched, StringComparison.Ordinal);
    }

    [Fact]
    public void Resolve_RejectsEscapingRelativePaths()
    {
        var current = Path.Combine(_root, "current.md");
        File.WriteAllText(current, "x");
        var outside = Path.Combine(Path.GetTempPath(), "vex-wiki-outside-" + Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(outside);
        File.WriteAllText(Path.Combine(outside, "escape.md"), "e");
        try
        {
            Assert.Null(WikiLinkResolver.Resolve("../escape/escape.md", current, []));
        }
        finally
        {
            TestDirectory.Delete(outside);
        }
    }

    [Fact]
    public void Resolve_RejectsAbsolutePathCandidates()
    {
        var current = Path.Combine(_root, "current.md");
        File.WriteAllText(current, "x");
        Assert.Null(WikiLinkResolver.Resolve("C:/Windows/notepad.exe", current, [_root]));
        Assert.Null(WikiLinkResolver.Resolve("/etc/hosts", current, [_root]));
    }

    [Fact]
    public void Resolve_AmbiguousNameReturnsNull()
    {
        var current = Path.Combine(_root, "current.md");
        File.WriteAllText(current, "x");
        var first = Directory.CreateDirectory(Path.Combine(_root, "a"));
        var second = Directory.CreateDirectory(Path.Combine(_root, "b"));
        File.WriteAllText(Path.Combine(first.FullName, "dup.md"), "1");
        File.WriteAllText(Path.Combine(second.FullName, "dup.md"), "2");
        Assert.Null(WikiLinkResolver.Resolve("dup", current, [_root]));
    }

    [Fact]
    public void Resolve_StripFragmentFromTarget()
    {
        var current = Path.Combine(_root, "current.md");
        var guide = Path.Combine(_root, "Guide.md");
        File.WriteAllText(current, "x");
        File.WriteAllText(guide, "g");
        Assert.Equal(Path.GetFullPath(guide), WikiLinkResolver.Resolve("Guide#安装", current, [_root]));
    }

    [Fact]
    public void Resolve_MatchesAllDocumentExtensionsAndAmbiguates()
    {
        var current = Path.Combine(_root, "current.md");
        File.WriteAllText(current, "x");
        var markdown = Path.Combine(_root, "page.markdown");
        File.WriteAllText(markdown, "m");
        Assert.Equal(Path.GetFullPath(markdown), WikiLinkResolver.Resolve("page", current, [_root]));
        File.Delete(markdown);
        var nested = Directory.CreateDirectory(Path.Combine(_root, "n")).FullName;
        File.WriteAllText(Path.Combine(nested, "page.mdown"), "d");
        Assert.Equal(Path.GetFullPath(Path.Combine(nested, "page.mdown")), WikiLinkResolver.Resolve("page", current, [_root]));
        File.WriteAllText(Path.Combine(nested, "page.markdown"), "m2");
        Assert.Null(WikiLinkResolver.Resolve("page", current, [_root]));
        Assert.Equal(Path.GetFullPath(Path.Combine(nested, "page.mdown")), WikiLinkResolver.Resolve("page.mdown", current, [_root]));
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
