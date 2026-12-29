using System.Text;
using CodeWF.Toolkit.EventBus;
using Vex.Core.Messaging;
using Vex.Modules.Workspace.Services;
using Xunit;

namespace Vex.Tests.Services;

[Collection("VexSequential")]
public sealed class DocumentStoreTests : IDisposable
{
    private readonly string _root;

    public DocumentStoreTests()
    {
        _root = Path.Combine(Path.GetTempPath(), "vex-document-tests", Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(_root);
    }

    public void Dispose()
    {
        Directory.Delete(_root, recursive: true);
    }

    [Fact]
    public async Task SavingDoesNotReplaceNewerInputOrReopenThePreviousDocument()
    {
        var store = new DocumentStore();
        var path = Path.Combine(_root, "save.md");
        store.LoadNew("first");
        var saving = store.SaveAsync(path, store.Markdown);
        store.UpdateContent("second");
        await saving;
        Assert.Equal("first", await File.ReadAllTextAsync(path));
        Assert.Equal("first", store.SavedBaseline);
        Assert.Equal("second", store.Markdown);
        Assert.True(store.IsDirty);
        saving = store.SaveAsync(path, store.Markdown);
        store.LoadNew("third");
        await saving;
        Assert.Null(store.FilePath);
        Assert.Equal("third", store.Markdown);
    }

    private string TempPath(string name) => Path.Combine(_root, name);

    [Fact]
    public async Task SavingTwiceKeepsTheLastEditUndoableAndPreservesRedo()
    {
        var path = TempPath("history.md");
        var store = new DocumentStore();
        store.LoadNew("before");
        store.UpdateContent("after");
        await store.SaveAsync(path, store.Markdown);
        await store.SaveAsync(path, store.Markdown);
        Assert.False(store.IsDirty);
        Assert.NotNull(store.TryUndo());
        Assert.Equal("before", store.Markdown);
        Assert.True(store.IsDirty);
        Assert.False(store.CanUndo);
        Assert.NotNull(store.TryRedo());
        Assert.Equal("after", store.Markdown);
        Assert.False(store.IsDirty);
        Assert.False(store.CanRedo);
        store.UpdateContent("after!");
        Assert.NotNull(store.TryUndo());
        Assert.Equal("after", store.Markdown);
        Assert.False(store.IsDirty);
    }

    [Fact]
    public async Task TwoWindowsCannotBothCommitChangesAgainstTheSameVersion()
    {
        var path = TempPath("shared.md");
        await File.WriteAllTextAsync(path, "original", TestContext.Current.CancellationToken);
        var left = new DocumentStore();
        var right = new DocumentStore();
        await Task.WhenAll(left.OpenAsync(path), right.OpenAsync(path));
        left.UpdateContent("left");
        right.UpdateContent("right");
        var writes = Task.WhenAll(left.SaveAsync(path, left.Markdown), right.SaveAsync(path, right.Markdown));
        await Assert.ThrowsAsync<DocumentConflictException>(() => writes);
        Assert.NotEqual(left.IsDirty, right.IsDirty);
        Assert.Equal(left.IsDirty ? "right" : "left", await File.ReadAllTextAsync(path, TestContext.Current.CancellationToken));
        Assert.Empty(Directory.GetFiles(_root, "*.tmp"));
    }

    [Fact]
    public async Task EncodingOnlyExternalChangeRequiresReviewAndReloadDetectsRemovedBom()
    {
        var path = TempPath("encoding.md");
        await File.WriteAllTextAsync(path, "same", new UTF8Encoding(true), TestContext.Current.CancellationToken);
        var store = new DocumentStore();
        await store.OpenAsync(path);
        await File.WriteAllTextAsync(path, "same", new UTF8Encoding(false), TestContext.Current.CancellationToken);
        Assert.True(store.HasExternalChanges());
        await Assert.ThrowsAsync<DocumentConflictException>(() => store.SaveAsync(path, "changed"));
        await store.OpenAsync(path, reload: true, reviewed: "same");
        await store.SaveAsync(path, "changed");
        Assert.Equal("changed"u8.ToArray(), await File.ReadAllBytesAsync(path, TestContext.Current.CancellationToken));
    }

    [Fact]
    public async Task Gb18030FilesOpenDecodeAndResaveWithoutTranscoding()
    {
        System.Text.Encoding.RegisterProvider(System.Text.CodePagesEncodingProvider.Instance);
        var encoding = System.Text.Encoding.GetEncoding("GB18030");
        var path = TempPath("legacy-encoding.md");
        var text = "# 标题\n\n中文正文。\r\n第二行 CRLF";
        await File.WriteAllBytesAsync(path, encoding.GetBytes(text), TestContext.Current.CancellationToken);
        var store = new DocumentStore();

        await store.OpenAsync(path, selectedEncoding: encoding);

        Assert.Equal(text, store.Markdown);
        Assert.Equal(encoding.CodePage, store.Encoding.CodePage);
        Assert.False(store.HasExternalChanges());
        store.UpdateContent(text + "\r\n追加一行");
        await store.SaveAsync(store.FilePath!, store.Markdown);
        Assert.Equal(encoding.GetBytes(store.Markdown), await File.ReadAllBytesAsync(path, TestContext.Current.CancellationToken));
        Assert.False(store.HasExternalChanges());
        await Assert.ThrowsAsync<System.Text.DecoderFallbackException>(
            () => new DocumentStore().OpenAsync(path, selectedEncoding: System.Text.Encoding.ASCII));
        Assert.Equal(encoding.GetBytes(store.Markdown), await File.ReadAllBytesAsync(path, TestContext.Current.CancellationToken));
    }

    [Fact]
    public async Task InvalidUtf8AutoDetectsGb18030AndResavesInOriginalEncoding()
    {
        System.Text.Encoding.RegisterProvider(System.Text.CodePagesEncodingProvider.Instance);
        var encoding = System.Text.Encoding.GetEncoding("GB18030");
        var path = TempPath("auto-gb.md");
        var text = "# 旧文档\n\nGB18030 编码的中文正文，无 BOM。";
        await File.WriteAllBytesAsync(path, encoding.GetBytes(text), TestContext.Current.CancellationToken);
        var store = new DocumentStore();

        await store.OpenAsync(path);

        Assert.Equal(text, store.Markdown);
        Assert.Equal(encoding.CodePage, store.Encoding.CodePage);
        Assert.False(store.IsDirty);
        store.UpdateContent(text + "\n\n追加内容。");
        await store.SaveAsync(store.FilePath!, store.Markdown);
        Assert.Equal(encoding.GetBytes(store.Markdown), await File.ReadAllBytesAsync(path, TestContext.Current.CancellationToken));
        Assert.False(store.HasExternalChanges());
    }

    [Fact]
    public async Task Utf8ChineseFilesStayUtf8WithoutMisDetection()
    {
        var path = TempPath("utf8-cn.md");
        var text = "# 中文文档\n\n这是 UTF-8 编码的正文。";
        await File.WriteAllTextAsync(path, text, new UTF8Encoding(false), TestContext.Current.CancellationToken);
        var store = new DocumentStore();

        await store.OpenAsync(path);

        Assert.Equal(text, store.Markdown);
        Assert.Equal(65001, store.Encoding.CodePage);
        store.UpdateContent(text + "改");
        await store.SaveAsync(store.FilePath!, store.Markdown);
        Assert.Equal(new UTF8Encoding(false).GetBytes(store.Markdown), await File.ReadAllBytesAsync(path, TestContext.Current.CancellationToken));
    }

    [Fact]
    public async Task InvalidUtf8CanBeInspectedButNeverSilentlyReencoded()
    {
        var path = TempPath("invalid.md");
        byte[] bytes = [0x41, 0xff, 0x42];
        await File.WriteAllBytesAsync(path, bytes, TestContext.Current.CancellationToken);
        var store = new DocumentStore();
        await store.OpenAsync(path);
        store.UpdateContent(store.Markdown + " edit");
        await Assert.ThrowsAsync<InvalidDataException>(() => store.SaveAsync(path, store.Markdown));
        await Assert.ThrowsAsync<DecoderFallbackException>(() => store.OpenAsync(path, reload: true, selectedEncoding: new UTF8Encoding(false)));
        Assert.Equal(bytes, await File.ReadAllBytesAsync(path, TestContext.Current.CancellationToken));
        Assert.EndsWith(" edit", store.Markdown);
        Assert.True(store.IsDirty);
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public async Task ChangedOrRemovedFilesCannotBeSilentlyOverwritten(bool removed)
    {
        var path = TempPath("外部文档.MD");
        Assert.True(DocumentStore.IsMarkdownFile(path));
        await File.WriteAllTextAsync(path, "original");
        var store = new DocumentStore();
        await store.OpenAsync(path);
        store.UpdateContent("local");
        if (removed) File.Delete(path);
        else await File.WriteAllTextAsync(path, "remote");
        Assert.True(store.HasExternalChanges());
        await Assert.ThrowsAsync<DocumentConflictException>(() => store.SaveAsync(path, store.Markdown));
        Assert.Equal("local", store.Markdown);
        Assert.Equal("original", store.SavedBaseline);
        Assert.True(store.IsDirty);
        if (removed) Assert.False(File.Exists(path));
        else Assert.Equal("remote", await File.ReadAllTextAsync(path));
        var copy = TempPath("copy.md");
        await store.SaveAsync(copy, store.Markdown);
        Assert.Equal("local", await File.ReadAllTextAsync(copy));
        Assert.Empty(Directory.GetFiles(_root, "*.tmp"));
    }

    [Fact]
    public async Task OpenAsync_ReadsContentAndSetsIdentity()
    {
        var path = TempPath("note.md");
        await File.WriteAllTextAsync(path, "# 标题\n\n正文。");
        var store = new DocumentStore();

        var snapshot = await store.OpenAsync(path);

        Assert.Equal(path, store.FilePath);
        Assert.Equal("# 标题\n\n正文。", store.Markdown);
        Assert.False(store.IsDirty);
        Assert.True(store.HasPath);
        Assert.Equal(path, snapshot.FilePath);
    }

    [Fact]
    public async Task OpenAsync_PreservesUtf8BomAcrossSave()
    {
        var path = TempPath("bom.md");
        await File.WriteAllBytesAsync(path, [0xEF, 0xBB, 0xBF, .. Encoding.UTF8.GetBytes("BOM 内容")]);
        var store = new DocumentStore();

        await store.OpenAsync(path);
        await store.SaveAsync(store.FilePath!, store.Markdown);

        var bytes = await File.ReadAllBytesAsync(path);
        Assert.Equal(0xEF, bytes[0]);
        Assert.Equal(0xBB, bytes[1]);
        Assert.Equal(0xBF, bytes[2]);
    }

    [Fact]
    public async Task SaveAsync_WritesNoBomByDefaultForNewDocuments()
    {
        var path = TempPath("new.md");
        var store = new DocumentStore();

        await store.SaveAsync(path, "无 BOM 正文");

        var bytes = await File.ReadAllBytesAsync(path);
        Assert.NotEqual(0xEF, bytes[0]);
        Assert.Equal("无 BOM 正文", await File.ReadAllTextAsync(path));
    }

    [Fact]
    public async Task UpdateContent_MarksDirty()
    {
        var path = TempPath("dirty.md");
        await File.WriteAllTextAsync(path, "原始");
        var store = new DocumentStore();
        await store.OpenAsync(path);

        store.UpdateContent("原始改");

        Assert.True(store.IsDirty);
        Assert.Equal("原始改", store.Markdown);
    }

    [Fact]
    public async Task UpdateContent_SameContentDoesNotMarkDirty()
    {
        var path = TempPath("same.md");
        await File.WriteAllTextAsync(path, "相同");
        var store = new DocumentStore();
        await store.OpenAsync(path);

        store.UpdateContent("相同");

        Assert.False(store.IsDirty);
    }

    [Fact]
    public async Task SaveAsync_ClearsDirtyAndUpdatesBaseline()
    {
        var path = TempPath("save.md");
        await File.WriteAllTextAsync(path, "旧");
        var store = new DocumentStore();
        await store.OpenAsync(path);
        store.UpdateContent("新正文");

        await store.SaveAsync(store.FilePath!, store.Markdown);

        Assert.False(store.IsDirty);
        Assert.Equal("新正文", await File.ReadAllTextAsync(path));
        Assert.Equal("新正文", store.SavedBaseline);
    }

    [Fact]
    public async Task OpenAsync_PublishesDocumentChangedCommand()
    {
        var probe = new DocumentChangedProbe();
        EventBus.Default.Subscribe(probe);
        try
        {
            var path = TempPath("publish.md");
            await File.WriteAllTextAsync(path, "总线正文");
            var store = new DocumentStore();

            await store.OpenAsync(path);

            Assert.NotNull(probe.Last);
            Assert.Equal(path, probe.Last!.FilePath);
        }
        finally
        {
            EventBus.Default.Unsubscribe(probe);
        }
    }

    [Fact]
    public void LoadNew_PublishesNewDocumentCommand()
    {
        var probe = new DocumentChangedProbe();
        EventBus.Default.Subscribe(probe);
        try
        {
            var store = new DocumentStore();

            store.LoadNew("草稿");

            Assert.NotNull(probe.Last);
            Assert.Null(probe.Last!.FilePath);
            Assert.False(store.HasPath);
            Assert.False(store.IsDirty);
        }
        finally
        {
            EventBus.Default.Unsubscribe(probe);
        }
    }

    [Fact]
    public async Task UpdateContent_PublishesTextChangedCommand()
    {
        var probe = new TextChangedProbe();
        EventBus.Default.Subscribe(probe);
        try
        {
            var store = new DocumentStore();
            store.LoadNew();

            store.UpdateContent("第一行\n第二行");

            Assert.NotNull(probe.Last);
            Assert.Equal(2, probe.Last!.LineCount);
            Assert.Equal("第一行\n第二行", probe.Last.Markdown);
        }
        finally
        {
            EventBus.Default.Unsubscribe(probe);
        }
    }

    [Fact]
    public async Task SaveAsync_PublishesSavedCommand()
    {
        var probe = new SavedProbe();
        EventBus.Default.Subscribe(probe);
        try
        {
            var path = TempPath("saved.md");
            var store = new DocumentStore();
            store.LoadNew("保存总线");

            await store.SaveAsync(path, store.Markdown);

            Assert.Equal(path, probe.Last?.FilePath);
        }
        finally
        {
            EventBus.Default.Unsubscribe(probe);
        }
    }

    [Fact]
    public void IsMarkdownFile_RecognizesSupportedExtensions()
    {
        Assert.True(DocumentStore.IsMarkdownFile("a.md"));
        Assert.True(DocumentStore.IsMarkdownFile("a.markdown"));
        Assert.True(DocumentStore.IsMarkdownFile("a.mdown"));
        Assert.True(DocumentStore.IsMarkdownFile("a.txt"));
        Assert.False(DocumentStore.IsMarkdownFile("a.png"));
        Assert.False(DocumentStore.IsMarkdownFile("a.csproj"));
    }

    private sealed class DocumentChangedProbe
    {
        public MarkdownDocumentChangedCommand? Last;
        [CodeWF.Toolkit.EventBus.EventHandler]
        public void Handle(MarkdownDocumentChangedCommand command) => Last = command;
    }

    private sealed class TextChangedProbe
    {
        public MarkdownTextChangedCommand? Last;
        [CodeWF.Toolkit.EventBus.EventHandler]
        public void Handle(MarkdownTextChangedCommand command) => Last = command;
    }

    private sealed class SavedProbe
    {
        public DocumentSavedCommand? Last;
        [CodeWF.Toolkit.EventBus.EventHandler]
        public void Handle(DocumentSavedCommand command) => Last = command;
    }
}
