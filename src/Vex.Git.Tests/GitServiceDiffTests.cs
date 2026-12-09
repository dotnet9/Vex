using Xunit;

namespace Vex.Git.Tests;

/// <summary>
/// GitService 二进制办公文档 diff 集成：真实临时仓库（LibGit2Sharp init + commit），
/// 验证 docx/pdf 的提取对比、未跟踪/删除口径、行数统计、NUL 嗅探与损坏文档占位。
/// </summary>
public sealed class GitServiceDiffTests : IDisposable
{
    private readonly TestRepository _repo = new();

    private static List<(char Kind, string Text)> Rows(TextDiff diff) =>
        [.. diff.Hunks.SelectMany(h => h.Lines).Select(l => (l.Kind, l.Text))];

    [Fact]
    public void TextDiff_ModifiedDocx_ShowsExtractedChanges()
    {
        _repo.Write("sample.docx", TestDocumentFactory.Docx(("Heading1", "第一段"), (null, "第二段")));
        _repo.CommitAll();
        _repo.Write("sample.docx", TestDocumentFactory.Docx(("Heading1", "第一段"), (null, "第三段")));

        var diff = _repo.Service.TextDiff("sample.docx");

        Assert.NotNull(diff);
        var rows = Rows(diff);
        Assert.Contains((' ', "# 第一段"), rows);
        Assert.Contains(('-', "第二段"), rows);
        Assert.Contains(('+', "第三段"), rows);
    }

    [Fact]
    public void TextDiff_UntrackedDocx_AllAdded()
    {
        _repo.Write("new.docx", TestDocumentFactory.Docx((null, "新文档")));

        var diff = _repo.Service.TextDiff("new.docx");

        Assert.NotNull(diff);
        var rows = Rows(diff);
        Assert.All(rows, r => Assert.Equal('+', r.Kind));
        Assert.Contains(('+', "新文档"), rows);
    }

    [Fact]
    public void TextDiff_DeletedDocx_AllDeleted()
    {
        _repo.Write("sample.docx", TestDocumentFactory.Docx(("Heading2", "要删除的标题")));
        _repo.CommitAll();
        File.Delete(_repo.FullPath("sample.docx"));

        var diff = _repo.Service.TextDiff("sample.docx");

        Assert.NotNull(diff);
        var rows = Rows(diff);
        Assert.All(rows, r => Assert.Equal('-', r.Kind));
        Assert.Contains(('-', "## 要删除的标题"), rows);
    }

    [Fact]
    public void TextDiff_ModifiedPdf_ShowsExtractedChanges()
    {
        _repo.Write("doc.pdf", TestDocumentFactory.MinimalPdf("Hello PDF"));
        _repo.CommitAll();
        _repo.Write("doc.pdf", TestDocumentFactory.MinimalPdf("Changed PDF"));

        var diff = _repo.Service.TextDiff("doc.pdf");

        Assert.NotNull(diff);
        var rows = Rows(diff);
        Assert.Contains(('-', "Hello PDF"), rows);
        Assert.Contains(('+', "Changed PDF"), rows);
    }

    [Fact]
    public void TextDiff_MetadataOnlyDocxChange_NoRowChanges()
    {
        _repo.Write("sample.docx", TestDocumentFactory.Docx((null, "相同内容")));
        _repo.CommitAll();
        // 文本相同、包字节不同（多一个空段落）
        _repo.Write("sample.docx", TestDocumentFactory.Docx((null, "相同内容"), (null, string.Empty)));

        var diff = _repo.Service.TextDiff("sample.docx");

        Assert.NotNull(diff);
        Assert.DoesNotContain(Rows(diff), r => r.Kind is '+' or '-');
    }

    [Fact]
    public void TextDiff_CorruptDocx_ReturnsNull()
    {
        _repo.Write("broken.docx", [0x50, 0x4b, 0x03, 0x04, 0x01, 0x02, 0x03, 0x04]);
        _repo.CommitAll();
        _repo.Write("broken.docx", [0x50, 0x4b, 0x05, 0x06, 0x04, 0x03, 0x02, 0x01]);

        Assert.Null(_repo.Service.TextDiff("broken.docx"));
    }

    [Fact]
    public void TextDiff_UnknownBinaryWithNul_ReturnsNull()
    {
        _repo.Write("asset.dat", [0x41, 0x00, 0x42, 0x43]);
        _repo.CommitAll();
        _repo.Write("asset.dat", [0x42, 0x00, 0x43, 0x44]);

        Assert.Null(_repo.Service.TextDiff("asset.dat"));
    }

    [Fact]
    public void Changes_DocxHasLineStats()
    {
        _repo.Write("sample.docx", TestDocumentFactory.Docx((null, "行一"), (null, "行二")));
        _repo.CommitAll();
        _repo.Write("sample.docx", TestDocumentFactory.Docx((null, "行一"), (null, "行二"), (null, "行三")));

        var entry = Assert.Single(_repo.Service.Changes(), c => c.Path == "sample.docx");

        Assert.True(entry.HasLineStats, "docx 应按提取文本产出 +/- 行数统计");
        Assert.Equal(1, entry.LinesAdded);
        Assert.Equal(0, entry.LinesDeleted);
    }

    [Fact]
    public void Changes_ImageStaysUnknownStats()
    {
        _repo.Write("pic.png", [0x89, 0x50, 0x4e, 0x47, 0x0d, 0x0a, 0x1a, 0x0a]);
        _repo.CommitAll();
        _repo.Write("pic.png", [0x89, 0x50, 0x4e, 0x47, 0x0d, 0x0a, 0x1a, 0x0b]);

        var entry = Assert.Single(_repo.Service.Changes(), c => c.Path == "pic.png");

        Assert.False(entry.HasLineStats);
    }

    [Fact]
    public void OpenImageStreams_WorkdirOldAndNew()
    {
        _repo.Write("pic.png", [0x01, 0x02]);
        _repo.CommitAll();
        _repo.Write("pic.png", [0x03, 0x04]);

        var (oldStream, newStream) = _repo.Service.OpenImageStreams("pic.png");

        using (oldStream) using (newStream)
        {
            Assert.NotNull(oldStream);
            Assert.NotNull(newStream);
            Assert.Equal([0x01, 0x02], ReadAll(oldStream));
            Assert.Equal([0x03, 0x04], ReadAll(newStream));
        }
    }

    [Fact]
    public void OpenImageStreams_UntrackedFile_HasNoOldSide()
    {
        _repo.Write("new.png", [0x0a]);

        var (oldStream, newStream) = _repo.Service.OpenImageStreams("new.png");

        using (newStream)
        {
            Assert.Null(oldStream);
            Assert.NotNull(newStream);
        }
    }

    [Fact]
    public void OpenCommitImageStreams_ParentAndCommit()
    {
        _repo.Write("pic.png", [0x01]);
        _repo.CommitAll();
        _repo.Write("pic.png", [0x02]);
        var sha = _repo.CommitAll();

        var (oldStream, newStream) = _repo.Service.OpenCommitImageStreams(sha, "pic.png");

        using (oldStream) using (newStream)
        {
            Assert.Equal([0x01], ReadAll(oldStream));
            Assert.Equal([0x02], ReadAll(newStream));
        }
    }

    [Fact]
    public void OpenCommitImageStreams_InitialCommit_HasNoOldSide()
    {
        _repo.Write("pic.png", [0x01]);
        var sha = _repo.CommitAll();

        var (oldStream, newStream) = _repo.Service.OpenCommitImageStreams(sha, "pic.png");

        using (newStream)
        {
            Assert.Null(oldStream);
            Assert.NotNull(newStream);
        }
    }

    [Theory]
    [InlineData("a.png", true)]
    [InlineData("b.JPG", true)]
    [InlineData("c.webp", true)]
    [InlineData("d.md", false)]
    [InlineData("e.docx", false)]
    public void IsImageDiffPath_ChecksExtension(string path, bool expected)
    {
        Assert.Equal(expected, GitService.IsImageDiffPath(path));
    }

    private static byte[] ReadAll(Stream? stream)
    {
        if (stream is null) return [];
        using var memory = new MemoryStream();
        stream.CopyTo(memory);
        return memory.ToArray();
    }

    public void Dispose() => _repo.Dispose();
}
