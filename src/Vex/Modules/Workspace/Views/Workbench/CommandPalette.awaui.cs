using AwAUI.Mvvm;
using AwAUI.UI;
using Vex.Modules.Workspace.ViewModels;

namespace Vex.Modules.Workspace.Views.Workbench;

public sealed partial class CommandPalette
{
    public WorkbenchViewModel Vm { get; set; } = null!;

    private State<string>? _query;
    private State<System.Collections.Generic.IReadOnlyList<WorkbenchViewModel.CommandEntry>?> _filtered =
        new(() => null);

    protected override void OnMount()
    {
        _query = new State<string>(string.Empty);
        Vm.I18n.LanguageChanged += RefreshLanguage;
        _filtered.Value = Vm.FilteredCommands;
        Invalidate();
    }

    private void RefreshLanguage()
    {
        _filtered!.Value = Vm.FilteredCommands;
        Invalidate();
    }

    protected override void OnUnmount()
    {
        Vm.I18n.LanguageChanged -= RefreshLanguage;
        _query = null;
        _filtered = null;
    }

    private string T(string key) => Vm.T(key);

    private void OnQueryChanged(string value)
    {
        _query!.Value = value;
        Vm.UpdatePaletteQuery(value);
        _filtered.Value = Vm.FilteredCommands;
    }

    private void RunCommand(string key)
    {
        Vm.RunCommand(key);
    }

    private void RunFirst(SubmitEvent e)
    {
        if (_filtered!.Value is { Count: > 0 } commands)
        {
            RunCommand(commands[0].Key);
        }
    }
}
