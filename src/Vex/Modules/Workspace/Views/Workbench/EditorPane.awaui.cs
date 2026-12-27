using System;
using AwA.Arc;
using AwA.Arc.Editor;
using AwAUI;
using AwAUI.UI;
using AwAUI.Mvvm;
using CodeWF.Toolkit.EventBus;
using Vex.Core.Messaging;
using Vex.Modules.Workspace.Services;
using Vex.Modules.Workspace.ViewModels;
using TextSelection = AwA.Arc.Editor.TextSelection;

namespace Vex.Modules.Workspace.Views.Workbench;

public sealed partial class EditorPane
{
    public WorkbenchViewModel Vm { get; set; } = null!;
    private ObservableStateAdapter<string>? _draft;
    private ObservableStateAdapter<int>? _prefs;
    private ObservableStateAdapter<int>? _focus;
    private CodeEditor? _editor;
    private IDisposable? _hoverRegistration;
    private readonly State<bool> _selectionActive = new(false);
    private readonly State<bool> _menuVisible = new(false);
    private readonly State<float> _menuX = new(0f);
    private readonly State<float> _menuY = new(0f);
    private readonly State<bool> _menuInTable = new(false);
    private readonly State<bool> _menuHasSelection = new(false);
    private readonly State<string?> _menuSub = new((string?)null);
    private Func<string, (int Start, int Length)>? _probe;
    private bool _skipNavigationOnce;
    private string[] _fonts = [];
    private int _version = -1;

    protected override void OnMount()
    {
        EventBus.Default.Subscribe(this);
        Vm.OutlineNavigated += NavigateToHeading;
        Vm.InlineStyleApplied += SelectStyledText;
        Vm.PropertyChanged += OnMatchChanged;
        _prefs = ObservableStateAdapter.For(Vm, nameof(WorkbenchViewModel.EditorPrefsVersion), x => x.EditorPrefsVersion);
        _focus = ObservableStateAdapter.For(Vm, nameof(WorkbenchViewModel.FocusVersion), x => x.FocusVersion);
        _draft = ObservableStateAdapter.For(Vm, nameof(WorkbenchViewModel.Markdown), x => x.Markdown);
        Invalidate();
    }

    protected override void OnUnmount()
    {
        EventBus.Default.Unsubscribe(this);
        Vm.OutlineNavigated -= NavigateToHeading;
        Vm.InlineStyleApplied -= SelectStyledText;
        Vm.PropertyChanged -= OnMatchChanged;
        _draft?.Dispose();
        _prefs?.Dispose();
        _focus?.Dispose();
        _hoverRegistration?.Dispose();
        _hoverRegistration = null;
        if (ReferenceEquals(Vm.Store.History.SelectionProbe, _probe))
        {
            Vm.Store.History.SelectionProbe = null;
        }
        _probe = null;
        _editor = null;
    }

    private string PaneClass()
    {
        _ = _focus?.State.Value;
        return Vm.IsTypewriterMode ? "editor-pane typewriter" : "editor-pane";
    }

    private string EditorLanguageId => Vm.Writing.SyntaxHighlight ? "markdown" : "plaintext";

    private string[] Fonts()
    {
        var version = _prefs?.State.Value ?? Vm.EditorPrefsVersion;
        if (version != _version)
        {
            _fonts = Vm.EditorFontFamily.Replace("\"", "").Split(',', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries);
            _version = version;
        }
        return _fonts;
    }

    private void OnReady(CodeEditor editor)
    {
        _editor = editor;
        _hoverRegistration = editor.Document?.RegisterHoverProvider(new SourceLinkHoverProvider(() => Vm.Markdown));
        _probe = CaptureSelection;
        Vm.Store.History.SelectionProbe = _probe;
        editor.OnCursorSelectionChanged += args =>
        {
            var hasSelection = args.Selection.StartLineNumber != args.Selection.EndLineNumber
                || args.Selection.StartColumn != args.Selection.EndColumn;
            _selectionActive.Value = hasSelection;
            Vm.Store.History.SelectionProbe = _probe;
            NotifySelectionStats();
        };
    }

    private void NotifySelectionStats()
    {
        var (start, length) = CaptureSelection(Vm.Markdown);
        Vm.UpdateSelectionStats(length > 0 && start >= 0 ? Vm.Markdown.Substring(start, length) : string.Empty);
    }

    private void OnSourcePointerUp(PointerEvent e)
    {
        if (e.Button != AwAUI.Platform.PointerButtons.Left || !e.Modifiers.HasFlag(AwAUI.Platform.KeyModifiers.Control)) return;
        var (start, length) = CaptureSelection(Vm.Markdown);
        if (start >= 0 && length == 0 && Vm.OpenLinkAt(start)) e.PreventDefault();
    }

    private void OnPanePointerDown(PointerEvent e)
    {
        if (e.Button != AwAUI.Platform.PointerButtons.Right) return;
        var position = e.Position;
        var viewport = Root?.ViewportSize.Width ?? position.X;
        Reactive.Batch(() =>
        {
            _menuX.Value = Math.Max(8f, Math.Min(position.X, viewport - 180f));
            _menuY.Value = Math.Max(8f, Math.Min(position.Y, (Root?.ViewportSize.Height ?? position.Y) - 220f));
            _menuInTable.Value = Vm.InTableAtCaret();
            var (menuStart, menuLength) = CaptureSelection(Vm.Markdown);
            _menuHasSelection.Value = menuStart >= 0 && menuLength > 0;
            _menuSub.Value = null;
            _menuVisible.Value = true;
        });
        e.StopPropagation();
        e.PreventDefault();
    }

    private void ClosePaneContextMenu()
    {
        _menuVisible.Value = false;
        _menuSub.Value = null;
    }

    private void ToggleMenuSub(string key) => _menuSub.Value = _menuSub.Peek() == key ? null : key;

    private void MenuUndo()
    {
        ClosePaneContextMenu();
        Vm.Undo();
    }

    private void MenuRedo()
    {
        ClosePaneContextMenu();
        Vm.Redo();
    }

    private async void MenuCut()
    {
        var selection = Vm.EditorSelection();
        ClosePaneContextMenu();
        if (selection.Length <= 0 || !_menuHasSelection.Peek() || Root?.Host?.Window.Clipboard is not { } clipboard) return;
        try
        {
            await clipboard.SetTextAsync(selection.Text);
            Vm.DeleteRange(selection.StartOffset, selection.Length);
        }
        catch (Exception error)
        {
            CodeWF.Toolkit.Logging.Logger.Warn($"[EditorPane] {error}", error);
        }
    }

    private async void MenuCopy()
    {
        var selection = Vm.EditorSelection();
        ClosePaneContextMenu();
        if (selection.Length <= 0 || !_menuHasSelection.Peek() || Root?.Host?.Window.Clipboard is not { } clipboard) return;
        try
        {
            await clipboard.SetTextAsync(selection.Text);
            Vm.SetStatus(Vm.T(Lang.WorkbenchView.WorkbenchCopied));
        }
        catch (Exception error)
        {
            CodeWF.Toolkit.Logging.Logger.Warn($"[EditorPane] {error}", error);
        }
    }

    private async void MenuPaste()
    {
        ClosePaneContextMenu();
        if (Root?.Host?.Window.Clipboard is not { } clipboard) return;
        try
        {
            if (await Vm.PasteSmartAsync(clipboard)) return;
            if (await clipboard.GetTextAsync() is not { } text || text.Length == 0) return;
            Vm.InsertAt(Vm.EditorSelection().StartOffset, text);
        }
        catch (Exception error)
        {
            CodeWF.Toolkit.Logging.Logger.Warn($"[EditorPane] {error}", error);
        }
    }

    private void MenuSelectAll()
    {
        ClosePaneContextMenu();
        _ = _editor?.ExecuteCommand("editor.action.selectAll");
    }

    private void RunConvert(string kind)
    {
        ClosePaneContextMenu();
        Vm.ConvertBlockAtCaret(kind);
    }

    private void MenuInsertTable()
    {
        ClosePaneContextMenu();
        Vm.InsertStarterTable();
    }

    private void RunTableAction(MarkdownTableAction action)
    {
        ClosePaneContextMenu();
        Vm.ApplyTableAction(action);
    }

    private void MenuParagraphAbove()
    {
        ClosePaneContextMenu();
        Vm.InsertParagraphAbove();
    }

    private void MenuParagraphBelow()
    {
        ClosePaneContextMenu();
        Vm.InsertParagraphBelow();
    }

    private void MenuToggleTask()
    {
        ClosePaneContextMenu();
        Vm.ToggleTaskList(Vm.EditorSelection().StartOffset);
    }

    private async void MenuCopyBlock()
    {
        var raw = Vm.BlockTextAtCaret();
        ClosePaneContextMenu();
        if (raw is null || Root?.Host?.Window.Clipboard is not { } clipboard) return;
        try
        {
            await clipboard.SetTextAsync(raw);
            Vm.SetStatus(Vm.T(Lang.WorkbenchView.WorkbenchCopied));
        }
        catch (Exception error)
        {
            CodeWF.Toolkit.Logging.Logger.Warn($"[EditorPane] {error}", error);
        }
    }

    private void MenuDeleteBlock()
    {
        ClosePaneContextMenu();
        Vm.DeleteBlockAtCaret();
    }

    private void OnDraftInput(string value)
    {
        if (Vm.Markdown == value) return;
        if (Vm.Writing.AutoPair && _editor is { IsImeComposing: false } && value.Length == Vm.Markdown.Length + 1
            && CaptureSelection(value) is var (start, length) && length == 0
            && MarkdownTyping.Pair(Vm.Markdown, value, start) is { } edit)
        {
            Vm.Markdown = edit.Text;
            Invalidate();
            Root?.RequestAfterLayout(() =>
            {
                if (Vm.Markdown == edit.Text) SelectMatch(edit.Caret, 0, false);
            });
            return;
        }
        Vm.Markdown = value;
    }

    private (int Start, int Length) CurrentSelection()
    {
        var selection = Vm.EditorSelection();
        return (selection.StartOffset, selection.Length);
    }

    private void WrapWith(string marker)
    {
        var (start, length) = CurrentSelection();
        if (length > 0) Vm.WrapSelection(start, length, marker);
    }

    private void WrapBold() => WrapWith("**");
    private void WrapItalic() => WrapWith("*");
    private void WrapStrikethrough() => WrapWith("~~");
    private void WrapInlineCode() => WrapWith("`");
    private void SelectionUnorderedList() => SelectionList("ul");
    private void SelectionOrderedList() => SelectionList("ol");
    private void SelectionTaskList() => SelectionList("task");

    private void SelectionHeading(int level)
    {
        var (start, length) = CurrentSelection();
        Vm.ToggleHeading(start, Math.Max(length, 0), level);
    }

    private void SelectionList(string kind)
    {
        var (start, _) = CurrentSelection();
        switch (kind)
        {
            case "ol": Vm.ToggleOrderedList(start); break;
            case "task": Vm.ToggleTaskList(start); break;
            default: Vm.ToggleUnorderedList(start); break;
        }
    }

    private string T(string key) => Vm.T(key);

    private void SelectionQuote()
    {
        var (start, _) = CurrentSelection();
        Vm.ToggleQuote(start);
    }

    private void SelectionLink()
    {
        var (start, length) = CurrentSelection();
        if (length > 0) Vm.WrapLink(start, length);
    }

    private void OnCursorChanged(CodeEditorCursorPositionChangedEventArgs args)
    {
        if (Vm.IsTypewriterMode && _editor?.GetPosition() is { } position)
            _editor.RevealPositionInCenter(position);
    }

    private void NavigateToHeading(int offset) => SelectMatch(offset, 0);

    private void SelectStyledText(int start, int length) =>
        Root?.RequestAfterLayout(() => SelectMatch(start, length));

    [CodeWF.Toolkit.EventBus.EventHandler]
    private void Handle(MarkdownTextChangedCommand command)
    {
        if (command.DocumentSource is { } source && source != Vm.Store.SourceId) return;
        TryRestoreSelection();
    }

    [CodeWF.Toolkit.EventBus.EventHandler]
    private void Handle(FindMatchNavigatedCommand command)
    {
        if (command.DocumentSource is { } source && source != Vm.Store.SourceId) return;
        if (_skipNavigationOnce)
        {
            _skipNavigationOnce = false;
            return;
        }
        SelectMatch(command.Start, command.Length);
    }

    [CodeWF.Toolkit.EventBus.EventHandler]
    private void Handle(RestoreCaretCommand command)
    {
        if (command.DocumentSource is { } source && source != Vm.Store.SourceId) return;
        SelectMatch(command.Offset, command.Length);
    }

    [CodeWF.Toolkit.EventBus.EventHandler]
    private void Handle(EditorSelectionQuery query)
    {
        if (query.Owner is not null && query.Owner != Vm) return;
        if (_editor?.GetSelection() is not { } selection) return;
        var source = Vm.Markdown;
        var start = SourceCoordinates.Offset(source, selection.StartLineNumber, selection.StartColumn);
        var end = SourceCoordinates.Offset(source, selection.EndLineNumber, selection.EndColumn);
        query.Result = new EditorSelectionInfo(source[start..end], start, end - start);
    }

    private void OnMatchChanged(object? sender, System.ComponentModel.PropertyChangedEventArgs e)
    {
        if (e.PropertyName == nameof(WorkbenchViewModel.CurrentMatch) && Vm.FindBarVisible)
            Root?.RequestAfterLayout(() =>
            {
                if (Vm.FindBarVisible && Vm.CurrentMatch is { } match) SelectMatch(match.Start, match.Length, false);
            });
    }

    private (int Start, int Length) CaptureSelection(string source)
    {
        if (_editor?.GetSelection() is not { } selection) return (-1, -1);
        var start = SourceCoordinates.Offset(source, selection.StartLineNumber, selection.StartColumn);
        var end = SourceCoordinates.Offset(source, selection.EndLineNumber, selection.EndColumn);
        return (start, end - start);
    }

    private void TryRestoreSelection()
    {
        if (Vm.Store.History.PeekPendingRestore() is not { } restore) return;
        if (!string.Equals(Vm.Markdown, restore.Markdown, StringComparison.Ordinal)) return;
        Vm.Store.History.TakePendingRestore();
        var target = restore;
        _skipNavigationOnce = true;
        if (Root is not null)
        {
            Root.RequestAfterLayout(() => SelectMatch(target.Start, target.Length, false));
        }
        else
        {
            SelectMatch(target.Start, target.Length, false);
        }
    }

    public void SelectMatch(int start, int length, bool focus = true)
    {
        if (_editor is null) return;
        var a = SourceCoordinates.Position(Vm.Markdown, start);
        var b = SourceCoordinates.Position(Vm.Markdown, start + length);
        var range = new TextSelection(a.Line, a.Column, b.Line, b.Column);
        _editor.SetSelection(range, "vex");
        _editor.RevealRangeInCenterIfOutsideViewport(range.Range);
        if (focus) _editor.FocusEditor();
    }
}
