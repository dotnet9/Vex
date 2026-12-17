using AwAUI.Platform;
using AwAUI.UI;
using Vex.Modules.Workspace.ViewModels;

namespace Vex.Modules.Workspace.Views.Workbench;

public sealed partial class TitleBar
{
    public WorkbenchViewModel Vm { get; set; } = null!;

    private State<string>? _document;

    private Window? CurrentWindow => Root?.Host?.TopLevel;

    protected override void OnMount()
    {
        _document = new State<string>(Vm.FileName ?? "未命名");
        Vm.PropertyChanged += (_, e) =>
        {
            if (e.PropertyName == nameof(WorkbenchViewModel.FileName))
            {
                _document!.Value = (Vm.FileName ?? "未命名") + (Vm.IsDirty ? " *" : string.Empty);
            }
        };
    }

    protected override void OnUnmount()
    {
        _document = null;
    }

    private void MenuClickedFile() { }

    private void MenuClickedView() { }

    private void MenuClickedHelp() { }

    private void OnDragStart(PointerEvent e)
    {
        if (e.Button == PointerButtons.Left)
        {
            CurrentWindow?.BeginDragMove();
        }
    }

    private void Minimize() => CurrentWindow?.Minimize();

    private void ToggleMaximize() => CurrentWindow?.ToggleMaximize();

    private void Close() => CurrentWindow?.Close();
}
