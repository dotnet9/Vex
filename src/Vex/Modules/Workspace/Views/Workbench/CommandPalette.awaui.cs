using AwAUI.Mvvm;
using AwAUI.UI;
using Vex.Modules.Workspace.ViewModels;

namespace Vex.Modules.Workspace.Views.Workbench;

public sealed partial class CommandPalette
{
    public WorkbenchViewModel Vm { get; set; } = null!;

    public System.Action? Closed { get; set; }
    public System.Action<string>? FileRequested { get; set; }
    private readonly Ref<Element> _list = new();
    private readonly State<int> _cursor = new(0);

    protected override void OnMount()
    {
        Vm.I18n.LanguageChanged += RefreshLanguage;
    }

    private void RefreshLanguage()
    {
        Vm.UpdatePaletteQuery(Vm.PaletteQuery);
        _cursor.Value = 0;
        Invalidate();
    }

    protected override void OnUnmount()
    {
        Vm.I18n.LanguageChanged -= RefreshLanguage;
    }

    private string T(string key) => Vm.T(key);

    private void OnQueryChanged(string value)
    {
        Vm.UpdatePaletteQuery(value);
        _cursor.Value = 0;
        Invalidate();
        Reveal();
    }

    private void RunCommand(string key)
    {
        var file = Vm.IsQuickOpen;
        Close();
        if (file) FileRequested?.Invoke(key);
        else Vm.RunCommand(key);
    }

    private void Close() => Closed?.Invoke();

    private void Reveal() => Root?.RequestAfterLayout(() =>
    {
        if (_list.Current is { } list && _cursor.Peek() < list.ElementChildren.Count)
            _ = list.ScrollController?.ScrollIntoView(list.ElementChildren[_cursor.Peek()], ScrollAlignment.Nearest);
    });

    private void Navigate(KeyEvent e)
    {
        var count = Vm.FilteredCommands.Count;
        if (count == 0) return;
        var next = e.Key switch
        {
            "ArrowDown" => (_cursor.Peek() + 1) % count,
            "ArrowUp" => (_cursor.Peek() + count - 1) % count,
            "Home" => 0,
            "End" => count - 1,
            _ => -1
        };
        if (next < 0) return;
        _cursor.Value = next;
        e.PreventDefault();
        e.StopPropagation();
        Reveal();
    }

    private void RunSelected(SubmitEvent e)
    {
        if (_cursor.Peek() < Vm.FilteredCommands.Count)
        {
            RunCommand(Vm.FilteredCommands[_cursor.Peek()].Key);
        }
    }
}
