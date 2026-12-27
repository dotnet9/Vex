using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using AwAUI;
using AwAUI.Mvvm;
using AwAUI.Platform;
using AwAUI.Svg;
using AwAUI.UI;
using StreamMark.AwAUI.Extensions;
using StreamMark.Mermaid;
using Vex.Core.Messaging;
using Vex.Core.Mermaid;
using Vex.Modules.Workspace.Services;
using Vex.Modules.Workspace.ViewModels;

namespace Vex.Modules.Workspace.Views.Workbench;

public sealed partial class FormatToolbar
{
    private const int TotalFormatSlots = 21;

    public WorkbenchViewModel Vm { get; set; } = null!;
    public int LanguageVersion { get; set; }
    public string Layout { get; set; } = "instant";
    public bool Pinned { get; set; } = true;
    public Ref<Element> PreviewTools { get; set; } = new();

    private readonly State<bool> _revealed = new(false);

    private string EditClass()
    {
        var revealed = _revealed.Peek();
        return Pinned ? "edit-options" : revealed ? "edit-options floating revealed-bar" : "edit-options floating hidden-bar";
    }

    private void Reveal()
    {
        if (!_revealed.Peek())
        {
            _revealed.Value = true;
            Invalidate();
        }
    }

    private void Hide()
    {
        if (_revealed.Peek())
        {
            _revealed.Value = false;
            Invalidate();
        }
    }

    private void TogglePin() => Vm.ConfigureWriting(Vm.Writing with { ToolbarPinned = !Pinned });

    private State<int>? _headingLevel;
    private ObservableStateAdapter<bool>? _canUndoAdapter;
    private ObservableStateAdapter<bool>? _canRedoAdapter;
    private State<bool>? _canUndo;
    private State<bool>? _canRedo;
    private State<bool>? _pickerVisible;
    private State<bool>? _overflowOpen;
    private State<int>? _visibleCount;
    private State<float>? _overflowLeft;
    private State<float>? _overflowTop;
    private State<string>? _activeGroup;
    private State<int>? _thumbVersion;
    private State<float>? _pickerLeft;
    private State<float>? _pickerTop;
    private State<float>? _pickerWidth;
    private readonly Ref<Element> _editOptions = new();
    private readonly Ref<Element> _toolbar = new();
    private readonly Ref<Element> _moreButton = new();
    private readonly Ref<Element> _overflowPanel = new();
    private readonly Ref<Element> _mermaidButton = new();
    private readonly Ref<Element> _dgTabs = new();
    private readonly Dictionary<string, SvgDocument?> _thumbs = new();
    private volatile int _thumbRun;
    private bool _thumbDark;
    private IDisposable? _viewportTimer;

    protected override void OnMount()
    {
        _headingLevel = new State<int>(0);
        _canUndoAdapter = ObservableStateAdapter.For(Vm, nameof(WorkbenchViewModel.CanUndo), x => x.CanUndo);
        _canUndo = _canUndoAdapter.State;
        _canRedoAdapter = ObservableStateAdapter.For(Vm, nameof(WorkbenchViewModel.CanRedo), x => x.CanRedo);
        _canRedo = _canRedoAdapter.State;
        _pickerVisible = new State<bool>(false);
        _overflowOpen = new State<bool>(false);
        _visibleCount = new State<int>(TotalFormatSlots);
        _overflowLeft = new State<float>(0);
        _overflowTop = new State<float>(0);
        _activeGroup = new State<string>(MermaidCatalog.Groups[0]);
        _thumbVersion = new State<int>(0);
        _thumbDark = Vm.ThemeService.IsDark;
        Vm.ThemeService.ThemeChanged += OnThumbThemeChanged;
        _pickerLeft = new State<float>(0);
        _pickerTop = new State<float>(0);
        _pickerWidth = new State<float>(660);
        if (Root is not null)
        {
            Root.Input.PreviewKeyDown += OnGlobalKey;
            RecomputeVisibleCount();
            ScheduleViewportPoll();
        }
        Invalidate();
    }

    protected override void OnUnmount()
    {
        if (Root is not null) Root.Input.PreviewKeyDown -= OnGlobalKey;
        _viewportTimer?.Dispose();
        _viewportTimer = null;
        Vm.ThemeService.ThemeChanged -= OnThumbThemeChanged;
        _thumbRun++;
        _headingLevel = null;
        _canUndoAdapter?.Dispose();
        _canRedoAdapter?.Dispose();
        _canUndoAdapter = null;
        _canRedoAdapter = null;
        _canUndo = null;
        _canRedo = null;
        _pickerVisible = null;
        _overflowOpen = null;
        _visibleCount = null;
        _overflowLeft = null;
        _overflowTop = null;
        _activeGroup = null;
        _thumbVersion = null;
        _pickerLeft = null;
        _pickerTop = null;
        _pickerWidth = null;
        _thumbs.Clear();
    }

    private void ScheduleViewportPoll()
    {
        _viewportTimer?.Dispose();
        _viewportTimer = Root?.Clock?.Schedule(TimeSpan.FromMilliseconds(250), PollViewport);
    }

    private void PollViewport()
    {
        if (_visibleCount is null) return;
        RecomputeVisibleCount();
        ScheduleViewportPoll();
    }

    private void RecomputeVisibleCount()
    {
        var width = Root?.ViewportSize.Width ?? 0;
        var target = width <= 0 ? TotalFormatSlots : width <= 850 ? 5 : width <= 1100 ? 8 : TotalFormatSlots;
        if (_visibleCount!.Peek() == target) return;
        Reactive.Batch(() =>
        {
            CloseOverflow(false);
            _visibleCount!.Value = target;
        });
    }

    private bool SlotVisible(int slot) => _visibleCount is null || _visibleCount.Value > slot;

    private bool HasOverflow => _visibleCount is { } count && count.Value < TotalFormatSlots;

    private static string Px(float value) => value.ToString(System.Globalization.CultureInfo.InvariantCulture);

    private void ToggleOverflow()
    {
        if (_overflowOpen!.Peek())
        {
            CloseOverflow(false);
            return;
        }
        var rect = _editOptions.Current?.BoundingRect ?? default;
        Reactive.Batch(() =>
        {
            _overflowLeft!.Value = rect.Left + 8;
            _overflowTop!.Value = rect.Bottom + 4;
            _overflowOpen.Value = true;
        });
        _moreButton.Current?.SetAttributeOverride("aria-expanded", "true");
        Root?.RequestAfterLayout(FocusOverflowFirst);
    }

    private void FocusOverflowFirst()
    {
        if (_overflowOpen is null || !_overflowOpen.Peek() || _overflowPanel.Current is not { } panel) return;
        var items = FocusItems(panel);
        if (items.Count > 0) items[0].Focus();
    }

    private void CloseOverflow(bool restoreFocus)
    {
        if (_overflowOpen is null || !_overflowOpen.Peek()) return;
        _overflowOpen.Value = false;
        _moreButton.Current?.SetAttributeOverride("aria-expanded", "false");
        if (restoreFocus) _moreButton.Current?.Focus();
    }

    private IReadOnlyList<Element> FocusItems(Element container)
    {
        if (Root is null) return [];
        return Root.FocusManager.GetTabOrder(container)
            .Where(item => !item.IsDisabled && item.BoundingRect.Width > 0)
            .ToList();
    }

    private void MoveFormatFocus(KeyEvent e, Element? container)
    {
        if (container is null || Root is null) return;
        if (e.Target == _moreButton.Current && e.Key == "ArrowDown")
        {
            e.PreventDefault();
            ToggleOverflow();
            return;
        }
        if (e.Key is not ("ArrowLeft" or "ArrowRight" or "ArrowUp" or "ArrowDown" or "Home" or "End")) return;
        var items = FocusItems(container);
        var focus = Root.FocusManager.FocusedElement;
        var index = -1;
        for (var i = 0; i < items.Count; i++)
        {
            if (items[i] == focus) index = i;
        }
        if (index < 0) return;
        e.PreventDefault();
        var next = e.Key switch
        {
            "Home" => 0,
            "End" => items.Count - 1,
            "ArrowLeft" or "ArrowUp" => (index + items.Count - 1) % items.Count,
            _ => (index + 1) % items.Count,
        };
        items[next].Focus();
    }

    private void OnGlobalKey(KeyEvent e)
    {
        if (e.Key != "Escape" || Root is null || DialogScope.Active(Root)) return;
        if (_overflowOpen!.Peek())
        {
            e.PreventDefault();
            e.StopPropagation();
            CloseOverflow(true);
            return;
        }
        if (_pickerVisible!.Peek())
        {
            e.PreventDefault();
            e.StopPropagation();
            CancelMermaidPicker();
        }
    }

    private (int Slot, string Label)[] OverflowRows() => new[]
    {
        (0, T(Lang.FormatToolbar.Undo)),
        (1, T(Lang.FormatToolbar.Redo)),
        (2, T(Lang.EditorPane.Bold)),
        (3, T(Lang.EditorPane.Italic)),
        (4, T(Lang.EditorPane.Strikethrough)),
        (5, T(Lang.FormatToolbar.Highlight)),
        (6, T(Lang.EditorPane.InlineCode)),
        (7, T(Lang.EditorPane.Quote)),
        (8, T(Lang.EditorPane.UnorderedList)),
        (9, T(Lang.EditorPane.OrderedList)),
        (10, T(Lang.EditorPane.TaskList)),
        (11, T(Lang.EditorPane.Link)),
        (12, T(Lang.FormatToolbar.Image)),
        (13, T(Lang.FormatToolbar.Table)),
        (14, T(Lang.FormatToolbar.CodeBlock)),
        (15, T(Lang.FormatToolbar.MathBlock)),
        (16, T(Lang.FormatToolbar.MenuMermaid)),
        (17, T(Lang.FormatToolbar.HorizontalRule)),
        (18, T(Lang.FormatToolbar.Footnote)),
        (19, T(Lang.FormatToolbar.Superscript)),
        (20, T(Lang.FormatToolbar.Subscript)),
    };

    private void RunSlot(int slot)
    {
        CloseOverflow(false);
        switch (slot)
        {
            case 0: Vm.Undo(); break;
            case 1: Vm.Redo(); break;
            case 2: WrapBold(); break;
            case 3: WrapItalic(); break;
            case 4: WrapStrike(); break;
            case 5: WrapHighlight(); break;
            case 6: WrapCode(); break;
            case 7: QuoteLine(); break;
            case 8: ListLine(); break;
            case 9: OrderedListLine(); break;
            case 10: TaskLine(); break;
            case 11: InsertLink(); break;
            case 12: InsertImageFromPicker(); break;
            case 13: InsertTable(); break;
            case 14: InsertCodeBlock(); break;
            case 15: InsertMath(); break;
            case 16: OpenMermaidPicker(); break;
            case 17: InsertRule(); break;
            case 18: InsertFootnote(); break;
            case 19: WrapSuperscript(); break;
            case 20: WrapSubscript(); break;
        }
    }

    public IReadOnlyList<(string Group, string Label)> TabItems() => MermaidCatalog.Groups
        .Select((group, index) => (group, T(GroupLabelKey(index))))
        .ToList();

    private static string GroupLabelKey(int index) => MermaidLabels.GroupKey(index);

    private static string ItemLabelKey(string key) => MermaidLabels.ItemKey(key);

    private IReadOnlyList<MermaidDiagramItem> ActiveGroupItems() => MermaidCatalog.Items
        .Where(item => item.Group == _activeGroup!.Value)
        .ToList();

    private void SelectGroup(string group) => _activeGroup!.Value = group;

    private SvgDocument? Thumb(string key) => _thumbs.TryGetValue(key, out var document) ? document : null;

    private void OnThumbThemeChanged()
    {
        if (_thumbVersion is null || _thumbDark == Vm.ThemeService.IsDark) return;
        _thumbDark = Vm.ThemeService.IsDark;
        var run = ++_thumbRun;
        _thumbs.Clear();
        if (_pickerVisible?.Peek() != true) return;
        _thumbVersion.Value++;
        StartThumbs(run);
    }

    private DiagramRenderContext ThumbContext() => new(
        IsDark: _thumbDark,
        Foreground: default,
        Background: _thumbDark ? Color.FromRgb(35, 35, 36) : Color.FromRgb(240, 240, 241),
        Accent: default,
        FontFamily: null,
        FontSize: 0);

    private void StartThumbs(int run)
    {
        if (Root is null) return;
        var context = ThumbContext();
        var group = _activeGroup?.Peek();
        var pending = MermaidCatalog.Items.Where(item => !_thumbs.ContainsKey(item.Key))
            .OrderByDescending(item => item.Group == group).ToList();
        if (pending.Count > 0) Task.Run(() => RenderThumbs(run, context, pending));
    }

    private void RenderThumbs(int run, DiagramRenderContext context, IReadOnlyList<MermaidDiagramItem> items)
    {
        foreach (var item in items)
        {
            if (run != _thumbRun) return;
            SvgDocument? document = null;
            try
            {
                if (VexMermaidDiagramRenderer.Shared.Render(MermaidCatalog.LocalizedSource(item), context, CancellationToken.None) is { } result)
                {
                    using (result)
                    {
                        if (VexMermaidDiagramRenderer.ExtractSvg(result) is { } svg)
                        {
                            document = SvgDocument.Parse(svg, VexSvgDiagramResult.SharedParseOptions.Value);
                        }
                    }
                }
            }
            catch (Exception error)
            {
                CodeWF.Toolkit.Logging.Logger.Warn($"[FormatToolbar] {error}", error);
            }
            var captured = document;
            Root?.Host?.Dispatcher?.Post(() =>
            {
                if (run != _thumbRun || _thumbVersion is null || _thumbs.ContainsKey(item.Key)) return;
                _thumbs[item.Key] = captured;
                if (item.Group == _activeGroup?.Peek()) _thumbVersion.Value++;
            });
        }
    }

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

    private void InsertLink() => InsertSnippet($"[{T(Lang.McpContractTools.SnippetLink)}](https://example.com)");

    private void InsertImageFromPicker()
    {
        if (Root?.Host?.Platform.Files is not { } storage) return;
        _ = InsertImageFromPickerAsync(storage);
    }

    private async Task InsertImageFromPickerAsync(AwAUI.Platform.StorageProvider storage)
    {
        try
        {
            var file = await storage.OpenFileAsync(new FilePickerOptions
            {
                Title = T(Lang.FormatToolbar.Image),
                FileTypes = { new FilePickerFileType(T(Lang.FormatToolbar.ImageFileTypes))
                    { Patterns = { "*.png", "*.jpg", "*.jpeg", "*.gif", "*.webp" } } }
            });
            if (file is null) return;
            var reference = await Vm.SaveImageReferenceAsync(file.Path);
            var label = Path.GetFileNameWithoutExtension(file.Path).Replace("[", string.Empty).Replace("]", string.Empty);
            InsertSnippet($"![{label}]({reference})");
        }
        catch (Exception error)
        {
            CodeWF.Toolkit.Logging.Logger.Warn($"[InsertImage] {error}", error);
            Vm.SetStatus(T(Lang.WorkbenchView.ErrorMessageCannotOpenFile));
        }
    }

    private void InsertImageSnippet() => InsertSnippet($"![{T(Lang.FormatToolbar.SnippetImage)}](image.png)");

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

    private void InsertCodeBlock() => InsertSnippet($"\n```\n{T(Lang.McpContractTools.SnippetCode)}\n```\n");

    private void InsertMath() => InsertSnippet("\n$$\nx^2 + y^2 = z^2\n$$\n");

    private void OpenMermaidPicker()
    {
        if (_pickerVisible!.Peek()) return;
        var run = ++_thumbRun;
        var rect = _mermaidButton.Current?.BoundingRect ?? default;
        var viewportWidth = Root?.ViewportSize.Width ?? 0;
        if (viewportWidth <= 0) viewportWidth = Math.Max(684, rect.Right + 684);
        var width = Math.Min(660f, viewportWidth - 24f);
        var left = Math.Max(8f, Math.Min(rect.Left, viewportWidth - width - 12f));
        Reactive.Batch(() =>
        {
            _activeGroup!.Value = MermaidCatalog.Groups[0];
            _pickerLeft!.Value = left;
            _pickerTop!.Value = rect.Bottom + 8;
            _pickerWidth!.Value = width;
            _pickerVisible.Value = true;
        });
        StartThumbs(run);
        Root?.RequestAfterLayout(FocusFirstTab);
    }

    private void FocusFirstTab()
    {
        if (_pickerVisible is null || !_pickerVisible.Peek() || _dgTabs.Current is not { } tabs) return;
        var items = FocusItems(tabs);
        if (items.Count > 0) items[0].Focus();
    }

    private void CancelMermaidPicker() => _pickerVisible!.Value = false;

    private void InsertDiagram(string key)
    {
        _pickerVisible!.Value = false;
        var selection = QuerySelection();
        Vm.InsertAt(selection.StartOffset, MermaidCatalog.Snippet(key));
    }

    private void InsertRule() => InsertSnippet("\n\n---\n\n");

    private void InsertFootnote() => InsertSnippet($"[^1]\n\n[^1]: {T(Lang.McpContractTools.SnippetFootnote)}\n");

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
        T(Lang.FormatToolbar.BandHeadingBody),
        T(Lang.EditorPane.Heading1),
        T(Lang.EditorPane.Heading2),
        T(Lang.FormatToolbar.Heading3),
        T(Lang.FormatToolbar.Heading4),
        T(Lang.FormatToolbar.Heading5),
        T(Lang.FormatToolbar.Heading6),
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
