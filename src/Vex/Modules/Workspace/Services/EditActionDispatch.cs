using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using AwAUI;
using AwAUI.Platform;
using AwAUI.UI;
using Vex.Modules.Workspace.ViewModels;

namespace Vex.Modules.Workspace.Services;

public enum EditActionKind
{
    Cut,
    Copy,
    Paste,
    SelectAll,
}

public interface IEditActionTarget
{
    bool Owns(Element? focused);

    bool CanExecute(EditActionKind action);

    Task ExecuteAsync(EditActionKind action);
}

public sealed class EditActionDispatchService
{
    private readonly List<IEditActionTarget> _targets = [];

    public Func<Element?>? FocusResolver { get; set; }

    public void Register(IEditActionTarget target)
    {
        _targets.RemoveAll(existing => existing.GetType() == target.GetType());
        _targets.Add(target);
    }

    public bool Unregister(IEditActionTarget target) => _targets.Remove(target);

    public IEditActionTarget? Resolve()
    {
        var focused = FocusResolver?.Invoke();
        return _targets.FirstOrDefault(target => target.Owns(focused));
    }

    public bool CanExecute(EditActionKind action) => Resolve() is { } target && target.CanExecute(action);

    public async Task<bool> ExecuteAsync(EditActionKind action)
    {
        if (Resolve() is not { } target || !target.CanExecute(action)) return false;
        try
        {
            await target.ExecuteAsync(action);
            return true;
        }
        catch (Exception error)
        {
            CodeWF.Toolkit.Logging.Logger.Warn($"[EditActionDispatch] {error.Message}", error);
            return false;
        }
    }
}

public static class EditActionClipboard
{
    public static async Task<bool> WriteTextAsync(Clipboard? clipboard, string text)
    {
        if (clipboard is null || text.Length == 0) return false;
        try
        {
            return await clipboard.SetTextAsync(text);
        }
        catch (Exception error)
        {
            CodeWF.Toolkit.Logging.Logger.Warn($"[EditActionClipboard] {error.Message}", error);
            return false;
        }
    }
}

public sealed class InputEditTarget(Func<InputElement?> input, Func<Clipboard?> clipboard) : IEditActionTarget
{
    private InputElement? Current => input() is { ReadOnly: false } target ? target : null;

    public bool Owns(Element? focused) => Current is { } current && ReferenceEquals(current, focused);

    public bool CanExecute(EditActionKind action) => Current is not null && action switch
    {
        EditActionKind.Cut or EditActionKind.Copy => Current!.SelectedText.Length > 0,
        EditActionKind.SelectAll => Current!.Value.Length > 0,
        _ => true,
    };

    public async Task ExecuteAsync(EditActionKind action)
    {
        if (Current is not { } target) return;
        switch (action)
        {
            case EditActionKind.Cut:
                if (await EditActionClipboard.WriteTextAsync(clipboard(), target.SelectedText))
                {
                    target.ReplaceRange(target.SelectionStart, target.SelectionEnd, string.Empty);
                }
                break;
            case EditActionKind.Copy:
                await EditActionClipboard.WriteTextAsync(clipboard(), target.SelectedText);
                break;
            case EditActionKind.Paste:
                if (clipboard() is not { } source) return;
                try
                {
                    if (await source.GetTextAsync() is { Length: > 0 } text)
                    {
                        target.ReplaceRange(target.SelectionStart, target.SelectionEnd, text);
                    }
                }
                catch (Exception error)
                {
                    CodeWF.Toolkit.Logging.Logger.Warn($"[InputEditTarget] {error.Message}", error);
                }
                break;
            case EditActionKind.SelectAll:
                target.SelectAll();
                break;
        }
    }
}

public sealed class SourceEditorEditTarget(WorkbenchViewModel vm, Func<Clipboard?> clipboard) : IEditActionTarget
{
    private const string EditorSlot = "arc-code-editor";

    public bool Owns(Element? focused) => focused?.GetAttribute("data-slot") == EditorSlot;

    public bool CanExecute(EditActionKind action) => action switch
    {
        EditActionKind.Cut or EditActionKind.Copy => vm.EditorSelection() is { Length: > 0 },
        _ => true,
    };

    public async Task ExecuteAsync(EditActionKind action)
    {
        switch (action)
        {
            case EditActionKind.Cut:
                if (vm.EditorSelection() is not { Length: > 0 } cut) return;
                if (await EditActionClipboard.WriteTextAsync(clipboard(), cut.Text))
                {
                    vm.DeleteRange(cut.StartOffset, cut.Length);
                }
                break;
            case EditActionKind.Copy:
                if (vm.EditorSelection() is not { Length: > 0 } copied) return;
                if (await EditActionClipboard.WriteTextAsync(clipboard(), copied.Text))
                {
                    vm.SetStatus(vm.T(Lang.WorkbenchView.WorkbenchCopied));
                }
                break;
            case EditActionKind.Paste:
                if (clipboard() is not { } source) return;
                try
                {
                    if (await vm.PasteSmartAsync(source)) return;
                    if (await source.GetTextAsync() is not { Length: > 0 } text) return;
                    if (vm.EditorSelection() is not { } selection) return;
                    vm.InsertAt(selection.StartOffset, text);
                }
                catch (Exception error)
                {
                    CodeWF.Toolkit.Logging.Logger.Warn($"[SourceEditorEditTarget] {error.Message}", error);
                }
                break;
            case EditActionKind.SelectAll:
                vm.SelectEditorRange(0, vm.Markdown.Length);
                break;
        }
    }
}

public sealed class ReaderSelectionEditTarget(WorkbenchViewModel vm, Func<string?> selection, Func<Clipboard?> clipboard) : IEditActionTarget
{
    private const string EditorSlot = "arc-code-editor";

    private string? SelectedText => selection();

    public bool Owns(Element? focused) => focused is not InputElement
        && focused?.GetAttribute("data-slot") != EditorSlot && SelectedText is { Length: > 0 };

    public bool CanExecute(EditActionKind action) => action is EditActionKind.Copy && SelectedText is { Length: > 0 };

    public async Task ExecuteAsync(EditActionKind action)
    {
        if (action is not EditActionKind.Copy || SelectedText is not { Length: > 0 } text) return;
        if (await EditActionClipboard.WriteTextAsync(clipboard(), text))
        {
            vm.SetStatus(vm.T(Lang.WorkbenchView.WorkbenchCopied));
        }
    }
}
