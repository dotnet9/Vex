using System;
using System.Threading.Tasks;
using AwAUI.Mvvm;
using AwAUI.Platform;
using AwAUI.UI;
using Vex.Modules.Workspace.ViewModels;

namespace Vex.Modules.Workspace.Views.Workbench;

public sealed partial class WorkbenchToolbar
{
    public WorkbenchViewModel Vm { get; set; } = null!;

    public Action? PreviewToggleRequested { get; set; }

    private State<bool>? _isDirty;

    protected override void OnMount()
    {
        if (Vm is { } vm)
        {
            _isDirty = ObservableStateAdapter.ToState(vm, nameof(WorkbenchViewModel.IsDirty), x => x.IsDirty);
        }
    }

    protected override void OnUnmount()
    {
        _isDirty = null;
    }

    private string T(string key) => Vm.T(key);

    private async Task OpenFolderAsync()
    {
        var storage = Root?.Host?.Window.StorageProvider;
        if (storage is null || Vm is null)
        {
            return;
        }
        var folder = await storage.OpenFolderAsync(new FilePickerOptions { Title = T(VexL.OpenFolder) });
        if (folder is not null)
        {
            Vm.OpenFolder(folder.Path);
        }
    }

    private async Task SaveAsync()
    {
        if (Vm is null)
        {
            return;
        }
        if (Vm.HasPath)
        {
            await Vm.SaveAsync();
            return;
        }
        await SaveAsAsync();
    }

    private async Task SaveAsAsync()
    {
        var storage = Root?.Host?.Window.StorageProvider;
        if (storage is null || Vm is null)
        {
            return;
        }
        var file = await storage.SaveFileAsync(new FilePickerOptions
        {
            Title = T(VexL.WorkbenchSaveAs),
            SuggestedFileName = Vm.FileName ?? "untitled.md",
            DefaultExtension = "md",
        });
        if (file is not null)
        {
            await Vm.SaveAsAsync(file.Path);
        }
    }
}
