using System;
using AwA.Arc;
using AwA.Arc.Editor;
using AwAUI.Mvvm;
using CodeWF.Toolkit.EventBus;
using Vex.Core.Messaging;
using Vex.Modules.Workspace.Services;
using Vex.Modules.Workspace.ViewModels;

namespace Vex.Modules.Workspace.Views.Workbench;

public sealed partial class EditorPane
{
    public WorkbenchViewModel Vm { get; set; } = null!;
    private ObservableStateAdapter<string>? _draft;
    private ObservableStateAdapter<int>? _prefs;
    private ObservableStateAdapter<int>? _focus;
    private CodeEditor? _editor;
    private string[] _fonts = [];
    private int _version = -1;

    protected override void OnMount()
    {
        EventBus.Default.Subscribe(this);
        Vm.OutlineNavigated += NavigateToHeading;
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
        Vm.PropertyChanged -= OnMatchChanged;
        _draft?.Dispose();
        _prefs?.Dispose();
        _focus?.Dispose();
        _editor = null;
    }

    private string PaneClass()
    {
        _ = _focus?.State.Value;
        return Vm.IsTypewriterMode ? "editor-pane typewriter" : "editor-pane";
    }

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

    private void OnReady(CodeEditor editor) => _editor = editor;

    private void OnDraftInput(string value)
    {
        if (Vm.Markdown != value) Vm.Markdown = value;
    }

    private void OnCursorChanged(CodeEditorCursorPositionChangedEventArgs args)
    {
        if (Vm.IsTypewriterMode && _editor?.GetPosition() is { } position)
            _editor.RevealPositionInCenter(position);
    }

    private void NavigateToHeading(int offset) => SelectMatch(offset, 0);

    [CodeWF.Toolkit.EventBus.EventHandler]
    private void Handle(FindMatchNavigatedCommand command) => SelectMatch(command.Start, command.Length);

    [CodeWF.Toolkit.EventBus.EventHandler]
    private void Handle(EditorSelectionQuery query)
    {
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
