using System;
using System.ComponentModel;
using AwAUI.Mvvm;
using AwAUI.UI;
using Vex.Modules.Workspace.ViewModels;

namespace Vex.Modules.Workspace.Views.Workbench;

public sealed partial class WorkbenchView
{
    public WorkbenchViewModel Vm { get; set; } = null!;

    private State<bool>? _showPreview;

    protected override void OnMount()
    {
        _showPreview = new State<bool>(true);
        Vm.PropertyChanged += OnVmPropertyChanged;
        if (HostWindow is { } window)
        {
            window.Title = Vm.TitleText;
        }
    }

    protected override void OnUnmount()
    {
        Vm.PropertyChanged -= OnVmPropertyChanged;
        _showPreview = null;
    }

    private void TogglePreview()
    {
        if (_showPreview is { } state)
        {
            state.Value = !state.Value;
        }
    }

    private void OnVmPropertyChanged(object? sender, PropertyChangedEventArgs e)
    {
        if (e.PropertyName == nameof(WorkbenchViewModel.TitleText)
            && HostWindow is { } window)
        {
            window.Title = Vm.TitleText;
        }
    }
}
