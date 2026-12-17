using System;
using AwAUI.UI;
using CodeWF.Toolkit.EventBus;
using Vex.Core.Messaging;
using Vex.Modules.Workspace.ViewModels;
using Vex.Services;

namespace Vex.Modules.Workspace.Views.Workbench;

public sealed partial class FindBar
{
    public WorkbenchViewModel Vm { get; set; } = null!;
    public int LanguageVersion { get; set; }

    public Action<int, int>? MatchNavigated { get; set; }

    public Action<string>? ReplaceOneRequested { get; set; }

    public Action<string>? ReplaceAllRequested { get; set; }

    public bool ReplaceVisible { get; set; }

    private string _replacement = string.Empty;

    private bool _caseSensitive;

    private bool _wholeWord;

    private bool _useRegex;

    private int _lastStart = -1;

    protected override void OnMount()
    {
        _caseSensitive = Vm.FindCaseSensitive;
        _wholeWord = Vm.FindWholeWord;
        _useRegex = Vm.FindUseRegex;
    }

    private string T(string key) => Vm.T(key);

    private string CountText()
    {
        var count = Vm.FindMatches.Count;
        if (count == 0)
        {
            return Vm.FindQuery.Length == 0 ? string.Empty : "0/0";
        }
        return (Vm.FindCurrent + 1) + "/" + count;
    }

    private void OnQueryChanged(string value)
    {
        _lastStart = -1;
        Vm.UpdateFindQuery(value);
    }

    private void ToggleCase()
    {
        _caseSensitive = !_caseSensitive;
        Vm.SetFindOption(_caseSensitive, null, null);
    }

    private void ToggleWord()
    {
        _wholeWord = !_wholeWord;
        Vm.SetFindOption(null, _wholeWord, null);
    }

    private void ToggleRegex()
    {
        _useRegex = !_useRegex;
        Vm.SetFindOption(null, null, _useRegex);
    }

    private void Close()
    {
        Vm.ToggleFindBar();
    }

    private void OnSubmit(SubmitEvent e)
    {
        Navigate(1);
    }

    private void Navigate(int direction)
    {
        var found = direction > 0
            ? Vm.FindNext(_lastStart < 0 ? -1 : _lastStart + (Vm.CurrentMatch?.Length ?? 0))
            : Vm.FindPrevious(_lastStart < 0 ? int.MaxValue : _lastStart);
        if (found >= 0 && Vm.CurrentMatch is { } match)
        {
            _lastStart = match.Start;
            EventBus.Default.Publish(new FindMatchNavigatedCommand(match.Start, match.Length));
        }
    }

    private void ReplaceOne()
    {
        if (Vm.CurrentMatch is { } match)
        {
            Vm.ReplaceCurrent(_replacement);
            EventBus.Default.Publish(new FindMatchNavigatedCommand(match.Start, _replacement.Length));
            _lastStart = match.Start + _replacement.Length;
        }
    }

    private void ReplaceEverything()
    {
        ReplaceAllRequested?.Invoke(_replacement);
        _lastStart = -1;
    }
}
