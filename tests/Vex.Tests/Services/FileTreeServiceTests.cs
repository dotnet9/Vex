using Vex.Modules.Workspace.Services;
using Xunit;

namespace Vex.Tests.Services;

[Collection("VexSequential")]
public sealed class FileTreeServiceTests : IDisposable
{
    private readonly string _root;

    public FileTreeServiceTests()
    {
        _root = Path.Combine(Path.GetTempPath(), "vex-filetree-tests", Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(Path.Combine(_root, "笔记"));
        Directory.CreateDirectory(Path.Combine(_root, ".git"));
        Directory.CreateDirectory(Path.Combine(_root, "bin"));
        Directory.CreateDirectory(Path.Combine(_root, "node_modules"));
        Directory.CreateDirectory(Path.Combine(_root, "笔记", "子目录"));

        File.WriteAllText(Path.Combine(_root, "根文档.md"), "# 根");
        File.WriteAllText(Path.Combine(_root, "说明.txt"), "文本");
        File.WriteAllText(Path.Combine(_root, "图片.png"), "binary");
        File.WriteAllText(Path.Combine(_root, "笔记", "子文档.md"), "# 子");
        File.WriteAllText(Path.Combine(_root, "笔记", "草稿.mdown"), "# 草稿");
        File.WriteAllText(Path.Combine(_root, "笔记", "子目录", "深文档.markdown"), "# 深");
        File.WriteAllText(Path.Combine(_root, ".git", "隐藏.md"), "# 忽略");
        File.WriteAllText(Path.Combine(_root, "bin", "构建.md"), "# 忽略");
        File.WriteAllText(Path.Combine(_root, "node_modules", "依赖.md"), "# 忽略");
    }

    public void Dispose()
    {
        try { Directory.Delete(_root, recursive: true); } catch { }
    }

    private FileTreeService CreateService()
    {
        return new FileTreeService(new DocumentStore());
    }

    [Fact]
    public void LoadTree_IncludesDirectoriesAndSupportedFilesOnly()
    {
        var tree = CreateService().LoadTree(_root);

        Assert.NotNull(tree);
        Assert.Equal(_root, tree!.FullPath);
        var names = tree.Children.Select(c => c.Name).ToList();
        Assert.Contains("笔记", names);
        Assert.Contains("根文档.md", names);
        Assert.Contains("说明.txt", names);
        Assert.DoesNotContain("图片.png", names);
        Assert.DoesNotContain(".git", names);
        Assert.DoesNotContain("bin", names);
        Assert.DoesNotContain("node_modules", names);
    }

    [Fact]
    public void LoadTree_BuildsNestedStructure()
    {
        var tree = CreateService().LoadTree(_root);
        var noteFolder = tree!.Children.Single(c => c.Name == "笔记");

        Assert.True(noteFolder.IsDirectory);
        var nestedNames = noteFolder.Children.Select(c => c.Name).ToList();
        Assert.Contains("子文档.md", nestedNames);
        Assert.Contains("草稿.mdown", nestedNames);
        Assert.Contains("子目录", nestedNames);
        var deep = noteFolder.Children.Single(c => c.Name == "子目录");
        Assert.Contains("深文档.markdown", deep.Children.Select(c => c.Name));
    }

    [Fact]
    public void LoadTree_MissingDirectoryReturnsNull()
    {
        Assert.Null(CreateService().LoadTree(Path.Combine(_root, "不存在")));
    }

    [Fact]
    public void ListMarkdownFiles_RecursesSkippingNoiseDirectories()
    {
        var files = CreateService().ListMarkdownFiles(_root);

        Assert.Equal(5, files.Count);
        Assert.Contains(Path.Combine(_root, "根文档.md"), files);
        Assert.Contains(Path.Combine(_root, "说明.txt"), files);
        Assert.Contains(Path.Combine(_root, "笔记", "子文档.md"), files);
        Assert.Contains(Path.Combine(_root, "笔记", "草稿.mdown"), files);
        Assert.Contains(Path.Combine(_root, "笔记", "子目录", "深文档.markdown"), files);
    }

    [Fact]
    public void LoadTree_GroupSortPutsDirectoriesFirst()
    {
        var tree = CreateService().LoadTree(_root);

        var names = tree!.Children.Select(c => c.Name).ToList();
        Assert.Equal("笔记", names[0]);
        Assert.False(names[^1].EndsWith("笔记", StringComparison.Ordinal));
        Assert.DoesNotContain("笔记", names.Skip(1));
    }

    [Fact]
    public void LoadTree_AlphaAscendingSortsByName()
    {
        var service = CreateService();
        service.SortKey = "alpha-asc";
        var tree = service.LoadTree(_root);

        var names = tree!.Children.Select(c => c.Name).ToList();
        var sorted = names.OrderBy(n => n, StringComparer.OrdinalIgnoreCase).ToList();
        Assert.Equal(sorted, names);
    }

    [Fact]
    public void LoadTree_AlphaDescendingSortsReversed()
    {
        var service = CreateService();
        service.SortKey = "alpha-desc";
        var tree = service.LoadTree(_root);

        var names = tree!.Children.Select(c => c.Name).ToList();
        var ascending = names.OrderBy(n => n, StringComparer.OrdinalIgnoreCase).ToList();
        Assert.Equal(Enumerable.Reverse(ascending).ToList(), names);
    }
}
