using AwA.Arc;
using AwAUI.Mvvm;
using AwAUI.UI;
using StreamMark.AwAUI.Extensions;
using StreamMark.Mermaid;
using Vex.Modules.Workspace.ViewModels;

namespace Vex.Modules.Workspace.Views.Workbench;

public sealed partial class PreviewPane
{
    public WorkbenchViewModel Vm { get; set; } = null!;

    public MarkdownServices Services { get; } = new()
    {
        Plugins = [new MermaidPlugin()],
    };

    private State<string>? _preview;

    protected override void OnMount()
    {
        _preview = ObservableStateAdapter.ToState(Vm, nameof(WorkbenchViewModel.PreviewMarkdown), x => x.PreviewMarkdown);
    }

    protected override void OnUnmount()
    {
        _preview = null;
    }

    private string T(string key) => Vm.T(key);
}
