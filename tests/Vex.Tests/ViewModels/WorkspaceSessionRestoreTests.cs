using System.Text.Json;
using Vex.Core.Services;
using Vex.Modules.Appearance.Services;
using Vex.Modules.Workspace.Services;
using Vex.Modules.Workspace.ViewModels;
using Vex.Serialization;
using Vex.Services;
using Xunit;

namespace Vex.Tests.ViewModels;

[Collection("VexSequential")]
public sealed class WorkspaceSessionRestoreTests : IDisposable
{
    private readonly string _root;
    private readonly List<WorkbenchViewModel> _sessions = [];

    public WorkspaceSessionRestoreTests()
    {
        _root = Path.Combine(Path.GetTempPath(), "vex-session-restore", Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(_root);
    }

    public void Dispose()
    {
        foreach (var vm in _sessions) vm.StopWatching();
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
        _sessions.Add(vm);
        return vm;
    }

    [Fact]
    public void RestartRestoresRootsOrderSortsAssignmentsAndExpansion()
    {
        var rootA = Path.Combine(_root, "项目甲");
        var rootB = Path.Combine(_root, "项目乙");
        Directory.CreateDirectory(Path.Combine(rootA, "子目录"));
        Directory.CreateDirectory(rootB);
        var fileA = Path.Combine(rootA, "甲.md");
        var fileB = Path.Combine(rootB, "乙.md");
        File.WriteAllText(fileA, "甲内容");
        File.WriteAllText(fileB, "乙内容");

        var first = CreateViewModel();
        first.MountRoot(rootA);
        first.MountRoot(rootB);
        first.OpenFolder(rootB);
        first.SetFileSort("alpha-asc");
        Assert.Null(first.AssignFileToRoot(fileA, rootB));
        AppSettingsStore.Shared.Update(settings => settings with
        {
            WorkspaceRoots = first.MountedRootPaths.ToList(),
            WorkspaceAssignments = JsonSerializer.Serialize(first.WorkspaceAssignments, VexJsonContext.Default.DictionaryStringString),
            WorkspaceSorts = JsonSerializer.Serialize(first.WorkspaceSorts, VexJsonContext.Default.DictionaryStringString),
            LastWorkspaceFolderPath = first.RootPath,
            ExpandedFolders = [Path.Combine(rootA, "子目录")],
        });

        var saved = AppSettingsStore.Shared.Current;
        var second = CreateViewModel();
        foreach (var rootPath in saved.WorkspaceRoots ?? [])
        {
            second.MountRoot(rootPath);
        }
        second.RestoreSorts(JsonSerializer.Deserialize(saved.WorkspaceSorts ?? "{}", VexJsonContext.Default.DictionaryStringString) ?? []);
        second.RestoreAssignments(JsonSerializer.Deserialize(saved.WorkspaceAssignments ?? "{}", VexJsonContext.Default.DictionaryStringString) ?? []);
        if (saved.LastWorkspaceFolderPath is { } active && Directory.Exists(active)) second.OpenFolder(active);

        Assert.Equal([rootA, rootB], second.MountedRootPaths);
        Assert.Equal(rootB, second.WorkspaceAssignments[fileA]);
        Assert.Equal("alpha-asc", second.WorkspaceSorts[rootB]);
        Assert.Equal(rootB, second.RootPath);
        var expanded = WorkspaceRootsService.RestoreExpansion(second.MountedRootPaths, saved.WorkspaceRoots ?? [], saved.ExpandedFolders ?? []);
        Assert.Contains(Path.Combine(rootA, "子目录"), expanded.OfType<string>());
    }
}
