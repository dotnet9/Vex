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
    public string? ListMode { get; set; }
    public Action? ListModeToggled { get; set; }
    public Action? OpenFolderRequested { get; set; }

    private void ToggleListMode() => ListModeToggled?.Invoke();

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

    private readonly State<bool> _showAddMenu = new(false);

    private void ToggleAddMenu() => _showAddMenu.Value = !_showAddMenu.Peek();

    private void ChooseRecentFolder(string path)
    {
        _showAddMenu.Value = false;
        Vm.TryOpenRecentFolder(path);
        Invalidate();
    }

    private void OpenFolderFromMenu()
    {
        _showAddMenu.Value = false;
        OpenFolderRequested?.Invoke();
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
}
