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
        try { Directory.Delete(_root, recursive: true); } catch { }
    }

    private string TempPath(string name) => Path.Combine(_root, name);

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
            Assert.False(probe.Last.IsNew);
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
            Assert.True(probe.Last!.IsNew);
            Assert.Null(probe.Last.FilePath);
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
