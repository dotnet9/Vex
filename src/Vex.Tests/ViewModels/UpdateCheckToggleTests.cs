using Vex.Modules.Appearance.Services;
using Vex.Modules.Workspace.Services;
using Vex.Modules.Workspace.ViewModels;
using Vex.Services;
using Xunit;

namespace Vex.Tests.ViewModels;

[Collection("VexSequential")]
public sealed class UpdateCheckToggleTests : IDisposable
{
    private readonly string _root;

    public UpdateCheckToggleTests()
    {
        _root = Path.Combine(Path.GetTempPath(), "vex-update-toggle-tests", Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(_root);
    }

    public void Dispose()
    {
        TestDirectory.Delete(_root);
    }

    private WorkbenchViewModel CreateVm()
    {
        return new WorkbenchViewModel(
            new DocumentStore(),
            new FileTreeService(new DocumentStore()),
            new I18nService(),
            new RecentFilesService(Path.Combine(_root, "recent.json")),
            new AutoSaveDraftService(Path.Combine(_root, "Drafts")),
            new ThemeService(),
            new WorkspaceRootsService(new FileTreeService(new DocumentStore())),
            new TypographyService(Path.Combine(AppContext.BaseDirectory, "Styles", "typography-themes.json")),
            new AttachmentService());
    }

    [Fact]
    public async Task DisabledAutoCheckSkipsSilentUpdateNetworkProbe()
    {
        var vm = CreateVm();
        Assert.True(vm.AutoCheckUpdates);
        vm.SetAutoCheckUpdates(false);
        var start = Environment.TickCount64;
        await vm.CheckForUpdateSilentlyAsync();
        Assert.True(Environment.TickCount64 - start < 5000);
    }

    [Fact]
    public void ToggleRaisesPropertyChangedNotification()
    {
        var vm = CreateVm();
        var raised = new List<string>();
        vm.PropertyChanged += (_, e) => raised.Add(e.PropertyName);
        vm.SetAutoCheckUpdates(false);
        Assert.False(vm.AutoCheckUpdates);
        Assert.Contains(nameof(WorkbenchViewModel.AutoCheckUpdates), raised);
    }
}
