using global::Avalonia;
using global::Avalonia.Controls;
using global::Avalonia.Controls.Primitives;
using global::Avalonia.Input;
using global::Avalonia.VisualTree;
using CodeWF.Avalonia.Markdown.Rendering;
using CodeWF.Avalonia.Markdown.Shared.Rendering;

namespace CodeWF.Avalonia.Markdown.Controls;

public partial class MarkdownViewer
{
    private void OnViewerPointerPressed(object? sender, PointerPressedEventArgs e)
    {
        if (_documentHost is null
            || e.GetCurrentPoint(this).Properties.PointerUpdateKind != PointerUpdateKind.LeftButtonPressed
            || IsLinkPointerSource(e)
            || IsInteractiveSelectionSource(e.Source as Visual))
        {
            return;
        }

        var documentPoint = e.GetPosition(_documentHost);
        
        
        
        
        
        if (!IsKeyboardFocusWithin)
        {
            global::Avalonia.Threading.Dispatcher.UIThread.Post(() => Focus());
        }
        var extending = e.KeyModifiers.HasFlag(KeyModifiers.Shift);
        if (_selectionController.Begin(documentPoint, extending))
        {
            _pointerSelectionState = new MarkdownPointerSelectionState(e.GetPosition(this));
            
            
            _nativeSelectionTextBlock = FindSelectableTextBlock(e.Source as Visual) is { } native
                && native.FindAncestorOfType<MarkdownTableGrid>() is null ? native : null;
            _isPointerSelecting = extending;
            UpdateSelectionState();
            if (extending) { e.Pointer.Capture(this); e.Handled = true; }
        }
    }

    private void OnViewerPointerMoved(object? sender, PointerEventArgs e)
    {
        if (_documentHost is null || _pointerSelectionState is not { } state)
        {
            return;
        }

        var properties = e.GetCurrentPoint(this).Properties;
        if (!properties.IsLeftButtonPressed)
        {
            _pointerSelectionState = null;
            _nativeSelectionTextBlock = null;
            _isPointerSelecting = false;
            e.Pointer.Capture(null);
            return;
        }

        if (!state.IsDragging(e.GetPosition(this)))
        {
            return;
        }

        if (!_isPointerSelecting
            && _nativeSelectionTextBlock is { } nativeTextBlock
            && IsPointerInside(nativeTextBlock, e))
        {
            return;
        }

        if (ResolveScrollHost() is { } scroll)
        {
            var pointer = e.GetPosition(scroll);
            var delta = pointer.Y < 0 ? Math.Max(-48, pointer.Y) : pointer.Y > scroll.Viewport.Height ? Math.Min(48, pointer.Y - scroll.Viewport.Height) : 0;
            if (delta != 0) { scroll.Offset = new Vector(scroll.Offset.X, Math.Clamp(scroll.Offset.Y + delta, 0, Math.Max(0, scroll.Extent.Height - scroll.Viewport.Height))); scroll.UpdateLayout(); }
        }
        if (_selectionController.Extend(e.GetPosition(_documentHost)))
        {
            _isPointerSelecting = true;
            e.Pointer.Capture(this);
            UpdateSelectionState();
            e.Handled = true;
            return;
        }

        if (_isPointerSelecting)
        {
            e.Handled = true;
        }
    }

    private void OnViewerPointerReleased(object? sender, PointerReleasedEventArgs e)
    {
        if (_pointerSelectionState is null)
        {
            return;
        }

        if (_isPointerSelecting)
        {
            e.Handled = true;
        }
        else
        {
            _selectionController.CommitClickWithoutDrag();
            UpdateSelectionState();
        }

        _pointerSelectionState = null;
        _nativeSelectionTextBlock = null;
        _isPointerSelecting = false;
        e.Pointer.Capture(null);
    }

    private void RefreshSelectionBlocks(bool preserveSelection = false)
    {
        
        
        
        
        
        var blocks = new List<MarkdownSelectionBlock>();
        foreach (var block in _renderedBlocks)
        {
            
            
            
            
            
            var tableControl = block.Control as MarkdownTableBlock
                ?? block.Control.GetVisualDescendants().OfType<MarkdownTableBlock>().FirstOrDefault();
            if (block.Kind == MarkdownBlockKind.Table && tableControl is not null)
            {
                var subIndex = 0;
                foreach (var cell in EnumerateTableCells(tableControl))
                {
                    var text = ExtractCellPlainText(cell);
                    if (text.Length == 0)
                    {
                        continue;
                    }

                    blocks.Add(new MarkdownSelectionBlock(
                        cell,
                        block.Start,
                        new MarkdownTextSpan(0, text.Length),
                        text,
                        subIndex++,
                        Grid.GetRow(cell),
                        Grid.GetColumn(cell)));
                }

                if (subIndex > 0)
                {
                    continue;
                }

                
                
            }

            var visuals = block.Control.GetVisualDescendants()
                .OfType<CodeWF.Avalonia.Markdown.Shared.Rendering.IMarkdownTextSelectionVisual>()
                .Where(visual => visual.PlainText.Length > 0)
                .ToList();
            if (visuals.Count > 0)
            {
                var subIndex = 0;
                foreach (var visual in visuals)
                {
                    blocks.Add(new MarkdownSelectionBlock(
                        (Control)visual,
                        block.Start,
                        new MarkdownTextSpan(0, visual.PlainText.Length),
                        visual.PlainText,
                        subIndex++));
                }

                continue;
            }

            blocks.Add(new MarkdownSelectionBlock(
                block.Control,
                block.Start,
                new MarkdownTextSpan(block.PlainTextStart, block.PlainTextEnd),
                block.PlainText));
        }

        _selectionController.SetBlocks(blocks, _documentHost, preserveSelection);
        UpdateSelectionState();
    }

        private static IEnumerable<Border> EnumerateTableCells(MarkdownTableBlock tableBlock)
    {
        var grid = tableBlock.GetVisualDescendants().OfType<MarkdownTableGrid>().FirstOrDefault();
        if (grid is null)
        {
            yield break;
        }

        foreach (var cell in grid.Children
            .OfType<Border>()
            .OrderBy(Grid.GetRow)
            .ThenBy(Grid.GetColumn))
        {
            yield return cell;
        }
    }

        private static string ExtractCellPlainText(Border cell)
    {
        var pieces = new List<string>();
        foreach (var descendant in cell.GetVisualDescendants())
        {
            if (descendant is MarkdownTextSegmentView segment && segment.PlainText.Length > 0)
            {
                pieces.Add(segment.PlainText);
            }
            else if (descendant is SelectableTextBlock textBlock)
            {
                var text = textBlock.Text;
                if (string.IsNullOrEmpty(text) && textBlock.Inlines is { } inlines)
                {
                    text = string.Join("", inlines.OfType<global::Avalonia.Controls.Documents.Run>()
                        .Select(run => run.Text ?? ""));
                }

                if (!string.IsNullOrEmpty(text))
                {
                    pieces.Add(text);
                }
            }
        }

        return string.Join("\n", pieces);
    }

        private bool _isSelectionRefreshQueued;

        private long _lastSelectionRefreshTick;

        private IDisposable? _selectionRefreshDeferral;

        private const int SelectionRefreshMinIntervalMs = 32;

        private void QueueSelectionBlocksRefresh()
    {
        if (_documentHost is null || _virtualizingHost is not { IsVirtualizing: true })
        {
            return;
        }

        if (_isSelectionRefreshQueued)
        {
            return;
        }

        _isSelectionRefreshQueued = true;
        var elapsed = Environment.TickCount64 - _lastSelectionRefreshTick;
        if (elapsed < SelectionRefreshMinIntervalMs)
        {
            _selectionRefreshDeferral?.Dispose();
            _selectionRefreshDeferral = global::Avalonia.Threading.DispatcherTimer.RunOnce(() =>
            {
                _selectionRefreshDeferral = null;
                _isSelectionRefreshQueued = false;
                QueueSelectionBlocksRefresh();
            }, TimeSpan.FromMilliseconds(SelectionRefreshMinIntervalMs - elapsed));
            return;
        }

        global::Avalonia.Threading.Dispatcher.UIThread.Post(() =>
        {
            _isSelectionRefreshQueued = false;
            RunDeferredSelectionBlocksRefresh();
        }, global::Avalonia.Threading.DispatcherPriority.Background);
    }

    private void RunDeferredSelectionBlocksRefresh()
    {
        if (_documentHost is null)
        {
            return;
        }

        
        _documentHost.UpdateLayout();
        _lastSelectionRefreshTick = Environment.TickCount64;
        RefreshSelectionBlocks(preserveSelection: true);
    }

    private void ResetSelectionState()
    {
        _selectionController.Clear();
        _pointerSelectionState = null;
        _nativeSelectionTextBlock = null;
        _isPointerSelecting = false;
        UpdateSelectionState();
    }

    private void UpdateSelectionState()
    {
        var selectedText = _selectionController.SelectedText;
        var hasSelection = !string.IsNullOrEmpty(selectedText);
        var changed = selectedText != SelectedText || hasSelection != HasSelection;
        SelectedText = selectedText;
        HasSelection = hasSelection;
        if (changed)
        {
            SelectionChanged?.Invoke(this, EventArgs.Empty);
        }
    }

    private static bool IsInteractiveSelectionSource(Visual? source)
    {
        for (var current = source; current is not null; current = current.GetVisualParent())
        {
            if (current is Button
                or MenuItem
                or CheckBox
                or ScrollBar
                or IMarkdownInteractiveVisual)
            {
                return true;
            }
        }

        return false;
    }

    private static bool IsPointerInside(Control control, PointerEventArgs e)
    {
        var point = e.GetPosition(control);
        return new Rect(control.Bounds.Size).Contains(point);
    }

    private static bool IsLinkPointerSource(PointerEventArgs e)
    {
        if (FindSelectableTextBlock(e.Source as Visual) is not { } textBlock)
        {
            return false;
        }

        string? url;
        return MarkdownLinkInteraction.TryGetLinkAtPointer(textBlock, e, out url);
    }

}
