using CodeWF.Toolkit.EventBus;
using Vex.Core.Messaging;
using Vex.Modules.Appearance.Services;
using Vex.Modules.Workspace.Services;
using Vex.Modules.Workspace.ViewModels;
using Vex.Services;
using Xunit;

namespace Vex.Tests.ViewModels;

[Collection("VexSequential")]
public sealed class WorkbenchLayoutCaretTests : IDisposable
{
    private readonly string _root;

    public WorkbenchLayoutCaretTests()
    {
        _root = Path.Combine(Path.GetTempPath(), "vex-layout-caret-tests", Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(_root);
    }

    public void Dispose()
    {
        TestDirectory.Delete(_root);
    }

    private WorkbenchViewModel CreateViewModel()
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
        vm.SetMarkdown("# 标题\n\n首段。\n\n## 小节\n\n正文内容。");
        return vm;
    }

    [Fact]
    public void SetLayout_FromEditorLayoutCapturesPendingCaret()
    {
        var vm = CreateViewModel();
        vm.SetLayout("source");
        Assert.True(vm.PendingCaret is not null);
        vm.SetLayout("read");
        Assert.Null(vm.PendingCaret);
    }

    [Fact]
    public void SetLayout_FromNonEditorLayoutDoesNotCapture()
    {
        var vm = CreateViewModel();
        vm.SetLayout("read");
        Assert.Null(vm.PendingCaret);
        vm.SetLayout("map");
        Assert.Null(vm.PendingCaret);
        vm.SetLayout("source");
        Assert.Null(vm.PendingCaret);
    }

    [Fact]
    public void SetLayout_TargetLayoutWithoutEditorDiscardsPendingCaret()
    {
        var vm = CreateViewModel();
        vm.SetLayout("source");
        Assert.True(vm.PendingCaret is not null);
        vm.SetLayout("map");
        Assert.Null(vm.PendingCaret);
    }

    [Fact]
    public void ClearPendingCaret_ResetsState()
    {
        var vm = CreateViewModel();
        vm.SetLayout("source");
        Assert.True(vm.PendingCaret is not null);
        vm.ClearPendingCaret();
        Assert.Null(vm.PendingCaret);
    }

    [Fact]
    public void RestoreCaret_PublishesCommandWithDocumentSource()
    {
        var vm = CreateViewModel();
        var probe = new RestoreCaretProbe();
        EventBus.Default.Subscribe(probe);
        try
        {
            vm.RestoreCaret(5, 2);
            Assert.NotNull(probe.Last);
            Assert.Equal(5, probe.Last!.Offset);
            Assert.Equal(2, probe.Last.Length);
            Assert.Equal(vm.Store.SourceId, probe.Last.DocumentSource);
        }
        finally
        {
            EventBus.Default.Unsubscribe(probe);
        }
    }

    private sealed class RestoreCaretProbe
    {
        public RestoreCaretCommand? Last;
        [CodeWF.Toolkit.EventBus.EventHandler]
        public void Handle(RestoreCaretCommand command) => Last = command;
    }
}
