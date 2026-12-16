using System;
using AwAUI.Mvvm;
using AwAUI.UI;
using Vex.Modules.Workspace.ViewModels;

namespace Vex.Modules.Workspace.Views.Workbench;

public sealed partial class EditorPane
{
    public WorkbenchViewModel Vm { get; set; } = null!;

    private ObservableStateAdapter<string>? _draft;

    protected override void OnMount()
    {
        _draft = ObservableStateAdapter.For(Vm,
            nameof(WorkbenchViewModel.Markdown),
            x => x.Markdown,
            (x, value) => x.Markdown = value);
    }

    protected override void OnUnmount()
    {
        _draft?.Dispose();
        _draft = null;
    }

    private string T(string key) => Vm.T(key);

    private void OnDraftInput(string value)
    {
        if (!string.Equals(_draft!.Value, value, StringComparison.Ordinal))
        {
            _draft!.State.Value = value;
        }
    }
}
