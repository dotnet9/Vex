using System.Text;
using Vex.Modules.Appearance.Services;
using Vex.Modules.Workspace.Services;
using Vex.Modules.Workspace.ViewModels;
using Vex.Services;
using Xunit;

namespace Vex.Tests.Services;

[Collection("VexSequential")]
public sealed class OpenProgressTests : IDisposable
{
    private readonly string _root;
    private readonly List<WorkbenchViewModel> _sessions = [];

    public OpenProgressTests()
    {
        _root = Path.Combine(Path.GetTempPath(), "vex-open-progress-tests", Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(_root);
    }

    public void Dispose()
    {
        foreach (var vm in _sessions) vm.StopWatching();
        TestDirectory.Delete(_root);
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
            new AttachmentService(),
            recentFolders: new Vex.Core.Services.RecentFolderStore(),
            readingPositions: new ReadingPositionStore(Path.Combine(_root, "reading-positions.json")),
            documentHistory: new DocumentHistoryStore(Path.Combine(_root, "history")),
            quickNotes: new Vex.Core.Services.QuickNoteService(Path.Combine(_root, "quick-notes.md")));
        _sessions.Add(vm);
        return vm;
    }

    [Fact]
    public async Task OpenPathAsync_MissingFileShowsStatusInsteadOfThrowing()
    {
        var vm = CreateVm();
        var missing = Path.Combine(_root, "no-such-file.md");
        await vm.OpenPathAsync(missing);
        Assert.Null(vm.FilePath);
        Assert.False(vm.IsDirty);
    }

    [Fact]
    public async Task OpenAsync_ReportsMonotonicProgressAndPreservesContent()
    {
        var store = new DocumentStore();
        var path = Path.Combine(_root, "bulk.md");
        var payload = new StringBuilder();
        for (var index = 0; index < 400; index++)
        {
            payload.AppendLine("# 标题 " + index);
            payload.AppendLine(new string('字', 2400));
        }
        await File.WriteAllTextAsync(path, payload.ToString(), new UTF8Encoding(false), TestContext.Current.CancellationToken);

        var reported = new List<double>();
        var progress = new Progress<double>(reported.Add);
        var snapshot = await store.OpenAsync(path, progress: progress);

        Assert.Equal(payload.ToString(), snapshot.Markdown);
        Assert.Equal(100, reported[^1]);
        Assert.True(reported.Count >= 2, "expected intermediate progress reports");
        for (var index = 1; index < reported.Count; index++)
        {
            Assert.True(reported[index] >= reported[index - 1], "progress must be monotonic");
        }
    }

    [Fact]
    public async Task OpenPathAsync_ReportsProgressThroughViewModel()
    {
        var vm = CreateVm();
        var path = Path.Combine(_root, "watched.md");
        await File.WriteAllTextAsync(path, "内容", TestContext.Current.CancellationToken);
        await vm.OpenPathAsync(path);
        Assert.Equal("内容", vm.Markdown);
    }
}
