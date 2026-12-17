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

    private State<System.Collections.Generic.IReadOnlyList<string>>? _roots;
    private State<string?>? _activeRoot;

    protected override void OnMount()
    {
        _roots = ObservableStateAdapter.ToState(Vm, nameof(WorkbenchViewModel.MountedRootPaths), x => x.MountedRootPaths);
        _activeRoot = ObservableStateAdapter.ToState(Vm, nameof(WorkbenchViewModel.ActiveRoot), x => x.ActiveRoot);
        Invalidate();
    }

    protected override void OnUnmount()
    {
        _roots = null;
        _activeRoot = null;
    }

    private string T(string key) => Vm.T(key);

    private void ActivateRoot(string path)
    {
        Vm.ActivateWorkspaceRoot(path);
    }

    private State<bool> _guardVisible = new(false);
    private string _guardPath = string.Empty;

    private void RemoveRoot(string path)
    {
        Vm.RemoveRoot(path);
    }

    private Task RemoveRootImpl(string path)
    {
        if (Vm.HasUnsavedDocumentsUnder(path))
        {
            _guardPath = path;
            _guardVisible.Value = true;
            return Task.CompletedTask;
        }
        RemoveRoot(path);
        return Task.CompletedTask;
    }

    private void CancelGuard()
    {
        _guardVisible.Value = false;
    }

    private void ConfirmGuardRemove()
    {
        _guardVisible.Value = false;
        RemoveRoot(_guardPath);
    }

    private void RetryWatcher(string path)
    {
        Vm.RetryWatcher(path);
    }

    private async Task AddRootAsync()
    {
        var storage = Root?.Host?.Window.StorageProvider;
        if (storage is null)
        {
            return;
        }
        var folder = await storage.OpenFolderAsync(new FilePickerOptions { Title = T(VexL.WorkspaceAddRoot) });
        if (folder is not null)
        {
            Vm.MountRoot(folder.Path);
        }
    }
}
