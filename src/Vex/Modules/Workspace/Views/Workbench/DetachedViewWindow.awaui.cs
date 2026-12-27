using System;
using System.ComponentModel;
using AwAUI.UI;
using Vex.Modules.Workspace.Services;
using Vex.Modules.Workspace.ViewModels;

namespace Vex.Modules.Workspace.Views.Workbench;

public sealed partial class DetachedViewWindow
{
    public WorkbenchViewModel Vm { get; set; } = null!;

    public string Slot { get; set; } = ViewDetachmentService.ReadSlot;

    private readonly State<string> _title = new(string.Empty);

    private string T(string key) => Vm.T(key);

    protected override void OnMount()
    {
        RefreshTitle();
        Vm.PropertyChanged += OnVmPropertyChanged;
    }

    protected override void OnUnmount()
    {
        Vm.PropertyChanged -= OnVmPropertyChanged;
    }

    private void OnVmPropertyChanged(object? sender, PropertyChangedEventArgs e)
    {
        if (e.PropertyName is not (nameof(WorkbenchViewModel.FilePath) or nameof(WorkbenchViewModel.LanguageVersion))) return;
        RefreshTitle();
        Invalidate();
    }

    private void RefreshTitle()
    {
        _title.Value = Vm.DetachmentTitle(Slot);
        if (HostWindow is { } window) window.Title = _title.Peek();
    }

    private void ReturnToWorkbench() => Vm.Detachment.Return(Slot);
}
