using Vex.Modules.Workspace.Services;
using Xunit;

namespace Vex.Tests.Services;

[Collection("VexSequential")]
public sealed class FullTextSearchServiceTests : IDisposable
{
    private readonly string _root;

    public FullTextSearchServiceTests()
    {
        _root = Path.Combine(Path.GetTempPath(), "vex-search-tests", Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(Path.Combine(_root, "子目录"));
        File.WriteAllText(Path.Combine(_root, "甲.md"), "# 甲\n\n这里提到维刻两次：维刻很好。\n");
        File.WriteAllText(Path.Combine(_root, "乙.txt"), "维刻出现在纯文本。\n");
        File.WriteAllText(Path.Combine(_root, "丙.png"), "binary");
        File.WriteAllText(Path.Combine(_root, "子目录", "丁.md"), "子目录里的维刻。\n");
        Directory.CreateDirectory(Path.Combine(_root, "node_modules"));
        File.WriteAllText(Path.Combine(_root, "node_modules", "噪声.md"), "维刻在噪声目录。\n");
    }

    public void Dispose()
    {
        try { Directory.Delete(_root, recursive: true); } catch { }
    }

    [Fact]
    public async Task Search_FindsMatchesAcrossFiles()
    {
        var results = await FullTextSearchService.SearchAsync(_root, "维刻", caseSensitive: false);
        Assert.Equal(3, results.Count);
        Assert.Contains(results, r => r.FileName == "甲.md");
        Assert.Contains(results, r => r.FileName == "乙.txt");
        Assert.Contains(results, r => r.FileName == "丁.md");
    }

    [Fact]
    public async Task Search_HitsCarryLineAndText()
    {
        var results = await FullTextSearchService.SearchAsync(_root, "子目录里的", caseSensitive: false);
        var hit = results.Single(r => r.FileName == "丁.md").Hits.Single();
        Assert.Equal(1, hit.Line);
        Assert.Contains("维刻", hit.LineText);
        Assert.True(hit.Column > 0);
    }

    [Fact]
    public async Task Search_CaseSensitiveFilters()
    {
        File.WriteAllText(Path.Combine(_root, "大小写.md"), "Alpha alpha ALPHA\n");
        var results = await FullTextSearchService.SearchAsync(_root, "Alpha", caseSensitive: true, maxHitsPerFile: 10);
        var hit = results.Single(r => r.FileName == "大小写.md");
        Assert.Single(hit.Hits);
    }

    [Fact]
    public async Task Search_EmptyQueryReturnsEmpty()
    {
        var results = await FullTextSearchService.SearchAsync(_root, "", caseSensitive: false);
        Assert.Empty(results);
    }

    [Fact]
    public async Task Search_MissingRootReturnsEmpty()
    {
        var results = await FullTextSearchService.SearchAsync(Path.Combine(_root, "不存在"), "维刻", caseSensitive: false);
        Assert.Empty(results);
    }

    [Fact]
    public async Task Search_MaxHitsPerFileCaps()
    {
        File.WriteAllText(Path.Combine(_root, "密集.md"), "维刻\n维刻\n维刻\n维刻\n维刻\n");
        var results = await FullTextSearchService.SearchAsync(_root, "维刻", caseSensitive: false, maxHitsPerFile: 2);
        var hit = results.Single(r => r.FileName == "密集.md");
        Assert.Equal(2, hit.Hits.Count);
        Assert.Equal(5, hit.MatchCount);
    }

    [Fact]
    public async Task Search_UsesUnsavedTextAndPreservesTheOriginalColumn()
    {
        var file = Path.Combine(_root, "甲.md");
        var result = Assert.Single(await FullTextSearchService.SearchFilesAsync([file], "test", false,
            3, true, true, CancellationToken.None, file, "one\r\n  例 Test tail\r\n"));
        var hit = Assert.Single(result.Hits);
        Assert.Equal(file, hit.FilePath);
        Assert.Equal((2, 5), (hit.Line, hit.Column));
        Assert.Equal(("例 ", "Test", " tail"), (hit.Prefix, hit.Match, hit.Suffix));
    }
}
