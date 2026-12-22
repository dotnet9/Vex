using System;
using System.Collections.Generic;
using System.Threading.Tasks;
using AwAUI.Mvvm;
using AwAUI.Platform;
using AwAUI.UI;
using Vex.Modules.Workspace.ViewModels;

namespace Vex.Modules.Workspace.Views.Workbench;

public sealed partial class WorkspaceRootsBar
{
    public WorkbenchViewModel Vm { get; set; } = null!;
    public int LanguageVersion { get; set; }
    private readonly State<bool> _showRoots = new(false);

    private void ToggleRoots() => _showRoots.Value = !_showRoots.Peek();

    private readonly State<bool> _showSort = new(false);
    private static readonly (string Key, string Label)[] SortChoices =
    [
        ("group", Lang.WorkbenchViewModel.SortByFolderGroup),
        ("alpha-asc", Lang.WorkbenchViewModel.SortNameAscending),
        ("alpha-desc", Lang.WorkbenchViewModel.SortNameDescending),
        ("natural", Lang.WorkbenchViewModel.SortNaturalAscending),
        ("natural-desc", Lang.WorkbenchViewModel.SortNaturalDescending),
        ("modified", Lang.WorkbenchViewModel.SortModifiedAscending),
        ("created", Lang.WorkbenchViewModel.SortCreatedAscending),
    ];

    private void ToggleSort() => _showSort.Value = !_showSort.Peek();

    private readonly State<bool> _showRecentFolders = new(false);

    private void ToggleRecentFolders() => _showRecentFolders.Value = !_showRecentFolders.Peek();

    private void ChooseRecentFolder(string path)
    {
        _showRecentFolders.Value = false;
        Vm.TryOpenRecentFolder(path);
        Invalidate();
    }

    private void ChooseSort(string key)
    {
        Vm.SetFileSort(key);
        _showSort.Value = false;
        Invalidate();
    }

    private ObservableStateAdapter<System.Collections.Generic.IReadOnlyList<string>>? _rootsAdapter;
    private ObservableStateAdapter<string?>? _activeRootAdapter;
    private State<System.Collections.Generic.IReadOnlyList<string>>? _roots;
    private State<string?>? _activeRoot;

    protected override void OnMount()
    {
        _rootsAdapter = ObservableStateAdapter.For(Vm, nameof(WorkbenchViewModel.MountedRootPaths), x => x.MountedRootPaths);
        _roots = _rootsAdapter.State;
        _activeRootAdapter = ObservableStateAdapter.For(Vm, nameof(WorkbenchViewModel.ActiveRoot), x => x.ActiveRoot);
        _activeRoot = _activeRootAdapter.State;
        Invalidate();
    }

    protected override void OnUnmount()
    {
        _rootsAdapter?.Dispose();
        _activeRootAdapter?.Dispose();
        _rootsAdapter = null;
        _activeRootAdapter = null;
        _roots = null;
        _activeRoot = null;
    }

    private string T(string key) => Vm.T(key);

    private void ActivateRoot(string path)
    {
        Vm.ActivateWorkspaceRoot(path);
    }

    public Action<string>? RemoveRequested { get; set; }

    private void RemoveRoot(string path)
    {
        _showRoots.Value = false;
        RemoveRequested?.Invoke(path);
    }

    private void RetryWatcher(string path)
    {
        _showRoots.Value = false;
        Vm.RetryWatcher(path);
    }
    private async Task AddRootAsync()
    {
        var storage = Root?.Host?.Window.StorageProvider;
        if (storage is null)
        {
            return;
        }
        var folder = await storage.OpenFolderAsync(new FilePickerOptions { Title = T(Lang.WorkbenchView.WorkspaceAddRoot) });
        if (folder is not null)
        {
            Vm.MountRoot(folder.Path);
        }
    }
}
