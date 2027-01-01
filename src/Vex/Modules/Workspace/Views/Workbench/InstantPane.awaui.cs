using System;
using System.Collections.Generic;
using System.ComponentModel;
using System.IO;
using System.Linq;
using AwAUI;
using AwA.Arc;
using StreamMark.AwAUI;
using StreamMark.AwAUI.Extensions;
using System.Threading.Tasks;
using AwAUI.Mvvm;
using AwAUI.UI;
using Vex.Core.FrontMatter;
using Vex.Modules.Workspace.ViewModels;
using Vex.Modules.Workspace.Services;
using StreamMark.AwAUI.Rendering;
using StreamMark.Mermaid;
using CodeWF.Toolkit.EventBus;
using Vex.Core.Messaging;

namespace Vex.Modules.Workspace.Views.Workbench;

public sealed partial class InstantPane
{
    private PointerEvent? _press;
    private readonly List<MarkdownView> _blockViews = new();
    private AwAUI.Css.Cascade.CascadeStyleSheet? _typographySheet;
    public WorkbenchViewModel Vm { get; set; } = null!;

    public bool Reader { get; set; }
    public Action<MarkdownView>? ReaderReady { get; set; }
    public int LanguageVersion { get; set; }
    private readonly State<DocumentTable?> _table = new((DocumentTable?)null);

    private string BodyStyle()
    {
        var theme = Vm.TypographyService.Find(Vm.TypographyKey);
        var accent = Vm.ThemeService.IsDark ? theme?.DarkColor : theme?.LightColor;
        var decoration = Vm.TypographyService.Decoration(Vm.TypographyKey, Vm.ThemeService.IsDark);
        return FormattableString.Invariant($"font-size:{_size.Value}px;line-height:{_leading.Value}px;--type-decoration:{decoration};--typography-accent:{accent};");
    }
    private DocumentMarkdownPipeline Pipeline { get; } = new(instant: true);
    private readonly Ref<Element> _scroll = new();
    private ScrollController? _scrollController;
    private readonly State<double> _size = new(16);
    private readonly State<double> _leading = new(30);
    private readonly State<bool> _frontMatterExpanded = new(false);

    private void ToggleFrontMatter() => _frontMatterExpanded.Value = !_frontMatterExpanded.Value;

    private string? CoverSource(string cover)
    {
        if (string.IsNullOrWhiteSpace(cover)) return null;
        var candidate = cover.Trim().Trim('"', '\'');
        if (Uri.TryCreate(candidate, UriKind.Absolute, out var uri)
            && (uri.Scheme is "http" or "https" || uri.IsFile))
        {
            return uri.IsFile ? uri.LocalPath : candidate;
        }
        if (Vm.FilePath is not { } documentPath) return null;
        var directory = Path.GetDirectoryName(documentPath);
        if (string.IsNullOrEmpty(directory)) return null;
        var full = Path.Combine(directory, candidate);
        return File.Exists(full) ? full : null;
    }

    private string ChipClass(string kind) => "fm-chip fm-chip-" + kind;

    private string FrontMatterMoreLabel(int count)
    {
        var template = T(_frontMatterExpanded.Value ? Lang.InstantPane.FrontMatterLess : Lang.InstantPane.FrontMatterMore);
        return template + " (" + count.ToString(System.Globalization.CultureInfo.CurrentCulture) + ")";
    }

    private readonly State<int> _activeIndex = new(-1);
    private readonly State<string> _draft = new(string.Empty);
    private InstantEditSession? _edit;
    private bool _typing;
    private Point _pressPoint;
    private Rect _pressBlockRect;
    private bool _pressValid;
    private IReadOnlyList<InstantBlock> _blocks = Array.Empty<InstantBlock>();
    private int _blocksVersion = -1;
    private static readonly IReadOnlyDictionary<int, IReadOnlyList<InstantHitSegment>> EmptyFindSegments =
        new Dictionary<int, IReadOnlyList<InstantHitSegment>>();
    private readonly State<IReadOnlyDictionary<int, IReadOnlyList<InstantHitSegment>>> _findSegments = new(EmptyFindSegments);
    private readonly State<long> _currentHit = new(-1);

    protected override void OnMount()
    {
        ReaderSelectionCopyQuery = () => CopySelectionText();
        Root!.Input.PreviewKeyDown += OnReaderKeyDown;
        ReaderSelectionSelectAll = () =>
        {
            if (Reader) SelectAllReader();
        };
        ReaderSelectionClear = ClearReaderSelection;
        ApplyTypography();
        ApplyTypographyStylesheet();
        Pipeline.OnDiagramSourceEdit = OnDiagramSourceEdit;
        Pipeline.Configure(Vm.Writing.Markdown);
        Pipeline.Update(Vm.FilePath);
        Vm.PropertyChanged += OnVmPropertyChanged;
        Vm.ThemeService.ThemeChanged += RefreshTypography;
        Vm.OutlineNavigated += ScrollToHeading;
        Vm.InlineStyleApplied += SelectStyledText;
        Vm.RemoteImagesRefreshRequested += OnRemoteImagesRefresh;
        EventBus.Default.Subscribe(this);
        Root?.RequestAfterLayout(HookOutlineSync);
        RefreshFindHighlights();
        Invalidate();
    }

    private void HookOutlineSync()
    {
        if (_scrollController is not null) return;
        if (_scroll.Current?.GetScrollContainer() is not { } controller) return;
        _scrollController = controller;
        controller.Scrolled += OnOutlineScroll;
    }

    private void OnOutlineScroll(ScrollEvent _) => SyncOutlineFromScroll();

    private void SyncOutlineFromScroll()
    {
        if (_scroll.Current is not { } scroll || _geometryPending) return;
        var blocks = Blocks();
        if (blocks.Count == 0 || scroll.Children.Count < blocks.Count) return;
        var top = scroll.GetBoundingClientRect().Top;
        var target = -1;
        for (var i = 0; i < blocks.Count; i++)
        {
            var rect = scroll.Children[i].GetBoundingClientRect();
            if (rect.Bottom <= top) continue;
            target = i;
            break;
        }
        if (target < 0) target = blocks.Count - 1;
        var start = blocks[target].Start;
        for (var i = target; i >= 0; i--)
        {
            if (blocks[i].Kind != "heading") continue;
            start = blocks[i].Start;
            break;
        }
        Vm.UpdateOutlineFollow(start);
        Vm.RecordReadingPosition(start);
    }

    protected override void OnUnmount()
    {
        Root!.Input.PreviewKeyDown -= OnReaderKeyDown;
        CancelFlyoutTimers();
        ReaderSelectionCopyQuery = null;
        ReaderSelectionSelectAll = null;
        ReaderSelectionClear = null;
        ClearReaderSelection();
        foreach (var view in _blockViews)
        {
            view.ImageClicked -= OnBlockImageClicked;
            view.TaskToggleRequested -= OnTaskToggle;
        }
        _blockViews.Clear();
        if (_typographySheet is not null && Root?.Pipeline is RenderPipeline pipeline)
        {
            pipeline.RemoveStyleSheet(_typographySheet);
            _typographySheet = null;
        }
        if (_scrollController is not null)
        {
            _scrollController.Scrolled -= OnOutlineScroll;
            _scrollController = null;
        }
        Vm.PropertyChanged -= OnVmPropertyChanged;
        Vm.ThemeService.ThemeChanged -= RefreshTypography;
        Vm.OutlineNavigated -= ScrollToHeading;
        Vm.InlineStyleApplied -= SelectStyledText;
        Vm.RemoteImagesRefreshRequested -= OnRemoteImagesRefresh;
        Pipeline.Dispose();
        EventBus.Default.Unsubscribe(this);
    }

    private void PreviewTable(DocumentTable table) => _table.Value = table;

    private readonly State<Vex.Modules.Workspace.ViewModels.InstantBlock?> _blockMenu = new((Vex.Modules.Workspace.ViewModels.InstantBlock?)null);
    private readonly State<BlockPreviewRequest?> _blockPreview = new((BlockPreviewRequest?)null);
    private readonly State<BlockMediaEditRequest?> _mediaEdit = new((BlockMediaEditRequest?)null);
    private readonly State<float> _blockMenuX = new(0f);
    private readonly State<float> _blockMenuY = new(0f);
    private State<string?>? _blockFlyoutState;
    private State<string?> _blockFlyout => _blockFlyoutState ??= new State<string?>(() => (string?)null);
    private readonly State<string> _flyoutPosition = new(string.Empty);
    private Ref<Element>? _flyoutPopupReference;
    private Ref<Element> _flyoutPopup => _flyoutPopupReference ??= new();
    private readonly Dictionary<string, Ref<Element>> _flyoutRows = new();
    private Ref<Element> FlyoutRow(string page) => _flyoutRows.TryGetValue(page, out var reference) ? reference : _flyoutRows[page] = new();
    private Ref<Element> CopyasRow => FlyoutRow("copyas");
    private Ref<Element> ConvertRow => FlyoutRow("convert");
    private Ref<Element> InsertRow => FlyoutRow("insert");
    private System.Threading.Timer? _flyoutOpenTimer;
    private System.Threading.Timer? _flyoutCloseTimer;
    private string? _flyoutPending;
    private Ref<Element>? _popupReference;
    private Ref<Element> _blockPopup => _popupReference ??= new();
    private float _blockAnchorY;

    private readonly State<int> _dropIndex = new(-1);
    private readonly State<bool> _dragVisible = new(false);
    private bool _blockDragPending;
    private bool _blockDragActive;
    private bool _suppressClick;
    private long _dragPointerId;
    private int _dragFromIndex = -1;
    private float _dragStartX;
    private float _dragStartY;
    private Element? _dragHandle;

    private void BeginBlockDrag(PointerEvent e, InstantBlock block)
    {
        if (e.Button != AwAUI.Platform.PointerButtons.Left || Reader || _activeIndex.Peek() >= 0) return;
        _blockDragPending = true;
        _dragPointerId = e.PointerId;
        _dragFromIndex = block.Index;
        _dragStartX = e.Position.X;
        _dragStartY = e.Position.Y;
        _dragHandle = e.CurrentTarget ?? e.Target;
        _dragHandle?.SetPointerCapture(e.PointerId);
    }

    private void OnBlockDragMove(PointerEvent e)
    {
        if (_dragFromIndex < 0 || e.PointerId != _dragPointerId) return;
        if (_blockDragPending)
        {
            var dx = MathF.Abs(e.Position.X - _dragStartX);
            var dy = MathF.Abs(e.Position.Y - _dragStartY);
            if (dx <= 3f && dy <= 3f) return;
            _blockDragPending = false;
            _blockDragActive = true;
            _dragVisible.Value = true;
            _dragHandle?.Focus();
        }
        if (!_blockDragActive) return;
        var slot = ComputeDropSlot(e.Position.Y);
        if (_dropIndex.Peek() != slot) _dropIndex.Value = slot;
    }

    private void OnBlockDragUp(PointerEvent e)
    {
        if (_dragFromIndex < 0 || e.PointerId != _dragPointerId) return;
        _dragHandle?.ReleasePointerCapture(e.PointerId);
        _dragHandle = null;
        var active = _blockDragActive;
        _blockDragPending = false;
        _blockDragActive = false;
        var from = _dragFromIndex;
        _dragFromIndex = -1;
        var slot = _dropIndex.Peek();
        if (active)
        {
            _suppressClick = true;
            _dropIndex.Value = -1;
            _dragVisible.Value = false;
        }
        if (!active || slot < 0) return;
        var to = slot > from ? slot - 1 : slot;
        if (to != from) Vm.MoveInstantBlock(from, to);
    }

    private void OnDragKeyDown(KeyEvent e)
    {
        if (e.Key != "Escape" || (!_blockDragActive && !_blockDragPending)) return;
        e.PreventDefault();
        e.StopPropagation();
        CancelBlockDrag();
    }

    private void CancelBlockDrag()
    {
        _dragHandle?.ReleasePointerCapture(_dragPointerId);
        _dragHandle = null;
        _blockDragPending = false;
        _blockDragActive = false;
        _dragFromIndex = -1;
        Reactive.Batch(() =>
        {
            _dropIndex.Value = -1;
            _dragVisible.Value = false;
        });
    }

    private bool _geometryPending;

    private void MarkGeometryPending()
    {
        _geometryPending = true;
        Root?.RequestAfterLayout(() => _geometryPending = false);
    }

    private void SweepStalePresses()
    {
        foreach (var view in _blockViews)
        {
            Vex.Services.MarkdownSelectionInterop.EndStalePress(view, _press);
        }
    }

    private int ComputeDropSlot(float y)
    {
        if (_geometryPending) return -1;
        if (_scroll.Current is not { } scroll) return -1;
        var blocks = Blocks();
        if (blocks.Count == 0 || scroll.Children.Count < blocks.Count) return -1;
        var slot = blocks.Count;
        for (var i = 0; i < blocks.Count; i++)
        {
            var rect = scroll.Children[i].GetBoundingClientRect();
            if (y < rect.Y + rect.Height / 2f)
            {
                slot = i;
                break;
            }
        }
        if (slot == 0 && HasFrontMatterBlock()) return -1;
        if (slot == _dragFromIndex || slot == _dragFromIndex + 1) return -1;
        return slot;
    }

    private bool HasFrontMatterBlock() => Blocks() is { Count: > 0 } blocks && IsFrontMatterBlock(blocks[0]);

    private string DropClass(string css, int index)
    {
        var drop = _dropIndex.Value;
        if (drop < 0) return css;
        var count = Blocks().Count;
        if (drop == index) return css + " drop-before";
        if (drop == count && index == count - 1) return css + " drop-after";
        return css;
    }

    private void OnBlockPointerDown(PointerEvent e, Vex.Modules.Workspace.ViewModels.InstantBlock block)
    {
        if (e.Button == AwAUI.Platform.PointerButtons.Left)
        {
            _pressPoint = e.Position;
            _pressBlockRect = (e.CurrentTarget ?? e.Target)?.GetBoundingClientRect() ?? default;
            _pressValid = true;
            return;
        }
        if (Reader || e.Button != AwAUI.Platform.PointerButtons.Right) return;
        e.PreventDefault();
        e.StopPropagation();
        var width = Root?.ViewportSize.Width ?? e.Position.X + 262;
        var height = Root?.ViewportSize.Height ?? e.Position.Y + 392;
        Reactive.Batch(() =>
        {
            _blockMenuX.Value = Math.Clamp(e.Position.X, 8, Math.Max(8, width - 262));
            _blockAnchorY = e.Position.Y;
            _blockMenuY.Value = Math.Clamp(e.Position.Y, 8, Math.Max(8, height - 254));
            CancelFlyoutTimers();
            _blockFlyout.Value = null;
            _blockMenu.Value = block;
        });
        Root?.RequestAfterLayout(PlaceBlockPopup);
    }

    private void ChangeBlockPage(string page)
    {
        if (page.Length == 0) CloseBlockFlyout();
        else OpenBlockFlyout(page);
    }

    private void OpenBlockFlyout(string page)
    {
        CancelFlyoutTimers();
        if (_blockFlyout.Peek() == page) return;
        Reactive.Batch(() =>
        {
            _flyoutPosition.Value = string.Empty;
            _blockFlyout.Value = page;
        });
        Root?.RequestAfterLayout(() =>
        {
            if (Root is null || _blockFlyout.Peek() != page || _flyoutPopup.Current is not { } panel || _blockPopup.Current is not { } menu) return;
            var viewport = Root.ViewportSize;
            var menuRect = menu.GetBoundingClientRect();
            var rowRect = FlyoutRow(page).Current?.GetBoundingClientRect() ?? menuRect;
            var panelRect = panel.GetBoundingClientRect();
            var left = menuRect.Right + 4;
            if (left + panelRect.Width > viewport.Width - 8) left = menuRect.Left - panelRect.Width - 4;
            left = Math.Clamp(left, 8, Math.Max(8, viewport.Width - panelRect.Width - 8));
            var top = Math.Clamp(rowRect.Y, 8, Math.Max(8, viewport.Height - panelRect.Height - 8));
            _flyoutPosition.Value = FormattableString.Invariant($"left:{left.ToString(System.Globalization.CultureInfo.InvariantCulture)}px;top:{top.ToString(System.Globalization.CultureInfo.InvariantCulture)}px;");
        });
    }

    private void ScheduleBlockFlyout(string page)
    {
        CancelFlyoutTimers();
        _flyoutPending = page;
        var pending = page;
        var dispatcher = Root?.Host?.Dispatcher;
        _flyoutOpenTimer = new System.Threading.Timer(_ => dispatcher?.Post(() =>
        {
            if (pending == _flyoutPending && _blockMenu.Peek() is not null) OpenBlockFlyout(pending);
        }), null, 120, System.Threading.Timeout.Infinite);
    }

    private void ScheduleFlyoutClose()
    {
        CancelFlyoutTimers();
        var dispatcher = Root?.Host?.Dispatcher;
        _flyoutCloseTimer = new System.Threading.Timer(_ => dispatcher?.Post(CloseBlockFlyout), null, 180, System.Threading.Timeout.Infinite);
    }

    private void CancelFlyoutClose()
    {
        _flyoutCloseTimer?.Dispose();
        _flyoutCloseTimer = null;
    }

    private void CancelFlyoutTimers()
    {
        _flyoutPending = null;
        CancelFlyoutClose();
        _flyoutOpenTimer?.Dispose();
        _flyoutOpenTimer = null;
    }

    private void CloseBlockFlyout()
    {
        CancelFlyoutTimers();
        if (_blockFlyout.Peek() is not null)
        {
            _blockFlyout.Value = null;
            _flyoutPosition.Value = string.Empty;
        }
    }

    private void PlaceBlockPopup()
    {
        if (Root is null || _blockMenu.Peek() is null || _blockPopup.Current is not { } popup) return;
        var actual = popup.GetBoundingClientRect();
        _blockMenuY.Value = Math.Clamp(_blockAnchorY, 8, Math.Max(8, Root.ViewportSize.Height - actual.Height - 8));
    }

    private void CloseBlockMenu() => _blockMenu.Value = null;

    private void ReplaceBlockRange(Vex.Modules.Workspace.ViewModels.InstantBlock block, string replacement)
    {
        var current = Vm.Markdown;
        if (block.Start < 0 || block.End > current.Length || block.Start >= block.End) return;
        Vm.Markdown = current[..block.Start] + replacement + current[block.End..];
    }

    private void ApplyTableAction(Vex.Modules.Workspace.ViewModels.InstantBlock block, int row, int column, TableAction action)
    {
        var gridBlock = Blocks().FirstOrDefault(candidate => candidate.Index == block.Index);
        if (gridBlock?.Table is not { } source) return;
        var mutation = DocumentTableOperations.Apply(source, action, row, column);
        if (mutation is null) return;
        var serialized = DocumentTableOperations.Serialize(source with
        {
            Rows = mutation.Rows,
            ColumnStyles = mutation.ColumnStyles,
            ColumnDashes = mutation.ColumnDashes,
        });
        ReplaceBlockRange(gridBlock, serialized);
    }

    private void ResizeTableColumn(Vex.Modules.Workspace.ViewModels.InstantBlock block, int column, int dashes)
    {
        var gridBlock = Blocks().FirstOrDefault(candidate => candidate.Index == block.Index);
        if (gridBlock is null) return;
        Vm.ResizeBlockTableColumn(gridBlock, column, dashes);
    }

    private void ConvertBlock(Vex.Modules.Workspace.ViewModels.InstantBlock block, string kind)
    {
        CloseBlockMenu();
        var fresh = Blocks().FirstOrDefault(candidate => candidate.Index == block.Index);
        if (fresh is null) return;
        ReplaceBlockRange(fresh, ConvertBlockRaw(fresh, kind));
    }

    private static string ConvertBlockRaw(Vex.Modules.Workspace.ViewModels.InstantBlock block, string kind)
    {
        var lines = block.Raw.Replace("\r\n", "\n").Split('\n');
        var content = lines.Select(line => System.Text.RegularExpressions.Regex
            .Replace(line, "^\\s*(?:#{1,6}\\s+|>\\s?|(?:[-+*]|\\d+[.)])\\s+(?:\\[[ xX]\\]\\s*)?)", "")).ToArray();
        if (kind.StartsWith("heading", StringComparison.Ordinal))
        {
            return new string('#', kind[^1] - '0') + " " + string.Join(" ", content).Trim();
        }
        if (kind == "paragraph")
        {
            return string.Join("\n", content);
        }
        return string.Join("\n", content.Select((line, index) => kind switch
        {
            "quote" => "> " + line,
            "list" => "- " + line,
            "ordered" => $"{index + 1}. " + line,
            "task" => "- [ ] " + line,
            _ => line,
        }));
    }

    private void InsertParagraphAbove(Vex.Modules.Workspace.ViewModels.InstantBlock block)
    {
        CloseBlockMenu();
        var fresh = Blocks().FirstOrDefault(candidate => candidate.Index == block.Index);
        if (fresh is null || fresh.Start <= 0) return;
        var source = Vm.Markdown;
        Vm.SetMarkdown(source[..fresh.Start] + "\n\n" + source[fresh.Start..]);
    }

    private void InsertParagraphBelow(Vex.Modules.Workspace.ViewModels.InstantBlock block)
    {
        CloseBlockMenu();
        var fresh = Blocks().FirstOrDefault(candidate => candidate.Index == block.Index);
        if (fresh is null) return;
        var source = Vm.Markdown;
        Vm.SetMarkdown(source[..Math.Min(fresh.End, source.Length)] + "\n\n" + source[Math.Min(fresh.End, source.Length)..]);
    }

    private void ToggleBlockTask(Vex.Modules.Workspace.ViewModels.InstantBlock block)
    {
        CloseBlockMenu();
        var fresh = Blocks().FirstOrDefault(candidate => candidate.Index == block.Index);
        if (fresh is null) return;
        ReplaceBlockRange(fresh, ToggleTaskRaw(fresh));
    }

    private static string ToggleTaskRaw(Vex.Modules.Workspace.ViewModels.InstantBlock block)
    {
        var lines = block.Raw.Replace("\r\n", "\n").Split('\n');
        lines[0] = lines[0] switch
        {
            var line when line.StartsWith("- [ ] ", StringComparison.Ordinal) => line["- [ ] ".Length..],
            var line when line.StartsWith("- [x] ", StringComparison.OrdinalIgnoreCase) => line["- [ ] ".Length..],
            var line when line.StartsWith("- ", StringComparison.Ordinal) => "- [ ] " + line["- ".Length..],
            var line => "- [ ] " + line,
        };
        return string.Join("\n", lines);
    }

    private void InsertBelow(Vex.Modules.Workspace.ViewModels.InstantBlock block, string snippet)
    {
        CloseBlockMenu();
        var fresh = Blocks().FirstOrDefault(candidate => candidate.Index == block.Index);
        if (fresh is null) return;
        var source = Vm.Markdown;
        var at = Math.Clamp(fresh.End, 0, source.Length);
        Vm.SetMarkdown(source[..at] + "\n\n" + snippet + source[at..]);
    }

    private string SnippetLink() => "[" + Vm.T(Lang.McpContractTools.SnippetLink) + "](https://example.com)";

    private string SnippetImage() => "![" + Vm.T(Lang.FormatToolbar.SnippetImage) + "](image.png)";

    private string SnippetCode() => "\n```\n" + Vm.T(Lang.McpContractTools.SnippetCode) + "\n```\n";

    private string SnippetMath() => "\n$$\nx^2 + y^2 = z^2\n$$\n";

    private string SnippetTable()
    {
        var columns = Enumerable.Range(1, 3).Select(number => Vm.T(Lang.WorkbenchViewModel.TableColumnTitle, number)).ToArray();
        return "| " + string.Join(" | ", columns) + " |\n| --- | --- | --- |\n|  |  |  |";
    }

    private bool CanBlockTable(Vex.Modules.Workspace.ViewModels.InstantBlock block, Vex.Core.Messaging.MarkdownTableAction action)
    {
        var parsed = MarkdownElementOperations.ParseTable(block.Raw);
        if (parsed is null) return false;
        var row = Math.Min(1, parsed.Rows.Length - 1);
        return MarkdownElementOperations.CanTable(parsed, action, row, 0);
    }

    private void RunBlockTableAction(Vex.Modules.Workspace.ViewModels.InstantBlock block, Vex.Core.Messaging.MarkdownTableAction action)
    {
        CloseBlockMenu();
        var fresh = Blocks().FirstOrDefault(candidate => candidate.Index == block.Index);
        if (fresh is null) return;
        Vm.ApplyBlockTableAction(fresh, action);
    }

    private async void PasteAfterBlock(InstantBlock block)
    {
        CloseBlockMenu();
        if (Root?.Host?.Window.Clipboard is not { } clipboard) return;
        var document = Vm.Store.DocumentId;
        var text = Vm.Markdown;
        try
        {
            var pasted = await clipboard.GetTextAsync();
            if (Vm.Store.DocumentId == document && Vm.Markdown == text && !string.IsNullOrEmpty(pasted))
                InsertBelow(block, pasted);
        }
        catch (Exception error)
        {
            CodeWF.Toolkit.Logging.Logger.Warn($"[InstantPane] {error}", error);
            Vm.SetStatus(Vm.T(Lang.WorkbenchView.ErrorMessageActionFailed));
        }
    }

    private async void CopyBlock(InstantBlock block, bool cut = false)
    {
        CloseBlockMenu();
        if (Root?.Host?.Window.Clipboard is not { } clipboard) return;
        try
        {
            var document = Vm.Store.DocumentId;
            var text = Vm.Markdown;
            await clipboard.SetTextAsync(block.Raw);
            if (cut && Vm.Store.DocumentId == document && Vm.Markdown == text) DeleteBlock(block);
            Vm.SetStatus(Vm.T(Lang.WorkbenchView.WorkbenchCopied));
        }
        catch (Exception error)
        {
            CodeWF.Toolkit.Logging.Logger.Warn($"[InstantPane] {error}", error);
        }
    }

    private void DeleteBlock(Vex.Modules.Workspace.ViewModels.InstantBlock block)
    {
        CloseBlockMenu();
        var current = Vm.Markdown;
        if (block.Start < 0 || block.End > current.Length || block.Start > block.End) return;
        var replacement = string.Empty;
        if (block.End < current.Length && current[block.End] == '\n')
        {
            replacement = "\n";
        }
        Vm.Markdown = current[..block.Start] + replacement + current[Math.Min(current.Length, block.End + 1)..];
    }
    private void CloseTable() => _table.Value = null;

    [CodeWF.Toolkit.EventBus.EventHandler]
    private void Handle(NavigateToLineCommand command)
    {
        if (command.DocumentSource is { } source && source != Vm.Store.SourceId) return;
        var text = Vm.Markdown;
        var offset = 0;
        for (var i = 1; i < command.Line; i++)
        {
            var end = text.IndexOf('\n', offset);
            if (end < 0) break;
            offset = end + 1;
        }
        RevealBlock(offset, ScrollAlignment.Nearest);
    }

    private void RefreshTypography()
    {
        ApplyTypography();
        Invalidate();
    }

    private void ApplyTypographyStylesheet()
    {
        SweepStalePresses();
        MarkGeometryPending();
        var pipeline = Root?.Pipeline as RenderPipeline;
        if (pipeline is null) return;
        if (_typographySheet is not null)
        {
            pipeline.RemoveStyleSheet(_typographySheet);
            _typographySheet = null;
        }
        if (Vm.TypographyService.IsBuiltIn(Vm.TypographyKey)) return;
        var css = Vm.TypographyService.BuildBlockCss(Vm.TypographyKey);
        if (css.Length == 0) return;
        _typographySheet = pipeline.AddStyleSheet(css, "vex-typography-" + Vm.TypographyKey);
    }

    private void ApplyTypography()
    {
        var (size, leading) = Vm.TypographyService.ReadingMetrics(Vm.TypographyKey, Vm.ThemeService.MarkdownDensity);
        if (Reader) size *= Vm.ReadingZoom / 100;
        Reactive.Batch(() =>
        {
            _size.Value = size;
            _leading.Value = size * leading;
        });
    }

    private readonly State<(int Block, int Offset)?> _selectionAnchor = new(default((int Block, int Offset)?));
    private readonly State<(int Block, int Offset)?> _selectionFocus = new(default((int Block, int Offset)?));
    private long _selectionPointerId = -1;
    private bool _selectionPending;
    private bool _selectionDragging;
    private float _selectionStartX;
    private float _selectionStartY;
    private Element? _selectionSurface;

    private void RecordPress(PointerEvent press)
    {
        _suppressClick = false;
        _press = press;
        BeginSelection(press);
    }

    private void BeginSelection(PointerEvent e)
    {
if (_edit is not null || _activeIndex.Peek() >= 0 || _blockDragActive || _blockDragPending) return;
        if (e.Button != AwAUI.Platform.PointerButtons.Left) return;
        var caret = CaretAt(e.Position.X, e.Position.Y);
        if (caret is null && !_geometryPending) return;
        _selectionPointerId = e.PointerId;
        _selectionPending = true;
        _selectionDragging = false;
        _selectionStartX = e.Position.X;
        _selectionStartY = e.Position.Y;
        _selectionSurface = _scroll.Current;
        if (caret is null) return;
        if (e.Modifiers.HasFlag(AwAUI.Platform.KeyModifiers.Shift) && _selectionAnchor.Value is { } extendAnchor)
        {
            if (_selectionFocus.Value != caret) _selectionFocus.Value = caret;
            if (_selectionAnchor.Value == caret) ClearReaderSelection();
            _selectionPending = false;
            return;
        }
        if (_selectionAnchor.Value != caret || _selectionFocus.Value != caret)
        {
            Reactive.Batch(() =>
            {
                _selectionAnchor.Value = caret;
                _selectionFocus.Value = caret;
            });
        }
        ApplyRenderedSelection();
    }

    private void OnSelectionPointerMove(PointerEvent e)
    {
        if ((!_selectionPending && !_selectionDragging) || e.PointerId != _selectionPointerId) return;
        if (_selectionPending)
        {
            var dx = MathF.Abs(e.Position.X - _selectionStartX);
            var dy = MathF.Abs(e.Position.Y - _selectionStartY);
            if (dx <= 3f && dy <= 3f) return;
            _selectionPending = false;
            _selectionDragging = true;
            _selectionSurface?.SetPointerCapture(e.PointerId);
            SweepStalePresses();
            if (_selectionAnchor.Value is null)
            {
                _selectionAnchor.Value = CaretAt(_selectionStartX, _selectionStartY);
            }
        }
        if (!_selectionDragging) return;
        var focus = CaretAt(e.Position.X, e.Position.Y);
        if (focus is not null && _selectionFocus.Value != focus) _selectionFocus.Value = focus;
        ApplyRenderedSelection();
    }

    private void OnSelectionPointerUp(PointerEvent e)
    {
        if (e.PointerId != _selectionPointerId) return;
        _selectionSurface?.ReleasePointerCapture(e.PointerId);
        _selectionSurface = null;
        _selectionPointerId = -1;
        if (_selectionPending)
        {
            _selectionPending = false;
            ClearReaderSelection();
            return;
        }
        if (_selectionDragging)
        {
            _selectionDragging = false;
            _suppressClick = true;
        }
        SweepStalePresses();
        ApplyRenderedSelection();
    }

    private void ClearReaderSelection()
    {
        var hadSelection = _selectionAnchor.Value is not null || _selectionFocus.Value is not null;
        if (hadSelection)
        {
            Reactive.Batch(() =>
            {
                _selectionAnchor.Value = null;
                _selectionFocus.Value = null;
            });
        }
        if (Reader && hadSelection) ApplyRenderedSelection();
    }

    private bool HasReaderSelection =>
        _selectionAnchor.Value is { } anchor && _selectionFocus.Value is { } focus && anchor != focus;

    private void ApplyRenderedSelection()
    {
        if (!Reader) return;
        Root?.RequestAfterLayout(() =>
        {
            if (_scroll.Current is not { } scroll) return;
            var blocks = Blocks();
            var range = OrderedSelection();
            for (var i = _blockViews.Count - 1; i >= 0; i--)
            {
                var view = _blockViews[i];
                var node = ((StreamMark.AwAUI.Selection.ISelectionHost)view).HostElement;
                while (node is not null && node.Parent != scroll) node = node.Parent;
                if (node is null)
                {
                    view.ImageClicked -= OnBlockImageClicked;
                    view.TaskToggleRequested -= OnTaskToggle;
                    _blockViews.RemoveAt(i);
                    continue;
                }
                var index = 0;
                while (index < scroll.Children.Count && scroll.Children[index] != node) index++;
                var inRange = range is { } bounds && index < blocks.Count
                    && index >= bounds.StartBlock && index <= bounds.EndBlock;
                RenderedSelectionHighlights.Apply(view, inRange);
            }
        });
    }

    public void SelectAllReader()
    {
        var blocks = Blocks();
        if (blocks.Count == 0) return;
        Reactive.Batch(() =>
        {
            _selectionAnchor.Value = (blocks[0].Index, 0);
            _selectionFocus.Value = (blocks[^1].Index, blocks[^1].Plain.Length);
        });
        ApplyRenderedSelection();
    }

    public string? CopySelectionText()
    {
        if (OrderedSelection() is not { } range) return null;
        var blocks = Blocks();
        var parts = new List<string>();
        for (var index = range.StartBlock; index <= range.EndBlock; index++)
        {
            var block = blocks.FirstOrDefault(candidate => candidate.Index == index);
            if (block is null) continue;
            if (!IsHighlightable(block))
            {
                if (IsBlockInRange(block)) parts.Add(block.Raw);
                continue;
            }
            var from = index == range.StartBlock ? range.StartOffset : 0;
            var to = index == range.EndBlock ? range.EndOffset : block.Plain.Length;
            if (to > from) parts.Add(block.Plain[from..to]);
        }
        return parts.Count == 0 ? null : string.Join("\n\n", parts);
    }

    private void OnReaderKeyDown(KeyEvent e)
    {
        if (_blockMenu.Peek() is not null && e.Key is "Escape" or "ArrowLeft")
        {
            if (_blockFlyout.Peek() is not null) CloseBlockFlyout();
            else CloseBlockMenu();
            e.PreventDefault();
            e.StopPropagation();
            return;
        }
if (!Reader && !HasReaderSelection) return;
if (!Reader && (_edit is not null || _activeIndex.Peek() >= 0)) return;
        if (e.Matches(ReaderCopyGesture))
        {
            if (CopySelectionText() is not { } text) return;
            e.StopPropagation();
            e.PreventDefault();
            _ = CopySelectionToClipboardAsync(text);
            return;
        }
        if (e.Matches(ReaderSelectAllGesture))
        {
            SelectAllReader();
            e.StopPropagation();
            e.PreventDefault();
            return;
        }
        if (e.Matches(ReaderEscapeGesture) && HasReaderSelection)
        {
            ClearReaderSelection();
            e.StopPropagation();
            e.PreventDefault();
        }
    }

    private async Task CopySelectionToClipboardAsync(string text)
    {
        try
        {
            var clipboard = Root?.Host?.Window.Clipboard;
            if (clipboard is null) return;
            await clipboard.SetTextAsync(text);
            Vm.SetStatus(T(Lang.WorkbenchView.WorkbenchCopied));
        }
        catch (Exception error)
        {
            CodeWF.Toolkit.Logging.Logger.Warn("[ReaderSelection] " + error.Message, error);
        }
    }

    private (int StartBlock, int StartOffset, int EndBlock, int EndOffset)? OrderedSelection()
    {
        var anchor = _selectionAnchor.Value;
        var focus = _selectionFocus.Value;
        if (anchor is null || focus is null || anchor == focus) return null;
        var first = (Block: anchor.Value.Block, Offset: anchor.Value.Offset);
        var second = (Block: focus.Value.Block, Offset: focus.Value.Offset);
        if (second.Block < first.Block || (second.Block == first.Block && second.Offset < first.Offset))
        {
            (first, second) = (second, first);
        }
        return (first.Block, first.Offset, second.Block, second.Offset);
    }

    private InstantBlock? BlockAt(float y)
    {
        if (_geometryPending) return null;
        if (_scroll.Current is not { } scroll) return null;
        var blocks = Blocks();
        if (blocks.Count == 0 || scroll.Children.Count < blocks.Count) return null;
        InstantBlock? best = null;
        var bestDistance = float.MaxValue;
        for (var i = 0; i < blocks.Count; i++)
        {
            var block = blocks[i];
            if (block.Index >= scroll.Children.Count) continue;
            var rect = scroll.Children[block.Index].GetBoundingClientRect();
            var distance = y < rect.Y ? rect.Y - y : y >= rect.Y + rect.Height ? y - (rect.Y + rect.Height) : 0f;
            if (distance < bestDistance)
            {
                bestDistance = distance;
                best = block;
            }
        }
        return best;
    }

    private (int Block, int Offset)? CaretAt(float x, float y)
    {
        if (_geometryPending) return null;
        if (_scroll.Current is null) return null;
        var block = BlockAt(y);
        if (block is null || block.Index >= _scroll.Current.Children.Count) return null;
        var rect = _scroll.Current.Children[block.Index].GetBoundingClientRect();
        if (!IsHighlightable(block))
        {
            var lowerHalf = y >= rect.Y + rect.Height / 2f;
            return (block.Index, lowerHalf ? Math.Max(block.Plain.Length, block.Raw.Length) : 0);
        }
        var relativeY = Math.Clamp(y - rect.Y, 0f, MathF.Max(0f, rect.Height));
        var relativeX = Math.Clamp(x - rect.X, 0f, MathF.Max(1f, rect.Width));
        var size = MathF.Max(4f, (float)_size.Value);
        var leading = MathF.Max(1f, (float)_leading.Value);
        var charsPerLine = MathF.Max(1f, rect.Width / (size * 0.9f));
        var totalLines = MathF.Max(1f, (int)MathF.Ceiling(MathF.Max(1f, block.Plain.Length) / charsPerLine));
        var line = Math.Clamp((int)(relativeY / leading), 0, (int)totalLines - 1);
        var offset = (int)(line * charsPerLine + relativeX / MathF.Max(1f, rect.Width) * charsPerLine);
        return (block.Index, Math.Clamp(offset, 0, block.Plain.Length));
    }

    private bool IsBlockInRange(InstantBlock block)
    {
        if (OrderedSelection() is not { } range) return false;
        return block.Index >= range.StartBlock && block.Index <= range.EndBlock;
    }

    private IReadOnlyList<InstantHitSegment>? SelectionSegments(InstantBlock block)
    {
        if (OrderedSelection() is not { } range) return null;
        if (!IsHighlightable(block)) return null;
        if (block.Index < range.StartBlock || block.Index > range.EndBlock) return null;
        var from = block.Index == range.StartBlock ? Math.Clamp(range.StartOffset, 0, block.Plain.Length) : 0;
        var to = block.Index == range.EndBlock ? Math.Clamp(range.EndOffset, 0, block.Plain.Length) : block.Plain.Length;
        if (to <= from) return null;
        var segments = new List<InstantHitSegment>();
        if (from > 0) segments.Add(new InstantHitSegment(0, block.Plain[..from], false));
        segments.Add(new InstantHitSegment(from, block.Plain[from..to], true));
        if (to < block.Plain.Length) segments.Add(new InstantHitSegment(to, block.Plain[to..], false));
        return segments;
    }

    private static readonly KeyGesture ReaderCopyGesture = KeyGesture.Parse("Ctrl+C");
    private static readonly KeyGesture ReaderSelectAllGesture = KeyGesture.Parse("Ctrl+A");
    private static readonly KeyGesture ReaderEscapeGesture = KeyGesture.Parse("Escape");

    public static Func<string?>? ReaderSelectionCopyQuery;
    public static Action? ReaderSelectionSelectAll;
    public static Action? ReaderSelectionClear;

    private void OnBlockLinkClicked(LinkClickedEventArgs args)
    {
        if (string.IsNullOrWhiteSpace(args.Url)) return;
        args.Handled = true;
        if (!Reader && _press?.Modifiers.HasFlag(AwAUI.Platform.KeyModifiers.Control) != true) return;
        foreach (var view in _blockViews)
        {
            Vex.Services.MarkdownSelectionInterop.EndStalePress(view, _press);
        }
        Vm.OpenMarkdownLink(args.Url, args.Text, args.RequiresConfirmation);
    }

    private void OnBlockImageClicked(object? sender, ImageClickedEventArgs args)
    {
        if (!Pipeline.MediaZoom)
        {
            args.Handled = true;
        }
    }

    private void OnTaskKeyDown(KeyEvent e, Vex.Modules.Workspace.ViewModels.InstantBlock block)
    {
        if (e.Key != " " || e.Modifiers != AwAUI.Platform.KeyModifiers.None) return;
        e.PreventDefault();
        e.StopPropagation();
        if (!e.IsRepeat) Vm.ToggleDocumentTask(block);
    }

    private void OnTaskToggle(object? sender, StreamMark.AwAUI.TaskToggleRequestedEventArgs request)
    {
        if (sender is not MarkdownView view || _scroll.Current is not { } scroll ||
            !view.IsCurrent(request) || request.Marker.Length != 3) return;
        var host = (StreamMark.AwAUI.Selection.ISelectionHost)view;
        var node = host.HostElement;
        while (node is not null && node.Parent != scroll) node = node.Parent;
        if (node is null) return;
        var index = 0;
        while (index < scroll.Children.Count && scroll.Children[index] != node) index++;
        var blocks = Blocks();
        if (index >= blocks.Count) return;
        var block = blocks[index];
        if (view.Snapshot?.SourceLength != block.Raw.Length ||
            !string.Equals(host.GetSource(0, 0, block.Raw.Length), block.Raw, StringComparison.Ordinal)) return;
        var origin = _edit?.Translate(block.Start, Vm.Markdown.Length) ?? block.Start;
        Vm.ToggleRenderedTask(block.Raw, origin, request.Marker.Start, request.IsChecked);
    }

    private bool OnDiagramSourceEdit(StreamMark.Core.Model.CodeBlock code, string newSource)
    {
        var markdown = Vm.Markdown;
        var fenceTag = "```mermaid";
        var index = 0;
        while ((index = markdown.IndexOf(fenceTag, index, System.StringComparison.Ordinal)) >= 0)
        {
            var bodyStart = markdown.IndexOf('\n', index);
            if (bodyStart < 0) break;
            var bodyEnd = markdown.IndexOf("\n```", bodyStart, System.StringComparison.Ordinal);
            if (bodyEnd < 0) break;
            var body = markdown[(bodyStart + 1)..bodyEnd].TrimEnd('\r');
            if (body == code.Code.TrimEnd('\r'))
            {
                _typing = true;
                Vm.Markdown = markdown[..(bodyStart + 1)] + newSource.TrimEnd('\r', '\n') + markdown[bodyEnd..];
                _typing = false;
                return true;
            }
            index = bodyEnd;
        }
        return false;
    }

    private void OnMarkdownReady(Markdown markdown)
    {
        if (markdown.View is { } view)
        {
            if (_blockViews.Contains(view) is false)
            {
                _blockViews.Add(view);
                view.ImageClicked += OnBlockImageClicked;
                view.TaskToggleRequested += OnTaskToggle;
                MarkGeometryPending();
                if (Reader) ReaderReady?.Invoke(view);
                if (Vm.FindMatches.Count > 0) Root?.RequestAfterLayout(HighlightRenderedBlocks);
                if (Reader && HasReaderSelection) ApplyRenderedSelection();
            }
        }
    }

    private void ScrollToHeading(int offset) => RevealBlock(offset, ScrollAlignment.Start);

    private void RevealBlock(int offset, ScrollAlignment alignment)
    {
        if (_scroll.Current is not { } scroll) return;
        var heading = Blocks().FirstOrDefault(block => block.Start <= offset && block.End >= offset);
        if (heading is not null && heading.Index < scroll.Children.Count)
        {
            _ = scroll.ScrollController.ScrollIntoView(scroll.Children[heading.Index], alignment);
        }
    }

    private void OnVmPropertyChanged(object? sender, PropertyChangedEventArgs e)
    {
        if (e.PropertyName == nameof(WorkbenchViewModel.CurrentMatch))
        {
            UpdateCurrentHit();
            Root?.RequestAfterLayout(RevealFindMatch);
        }
        if (e.PropertyName == nameof(WorkbenchViewModel.FindMatches)
            && !_typing && _edit is null && _blocksVersion == Vm.MapVersion)
        {
            RefreshFindHighlights();
        }
        if (e.PropertyName is nameof(WorkbenchViewModel.FilePath) or nameof(WorkbenchViewModel.Writing))
        {
            Pipeline.Configure(Vm.Writing.Markdown);
            Pipeline.Update(Vm.FilePath);
            Invalidate();
            if (e.PropertyName == nameof(WorkbenchViewModel.FilePath)) Root?.RequestAfterLayout(RevealReadingPosition);
        }
        if (e.PropertyName is nameof(WorkbenchViewModel.TypographyKey) or nameof(WorkbenchViewModel.ReadingZoom) or nameof(WorkbenchViewModel.TypographyThemes))
        {
            ApplyTypography();
            ApplyTypographyStylesheet();
            Invalidate();
        }
        if (!_typing && e.PropertyName == nameof(WorkbenchViewModel.MapVersion))
        {
            _table.Value = null;
            ClearReaderSelection();
            if (_edit is not null || _activeIndex.Peek() >= 0)
            {
                ResetEditor();
            }
            else
            {
                RefreshFindHighlights();
            }
            Invalidate();
        }
    }

    private Element? _located;

    private void RevealReadingPosition()
    {
        if (_scroll.Current is not { } scroll || scroll.Children.Count == 0) return;
        if (Vm.ConsumePendingReadingOffset() is not { } offset) return;
        var blocks = Blocks();
        var block = blocks.FirstOrDefault(item => item.Start <= offset && item.End >= offset)
            ?? blocks.LastOrDefault(item => item.Start < offset);
        if (block is null || block.Index >= scroll.Children.Count) return;
        _ = scroll.ScrollController.ScrollIntoView(scroll.Children[block.Index], ScrollAlignment.Nearest);
    }

    private void RevealFindMatch()
    {
        _located?.SetAttributeOverride("data-located", null);
        _located = null;
        if (!Vm.FindBarVisible || Vm.CurrentMatch is not { } match || _scroll.Current is not { } scroll) return;
        var block = Blocks().FirstOrDefault(item => item.Start <= match.Start && item.End >= match.Start);
        if (block is null || block.Index >= scroll.Children.Count) return;
        _located = scroll.Children[block.Index];
        _located.SetAttributeOverride("data-located", "true");
        _ = scroll.ScrollController.ScrollIntoView(_located, ScrollAlignment.Center);
    }

    private void RefreshFindHighlights()
    {
        if (Root is null)
        {
            ApplyFindHighlights();
        }
        else
        {
            Root.RequestAfterLayout(ApplyFindHighlights);
        }
    }

    private void ApplyFindHighlights() => Reactive.Batch(() =>
    {
        _findSegments.Value = BuildFindSegments();
        _currentHit.Value = CurrentHitKey();
        HighlightRenderedBlocks();
    });

    private void UpdateCurrentHit()
    {
        _currentHit.Value = CurrentHitKey();
        Root?.RequestAfterLayout(HighlightRenderedBlocks);
    }

    private void HighlightRenderedBlocks()
    {
        if (_scroll.Current is not { } scroll) return;
        var blocks = Blocks();
        for (var i = _blockViews.Count - 1; i >= 0; i--)
        {
            var view = _blockViews[i];
            var node = ((StreamMark.AwAUI.Selection.ISelectionHost)view).HostElement;
            while (node is not null && node.Parent != scroll) node = node.Parent;
            if (node is null)
            {
                view.ImageClicked -= OnBlockImageClicked;
                view.TaskToggleRequested -= OnTaskToggle;
                _blockViews.RemoveAt(i);
                continue;
            }
            var index = 0;
            while (index < scroll.Children.Count && scroll.Children[index] != node) index++;
            if (index >= blocks.Count) continue;
            var block = blocks[index];
            RenderedFindHighlights.Apply(view, block.Raw, block.Start, Vm.FindMatches, Vm.CurrentMatch);
        }
    }

    private IReadOnlyDictionary<int, IReadOnlyList<InstantHitSegment>> BuildFindSegments()
    {
        if (Vm.FindQuery.Length == 0 || Vm.FindMatches.Count == 0) return EmptyFindSegments;
        var matches = Vm.FindMatches;
        var blocks = Blocks();
        var result = new Dictionary<int, IReadOnlyList<InstantHitSegment>>(blocks.Count);
        var cursor = 0;
        foreach (var block in blocks)
        {
            if (!IsHighlightable(block)) continue;
            var origin = block.Raw.LastIndexOf(block.Plain, StringComparison.Ordinal);
            if (origin < 0) continue;
            var plainStart = block.Start + origin;
            var plainEnd = plainStart + block.Plain.Length;
            var segments = new List<InstantHitSegment>();
            var position = 0;
            while (cursor < matches.Count && matches[cursor].Start + matches[cursor].Length <= plainStart) cursor++;
            for (var i = cursor; i < matches.Count; i++)
            {
                var match = matches[i];
                if (match.Start >= plainEnd) break;
                var from = Math.Max(position, match.Start - plainStart);
                var to = Math.Min(block.Plain.Length, match.Start + match.Length - plainStart);
                if (to <= from) continue;
                if (from > position) segments.Add(new InstantHitSegment(position, block.Plain[position..from], false));
                segments.Add(new InstantHitSegment(from, block.Plain[from..to], true));
                position = to;
            }
            if (segments.Count == 0) continue;
            if (position < block.Plain.Length) segments.Add(new InstantHitSegment(position, block.Plain[position..], false));
            result[block.Index] = segments;
        }
        return result;
    }

    private long CurrentHitKey()
    {
        if (Vm.CurrentMatch is not { } match) return -1;
        var block = Blocks().FirstOrDefault(item => item.Start <= match.Start && item.End >= match.Start);
        if (block is null || !IsHighlightable(block)) return -1;
        var origin = block.Raw.LastIndexOf(block.Plain, StringComparison.Ordinal);
        if (origin < 0) return -1;
        var start = match.Start - block.Start - origin;
        if (start < 0 || start >= block.Plain.Length) return -1;
        return PackHit(block.Index, start);
    }

    private bool IsHighlightable(InstantBlock block) =>
        block.IsPlainHeading || block.IsPlainTask || block.IsPlainQuote || block.IsPlainParagraph;

    private void OnContainerPointerMove(PointerEvent e)
    {
        OnBlockDragMove(e);
        OnSelectionPointerMove(e);
    }

    private void OnContainerPointerUp(PointerEvent e)
    {
        OnBlockDragUp(e);
        OnSelectionPointerUp(e);
        if (e.Button == AwAUI.Platform.PointerButtons.Left && e.Modifiers.HasFlag(AwAUI.Platform.KeyModifiers.Control)
            && _edit is { } edit && DraftInput() is { } input && input.SelectionStart == input.SelectionEnd
            && input.GetBoundingClientRect().Contains(e.Position)
            && Vm.OpenLinkAt(edit.Start + input.SelectionStart)) e.PreventDefault();
    }

    private IReadOnlyList<InstantHitSegment>? PlainSegments(InstantBlock block, out bool selected)
    {
        if (SelectionSegments(block) is { } selection)
        {
            selected = true;
            return selection;
        }
        selected = false;
        return FindSegments(block);
    }

    private string SegmentClass(int blockIndex, InstantHitSegment segment, bool selected) =>
        selected ? "instant-sel" : HitClass(blockIndex, segment);

    private IReadOnlyList<InstantHitSegment>? FindSegments(InstantBlock block) =>
        _findSegments.Value.TryGetValue(block.Index, out var segments) ? segments : null;

    private string HitClass(int blockIndex, InstantHitSegment segment) =>
        PackHit(blockIndex, segment.Start) == _currentHit.Value ? "instant-hit instant-hit-current" : "instant-hit";

    private static long PackHit(int blockIndex, int start) => (long)blockIndex << 32 | (uint)start;

    private IReadOnlyList<InstantBlock> Blocks()
    {
        var version = Vm.MapVersion;
        if (_edit is null && _blocksVersion != version)
        {
            _blocks = Vm.InstantBlocks();
            _blocksVersion = version;
        }
        return _blocks;
    }

    private bool IsFrontMatterBlock(InstantBlock block) =>
        block.Index == 0
        && Vm.FrontMatterEntries.Count > 0
        && block.Raw.TrimStart().StartsWith("---", StringComparison.Ordinal);

    private string BlockClass(InstantBlock block) => block.Kind switch
    {
        "heading" => "instant-block instant-block-heading",
        "code" => "instant-block instant-block-code",
        "quote" or "alert" => "instant-block instant-block-quote",
        _ => "instant-block",
    };

    private static int BlockLevel(InstantBlock block) => block.Kind == "heading" ? block.Level : 0;

    private string EditorHeightStyle()
    {
        var size = MathF.Max(4f, (float)_size.Value);
        var charsPerLine = MathF.Max(1f, 606f / (size * 0.9f));
        var lines = 0;
        foreach (var chunk in _draft.Value.Split('\n'))
        {
            lines += Math.Max(1, (int)MathF.Ceiling(chunk.Length / charsPerLine));
        }
        var leading = MathF.Max(1f, (float)_leading.Value);
        var height = MathF.Max(leading, lines * leading) + 10;
        return FormattableString.Invariant($"min-height:{height:0.#}px;");
    }

    private static string TocIndent(int level) => FormattableString.Invariant(
        $"padding-left:{8 + (System.Math.Clamp(level, 1, 3) - 1) * 18}px;");

    private void ResetEditor()
    {
        _edit = null;
        Reactive.Batch(() =>
        {
            _activeIndex.Value = -1;
            _draft.Value = string.Empty;
        });
        RefreshFindHighlights();
    }

    private void StartEdit(InstantBlock block)
    {
        if (Reader) return;
        if (_suppressClick)
        {
            _suppressClick = false;
            return;
        }
        if (_activeIndex.Peek() == block.Index) return;
        var start = _edit?.Translate(block.Start, Vm.Markdown.Length) ?? block.Start;
        _blocksVersion = -1;
        _blocks = Vm.InstantBlocks();
        var current = _blocks.FirstOrDefault(candidate => candidate.Start == start);
        if (current is null)
        {
            ResetEditor();
            return;
        }
        _edit = new InstantEditSession(Vm.Markdown, current.Start, current.End);
        var caret = _pressValid ? EstimateCaret(current) : 0;
        _pressValid = false;
        Reactive.Batch(() =>
        {
            _draft.Value = current.Raw;
            _activeIndex.Value = current.Index;
        });
        RefreshFindHighlights();
        Root?.RequestAfterLayout(() => FocusDraft(caret));
    }

    private int EstimateCaret(InstantBlock block)
    {
        if (_pressBlockRect.Width <= 0 || _pressBlockRect.Height <= 0) return 0;
        var relativeY = Math.Clamp(_pressPoint.Y - _pressBlockRect.Y, 0f, _pressBlockRect.Height);
        var relativeX = Math.Clamp(_pressPoint.X - _pressBlockRect.X, 0f, _pressBlockRect.Width);
        var size = MathF.Max(4f, (float)_size.Value);
        var leading = MathF.Max(1f, (float)_leading.Value);
        var charWidth = MathF.Max(1f, size * 0.9f);
        var charsPerLine = MathF.Max(1f, (_pressBlockRect.Width - 20f) / charWidth);
        var totalLines = MathF.Max(1f, (int)MathF.Ceiling(MathF.Max(1f, block.Raw.Length) / charsPerLine));
        var line = Math.Clamp((int)(relativeY / leading), 0, (int)totalLines - 1);
        var column = (int)(relativeX / charWidth);
        var prefix = block.Raw.EndsWith(block.Plain, StringComparison.Ordinal)
            ? block.Raw.Length - block.Plain.Length
            : 0;
        return Math.Clamp(line * (int)charsPerLine + column + prefix, 0, block.Raw.Length);
    }

    private void FocusDraft(int caret = 0)
    {
        var input = DraftInput();
        if (input is null) return;
        input.Focus();
        if (caret > 0) input.SetSelectionRange(caret, caret);
    }

    private void SelectStyledText(int start, int length)
    {
        if (Reader) return;
        var block = Blocks().FirstOrDefault(item => item.Start <= start && item.End >= start + length);
        if (block is null || block.Index < 0) return;
        StartEdit(block);
        Root?.RequestAfterLayout(() =>
        {
            if (DraftInput() is not { } input || _edit?.Start != block.Start) return;
            input.Focus();
            input.SetSelectionRange(start - block.Start, start - block.Start + length);
        });
    }

    private InputElement? DraftInput()
    {
        if (Reader || _scroll.Current is not { } scroll) return null;
        foreach (var child in scroll.Children)
        {
            if (child.Classes.Contains("editing") || child.Classes.Contains("empty-block"))
                return FindInput(child);
        }
        return null;
    }

    private static InputElement? FindInput(Element container)
    {
        if (container is InputElement input) return input;
        foreach (var child in container.Children)
        {
            if (FindInput(child) is { } nested) return nested;
        }
        return null;
    }

    [CodeWF.Toolkit.EventBus.EventHandler]
    private void Handle(EditorSelectionQuery query)
    {
        if (query.Owner is not null && query.Owner != Vm) return;
        if (DraftInput() is { } input)
        {
            var start = (_edit?.Start ?? 0) + input.SelectionStart;
            query.Result = new EditorSelectionInfo(input.SelectedText, start, input.SelectionEnd - input.SelectionStart);
            return;
        }
        if (Reader) return;
        if (_selectionAnchor.Value is { } anchor && _selectionFocus.Value is { } focus)
        {
            var blocks = Blocks();
            var anchorBlock = blocks.FirstOrDefault(item => item.Index == anchor.Block);
            var focusBlock = blocks.FirstOrDefault(item => item.Index == focus.Block);
            if (anchorBlock is not null && focusBlock is not null)
            {
                var start = anchorBlock.Start + Math.Min(anchor.Offset, anchorBlock.Raw.Length);
                var end = focusBlock.Start + Math.Min(focus.Offset, focusBlock.Raw.Length);
                if (start > end) (start, end) = (end, start);
                query.Result = new EditorSelectionInfo(Vm.Markdown[start..end], start, end - start);
                return;
            }
        }
        if (BlockAt(0f) is { } top)
        {
            query.Result = new EditorSelectionInfo(string.Empty, top.Start, 0);
        }
    }

    [CodeWF.Toolkit.EventBus.EventHandler]
    private void Handle(RestoreCaretCommand command)
    {
        if (command.DocumentSource is { } source && source != Vm.Store.SourceId) return;
        SelectStyledText(command.Offset, command.Length);
    }

    private void OnDraftInput(string value)
    {
        if (_selectionBar.Peek() && DraftInput() is { } current && current.SelectionEnd <= current.SelectionStart)
        {
            HideSelectionBar();
        }
        _edit ??= new InstantEditSession(Vm.Markdown, 0, Vm.Markdown.Length);
        _typing = true;
        try
        {
            if (Vm.Writing.AutoPair && DraftInput() is { IsComposing: false } input
                && MarkdownTyping.Pair(_draft.Peek(), value, input.SelectionStart) is { } pair)
            {
                value = pair.Text;
                Invalidate();
                Root?.RequestAfterLayout(() =>
                {
                    if (_draft.Peek() == pair.Text && DraftInput() == input) input.SetSelectionRange(pair.Caret, pair.Caret);
                });
            }
            if (value.Length > 0 && value[^1] == '/' && (value.Length == 1 || char.IsWhiteSpace(value[^2])))
            {
                OpenSlashMenu(value.Length);
            }
            else if (_slashVisible.Peek())
            {
                if (_slashInsertOffset > value.Length) CloseSlashMenu();
                else _slashQuery.Value = value[_slashInsertOffset..];
            }
            _draft.Value = value;
            Vm.Markdown = _edit.Update(value);
        }
        finally
        {
            _typing = false;
        }
    }

    private readonly State<bool> _selectionBar = new(false);

    private void OnEditorPointerUp(PointerEvent e)
    {
        Root?.RequestAfterLayout(() =>
        {
            var hasSelection = DraftInput() is { } input && input.SelectionEnd > input.SelectionStart;
            if (_selectionBar.Peek() != hasSelection)
            {
                _selectionBar.Value = hasSelection;
                Invalidate();
            }
        });
    }

    private void HideSelectionBar()
    {
        if (_selectionBar.Peek())
        {
            _selectionBar.Value = false;
            Invalidate();
        }
    }

    private void ApplySelectionWrap(string marker)
    {
        if (DraftInput() is not { } input || input.SelectionEnd <= input.SelectionStart) return;
        var start = (_edit?.Start ?? 0) + input.SelectionStart;
        var length = input.SelectionEnd - input.SelectionStart;
        HideSelectionBar();
        Vm.WrapSelection(start, length, marker);
    }

    private void ApplySelectionHeading(int level)
    {
        if (DraftInput() is not { } input || input.SelectionEnd <= input.SelectionStart) return;
        var start = (_edit?.Start ?? 0) + input.SelectionStart;
        var length = input.SelectionEnd - input.SelectionStart;
        HideSelectionBar();
        Vm.ToggleHeading(start, length, level);
    }

    private void ApplySelectionLink()
    {
        HideSelectionBar();
        Vm.InsertLinkAtSelection();
    }

    private void ApplySelectionList()
    {
        if (DraftInput() is not { } input) return;
        var start = (_edit?.Start ?? 0) + input.SelectionStart;
        HideSelectionBar();
        Vm.ToggleUnorderedList(start);
    }

    private void IndentBlock(Vex.Modules.Workspace.ViewModels.InstantBlock block, int direction)
    {
        CloseBlockMenu();
        var fresh = Blocks().FirstOrDefault(candidate => candidate.Index == block.Index);
        if (fresh is null) return;
        var lines = fresh.Raw.Replace("\r\n", "\n").Split('\n');
        var changed = lines.Select(line => direction > 0
            ? (line.Length == 0 ? line : "  " + line)
            : line.StartsWith("  ", StringComparison.Ordinal) ? line[2..] : line).ToArray();
        ReplaceBlockRange(fresh, string.Join("\n", changed));
    }

    private static string? BlockMediaKind(string raw) => BlockMediaMenuService.DetectKind(raw);

    private void OpenBlockPreview(Vex.Modules.Workspace.ViewModels.InstantBlock block, string kind)
    {
        var fresh = Blocks().FirstOrDefault(candidate => candidate.Index == block.Index);
        if (fresh is null) return;
        Reactive.Batch(() =>
        {
            CancelFlyoutTimers();
            _blockFlyout.Value = null;
            _blockMenu.Value = null;
            _blockPreview.Value = new BlockPreviewRequest(fresh, kind);
        });
    }

    private void CloseBlockPreview() => _blockPreview.Value = null;

    private void OpenMediaEditDialog(Vex.Modules.Workspace.ViewModels.InstantBlock block, string mode)
    {
        var fresh = Blocks().FirstOrDefault(candidate => candidate.Index == block.Index);
        var token = fresh is null ? null : BlockMediaMenuService.ParseToken(fresh.Raw);
        if (fresh is null || token is null) return;
        Reactive.Batch(() =>
        {
            CancelFlyoutTimers();
            _blockFlyout.Value = null;
            _blockMenu.Value = null;
            _mediaEdit.Value = new BlockMediaEditRequest(fresh, mode, token.Url, token.Label);
        });
    }

    private void CloseMediaEditDialog() => _mediaEdit.Value = null;

    private void CommitMediaEdit(Vex.Modules.Workspace.ViewModels.InstantBlock block, string mode, string url, string label)
    {
        _mediaEdit.Value = null;
        var fresh = Blocks().FirstOrDefault(candidate => candidate.Index == block.Index);
        var token = fresh is null ? null : BlockMediaMenuService.ParseToken(fresh.Raw);
        if (fresh is null || token is null) return;
        ReplaceBlockRange(fresh, BlockMediaMenuService.ReplaceToken(fresh.Raw, token, label, url));
    }

    private void CommitMathEdit(Vex.Modules.Workspace.ViewModels.InstantBlock block, string raw)
    {
        var fresh = Blocks().FirstOrDefault(candidate => candidate.Index == block.Index);
        if (fresh is null || raw.Length == 0) return;
        ReplaceBlockRange(fresh, raw);
    }

    private async void ReplaceImageFromPicker(Vex.Modules.Workspace.ViewModels.InstantBlock block)
    {
        CloseBlockMenu();
        if (Root?.Host?.Platform.Files is not { } storage) return;
        try
        {
            var file = await storage.OpenFileAsync(new AwAUI.Platform.FilePickerOptions
            {
                Title = T(Lang.InstantPane.ElementMenuReplaceImage),
                FileTypes = { new AwAUI.Platform.FilePickerFileType(T(Lang.FormatToolbar.ImageFileTypes))
                    { Patterns = { "*.png", "*.jpg", "*.jpeg", "*.gif", "*.webp" } } }
            });
            if (file is null) return;
            var fresh = Blocks().FirstOrDefault(candidate => candidate.Index == block.Index);
            var token = fresh is null ? null : BlockMediaMenuService.ParseToken(fresh.Raw);
            if (fresh is null || token is null || !token.Image) return;
            var reference = await Vm.SaveImageReferenceAsync(file.Path);
            ReplaceBlockRange(fresh, BlockMediaMenuService.ReplaceToken(fresh.Raw, token, token.Label, reference));
        }
        catch (Exception error)
        {
            CodeWF.Toolkit.Logging.Logger.Warn($"[ReplaceImage] {error}", error);
            Vm.SetStatus(T(Lang.WorkbenchView.ErrorMessageCannotOpenFile));
        }
    }

    private void ExpandDiagram(Vex.Modules.Workspace.ViewModels.InstantBlock block)
    {
        CloseBlockMenu();
        var fresh = Blocks().FirstOrDefault(candidate => candidate.Index == block.Index);
        if (fresh is null || !fresh.Raw.TrimStart().StartsWith("```mermaid", StringComparison.Ordinal)) return;
        StartEdit(fresh);
    }

    private void CopyImageUrl(Vex.Modules.Workspace.ViewModels.InstantBlock block)
    {
        CloseBlockMenu();
        var match = System.Text.RegularExpressions.Regex.Match(block.Raw, "!\\[[^\\]]*\\]\\(([^)\\s]+)");
        if (!match.Success) return;
        if (Root?.Host?.Window.Clipboard is not { } clipboard) return;
        try
        {
            clipboard.SetTextAsync(match.Groups[1].Value);
            Vm.SetStatus(Vm.T(Lang.WorkbenchView.WorkbenchCopied));
        }
        catch (Exception error)
        {
            CodeWF.Toolkit.Logging.Logger.Warn($"[InstantPane] {error}", error);
        }
    }

    private void CopyCodeContent(Vex.Modules.Workspace.ViewModels.InstantBlock block)
    {
        CloseBlockMenu();
        var lines = block.Raw.Replace("\r\n", "\n").Split('\n');
        if (lines.Length < 2) return;
        var inner = string.Join("\n", lines.Skip(1).TakeWhile(line => !line.TrimStart().StartsWith("```", StringComparison.Ordinal)));
        if (Root?.Host?.Window.Clipboard is not { } clipboard) return;
        try
        {
            clipboard.SetTextAsync(inner);
            Vm.SetStatus(Vm.T(Lang.WorkbenchView.WorkbenchCopied));
        }
        catch (Exception error)
        {
            CodeWF.Toolkit.Logging.Logger.Warn($"[InstantPane] {error}", error);
        }
    }

    private void RefreshBlockContent()
    {
        CloseBlockMenu();
        Vm.RequestRemoteImagesRefresh();
        Vm.SetStatus(T(Lang.StatusBarView.StatusPreviewRefreshed));
    }

    private void OnRemoteImagesRefresh()
    {
        Pipeline.RefreshRemoteImages();
        Invalidate();
    }

    private void FormatTableSource(Vex.Modules.Workspace.ViewModels.InstantBlock block)
    {
        CloseBlockMenu();
        var fresh = Blocks().FirstOrDefault(candidate => candidate.Index == block.Index);
        if (fresh is null) return;
        var rows = fresh.Raw.Replace("\r\n", "\n").Split('\n')
            .Where(line => line.Trim().Length > 0).ToArray();
        if (rows.Length < 2) return;
        var cells = rows.Select(row => row.Trim().Trim('|').Split('|').Select(cell => cell.Trim()).ToArray()).ToArray();
        var width = cells.Max(row => row.Length);
        var widths = new int[width];
        foreach (var row in cells)
        {
            for (var i = 0; i < row.Length; i++) widths[i] = Math.Max(widths[i], row[i].Length);
        }
        if (widths.Length > 0) widths[0] = Math.Max(widths[0], 3);
        var formatted = cells.Select((row, index) =>
        {
            if (index == 1) return "| " + string.Join(" | ", widths.Select(w => new string('-', w))) + " |";
            var padded = Enumerable.Range(0, widths.Length).Select(i => i < row.Length ? row[i].PadRight(widths[i]) : string.Empty.PadRight(widths[i]));
            return "| " + string.Join(" | ", padded) + " |";
        }).ToArray();
        ReplaceBlockRange(fresh, string.Join("\n", formatted));
    }

    private readonly State<bool> _slashVisible = new(false);
    private readonly State<string> _slashQuery = new(string.Empty);
    private int _slashInsertOffset;

    private void OnImageDragOver(AwAUI.UI.DragEvent e)
    {
        if (Reader || Vm.ImagePasteMode == "skip") return;
        if (FirstDroppedImagePath(e.Data) is null) return;
        e.Effect = AwAUI.Platform.DragDropEffects.Copy;
    }

    private void OnImageDrop(AwAUI.UI.DragEvent e)
    {
        if (Reader || Vm.ImagePasteMode == "skip") return;
        var path = FirstDroppedImagePath(e.Data);
        if (path is null) return;
        e.Effect = AwAUI.Platform.DragDropEffects.Copy;
        e.StopPropagation();
        _ = DropImageFileAsync(path, e.Position.Y);
    }

    internal static string? FirstDroppedImagePath(AwAUI.Platform.DataTransfer data)
    {
        foreach (var file in data.Files)
        {
            var path = file.Path;
            if (!string.IsNullOrWhiteSpace(path) && System.IO.File.Exists(path)
                && Vex.Core.Paste.ImageFiles.IsImage(path)) return path;
        }
        return null;
    }

    private async Task DropImageFileAsync(string imagePath, float y)
    {
        try
        {
            var reference = await Vm.SaveImageReferenceAsync(imagePath);
            var snippet = "![](" + reference + ")";
            var blocks = Blocks();
            var blockIndex = NearestBlockIndex(y);
            while (blockIndex >= 0 && blockIndex < blocks.Count && IsFrontMatterBlock(blocks[blockIndex]))
            {
                blockIndex++;
            }
            if (blockIndex >= 0 && blockIndex < blocks.Count)
            {
                var block = blocks[blockIndex];
                if (block.Index == _activeIndex.Peek())
                {
                    InsertIntoActiveDraft(snippet);
                    return;
                }
                Vm.InsertAt(block.End, "\n\n" + snippet);
                return;
            }
            AppendToDocument(snippet);
        }
        catch (Exception error)
        {
            CodeWF.Toolkit.Logging.Logger.Warn($"[DropImage] {error}", error);
            Vm.SetStatus(T(Lang.WorkbenchView.ErrorMessageCannotOpenFile));
        }
    }

    private int NearestBlockIndex(float y)
    {
        if (_geometryPending) return -1;
        if (_scroll.Current is not { } scroll) return -1;
        var blocks = Blocks();
        if (blocks.Count == 0 || scroll.Children.Count < blocks.Count) return -1;
        for (var i = 0; i < blocks.Count; i++)
        {
            var rect = scroll.Children[i].GetBoundingClientRect();
            if (y < rect.Bottom) return i;
        }
        return blocks.Count - 1;
    }

    private void InsertIntoActiveDraft(string snippet)
    {
        if (_edit is null) return;
        var input = DraftInput();
        var caret = input is null ? _draft.Value.Length : Math.Min(input.SelectionStart, _draft.Value.Length);
        var value = _draft.Value;
        _draft.Value = value[..caret] + snippet + value[caret..];
        Vm.Markdown = _edit.Update(_draft.Value);
        if (input is not null)
        {
            Root?.RequestAfterLayout(() =>
            {
                if (_draft.Peek().Length >= caret + snippet.Length && DraftInput() == input)
                {
                    input.SetSelectionRange(caret + snippet.Length, caret + snippet.Length);
                }
            });
        }
    }

    private void AppendToDocument(string markdown)
    {
        var current = Vm.Markdown;
        Vm.Markdown = current.Length == 0 ? markdown : current.TrimEnd() + "\n\n" + markdown + "\n";
    }

    private async Task HandleImagePasteAsync()
    {
        if (Vm.ImagePasteMode == "skip") return;
        var clipboard = Root?.Input?.Clipboard;
        if (clipboard is null) return;
        try
        {
            var text = await clipboard.GetTextAsync();
            if (!string.IsNullOrWhiteSpace(text)) return;
            var image = await clipboard.GetImageAsync();
            if (image is null) return;
            var bytes = AwAUI.Imaging.PngCodec.Encode(image);
            if (Vm.ImagePasteMode == "file" && Vm.HasPath)
            {
                var relative = await Vm.SaveImageAttachmentAsync(bytes);
                if (relative is not null)
                {
                    AppendToDocument("![](" + relative + ")");
                    return;
                }
            }
            AppendToDocument("![](data:image/png;base64," + Convert.ToBase64String(bytes) + ")");
        }
        catch (Exception error)
        {
            CodeWF.Toolkit.Logging.Logger.Warn($"[ImagePaste] {error}", error);
        }
    }

    private void OnEditorKeyDown(KeyEvent e)
    {
        if (e.Key == "Escape") HideSelectionBar();
        if ((e.Key == "V" || e.Key == "v") && e.Modifiers.HasFlag(AwAUI.Platform.KeyModifiers.Control))
        {
            _ = HandleImagePasteAsync();
        }
        if (e.Key == "Tab" && e.Modifiers == AwAUI.Platform.KeyModifiers.None && DraftInput() is { IsComposing: false } indent)
        {
            var text = _draft.Peek();
            var caret = indent.SelectionStart;
            var column = caret == 0 ? 0 : caret - text.LastIndexOf('\n', caret - 1) - 1;
            var spaces = Vm.Writing.IndentSize - column % Vm.Writing.IndentSize;
            OnDraftInput(text[..caret] + new string(' ', spaces) + text[indent.SelectionEnd..]);
            Root?.RequestAfterLayout(() => indent.SetSelectionRange(caret + spaces, caret + spaces));
            e.PreventDefault();
            e.StopPropagation();
            return;
        }
        if (_slashVisible.Peek())
        {
            if (e.Key is "ArrowDown") { MoveSlashIndex(1); e.PreventDefault(); return; }
            if (e.Key is "ArrowUp") { MoveSlashIndex(-1); e.PreventDefault(); return; }
            if (e.Key == "Escape") { CloseSlashMenu(); e.PreventDefault(); return; }
            if (e.Key == "Enter" && !e.Modifiers.HasFlag(AwAUI.Platform.KeyModifiers.Control))
            {
                ApplySlash();
                e.PreventDefault();
                return;
            }
        }
        if (e.Key == "Enter" && e.Modifiers.HasFlag(AwAUI.Platform.KeyModifiers.Control))
        {
            ResetEditor();
            Invalidate();
            e.PreventDefault();
        }
        else if (e.Modifiers.HasFlag(AwAUI.Platform.KeyModifiers.Control) &&
                 e.Key is "b" or "B" or "i" or "I" && DraftInput() is { } input)
        {
            Vm.WrapSelection((_edit?.Start ?? 0) + input.SelectionStart,
                input.SelectionEnd - input.SelectionStart, e.Key is "b" or "B" ? "**" : "*");
            e.PreventDefault();
        }
        else if (e.Key == "Escape")
        {
            if (_edit is { } session) Vm.SetMarkdown(session.Original);
            ResetEditor();
            Invalidate();
            e.PreventDefault();
        }
    }

    private StreamMark.AwAUI.Rendering.MarkdownStyle BuildCellStyle(bool table = false) =>
        Vm.TypographyService.BuildMarkdownStyle(
            Vm.TypographyKey, Vm.ThemeService.IsDark, table ? Math.Max(11, _size.Value * 0.75) : _size.Value, _leading.Value / _size.Value);

    private string T(string key) => Vm.T(key);

    private void OpenSlashMenu(int offset)
    {
        _slashInsertOffset = offset;
        _slashQuery.Value = string.Empty;
        _slashVisible.Value = true;
        Invalidate();
    }

    private void CloseSlashMenu()
    {
        _slashVisible.Value = false;
        _slashQuery.Value = string.Empty;
        Invalidate();
    }

    private void ApplySlash()
    {
        var items = FilteredSlashItems();
        if (_slashIndex >= items.Count) _slashIndex = 0;
        CloseSlashMenu();
        if (items.Count == 0) return;
        var item = items[_slashIndex];
        var value = _draft.Value;
        var caret = Math.Min(_slashInsertOffset, value.Length);
        var start = caret > 0 && value[caret - 1] == '/' ? caret - 1 : caret;
        var end = Math.Min(caret + _slashQuery.Value.Length, value.Length);
        var insert = item.InsertKey is null ? item.Insert : T(item.InsertKey);
        var text = value[..start] + insert + value[end..];
        var target = start + (item.Caret >= 0 ? Math.Min(item.Caret, insert.Length) : insert.Length);
        _draft.Value = text;
        Vm.Markdown = _edit!.Update(text);
        Root?.RequestAfterLayout(() =>
        {
            if (_draft.Peek() == text && DraftInput() is { } input) input.SetSelectionRange(target, target);
        });
    }

    private int _slashIndex;

    private void MoveSlashIndex(int delta)
    {
        var items = FilteredSlashItems();
        if (items.Count == 0) return;
        _slashIndex = ((_slashIndex + delta) % items.Count + items.Count) % items.Count;
        Invalidate();
    }

    private System.Collections.Generic.IReadOnlyList<Vex.Core.Paste.SlashMenuItem> FilteredSlashItems()
    {
        var query = _slashQuery.Value;
        return query.Length == 0
            ? Vex.Core.Paste.SlashMenuItems.Default
            : Vex.Core.Paste.SlashMenuItems.Default.Where(item => T(item.Key).Contains(query, StringComparison.OrdinalIgnoreCase)).ToArray();
    }
}

internal sealed record InstantHitSegment(int Start, string Text, bool Hit);

internal sealed record BlockPreviewRequest(Vex.Modules.Workspace.ViewModels.InstantBlock Block, string Kind);

internal sealed record BlockMediaEditRequest(Vex.Modules.Workspace.ViewModels.InstantBlock Block, string Mode, string Url, string Label);
