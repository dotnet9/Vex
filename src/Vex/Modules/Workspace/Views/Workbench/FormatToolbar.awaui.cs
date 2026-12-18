using System;
using System.Collections.Generic;
using System.Linq;
using AwAUI.Mvvm;
using AwAUI.UI;
using Vex.Core.Messaging;
using Vex.Core.Mermaid;
using Vex.Modules.Workspace.Services;
using Vex.Modules.Workspace.ViewModels;

namespace Vex.Modules.Workspace.Views.Workbench;

public sealed partial class FormatToolbar
{
    public WorkbenchViewModel Vm { get; set; } = null!;
    public int LanguageVersion { get; set; }
    public string Layout { get; set; } = "instant";
    public bool Pinned { get; set; } = true;
    public Ref<Element> PreviewTools { get; set; } = new();

    private void TogglePin() => Vm.ConfigureWriting(Vm.Writing with { ToolbarPinned = !Pinned });

    private State<int>? _headingLevel;
    private ObservableStateAdapter<bool>? _canUndoAdapter;
    private ObservableStateAdapter<bool>? _canRedoAdapter;
    private State<bool>? _canUndo;
    private State<bool>? _canRedo;
    private State<bool>? _pickerVisible;

    protected override void OnMount()
    {
        _headingLevel = new State<int>(0);
        _canUndoAdapter = ObservableStateAdapter.For(Vm, nameof(WorkbenchViewModel.CanUndo), x => x.CanUndo);
        _canUndo = _canUndoAdapter.State;
        _canRedoAdapter = ObservableStateAdapter.For(Vm, nameof(WorkbenchViewModel.CanRedo), x => x.CanRedo);
        _canRedo = _canRedoAdapter.State;
        _pickerVisible = new State<bool>(false);
        Invalidate();
    }

    protected override void OnUnmount()
    {
        _headingLevel = null;
        _canUndoAdapter?.Dispose();
        _canRedoAdapter?.Dispose();
        _canUndoAdapter = null;
        _canRedoAdapter = null;
        _canUndo = null;
        _canRedo = null;
        _pickerVisible = null;
    }

    public IReadOnlyList<(string Group, IReadOnlyList<MermaidDiagramItem> Items)> PickerGroups =>
        MermaidCatalog.Groups
            .Select(group => (group, (IReadOnlyList<MermaidDiagramItem>)MermaidCatalog.Items
                .Where(item => item.Group == group)
                .ToList()))
            .ToList();

    private void WrapBold() => EmitWrap("**");

    private void WrapSuperscript() => EmitWrap("^");

    private void WrapSubscript() => EmitWrap("~");

    private void WrapItalic() => EmitWrap("*");

    private void WrapStrike() => EmitWrap("~~");

    private void WrapHighlight() => EmitWrap("==");

    private void WrapCode() => EmitWrap("`");

    private void QuoteLine() => QuoteAtSelection();

    private void ListLine() => Vm.ToggleUnorderedList(QuerySelection().StartOffset);

    private void OrderedListLine() => Vm.ToggleOrderedList(QuerySelection().StartOffset);

    private void TaskLine() => Vm.ToggleTaskList(QuerySelection().StartOffset);

    private void InsertLink() => InsertSnippet($"[{T(VexL.SnippetLink)}](https://example.com)");

    private void InsertImageSnippet() => InsertSnippet($"![{T(VexL.SnippetImage)}](image.png)");

    private readonly State<EditorSelectionInfo?> _tableSelection = new((EditorSelectionInfo?)null);
    private readonly State<string> _rows = new("3");
    private readonly State<string> _columns = new("3");

    private void InsertTable()
    {
        var selection = QuerySelection();
        Reactive.Batch(() =>
        {
            _rows.Value = "3";
            _columns.Value = "3";
            _tableSelection.Value = selection;
        });
    }

    private void CloseTable() => _tableSelection.Value = null;

    private void ConfirmTable()
    {
        if (_tableSelection.Peek() is { } selection && TableDimensions.Parse(_rows.Peek(), _columns.Peek()) is { } size
            && Vm.InsertTable(selection, size)) CloseTable();
    }

    private void InsertCodeBlock() => InsertSnippet($"\n```\n{T(VexL.SnippetCode)}\n```\n");

    private void InsertMath() => InsertSnippet("\n$$\nx^2 + y^2 = z^2\n$$\n");

    private void OpenMermaidPicker() => _pickerVisible!.Value = true;

    private void CancelMermaidPicker() => _pickerVisible!.Value = false;

    private void InsertDiagram(string key)
    {
        _pickerVisible!.Value = false;
        var selection = QuerySelection();
        Vm.InsertAt(selection.StartOffset, MermaidCatalog.Snippet(key));
    }

    private void InsertRule() => InsertSnippet("\n\n---\n\n");

    private void InsertFootnote() => InsertSnippet($"[^1]\n\n[^1]: {T(VexL.SnippetFootnote)}\n");

    private void InsertSnippet(string snippet)
    {
        var selection = QuerySelection();
        Vm.InsertAt(selection.StartOffset, snippet);
    }

    private void EmitWrap(string marker)
    {
        var selection = QuerySelection();
        Vm.WrapSelection(selection.StartOffset, selection.Length, marker);
    }

    private void QuoteAtSelection()
    {
        var selection = QuerySelection();
        Vm.ToggleQuote(selection.StartOffset);
    }

    private string[] HeadingItems() => new[]
    {
        T(VexL.BandHeadingBody),
        T(VexL.Heading1),
        T(VexL.Heading2),
        T(VexL.Heading3),
        T(VexL.Heading4),
        T(VexL.Heading5),
        T(VexL.Heading6),
    };

    private void OnHeadingLevelChanged(int level)
    {
        var selection = QuerySelection();
        Vm.ToggleHeading(selection.StartOffset, selection.Length, level);
        _headingLevel!.Value = 0;
    }

    private EditorSelectionInfo QuerySelection() => Vm.EditorSelection();

    private string T(string key) => Vm.T(key);
}
