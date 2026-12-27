using System;
using System.IO;
using AwA.Arc;
using StreamMark.AwAUI.Selection;
using StreamMark.Core.Parsing;
using Vex.Modules.Workspace.Services;
using Xunit;

namespace Vex.Tests.Services;

public sealed class PlainTextAndSortTests : IDisposable
{
    private readonly string _root;

    public PlainTextAndSortTests()
    {
        _root = Path.Combine(Path.GetTempPath(), "vex-plaintext-sort-" + Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(_root);
        ArcTheme.Register();
    }

    public void Dispose()
    {
        TestDirectory.Delete(_root);
    }

    [Fact]
    public void PlainText_StripsMarkdownSyntax()
    {
        const string markdown = "# 标题\n\n带**加粗**与*斜体*的`代码`段落。\n\n- 列表甲\n- 列表乙\n\n> 引用文字\n\n```csharp\nvar answer = 42;\n```\n";
        var blocks = MarkdownParser.Parse(markdown);
        var text = MarkdownViewExtensions.PlainText(blocks, null);
        Assert.DoesNotContain("**", text);
        Assert.DoesNotContain("*", text);
        Assert.DoesNotContain("`", text);
        Assert.DoesNotContain("#", text);
        Assert.DoesNotContain("```", text);
        Assert.Contains("标题", text);
        Assert.Contains("加粗", text);
        Assert.Contains("代码", text);
        Assert.Contains("var answer = 42;", text);
    }

    [Fact]
    public void PlainText_EmptyMarkdownYieldsEmptyText()
    {
        var text = MarkdownViewExtensions.PlainText(MarkdownParser.Parse(string.Empty), null);
        Assert.Equal(string.Empty, text);
    }

    private static void WriteFile(string path, string content, DateTime lastWrite)
    {
        File.WriteAllText(path, content);
        File.SetLastWriteTime(path, lastWrite);
    }

    [Fact]
    public void SortNodes_TimeSortsDirectoriesFirstThenOldestFilesFirst()
    {
        var alpha = Path.Combine(_root, "alpha.md");
        var beta = Path.Combine(_root, "beta.md");
        var gamma = Path.Combine(_root, "gamma.md");
        WriteFile(alpha, "# 甲\n", new DateTime(2026, 1, 3));
        WriteFile(beta, "# 乙\n", new DateTime(2026, 1, 1));
        WriteFile(gamma, "# 丙\n", new DateTime(2026, 1, 2));
        var directory = Path.Combine(_root, "子目录");
        Directory.CreateDirectory(directory);
        var service = new FileTreeService(new DocumentStore());
        var nodes = new[]
        {
            new FileNode { Name = "alpha.md", FullPath = alpha, IsDirectory = false, LastWriteTime = new DateTimeOffset(new DateTime(2026, 1, 3)) },
            new FileNode { Name = "beta.md", FullPath = beta, IsDirectory = false, LastWriteTime = new DateTimeOffset(new DateTime(2026, 1, 1)) },
            new FileNode { Name = "gamma.md", FullPath = gamma, IsDirectory = false, LastWriteTime = new DateTimeOffset(new DateTime(2026, 1, 2)) },
            new FileNode { Name = "子目录", FullPath = directory, IsDirectory = true },
        };
        var modified = service.SortNodes(nodes, "modified");
        Assert.Equal("子目录", modified[0].Name);
        Assert.Equal("beta.md", modified[1].Name);
        Assert.Equal("gamma.md", modified[2].Name);
        Assert.Equal("alpha.md", modified[3].Name);
        var created = service.SortNodes(nodes, "created");
        Assert.True(created[0].IsDirectory);
        Assert.Equal(4, created.Count);
    }

    [Fact]
    public void LoadTree_ModifiedSortOrdersFilesByWriteTime()
    {
        var directory = Path.Combine(_root, "树");
        Directory.CreateDirectory(directory);
        WriteFile(Path.Combine(directory, "新.md"), "# 新\n", new DateTime(2026, 3, 5));
        WriteFile(Path.Combine(directory, "旧.md"), "# 旧\n", new DateTime(2026, 3, 1));
        WriteFile(Path.Combine(directory, "中.md"), "# 中\n", new DateTime(2026, 3, 3));
        var service = new FileTreeService(new DocumentStore());
        var tree = service.LoadTree(directory, "modified");
        Assert.NotNull(tree);
        var names = tree.Children.Select(node => node.Name).ToList();
        Assert.Equal(["旧.md", "中.md", "新.md"], names);
    }
}
