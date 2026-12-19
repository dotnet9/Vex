using Avalonia;
using global::Avalonia.Controls;
using global::Avalonia.Controls.Presenters;
using global::Avalonia.VisualTree;
using global::Avalonia.Input;
using global::Avalonia.Input.Platform;
using global::Avalonia.Interactivity;
using global::Avalonia.Layout;
using global::Avalonia.Media;
using global::Avalonia.Platform.Storage;
using global::Avalonia.Styling;

using CodeWF.Avalonia.Markdown.Editor;
using CodeWF.Avalonia.Markdown.Controls;

using CodeWF.Avalonia.Markdown.Editor.Controls.Wysiwyg;
using CodeWF.Avalonia.Markdown.Core;
using CodeWF.Avalonia.Markdown.Core.Blocks;
using CodeWF.Avalonia.Markdown.Editor.Services;

namespace CodeWF.Avalonia.Markdown.Editor.Controls;

public partial class MarkdownLiveEditorView : UserControl
{
    private const string DefaultEditorBackgroundKey = "CodeWFMarkdownEditorBackgroundBrush";
    private const string DefaultEditorForegroundKey = "CodeWFMarkdownEditorForegroundBrush";
    private const string DefaultSeparatorKey = "CodeWFMarkdownEditorSeparatorBrush";

    private readonly MarkdownEditorOptions _options;
    private readonly IMarkdownEditorLocalizer _localizer;
    private readonly MarkdownBlockViewOptions _blockOptions;
    private readonly WindowedStackPanel _blockHost = new() { EstimatedItemHeight = 55, OverscanViewports = 1 };
    private readonly List<int> _hostIndices = [];
    private readonly List<Control> _blockViews = [];
    private readonly List<MarkdownBlockModel> _models = [];
    private readonly MarkdownBlockEditorCore _core;
    private readonly MarkdownLiveTextBuffer _textBuffer;
    private readonly Border _container;
    private readonly Canvas _reorderIndicatorHost;
    private readonly Border _paneHead;
    private readonly TextBlock _paneTitle;
    private readonly Border _chipHost;
    private readonly TextBlock _chipText = new();

    private bool _suppressChanged;
    private bool _autoPairEnabled = true;
    private int _activeIndex = -1;
    private readonly List<MarkdownLiveUndoEntry> _undo = [];
    private readonly List<MarkdownLiveUndoEntry> _redo = [];
    private MarkdownLiveEditorSnapshot _lastSnapshot = new(string.Empty, -1, 0, 0);
    private bool _restoringHistory;
    
    
    
    private long _lastUndoPush;
    private bool _undoSeparate = true;
    private const int UndoEntryLimit = 200;
    private const long UndoMemoryBudgetChars = 8_000_000;
        private bool _pendingBlankFocus;

    public static readonly StyledProperty<string?> ImageBasePathProperty =
        AvaloniaProperty.Register<MarkdownLiveEditorView, string?>(nameof(ImageBasePath));

        public string? ImageBasePath
    {
        get => GetValue(ImageBasePathProperty);
        set => SetValue(ImageBasePathProperty, value);
    }

        public static readonly StyledProperty<MarkdownSyntaxOptions?> SyntaxOptionsProperty =
        AvaloniaProperty.Register<MarkdownLiveEditorView, MarkdownSyntaxOptions?>(nameof(SyntaxOptions));
    public MarkdownSyntaxOptions? SyntaxOptions { get => GetValue(SyntaxOptionsProperty); set => SetValue(SyntaxOptionsProperty, value); }

        public static readonly StyledProperty<double> CodeFontSizeProperty =
        AvaloniaProperty.Register<MarkdownLiveEditorView, double>(nameof(CodeFontSize), 13);
    public double CodeFontSize { get => GetValue(CodeFontSizeProperty); set => SetValue(CodeFontSizeProperty, value); }
    public static readonly StyledProperty<bool> CodeWrapProperty = AvaloniaProperty.Register<MarkdownLiveEditorView, bool>(nameof(CodeWrap));
    public bool CodeWrap { get => GetValue(CodeWrapProperty); set => SetValue(CodeWrapProperty, value); }

        public static readonly StyledProperty<double> DocumentMaxWidthProperty =
        AvaloniaProperty.Register<MarkdownLiveEditorView, double>(nameof(DocumentMaxWidth), double.PositiveInfinity);
    public double DocumentMaxWidth { get => GetValue(DocumentMaxWidthProperty); set => SetValue(DocumentMaxWidthProperty, value); }
    public static readonly StyledProperty<Thickness> DocumentPaddingProperty =
        AvaloniaProperty.Register<MarkdownLiveEditorView, Thickness>(nameof(DocumentPadding), new Thickness(32, 20, 32, 48));
    public Thickness DocumentPadding { get => GetValue(DocumentPaddingProperty); set => SetValue(DocumentPaddingProperty, value); }

        public static readonly DirectProperty<MarkdownLiveEditorView, int> ContextSourceLineProperty =
        AvaloniaProperty.RegisterDirect<MarkdownLiveEditorView, int>(nameof(ContextSourceLine),
            editor => editor.ContextSourceLine, (editor, value) => editor.ContextSourceLine = value,
            defaultBindingMode: global::Avalonia.Data.BindingMode.OneWayToSource);
    private int _contextSourceLine = 1;
    public int ContextSourceLine
    {
        get => _contextSourceLine;
        set => SetAndRaise(ContextSourceLineProperty, ref _contextSourceLine, Math.Max(1, value));
    }

    private void UpdateContextSourceLine(Point position)
    {
        ContextSourceLine = 1;
        for (var i = 0; i < _blockViews.Count; i++)
        {
            var block = _blockViews[i];
            if (!block.IsEffectivelyVisible || block.Bounds.Width <= 0 || block.Bounds.Height <= 0
                || block.TranslatePoint(default, this) is not { } origin) continue;
            if (new Rect(origin, block.Bounds.Size).Contains(position))
            {
                ContextSourceLine = Math.Max(1, _models[i].SourceLine);
                return;
            }
        }
    }

        public void NavigateToSourceLine(int line, bool beginEdit = false)
    {
        if (_blockViews.Count == 0) return;
        var parsed = MarkdownBlockParser.Parse(Text);
        var index = parsed.FindLastIndex(model => model.SourceLine <= Math.Max(1, line));
        index = Math.Clamp(index, 0, _blockViews.Count - 1);
        if (index < 0) return;
        RevealBlock(index);
        if (beginEdit) FocusBlock(index);
    }

    public static readonly StyledProperty<double> DocumentBlockSpacingProperty =
        AvaloniaProperty.Register<MarkdownLiveEditorView, double>(nameof(DocumentBlockSpacing));
    public double DocumentBlockSpacing { get => GetValue(DocumentBlockSpacingProperty); set => SetValue(DocumentBlockSpacingProperty, value); }

    public MarkdownLiveEditorView()
        : this(new MarkdownEditorOptions(), null)
    {
    }

    public MarkdownLiveEditorView(
        MarkdownEditorOptions? options = null,
        IMarkdownEditorLocalizer? localizer = null)
    {
        _options = options ?? new MarkdownEditorOptions();
        _autoPairEnabled = _options.EnableAutoPair;
        _localizer = localizer ?? new MarkdownEditorLocalizer();
        _blockOptions = new MarkdownBlockViewOptions();

        _blockHost.Spacing = DocumentBlockSpacing;
        _blockHost.Margin = DocumentPadding;
        Focusable = true;

        BuildPaneHead(out _paneHead, out _chipHost, out _paneTitle);
        UpdatePaneHead();

        
        
        
        
        _reorderIndicatorHost = new Canvas { IsHitTestVisible = false, ZIndex = 20 };
        _container = new Border
        {
            MaxWidth = DocumentMaxWidth,
            Child = new Grid
            {
                Children = { _blockHost, _reorderIndicatorHost }
            }
        };
        
        
        
        
        this.AddHandler(PointerPressedEvent, (_, e) =>
        {
            try { CodeWF.Toolkit.Logging.Logger.Debug("live pressed src=" + e.Source?.GetType().Name); } catch { }
            if (e.Source is not Visual source) return;
            
            
            
            if (source.GetSelfAndVisualAncestors().OfType<global::Avalonia.Controls.Primitives.ScrollBar>().Any()) return;
            foreach (var view in _blockViews)
            {
                if (ReferenceEquals(source, view) || source.GetVisualAncestors().Contains(view)) return;
            }
            var nearest = FindNearestBlockIndex(e.GetCurrentPoint(_container).Position.Y);
            if (nearest >= 0)
            {
                FocusBlock(nearest);
                
                
                
                e.Handled = true;
            }
        }, RoutingStrategies.Tunnel);
        Content = BuildContent();

        _core = new MarkdownBlockEditorCore(_models);
        _textBuffer = new MarkdownLiveTextBuffer(_models);
        
        LayoutUpdated += (_, _) => TryConsumePendingBlankFocus();
        SetText(string.Empty);
        ActualThemeVariantChanged += (_, _) => ApplyThemedVisuals();
        AttachedToVisualTree += (_, _) => ApplyThemedVisuals();
        ApplyThemedVisuals();
        InitializeDocumentSelection();
        InitializeSearch();
        
        
        global::Avalonia.Input.DragDrop.SetAllowDrop(this, true);
        AddHandler(global::Avalonia.Input.DragDrop.DragOverEvent, OnImageFileDragOver);
        AddHandler(global::Avalonia.Input.DragDrop.DropEvent, OnImageFileDrop);
        AddHandler(KeyDownEvent, (_, e) =>
        {
            if (e.KeyModifiers == KeyModifiers.Control && e.Key is Key.Z or Key.Y)
            {
                ApplyAction(e.Key == Key.Z ? MarkdownEditorAction.Undo : MarkdownEditorAction.Redo);
                e.Handled = true;
            }
        }, RoutingStrategies.Tunnel);
    }

        public event EventHandler<string>? MarkdownChanged;

        public event EventHandler<Shared.Rendering.MarkdownLinkClickEventArgs>? LinkActivated;

        public event EventHandler<MarkdownCaretEventArgs>? SelectionChanged;

        public event EventHandler<MarkdownEditorAction>? ActionRequested;

        public static readonly StyledProperty<string?> HeaderTextProperty =
        AvaloniaProperty.Register<MarkdownLiveEditorView, string?>(nameof(HeaderText));

        public static readonly StyledProperty<string?> ChipTextProperty =
        AvaloniaProperty.Register<MarkdownLiveEditorView, string?>(nameof(ChipText), "Markdown");

        public static readonly StyledProperty<string> EditorBackgroundKeyProperty =
        AvaloniaProperty.Register<MarkdownLiveEditorView, string>(nameof(EditorBackgroundKey), DefaultEditorBackgroundKey);

        public static readonly StyledProperty<string> EditorForegroundKeyProperty =
        AvaloniaProperty.Register<MarkdownLiveEditorView, string>(nameof(EditorForegroundKey), DefaultEditorForegroundKey);

    public string? HeaderText
    {
        get => GetValue(HeaderTextProperty);
        set => SetValue(HeaderTextProperty, value);
    }

    public string? ChipText
    {
        get => GetValue(ChipTextProperty);
        set => SetValue(ChipTextProperty, value);
    }

    public string EditorBackgroundKey
    {
        get => GetValue(EditorBackgroundKeyProperty);
        set => SetValue(EditorBackgroundKeyProperty, value);
    }

    public string EditorForegroundKey
    {
        get => GetValue(EditorForegroundKeyProperty);
        set => SetValue(EditorForegroundKeyProperty, value);
    }

        public bool EnableAutoPair
    {
        get => _autoPairEnabled;
        set => _autoPairEnabled = value;
    }

        public static readonly StyledProperty<double> EditorFontSizeProperty =
        AvaloniaProperty.Register<MarkdownLiveEditorView, double>(nameof(EditorFontSize), 15);

        public static readonly StyledProperty<IBrush?> TableHeaderBackgroundBrushProperty =
        AvaloniaProperty.Register<MarkdownLiveEditorView, IBrush?>(nameof(TableHeaderBackgroundBrush));

    public IBrush? TableHeaderBackgroundBrush
    {
        get => GetValue(TableHeaderBackgroundBrushProperty);
        set => SetValue(TableHeaderBackgroundBrushProperty, value);
    }

    public double EditorFontSize
    {
        get => GetValue(EditorFontSizeProperty);
        set => SetValue(EditorFontSizeProperty, value);
    }

    public static readonly StyledProperty<FontFamily> CodeFontFamilyProperty =
        AvaloniaProperty.Register<MarkdownLiveEditorView, FontFamily>(nameof(CodeFontFamily), MarkdownWysiwygPalette.CodeFontFamily);
        public FontFamily CodeFontFamily
    {
        get => GetValue(CodeFontFamilyProperty);
        set => SetValue(CodeFontFamilyProperty, value);
    }

    public static readonly StyledProperty<string?> TypographyThemeProperty =
        AvaloniaProperty.Register<MarkdownLiveEditorView, string?>(nameof(TypographyTheme));
    public static readonly StyledProperty<string?> TypographySizeProperty =
        AvaloniaProperty.Register<MarkdownLiveEditorView, string?>(nameof(TypographySize));
    public string? TypographyTheme
    {
        get => GetValue(TypographyThemeProperty);
        set => SetValue(TypographyThemeProperty, value);
    }
    public string? TypographySize
    {
        get => GetValue(TypographySizeProperty);
        set => SetValue(TypographySizeProperty, value);
    }

        public IBrush TextBrush => _blockOptions.TextBrush;

        public IBrush MutedBrush => _blockOptions.MutedBrush;

        public IBrush AccentBrush => _blockOptions.AccentBrush;

        public IBrush CodeBrush => _blockOptions.CodeBrush;

        public IBrush LinkBrush => _blockOptions.LinkBrush;

        public IBrush CodeBackgroundBrush => _blockOptions.CodeBackgroundBrush;

        public IBrush SeparatorBrush => _blockOptions.SeparatorBrush;

        public string Text => _textBuffer.Text;

        public int BlockCount => _models.Count;

        public int ActiveBlockIndex => _activeIndex;

    public string SelectedText => _documentSelection is { } range ? Text.Substring(range.Start, range.Length) : ActiveTextBox?.SelectedText ?? string.Empty;
    private TextBox? ActiveTextBox => _activeIndex >= 0 && _activeIndex < _blockViews.Count ? FindActiveEditor(_blockViews[_activeIndex]) : null;
    private TextBox? SelectionTextBox => _activeIndex >= 0 && _activeIndex < _blockViews.Count ? FindBlockView(_blockViews[_activeIndex])?.EditingInput : null;
    public bool CanUndo => _undo.Count > 0;
    public bool CanRedo => _redo.Count > 0;
    public bool Undo() => CanUndo && ChangeHistory(_undo, _redo, undo: true);
    public bool Redo() => CanRedo && ChangeHistory(_redo, _undo, undo: false);

        public (int Start, int Length) Selection
    {
        get
        {
            if (_documentSelection is { } range) return range;
            if (_activeIndex < 0 || _activeIndex >= _models.Count) return (0, 0);
            if (_models[_activeIndex].Kind == MarkdownBlockKind.Table
                && _activeIndex < _blockViews.Count
                && FindTableView(_blockViews[_activeIndex]) is { } table
                && GetTableSelection(table) is { } tableSelection) return tableSelection;
            var found = GetContentStart(_activeIndex);
            var box = SelectionTextBox;
            var start = Math.Min(box?.SelectionStart ?? 0, box?.SelectionEnd ?? 0);
            return (Math.Min(_selectionMappedLength, found + start), Math.Abs((box?.SelectionEnd ?? 0) - (box?.SelectionStart ?? 0)));
        }
    }

    public MarkdownLiveEditorState CaptureState()
    {
        var current = CaptureSnapshot();
        var undo = _undo.ToArray();
        var redo = _redo.ToArray();
        return new MarkdownLiveEditorState(current, [], [])
        {
            InternalUndo = undo,
            InternalRedo = redo,
            UndoMaterializer = () => MaterializeHistory(undo, current.Text, reverse: true),
            RedoMaterializer = () => MaterializeHistory(redo, current.Text, reverse: false),
        };
    }

    public void RestoreState(MarkdownLiveEditorState state)
    {
        RestoreSnapshot(state.Current);
        if (state.InternalUndo is { } undo && CanRestoreInternal(undo)
            && (state.InternalRedo is null || CanRestoreInternal(state.InternalRedo)))
        {
            _undo.Clear(); _undo.AddRange(undo.Cast<MarkdownLiveUndoEntry>());
            _redo.Clear();
            if (state.InternalRedo is { } redo) _redo.AddRange(redo.Cast<MarkdownLiveUndoEntry>());
        }
        else
        {
            var undoSnapshots = state.UndoMaterializer?.Invoke() ?? state.Undo;
            var redoSnapshots = state.RedoMaterializer?.Invoke() ?? state.Redo;
            _undo.Clear(); foreach (var snapshot in undoSnapshots) _undo.Add(new SnapshotEntry(snapshot));
            _redo.Clear(); foreach (var snapshot in redoSnapshots) _redo.Add(new SnapshotEntry(snapshot));
        }
        _undoSeparate = true;
        TrimUndo();
    }

    private bool CanRestoreInternal(IReadOnlyList<object> entries) => entries.All(entry =>
        entry is not TextEditEntry text || _models.Contains(text.Model));

    private static IReadOnlyList<MarkdownLiveEditorSnapshot> MaterializeHistory(
        IReadOnlyList<MarkdownLiveUndoEntry> entries, string currentText, bool reverse)
    {
        var texts = new string[entries.Count];
        var text = currentText;
        if (reverse)
        {
            for (var i = entries.Count - 1; i >= 0; i--)
            {
                var entry = entries[i];
                if (entry is SnapshotEntry snapshot)
                {
                    text = snapshot.Snapshot.Text;
                    texts[i] = text;
                }
                else if (entry is TextEditEntry edit)
                {
                    var index = FindHistoryText(text, edit.NewText, edit.Offset, edit.Before.ActiveBlock);
                    if (index >= 0) text = text.Remove(index, edit.NewText.Length).Insert(index, edit.OldText);
                    texts[i] = text;
                }
            }
        }
        else
        {
            for (var i = 0; i < entries.Count; i++)
            {
                var entry = entries[i];
                if (entry is SnapshotEntry snapshot)
                {
                    text = snapshot.Snapshot.Text;
                    texts[i] = text;
                }
                else if (entry is TextEditEntry edit)
                {
                    var index = FindHistoryText(text, edit.OldText, edit.Offset, edit.Before.ActiveBlock);
                    if (index >= 0) text = text.Remove(index, edit.OldText.Length).Insert(index, edit.NewText);
                    texts[i] = text;
                }
            }
        }
        return texts.Select((value, index) =>
        {
            MarkdownLiveEditorPosition position;
            if (entries[index] is TextEditEntry edit)
                position = reverse ? edit.Before : edit.After;
            else
            {
                var snapshot = ((SnapshotEntry)entries[index]).Snapshot;
                position = new MarkdownLiveEditorPosition(snapshot.ActiveBlock, snapshot.SelectionStart, snapshot.SelectionEnd);
            }
            return new MarkdownLiveEditorSnapshot(value, position.ActiveBlock, position.SelectionStart, position.SelectionEnd);
        }).ToArray();
    }

    private static int FindHistoryText(string text, string expected, int offset, int blockIndex)
    {
        if (expected.Length == 0) return Math.Clamp(offset, 0, text.Length);
        var models = MarkdownBlockParser.Parse(text);
        if (blockIndex >= 0 && blockIndex < models.Count)
        {
            var content = GetModelText(models[blockIndex]);
            if (string.Equals(content, expected, StringComparison.Ordinal))
            {
                var (_, spans) = MarkdownBlockParser.WriteWithSpans(models);
                var spanIndex = spans.FindLastIndex(span => span.FirstBlockIndex <= blockIndex);
                if (spanIndex >= 0)
                {
                    var span = spans[spanIndex];
                    var blockOffset = text.IndexOf(content, span.Start, span.Length, StringComparison.Ordinal);
                    if (blockOffset >= 0) return blockOffset;
                }
            }
        }
        var index = text.IndexOf(expected, Math.Clamp(offset, 0, text.Length), StringComparison.Ordinal);
        if (index >= 0) return index;
        index = text.IndexOf(expected, StringComparison.Ordinal);
        if (index < 0) return -1;
        var nearest = index;
        var distance = Math.Abs(index - offset);
        while ((index = text.IndexOf(expected, index + 1, StringComparison.Ordinal)) >= 0)
        {
            var candidate = Math.Abs(index - offset);
            if (candidate < distance) { nearest = index; distance = candidate; }
        }
        return nearest;
    }

    private MarkdownLiveEditorSnapshot CaptureSnapshot()
    {
        var (materializer, length) = _textBuffer.CaptureText();
        return new(materializer, length, _activeIndex,
            SelectionTextBox?.SelectionStart ?? 0, SelectionTextBox?.SelectionEnd ?? 0);
    }

    private MarkdownLiveEditorPosition CapturePosition() =>
        new(_activeIndex, SelectionTextBox?.SelectionStart ?? 0, SelectionTextBox?.SelectionEnd ?? 0);

    private void RestorePosition(MarkdownLiveEditorPosition position)
    {
        if (position.ActiveBlock < 0 || position.ActiveBlock >= _models.Count) return;
        FocusBlock(position.ActiveBlock);
        if (ActiveTextBox is not { } box) return;
        var length = box.Text?.Length ?? 0;
        box.CaretIndex = Math.Clamp(position.SelectionEnd, 0, length);
        box.SelectionStart = Math.Clamp(position.SelectionStart, 0, length);
        box.SelectionEnd = Math.Clamp(position.SelectionEnd, 0, length);
        _lastSnapshot = CaptureSnapshot();
    }

    private void RestoreSnapshot(MarkdownLiveEditorSnapshot snapshot)
    {
        _restoringHistory = true;
        try
        {
            if (!string.Equals(Text, snapshot.Text, StringComparison.Ordinal)) SetText(snapshot.Text);
            RestorePosition(new MarkdownLiveEditorPosition(snapshot.ActiveBlock, snapshot.SelectionStart, snapshot.SelectionEnd));
            _lastSnapshot = CaptureSnapshot();
        }
        finally { _restoringHistory = false; }
    }

        public void SetText(string? markdown) => SetText(markdown, ImageBasePath);

        private int _asyncParseGeneration;

        private const int AsyncParseThreshold = 200_000;

    public void SetText(string? markdown, string? imageBasePath)
    {
        var sw = System.Diagnostics.Stopwatch.StartNew();
        CodeWF.Toolkit.Logging.Logger.Debug("SetText len=" + (markdown?.Length ?? -1));
        ContextSourceLine = 1;
        _suppressChanged = true;
        
        
        
        foreach (var wrapper in _blockViews)
        {
            if (FindBlockView(wrapper) is not { } blockView || !blockView.IsEditing) continue;
            blockView.EditingInput?.RaiseEvent(new KeyEventArgs
            {
                RoutedEvent = InputElement.KeyDownEvent,
                Source = blockView.EditingInput,
                Key = Key.Escape,
            });
        }
        if (markdown?.Length > AsyncParseThreshold)
        {
            
            
            
            
            
            var generation = ++_asyncParseGeneration;
            var pending = markdown;
            var pendingBasePath = imageBasePath;
            AsyncParseStarted?.Invoke(this, new AsyncParseEventArgs(pending.Length));
            System.Threading.Tasks.Task.Run(() =>
            {
                var models = MarkdownBlockParser.Parse(pending);
                global::Avalonia.Threading.Dispatcher.UIThread.Post(() =>
                {
                    var stale = generation != _asyncParseGeneration;
                    AsyncParseFinished?.Invoke(this, new AsyncParseEventArgs(pending!.Length, stale));
                    if (stale)
                    {
                        return;
                    }
                    ApplyParsedDocument(models, pending, pendingBasePath!, sw);
                }, global::Avalonia.Threading.DispatcherPriority.Background);
            });
            return;
        }
        try
        {
            ClearDocumentSelection();
            _selectionContentStarts = null;
            ImageBasePath = imageBasePath;
            _models.Clear();
            _activeIndex = -1;
            _models.AddRange(MarkdownBlockParser.Parse(markdown));
            var parseMs = sw.ElapsedMilliseconds;
            
            
            
            
            
            
            _core.EnsureFirstBlock();
            _textBuffer.Reset();
            RebuildBlocks();
            CodeWF.Toolkit.Logging.Logger.Debug(
                $"SetText 分解 len={markdown?.Length ?? -1} parse={parseMs}ms rebuild={sw.ElapsedMilliseconds - parseMs}ms 总={sw.ElapsedMilliseconds}ms 块数={_models.Count}");
            if (_models.Count == 1 && _models[0].Kind == MarkdownBlockKind.Paragraph && _models[0].Text.Length == 0)
            {
                _pendingBlankFocus = true;
                TryConsumePendingBlankFocus();
            }
            else
            {
                _pendingBlankFocus = false;
            }
            if (!_restoringHistory) { _undo.Clear(); _redo.Clear(); _undoSeparate = true; }
            _lastSnapshot = CaptureSnapshot();
        }
        finally
        {
            _suppressChanged = false;
        }
    }

        private void ApplyParsedDocument(
        System.Collections.Generic.IReadOnlyList<MarkdownBlockModel> models,
        string markdown,
        string imageBasePath,
        System.Diagnostics.Stopwatch sw)
    {
        _suppressChanged = true;
        try
        {
            ClearDocumentSelection();
            _selectionContentStarts = null;
            ImageBasePath = imageBasePath;
            _models.Clear();
            _activeIndex = -1;
            _models.AddRange(models);
            var parseMs = sw.ElapsedMilliseconds;
            _core.EnsureFirstBlock();
            _textBuffer.Reset();
            RebuildBlocks();
            CodeWF.Toolkit.Logging.Logger.Debug(
                $"SetText 分解(异步) len={markdown?.Length ?? -1} parse+等待={parseMs}ms rebuild={sw.ElapsedMilliseconds - parseMs}ms 总={sw.ElapsedMilliseconds}ms 块数={_models.Count}");
            if (_models.Count == 1 && _models[0].Kind == MarkdownBlockKind.Paragraph && _models[0].Text.Length == 0)
            {
                _pendingBlankFocus = true;
                TryConsumePendingBlankFocus();
            }
            else
            {
                _pendingBlankFocus = false;
            }
            if (!_restoringHistory) { _undo.Clear(); _redo.Clear(); _undoSeparate = true; }
            _lastSnapshot = CaptureSnapshot();
        }
        finally
        {
            _suppressChanged = false;
        }
    }

        private void TryConsumePendingBlankFocus()
    {
        if (!_pendingBlankFocus || !this.IsAttachedToVisualTree() || !IsEffectivelyVisible) return;
        _pendingBlankFocus = false;
        FocusBlock(0);
    }

        public void FocusBlankIfBlank()
    {
        if (!this.IsAttachedToVisualTree() || !IsEffectivelyVisible) return;
        if (_models.Count == 1 && _models[0].Kind == MarkdownBlockKind.Paragraph && _models[0].Text.Length == 0)
        {
            FocusBlock(0);
        }
    }

        public void ApplyExternalEdit(string markdown, int start, int length)
    {
        
        
        var editor = _activeIndex >= 0 && _activeIndex < _blockViews.Count ? FindActiveEditor(_blockViews[_activeIndex]) : null;
        var caret = editor?.CaretIndex ?? 0;
        _undoSeparate = true;
        ClearDocumentSelection();
        ApplyExternalEditCore(markdown ?? string.Empty);
        
        var nextEditSeparate = true;
        if (editor is not null && _activeIndex >= 0 && _activeIndex < _blockViews.Count
            && ReferenceEquals(FindActiveEditor(_blockViews[_activeIndex]), editor))
        {
            var maxLength = editor.Text?.Length ?? 0;
            editor.CaretIndex = Math.Clamp(caret, 0, maxLength);
            editor.SelectionStart = editor.CaretIndex;
            editor.SelectionEnd = editor.CaretIndex;
        }
        RaiseChanged();
        _undoSeparate = nextEditSeparate;
    }

        private static List<(int FirstIndex, List<MarkdownBlockModel> Models)> SplitGroups(List<MarkdownBlockModel> models)
    {
        var groups = new List<(int FirstIndex, List<MarkdownBlockModel> Models)>();
        for (var i = 0; i < models.Count;)
        {
            var source = models[i].Source;
            var first = i;
            var group = new List<MarkdownBlockModel> { models[i] };
            i++;
            while (source is not null && i < models.Count && ReferenceEquals(models[i].Source, source))
            {
                group.Add(models[i]);
                i++;
            }
            groups.Add((first, group));
        }
        return groups;
    }

    private static bool CanonicalGroupEquals(List<MarkdownBlockModel> oldGroup, List<MarkdownBlockModel> newGroup) =>
        oldGroup.Count == newGroup.Count
        && string.Equals(MarkdownBlockParser.WriteCanonical(oldGroup), MarkdownBlockParser.WriteCanonical(newGroup), StringComparison.Ordinal);

        private static void CopyGroupIdentity(List<MarkdownBlockModel> oldGroup, List<MarkdownBlockModel> newGroup)
    {
        var source = newGroup.Count > 0 ? newGroup[0].Source : null;
        var sourceLine = newGroup.Count > 0 ? newGroup[0].SourceLine : 1;
        foreach (var model in oldGroup)
        {
            model.Source = source;
            model.SourceLine = sourceLine;
        }
    }

    private void ApplyExternalEditCore(string markdown)
    {
        var newModels = MarkdownBlockParser.Parse(markdown);
        var oldGroups = SplitGroups(_models);
        var newGroups = SplitGroups(newModels);

        var prefix = 0;
        while (prefix < oldGroups.Count && prefix < newGroups.Count
            && CanonicalGroupEquals(oldGroups[prefix].Models, newGroups[prefix].Models))
        {
            prefix++;
        }
        var oldEnd = oldGroups.Count;
        var newEnd = newGroups.Count;
        while (oldEnd > prefix && newEnd > prefix
            && CanonicalGroupEquals(oldGroups[oldEnd - 1].Models, newGroups[newEnd - 1].Models))
        {
            oldEnd--;
            newEnd--;
        }
        for (var g = 0; g < prefix; g++) CopyGroupIdentity(oldGroups[g].Models, newGroups[g].Models);
        for (int g = oldEnd, n = newEnd; g < oldGroups.Count; g++, n++) CopyGroupIdentity(oldGroups[g].Models, newGroups[n].Models);

        var removeStart = prefix < oldGroups.Count ? oldGroups[prefix].FirstIndex : _models.Count;
        var removeEnd = oldEnd < oldGroups.Count ? oldGroups[oldEnd].FirstIndex : _models.Count;
        var middle = new List<MarkdownBlockModel>();
        for (var g = prefix; g < newEnd; g++) middle.AddRange(newGroups[g].Models);

        var removedCount = removeEnd - removeStart;
        _models.RemoveRange(removeStart, removedCount);
        _models.InsertRange(removeStart, middle);
        
        for (var i = 0; i < removedCount; i++) HostRemoveModel(removeStart);
        for (var i = 0; i < middle.Count; i++) HostInsertModel(removeStart + i);

        
        if (_activeIndex >= removeStart && _activeIndex < removeEnd)
        {
            _activeIndex = -1;
        }
        else if (_activeIndex >= removeEnd)
        {
            _activeIndex += middle.Count - removedCount;
        }
    }

        public void InsertText(string text)
    {
        if (_documentSelection is not null) { ReplaceDocumentSelection(text); return; }
        if (string.IsNullOrEmpty(text))
        {
            return;
        }

        if (_activeIndex >= 0 && _activeIndex < _models.Count)
        {
            if (FindBlockView(_blockViews[_activeIndex]) is { } view)
            {
                view.InsertText(text);
            }
            return;
        }

        _models.Add(new MarkdownBlockModel { Kind = MarkdownBlockKind.Paragraph, Text = text });
        RebuildBlocks();
        RaiseChanged();
    }

        public async Task CopyPlainTextAsync()
    {
        var text = MarkdownTextRunParser.ToPlainText(
            SelectedText.Length > 0
                ? MarkdownTextRunParser.Parse(SelectedText)
                : _activeIndex >= 0 && _activeIndex < _models.Count ? MarkdownTextRunParser.Parse(_models[_activeIndex].Text)
                : []);

        if (text.Length == 0)
        {
            text = Text;
        }

        if (TopLevel.GetTopLevel(this)?.Clipboard is { } clipboard)
        {
            await clipboard.SetTextAsync(text);
        }
    }

        public Task ExecuteAsync(MarkdownEditorAction action)
    {
        ActionRequested?.Invoke(this, action);
        ApplyAction(action);
        return Task.CompletedTask;
    }

        public sealed record MarkdownClipboardImage(string? SourceFilePath, byte[] PngBytes);

        public Func<MarkdownClipboardImage, Task<string?>>? ClipboardImageSaver { get; set; }

        public IMarkdownHtmlPasteConverter? HtmlPasteConverter { get; set; }

        public event EventHandler<MarkdownHtmlPasteCompletedEventArgs>? HtmlPasteCompleted;

        private async Task<bool> HandleClipboardPasteAsync()
    {
        if (await HandleClipboardImagePasteAsync())
        {
            return true;
        }

        var converter = HtmlPasteConverter;
        if (converter is null) return false;
        var clipboard = TopLevel.GetTopLevel(this)?.Clipboard;
        if (clipboard is null) return false;
        try
        {
            var html = await MarkdownClipboardHtmlReader.TryReadHtmlAsync(clipboard);
            if (string.IsNullOrWhiteSpace(html)) return false;
            var result = converter.Html2MarkdownWithIssues(html);
            if (string.IsNullOrWhiteSpace(result.Markdown)) return false;
            InsertText(result.Markdown);
            HtmlPasteCompleted?.Invoke(this, new MarkdownHtmlPasteCompletedEventArgs(result.Issues.Count) { Issues = result.Issues });
            return true;
        }
        catch (Exception ex)
        {
            CodeWF.Toolkit.Logging.Logger.Warn($"[MarkdownLiveEditorView] {ex}", ex);
            
            return false;
        }
    }

    private async Task<bool> HandleClipboardImagePasteAsync()
    {
        var saver = ClipboardImageSaver;
        if (saver is null) return false;
        var clipboard = TopLevel.GetTopLevel(this)?.Clipboard;
        if (clipboard is null) return false;
        try
        {
            using var data = await clipboard.TryGetDataAsync();
            if (data is null) return false;
            foreach (var item in data.Items)
            {
                
                if (item.Contains(DataFormat.File)
                    && await item.TryGetValueAsync(DataFormat.File) is { } file
                    && file.Path is { IsFile: true } fileUri && IsImagePath(fileUri.LocalPath))
                {
                    return await CommitClipboardImageAsync(new MarkdownClipboardImage(fileUri.LocalPath, []), saver);
                }
                
                if (item.Contains(DataFormat.Bitmap)
                    && await item.TryGetValueAsync(DataFormat.Bitmap) is { } bitmap)
                {
                    using var output = new MemoryStream();
                    bitmap.Save(output);
                    return await CommitClipboardImageAsync(new MarkdownClipboardImage(null, output.ToArray()), saver);
                }
            }
        }
        catch (Exception ex)
        {
            CodeWF.Toolkit.Logging.Logger.Warn($"[MarkdownLiveEditorView] {ex}", ex);
            
        }
        return false;
    }

    private async Task<bool> CommitClipboardImageAsync(MarkdownClipboardImage image, Func<MarkdownClipboardImage, Task<string?>> saver)
    {
        var path = await saver(image);
        if (string.IsNullOrEmpty(path)) return false;
        InsertText($"![]({path})");
        return true;
    }

    private static bool IsImagePath(string path) => Path.GetExtension(path) is ".png" or ".jpg" or ".jpeg" or ".gif"
        or ".bmp" or ".webp" or ".svg" or ".ico" or ".avif";

    

    private void OnImageFileDragOver(object? sender, DragEventArgs e)
    {
        if (FindFirstImageFilePath(e) is null)
        {
            return;
        }

        e.DragEffects = DragDropEffects.Copy;
        e.Handled = true;
    }

    private void OnImageFileDrop(object? sender, DragEventArgs e)
    {
        if (FindFirstImageFilePath(e) is null)
        {
            return;
        }

        e.DragEffects = DragDropEffects.Copy;
        e.Handled = true;
        _ = InsertImageFileAtDropAsync(e);
    }

    internal static string? FindFirstImageFilePath(DragEventArgs e)
    {
        var files = e.DataTransfer.TryGetFiles();
        if (files is null)
        {
            return null;
        }

        foreach (var item in files)
        {
            var path = item.TryGetLocalPath();
            if (!string.IsNullOrWhiteSpace(path) && File.Exists(path) && IsImagePath(path))
            {
                return path;
            }
        }

        return null;
    }

    private async Task InsertImageFileAtDropAsync(DragEventArgs e)
    {
        var path = FindFirstImageFilePath(e);
        if (path is null)
        {
            return;
        }

        
        var index = FindNearestBlockIndex(e.GetPosition(_container).Y);
        if (index >= 0)
        {
            FocusBlock(index);
            FindBlockView(_blockViews[index])?.BeginEdit(
                FindBlockView(_blockViews[index])?.GetPositionTextOffset(e.GetPosition(FindBlockView(_blockViews[index])!)) ?? 0);
        }

        await InsertImageFileAsync(path);
    }

        internal async Task InsertImageFileAsync(string filePath)
    {
        var saver = ClipboardImageSaver;
        var path = saver is null
            ? filePath
            : await saver(new MarkdownClipboardImage(filePath, []));
        if (string.IsNullOrEmpty(path))
        {
            return;
        }

        InsertText($"![]({path})");
    }

        private int FindNearestBlockIndex(double y)
    {
        if (_blockViews.Count == 0) return -1;
        int nearest = -1;
        double best = double.MaxValue;
        for (var i = 0; i < _blockViews.Count; i++)
        {
            var top = _blockViews[i].TranslatePoint(new Point(0, 0), _container);
            if (top is not { } origin) continue;
            var bottom = origin.Y + _blockViews[i].Bounds.Height;
            if (y >= origin.Y && y <= bottom) return i;
            var distance = y < origin.Y ? origin.Y - y : y - bottom;
            if (distance < best) { best = distance; nearest = i; }
        }
        return nearest;
    }

        public void FocusLastParagraph()
    {
        if (_blockViews.Count == 0) return;
        FocusBlock(_blockViews.Count - 1);
    }

    public void FocusBlock(int index)
    {
        CodeWF.Toolkit.Logging.Logger.Debug("FocusBlock index=" + index);
        if (index < 0 || index >= _blockViews.Count)
        {
            return;
        }

        _activeIndex = index;
        RevealBlock(index);
        var found = FindBlockView(_blockViews[index]);
        CodeWF.Toolkit.Logging.Logger.Debug($"FocusBlock found={found is not null} lazyAttached={this.IsAttachedToVisualTree()} lazyVisible={IsEffectivelyVisible}");
        found?.BeginEditAtEnd();

        RaiseSelectionChanged();
    }

    public void FocusEditor()
    {
        if (_models.Count == 0)
        {
            return;
        }

        FocusBlock(Math.Clamp(_activeIndex < 0 ? 0 : _activeIndex, 0, _models.Count - 1));
    }

    #region 视图构建
    protected override void OnPropertyChanged(AvaloniaPropertyChangedEventArgs change)
    {
        base.OnPropertyChanged(change);
        if (_paneHead is null) return;
        if (change.Property == ContextMenuProperty)
        {
            _blockOptions.IsDefaultContextMenuEnabled = ContextMenu is null;
            RebuildPreservingEdit();
        }
        if (change.Property == SyntaxOptionsProperty)
        {
            _blockOptions.SyntaxOptions = SyntaxOptions;
            RebuildPreservingEdit();
        }
        if (change.Property == DocumentBlockSpacingProperty) _blockHost.Spacing = DocumentBlockSpacing;
        if (change.Property == DocumentPaddingProperty) _blockHost.Margin = DocumentPadding;
        if (change.Property == DocumentMaxWidthProperty && _container is not null) _container.MaxWidth = DocumentMaxWidth;
        if (change.Property == HeaderTextProperty || change.Property == ChipTextProperty) UpdatePaneHead();
        if (change.Property == ImageBasePathProperty)
        {
            _blockOptions.ImageBasePath = ImageBasePath;
            if (!_suppressChanged) RebuildPreservingEdit();
        }
        if (change.Property == EditorFontSizeProperty || change.Property == CodeFontSizeProperty || change.Property == CodeWrapProperty || change.Property == FontFamilyProperty) RebuildPreservingEdit();
        if (change.Property == CodeFontFamilyProperty)
        {
            _blockOptions.CodeFontFamily = CodeFontFamily;
            RebuildPreservingEdit();
        }
        if (change.Property == TableHeaderBackgroundBrushProperty)
        {
            _blockOptions.TableHeaderBackgroundBrush = TableHeaderBackgroundBrush;
            RebuildPreservingEdit();
        }
        if (change.Property == TypographyThemeProperty || change.Property == TypographySizeProperty)
        {
            _blockOptions.TypographyTheme = TypographyTheme;
            _blockOptions.TypographySize = TypographySize;
            RebuildPreservingEdit();
        }
        if (change.Property == EditorBackgroundKeyProperty || change.Property == EditorForegroundKeyProperty) ApplyThemedVisuals();
    }


    private Control BuildContent()
    {
        
        var host = new Grid { RowDefinitions = new RowDefinitions("Auto,*"), Background = Brushes.Transparent };
        host.Children.Add(_paneHead);

        var scroll = new ScrollViewer
        {
            Classes = { "MdEditorScroll" },
            HorizontalScrollBarVisibility = global::Avalonia.Controls.Primitives.ScrollBarVisibility.Disabled,
            VerticalScrollBarVisibility = global::Avalonia.Controls.Primitives.ScrollBarVisibility.Auto,
            
            Background = global::Avalonia.Media.Brushes.Transparent,
            Content = _container
        };
        _blockHost.ScrollHost = scroll;
        Grid.SetRow(scroll, 1);
        host.Children.Add(scroll);
        return host;
    }

    private void BuildPaneHead(out Border head, out Border chipHost, out TextBlock title)
    {
        title = new TextBlock
        {
            Classes = { "pane-title" },
            VerticalAlignment = VerticalAlignment.Center
        };

        var icon = new global::Avalonia.Controls.Shapes.Path
        {
            Classes = { "stroke-ico" },
            VerticalAlignment = VerticalAlignment.Center
        };
        icon.SetValue(WidthProperty, 12, global::Avalonia.Data.BindingPriority.Style);
        icon.SetValue(HeightProperty, 12, global::Avalonia.Data.BindingPriority.Style);
        icon.SetValue(global::Avalonia.Controls.Shapes.Path.DataProperty,
            Geometry.Parse("M11 4H4a2 2 0 0 0-2 2v14a2 2 0 0 0 2 2h14a2 2 0 0 0 2-2v-7 M18.5 2.5a2.12 2.12 0 0 1 3 3L12 15l-4 1 1-4z"),
            global::Avalonia.Data.BindingPriority.Style);

        var left = new StackPanel { Orientation = Orientation.Horizontal, Spacing = 8 };
        left.Children.Add(icon);
        left.Children.Add(title);

        chipHost = new Border { Classes = { "kbd-chip" }, Child = _chipText };

        var grid = new Grid { ColumnDefinitions = new ColumnDefinitions("*,Auto") };
        grid.Children.Add(left);
        Grid.SetColumn(chipHost, 1);
        grid.Children.Add(chipHost);

        head = new Border { Classes = { "pane-head" }, Child = grid };
    }

    private void UpdatePaneHead()
    {
        _paneTitle.Text = HeaderText ?? string.Empty;
        _paneHead.IsVisible = !string.IsNullOrEmpty(HeaderText);
        _chipText.Text = ChipText ?? string.Empty;
        _chipHost.IsVisible = !string.IsNullOrEmpty(ChipText);
    }

    private void RebuildPreservingEdit()
    {
        var box = ActiveTextBox;
        var index = _activeIndex;
        var start = box?.SelectionStart ?? 0;
        var end = box?.SelectionEnd ?? 0;
        RebuildBlocks();
        if (box is null || index < 0 || index >= _blockViews.Count) return;
        FocusBlock(index);
        if (ActiveTextBox is { } current) { current.SelectionStart = start; current.SelectionEnd = end; }
    }

    private void RebuildBlocks()
    {
        _blockHost.ClearItems();
        _blockViews.Clear();
        _hostIndices.Clear();

        for (var index = 0; index < _models.Count; index++)
        {
            var model = _models[index];
            var end = index + 1;
            if (model.Kind == MarkdownBlockKind.Quote && model.QuoteDepth == 1 && model.Source is not null)
            {
                while (end < _models.Count && _models[end].Kind == MarkdownBlockKind.Quote
                    && _models[end].QuoteDepth == 1 && ReferenceEquals(_models[end].Source, model.Source)) end++;
            }

            if (end - index > 1)
            {
                var paragraphs = new StackPanel();
                for (; index < end; index++)
                {
                    var paragraph = CreateLazyBlock(_models[index], quote: true);
                    _blockViews.Add(paragraph);
                    paragraphs.Children.Add(paragraph);
                }
                _hostIndices.AddRange(Enumerable.Repeat(_blockHost.ItemCount, end - _hostIndices.Count));
                var quote = new Border { Classes = { "MdQuote", "MdLiveQuote" }, Child = paragraphs };
                quote.SetValue(Border.BorderBrushProperty, _blockOptions.AccentBrush, global::Avalonia.Data.BindingPriority.Style);
                quote.SetValue(Border.BackgroundProperty, _blockOptions.CodeBackgroundBrush, global::Avalonia.Data.BindingPriority.Style);
                _blockHost.AddItem(quote);
                index--;
            }
            else
            {
                var lazy = CreateLazyBlock(model);
                _blockViews.Add(lazy);
                _hostIndices.Add(_blockHost.ItemCount);
                _blockHost.AddItem(lazy);
            }
        }
    }

        private Control CreateLazyBlock(MarkdownBlockModel model, bool quote = false)
    {
        var lazy = new LazyLiveBlock(() =>
        {
            var content = BuildBlockView(model);
            if (quote && FindBlockView(content) is { } block) block.RenderQuoteAsParagraph = true;
            return content;
        });
        return lazy;
    }

        private int CurrentIndexOf(MarkdownBlockModel model) => Math.Max(0, _models.IndexOf(model));

        private void ActivateModel(MarkdownBlockModel model)
    {
        var index = _models.IndexOf(model);
        if (index < 0) return;
        _activeIndex = index;
        if (index < _hostIndices.Count)
        {
            _blockHost.DetachAllPinned();
            _blockHost.PinItem(_hostIndices[index]);
        }
    }

    
    
    

        private bool IsQuoteGroupedMember(int index)
    {
        if (index < 0 || index >= _models.Count) return false;
        var model = _models[index];
        if (model.Kind != MarkdownBlockKind.Quote || model.QuoteDepth != 1 || model.Source is null) return false;
        if (index > 0 && _models[index - 1] is { Kind: MarkdownBlockKind.Quote, QuoteDepth: 1, Source: { } } prev
            && ReferenceEquals(prev.Source, model.Source)) return true;
        if (index + 1 < _models.Count && _models[index + 1] is { Kind: MarkdownBlockKind.Quote, QuoteDepth: 1, Source: { } } next
            && ReferenceEquals(next.Source, model.Source)) return true;
        return false;
    }

        private bool CanUpdateIncrementally(int index)
    {
        return !IsQuoteGroupedMember(index - 1) && !IsQuoteGroupedMember(index) && !IsQuoteGroupedMember(index + 1);
    }

        private void HostInsertModel(int newIndex)
    {
        if (!CanUpdateIncrementally(newIndex))
        {
            RebuildBlocks();
            return;
        }
        var lazy = CreateLazyBlock(_models[newIndex]);
        var hostPos = newIndex == 0 ? 0 : _hostIndices[newIndex - 1] + 1;
        _blockHost.InsertItem(hostPos, lazy);
        _blockViews.Insert(newIndex, lazy);
        _hostIndices.Insert(newIndex, hostPos);
        for (var i = newIndex + 1; i < _hostIndices.Count; i++) _hostIndices[i]++;
    }

        private void HostRemoveModel(int removedIndex)
    {
        if (removedIndex < 0 || removedIndex >= _blockViews.Count
            || !CanUpdateIncrementally(Math.Min(removedIndex, _models.Count - 1)))
        {
            RebuildBlocks();
            return;
        }
        var hostPos = _hostIndices[removedIndex];
        _blockHost.RemoveAt(hostPos);
        _blockViews.RemoveAt(removedIndex);
        _hostIndices.RemoveAt(removedIndex);
        for (var i = removedIndex; i < _hostIndices.Count; i++) _hostIndices[i]--;
    }

        private void RefreshBlockView(int index)
    {
        if (index < 0 || index >= _blockViews.Count || index >= _hostIndices.Count
            || !CanUpdateIncrementally(index))
        {
            RebuildBlocks();
            return;
        }
        var hostPos = _hostIndices[index];
        var lazy = CreateLazyBlock(_models[index]);
        _blockHost.RemoveAt(hostPos);
        _blockHost.InsertItem(hostPos, lazy);
        _blockViews[index] = lazy;
    }
    private void RevealBlock(int index)
    {
        if (index < 0 || index >= _hostIndices.Count) return;
        var hostIndex = _hostIndices[index];
        _blockHost.DetachAllPinned(); _blockHost.PinItem(hostIndex); _blockHost.RealizeItem(hostIndex);
        if (_blockHost.ScrollHost is not { } scroll) return;
        
        
        for (var pass = 0; pass < 4; pass++)
        {
            scroll.UpdateLayout();
            if (scroll.Viewport.Height <= 0 || _blockViews[index].TranslatePoint(default, scroll) is not { } origin) return;
            var target = Math.Clamp(scroll.Offset.Y + RevealShiftDelta(origin.Y, _blockViews[index].Bounds.Height, scroll.Viewport.Height),
                0, Math.Max(0, scroll.Extent.Height - scroll.Viewport.Height));
            if (Math.Abs(target - scroll.Offset.Y) < .5) return;
            scroll.Offset = new Vector(scroll.Offset.X, target);
        }
        scroll.UpdateLayout();
    }

        internal static double RevealShiftDelta(double originY, double height, double viewportHeight) =>
        originY < 0 || originY >= viewportHeight
            ? height >= viewportHeight ? originY : Math.Max(0, originY + height - viewportHeight)
            : 0d;

        private Control BuildBlockView(MarkdownBlockModel model)
    {
        _blockOptions.FontSize = EditorFontSize;
        _blockOptions.CodeFontSize = CodeFontSize;
        _blockOptions.CodeWrap = CodeWrap;
        _blockOptions.ContentFontFamily = FontFamily;
        var index = _models.IndexOf(model);
        var beforeHeading = index + 1 < _models.Count
            && _models[index + 1] is { Kind: MarkdownBlockKind.Heading, HeadingLevel: <= 4 };

        if (model.Kind == MarkdownBlockKind.Table)
        {
            var table = new MarkdownTableView(model, _blockOptions)
            {
                CellsChanged = _ => RaiseChanged(model, null),
                CellEditingStarted = _ => { ActivateModel(model); RaiseSelectionChanged(); },
                CellSelectionChanged = RaiseSelectionChanged,
                StructureChangeRequested = (tableView, action) =>
                {
                    if (MarkdownTableEditor.ChangeStructure(model, action))
                    {
                        tableView.RefreshFromModel();
                        RaiseChanged();
                    }
                }
            };
            table.Classes.Set("MdBeforeHeading", beforeHeading);
            return table;
        }

        if (model.Kind == MarkdownBlockKind.ThematicBreak)
        {
            var rule = new Border
            {
                Height = 1,
                Margin = new Thickness(0, 8, 0, 8),
                Background = _blockOptions.SeparatorBrush
            };
            return rule;
        }

        var view = new MarkdownBlockView(model, isCode: model.Kind == MarkdownBlockKind.Code, _blockOptions)
        {
            TextCommitted = OnBlockTextCommitted,
            NavigateRequested = direction => FocusBlock(Math.Clamp(CurrentIndexOf(model) + direction, 0, _models.Count - 1)),
            BoundaryNavigateRequested = (direction, x) => FocusAdjacentBlock(CurrentIndexOf(model), direction, x),
            MergeRequested = direction => MergeBlock(CurrentIndexOf(model), direction),
            IndentRequested = delta => ChangeIndent(delta),
            EditingStarted = _ => ActivateModel(model),
            SplitRequested = SplitBlock,
            LinkActivated = args => LinkActivated?.Invoke(this, args)
        };
        AttachAutoPair(view);
        view.Classes.Set("MdBeforeHeading", beforeHeading);
        view.EditorSelectionChanged = RaiseSelectionChanged;
        view.RunFontSize = model.Kind switch
        {
            MarkdownBlockKind.Heading => model.HeadingLevel switch
            {
                1 => EditorFontSize * 2,
                2 => EditorFontSize * 1.5,
                3 => EditorFontSize * 1.2142857,
                4 => EditorFontSize * 1.15,
                _ => EditorFontSize
            },
            MarkdownBlockKind.Code => CodeFontSize,
            _ => EditorFontSize
        };

        var root = DecorateBlock(model, view);
        root.Classes.Set("MdBeforeHeading", beforeHeading);
        return root;
    }

    private Control DecorateBlock(MarkdownBlockModel model, MarkdownBlockView view)
    {
        switch (model.Kind)
        {
            case MarkdownBlockKind.ListItem:
                var row = new Grid
                {
                    ColumnDefinitions = new ColumnDefinitions("Auto,*"),
                    Margin = new Thickness(model.IndentLevel * 18, 0, 0, 0)
                };

                Control marker;
                if (model.IsTask)
                {
                    
                    var box = new CheckBox
                    {
                        IsChecked = model.IsChecked,
                        VerticalAlignment = VerticalAlignment.Top
                    };
                    box.SetValue(Control.MarginProperty, new Thickness(0, 7, 6, 0), global::Avalonia.Data.BindingPriority.Style);
                    box.Classes.Add("MdTaskMarkerBox");
                    box.IsCheckedChanged += (_, _) =>
                    {
                        model.IsChecked = box.IsChecked == true;
                        view.NotifyModelChanged();
                    };
                    row.Children.Add(box);
                    marker = box;
                }
                else
                {
                    marker = new TextBlock
                    {
                        Text = model.IsOrdered || model.OrderedNumber > 0 ? $"{model.OrderedNumber}. " : "• ",
                        VerticalAlignment = VerticalAlignment.Center,
                        Foreground = _blockOptions.MutedBrush,
                        MinWidth = 20
                    };
                    row.Children.Add(marker);
                }

                
                
                Grid.SetColumn(view, 1);
                row.Children.Add(view);
                return new Border { Classes = { "MdLiveListItem" }, Child = row };

            case MarkdownBlockKind.Quote:
            case MarkdownBlockKind.Heading:
            case MarkdownBlockKind.Code:
                return view;

            default:
                return view;
        }
    }


    #endregion

    #region 编辑事件

    private void OnBlockTextCommitted(MarkdownBlockView view, string text, string? previousText)
    {
        if (previousText is null || view.Model is not { } model) { RaiseChanged(); return; }
        var index = _models.IndexOf(model);
        var offset = index >= 0 ? _textBuffer.GetGroupBounds(index)?.Start ?? -1 : -1;
        var selection = view.SelectionBeforeTextChange;
        var (materializer, length) = _textBuffer.CaptureText();
        var before = new MarkdownLiveEditorSnapshot(materializer, length, index, selection.Start, selection.End);
        RaiseChanged(model, previousText, before, offset);
    }

    private bool FocusAdjacentBlock(int index, int direction, double? x)
    {
        var next = index + direction;
        if (next < 0 || next >= _blockViews.Count || _models[next].Kind is MarkdownBlockKind.Table or MarkdownBlockKind.ThematicBreak) return false;
        var leaving = FindBlockView(_blockViews[index]);
        
        if (leaving is { IsPureText: false }) leaving.CommitAndRender();
        FocusBlock(next);
        if (ActiveTextBox is { } box)
        {
            var caret = direction < 0 ? box.Text?.Length ?? 0 : 0;
            if (x is { } horizontal && box.GetVisualDescendants().OfType<TextPresenter>().FirstOrDefault() is { } presenter)
            {
                box.UpdateLayout();
                var y = direction < 0 ? Math.Max(0, presenter.TextLayout.Height - 1) : 0;
                caret = presenter.TextLayout.HitTestPoint(new Point(horizontal, y)).TextPosition;
            }
            box.CaretIndex = box.SelectionStart = box.SelectionEnd = caret;
        }
        return true;
    }

    private bool MergeBlock(int index, int direction)
    {
        
        
        var before = _models.Count;
        var result = direction < 0 ? _core.Backspace(index) : _core.MergeForward(index);
        if (result is null) return false;
        if (_models.Count < before)
        {
            
            HostRemoveModel(direction < 0 ? index : index + 1);
            if (FindBlockView(_blockViews[result.FocusIndex]) is { } surviving)
                surviving.SyncEditorFromModel(result.Caret);
        }
        else
        {
            
            RefreshBlockView(index);
        }
        RaiseChanged();
        FocusBlock(result.FocusIndex);
        if (ActiveTextBox is { } box) box.CaretIndex = box.SelectionStart = box.SelectionEnd = result.Caret;
        return true;
    }

    private void SplitBlock(MarkdownBlockView view, int caret)
    {
        var index = _models.IndexOf(view.Model);
        if (index < 0) return;
        
        var before = _models.Count;
        var result = _core.Enter(index, caret);
        if (!result.Changed) return;
        if (_models.Count > before)
        {
            HostInsertModel(index + 1);
            
            if (FindBlockView(_blockViews[index]) is { } head) head.SyncEditorFromModel(caret);
        }
        else
        {
            
            RefreshBlockView(index);
        }
        RaiseChanged();
        FocusBlock(result.FocusIndex);
        
        if (ActiveTextBox is { } box) box.CaretIndex = box.SelectionStart = box.SelectionEnd = result.Caret;
    }

    private void AttachAutoPair(MarkdownBlockView view)
    {
        view.AddHandler(InputElement.KeyDownEvent, OnBlockKeyDown, RoutingStrategies.Tunnel);
        view.TextEntering = e => OnBlockTextInput(view, e);
        view.FenceCompleted = fenceView => TryEnterFenceMarker(fenceView);
        view.PasteFromClipboard = HandleClipboardPasteAsync;
        view.ReorderDragStarted += BeginReorderDrag;
    }

        private void BeginReorderDrag(object? sender, PointerPressedEventArgs args)
    {
        if (sender is not MarkdownBlockView sourceView) return;
        var fromIndex = _models.IndexOf(sourceView.Model);
        if (fromIndex < 0) return;
        var grip = sourceView;
        var pointer = args.Pointer;
        pointer.Capture(grip);

        var indicator = new Border
        {
            Background = _blockOptions.AccentBrush,
            Height = 2,
            IsHitTestVisible = false,
        };
        _reorderIndicatorHost.Children.Add(indicator);
        Canvas.SetLeft(indicator, 0);
        indicator.Width = _container.Bounds.Width > 0 ? _container.Bounds.Width : double.NaN;
        var dragTarget = fromIndex;
        var dragActive = true;

        void FinishDrag(bool commit)
        {
            if (!dragActive) return;
            dragActive = false;
            grip.PointerMoved -= OnDragMove;
            grip.PointerReleased -= OnDragRelease;
            grip.PointerCaptureLost -= OnDragCaptureLost;
            this.RemoveHandler(InputElement.KeyDownEvent, OnDragKeyDown);
            pointer.Capture(null);
            _reorderIndicatorHost.Children.Remove(indicator);
            if (commit && dragTarget != fromIndex && dragTarget != fromIndex + 1)
            {
                MoveBlockTo(fromIndex, dragTarget);
            }
        }

        void OnDragCaptureLost(object? o, PointerCaptureLostEventArgs e) => FinishDrag(false);

        void OnDragKeyDown(object? o, KeyEventArgs e)
        {
            if (e.Key != Key.Escape) return;
            e.Handled = true;
            FinishDrag(false);
        }

        void PositionIndicator(int insertBefore)
        {
            var anchor = insertBefore < _blockViews.Count
                ? _blockViews[insertBefore].TranslatePoint(default, _container)?.Y
                : (_blockViews.Count > 0
                    ? _blockViews[^1].TranslatePoint(default, _container)?.Y + _blockViews[^1].Bounds.Height
                    : null);
            if (anchor is { } y) Canvas.SetTop(indicator, Math.Max(0, y - 1));
        }

        void OnDragMove(object? o, PointerEventArgs e)
        {
            var y = e.GetPosition(_container).Y;
            var insertBefore = _blockViews.Count;
            for (var i = 0; i < _blockViews.Count; i++)
            {
                if (_blockViews[i].TranslatePoint(default, _container) is not { } top) continue;
                var middle = top.Y + _blockViews[i].Bounds.Height / 2;
                if (y < middle) { insertBefore = i; break; }
            }
            dragTarget = insertBefore;
            PositionIndicator(insertBefore);
        }

        void OnDragRelease(object? o, PointerReleasedEventArgs e) => FinishDrag(true);

        grip.PointerMoved += OnDragMove;
        grip.PointerReleased += OnDragRelease;
        grip.PointerCaptureLost += OnDragCaptureLost;
        this.AddHandler(InputElement.KeyDownEvent, OnDragKeyDown, RoutingStrategies.Tunnel);
        PositionIndicator(fromIndex);
    }

        private void MoveBlockTo(int from, int insertBefore)
    {
        if (from < 0 || from >= _models.Count) return;
        var adjusted = insertBefore > from ? insertBefore - 1 : insertBefore;
        if (adjusted == from) return;

        
        _undo.Add(new SnapshotEntry(_lastSnapshot));
        TrimUndo();
        _redo.Clear();
        _undoSeparate = true;

        var moved = _models[from];
        _models.RemoveAt(from);
        _models.Insert(adjusted, moved);
        HostRemoveModel(from);
        HostInsertModel(adjusted);
        RebuildBlocks();
        if (_activeIndex == from) _activeIndex = adjusted;
        else if (_activeIndex > from && _activeIndex < insertBefore) _activeIndex--;
        _restoringHistory = true;
        try { RaiseChanged(); }
        finally { _restoringHistory = false; }
        RaiseSelectionChanged();
    }

    private bool TryEnterFenceMarker(MarkdownBlockView view)
    {
        var index = _models.IndexOf(view.Model);
        if (index < 0) return false;
        var lineText = view.Model.Text;
        if (!lineText.TrimStart().StartsWith("```", StringComparison.Ordinal)) return false;
        
        
        
        if (_core.EnterFenceMarker(index, lineText, 0, lineText.Length, lineText) is null) return false;
        
        
        view.SyncEditorFromModel(0);
        RefreshBlockView(index);
        RevealBlock(index);
        _activeIndex = index;
        FindBlockView(_blockViews[index])?.BeginEdit(0);
        RaiseChanged();
        return true;
    }

    private void OnBlockTextInput(object? sender, TextInputEventArgs e)
    {
        if (e.Text is not { Length: > 0 } input || sender is not MarkdownBlockView { ActiveEditor: { } box } view) return;
        
        if (input == "/")
        {
            var slashCaret = Math.Min(box.SelectionStart, box.SelectionEnd);
            var slashText = box.Text ?? string.Empty;
            if (slashCaret == 0 || char.IsWhiteSpace(slashText[slashCaret - 1]))
            {
                TryOpenSlashMenu(view, box);
            }
        }

        var start = Math.Min(box.SelectionStart, box.SelectionEnd);
        var end = Math.Max(box.SelectionStart, box.SelectionEnd);
        var text = box.Text ?? string.Empty;
        
        
        if (start <= 8 && input.Contains(' '))
        {
            var index = _models.IndexOf(view.Model);
            var wasGrouped = IsQuoteGroupedMember(index);
            if (_core.EnterBlockMarker(index, text, start, end, input) is { } result)
            {
                e.Handled = true;
                
                _selectionContentStarts = null;
                view.SyncEditorFromModel(result.Caret);
                if (wasGrouped) RebuildBlocks(); else RefreshBlockView(index);
                RevealBlock(index);
                _activeIndex = index;
                FindBlockView(_blockViews[index])?.BeginEdit(result.Caret);
                RaiseChanged();
                return;
            }
        }
        if (!_autoPairEnabled || input.Length != 1
            || TextAutoPair.HandleTextInput(text, start, end - start, input) is not { } change) return;
        e.Handled = true;
        if (change.Length > 0 || change.Text.Length > 0)
            box.Text = (box.Text ?? string.Empty).Remove(change.Start, change.Length).Insert(change.Start, change.Text);
        box.CaretIndex = change.CaretOffset;
        box.SelectionStart = box.SelectionEnd = change.CaretOffset;
    }

    private void OnBlockKeyDown(object? sender, KeyEventArgs e)
    {
        
        if (_slash is not null && sender is MarkdownBlockView slashView && ReferenceEquals(slashView, _slashBlock))
        {
            switch (e.Key)
            {
                case Key.Down:
                    _slash.Move(1);
                    _slashMenu?.Refresh(_slash);
                    e.Handled = true;
                    return;
                case Key.Up:
                    _slash.Move(-1);
                    _slashMenu?.Refresh(_slash);
                    e.Handled = true;
                    return;
                case Key.Enter:
                case Key.Tab:
                    ConfirmSlashMenu();
                    e.Handled = true;
                    return;
                case Key.Escape:
                    CloseSlashMenu();
                    e.Handled = true;
                    return;
                case Key.Left:
                case Key.Right:
                    CloseSlashMenu();
                    return;
            }
        }

        if (sender is not MarkdownBlockView view || !_autoPairEnabled)
        {
            return;
        }

        if (e.Key == Key.Back && e.KeyModifiers == KeyModifiers.None && view.ActiveEditor is { } backBox)
        {
            var result = TextAutoPair.HandleBackspace(backBox.Text ?? string.Empty, Math.Min(backBox.SelectionStart, backBox.SelectionEnd), Math.Abs(backBox.SelectionEnd - backBox.SelectionStart));
            if (result is { } change)
            {
                backBox.Text = (backBox.Text ?? string.Empty).Remove(change.Start, change.Length).Insert(change.Start, change.Text);
                backBox.CaretIndex = change.CaretOffset;
                e.Handled = true;
            }
        }
    }

    private sealed record MarkdownLiveEditorPosition(int ActiveBlock, int SelectionStart, int SelectionEnd);

        private abstract record MarkdownLiveUndoEntry
    {
                public abstract long Cost { get; }
    }

        private sealed record TextEditEntry(MarkdownBlockModel Model, string OldText, string NewText, int Offset,
        MarkdownLiveEditorPosition Before, MarkdownLiveEditorPosition After) : MarkdownLiveUndoEntry
    {
        public override long Cost => (long)OldText.Length + NewText.Length;
    }

        private sealed record SnapshotEntry(MarkdownLiveEditorSnapshot Snapshot) : MarkdownLiveUndoEntry
    {
        public override long Cost => Snapshot.TextLength;
    }

    private void RaiseChanged() => RaiseChanged(null, null);

        private void RaiseChanged(MarkdownBlockModel? edited, string? previousText,
        MarkdownLiveEditorSnapshot? beforeSnapshot = null, int textOffset = -1)
    {
        var historyBefore = beforeSnapshot ?? _lastSnapshot;
        if (_suppressChanged)
        {
            return;
        }

        var beforeLength = _textBuffer.TextLength;
        var beforeVersion = _textBuffer.Version;
        bool textChanged;
        var editedIndex = edited is null ? -1 : _models.IndexOf(edited);
        
        var bounds = editedIndex >= 0 ? _textBuffer.GetGroupBounds(editedIndex) : null;
        if (bounds is not null && _textBuffer.Splice(editedIndex))
        {
            textChanged = _textBuffer.Version != beforeVersion;
            if (textChanged)
            {
                UpdateSelectionMapAfterSplice(bounds.Value, _textBuffer.TextLength - beforeLength);
            }
        }
        else
        {
            _textBuffer.Reset();
            textChanged = _textBuffer.Version != beforeVersion;
            _selectionContentStarts = null;
        }

        if (textChanged && !_restoringHistory)
        {
            var now = Environment.TickCount64;
            var separate = _undoSeparate || now - _lastUndoPush > 650
                || Math.Abs(_textBuffer.TextLength - historyBefore.TextLength) > 32;
            if (separate)
            {
                _undo.Add(CreateUndoEntry(edited, previousText, historyBefore, textOffset));
                TrimUndo();
            }
            else if (edited is not null && previousText is not null
                && _undo.Count > 0 && _undo[^1] is TextEditEntry top
                && ReferenceEquals(top.Model, edited)
                && string.Equals(top.NewText, previousText, StringComparison.Ordinal))
            {
                
                _undo[^1] = top with { NewText = GetModelText(edited), After = CapturePosition() };
            }
            else
            {
                
                
                _undo.Add(CreateUndoEntry(edited, previousText, historyBefore, textOffset));
                TrimUndo();
            }
            _redo.Clear();
            _lastUndoPush = now;
            _undoSeparate = false;
        }
        _lastSnapshot = CaptureSnapshot();
        MarkdownChanged?.Invoke(this, _textBuffer.Text);
        RaiseSelectionChanged();
    }

        private void TrimUndo()
    {
        while (_undo.Count > UndoEntryLimit
            || _undo.Count > 1 && _undo.Sum(item => item.Cost) > UndoMemoryBudgetChars)
        {
            _undo.RemoveAt(0);
        }
    }

    private MarkdownLiveUndoEntry CreateUndoEntry(MarkdownBlockModel? edited, string? previousText,
        MarkdownLiveEditorSnapshot before, int textOffset)
    {
        if (edited is not null && previousText is not null)
        {
            var offset = textOffset >= 0 ? textOffset : Math.Max(0, before.Text.IndexOf(previousText, StringComparison.Ordinal));
            return new TextEditEntry(edited, previousText, GetModelText(edited), offset,
                new MarkdownLiveEditorPosition(before.ActiveBlock, before.SelectionStart, before.SelectionEnd),
                CapturePosition());
        }
        return new SnapshotEntry(before);
    }

    private static string GetModelText(MarkdownBlockModel model) =>
        model.Kind == MarkdownBlockKind.Raw ? model.Raw : model.Text;

    private static void SetModelText(MarkdownBlockModel model, string value)
    {
        if (model.Kind == MarkdownBlockKind.Raw) model.Raw = value; else model.Text = value;
    }

        private void UpdateSelectionMapAfterSplice(
        (int FirstBlockIndex, int LastBlockIndex, int Start, int OldLength) bounds, int delta)
    {
        if (_selectionContentStarts is null) return;
        _selectionMappedLength = _textBuffer.TextLength;
        for (var i = bounds.LastBlockIndex + 1; i < _selectionContentStarts.Length; i++)
        {
            _selectionContentStarts[i] += delta;
        }
        var windowLength = bounds.OldLength + delta;
        var segment = _textBuffer.GetText(bounds.Start, windowLength);
        var cursor = bounds.Start;
        for (var i = bounds.FirstBlockIndex; i <= bounds.LastBlockIndex && i < _selectionContentStarts.Length; i++)
        {
            var content = _models[i].Kind == MarkdownBlockKind.Raw ? _models[i].Raw : _models[i].Text;
            var searchStart = Math.Clamp(cursor - bounds.Start, 0, segment.Length);
            var found = segment.IndexOf(content, searchStart, segment.Length - searchStart, StringComparison.Ordinal);
            if (found < 0) found = Math.Min(cursor - bounds.Start, segment.Length);
            _selectionContentStarts[i] = bounds.Start + found;
            cursor = _selectionContentStarts[i] + content.Length;
        }
    }

    private void RaiseSelectionChanged()
    {
        if (_suppressChanged) return;
        _lastSnapshot = CaptureSnapshot();
        EnsureSelectionMap();
        var offset = Math.Clamp(Selection.Start, 0, _textBuffer.TextLength);
        var (line, column) = _textBuffer.GetLineColumn(offset);
        SelectionChanged?.Invoke(this, new MarkdownCaretEventArgs(line, column, _textBuffer.LineCount));
    }

    #endregion

    #region 动作

    private void ApplyAction(MarkdownEditorAction action)
    {
        if (ApplyDocumentSelectionAction(action)) return;
        if (action is not MarkdownEditorAction.Undo and not MarkdownEditorAction.Redo and not MarkdownEditorAction.FocusEditor)
        {
            EnsureActiveBlockEditing();
        }
        var activeEditor = (_activeIndex >= 0 && _activeIndex < _blockViews.Count)
            ? FindActiveEditor(_blockViews[_activeIndex])
            : null;

        switch (action)
        {
            case MarkdownEditorAction.Undo:
                ChangeHistory(_undo, _redo, undo: true);
                break;
            case MarkdownEditorAction.Redo:
                ChangeHistory(_redo, _undo, undo: false);
                break;
            case MarkdownEditorAction.Cut:
                activeEditor?.Cut();
                break;
            case MarkdownEditorAction.Copy:
                activeEditor?.Copy();
                break;
            case MarkdownEditorAction.Paste:
                activeEditor?.Paste();
                break;
            case MarkdownEditorAction.SelectAll:
                activeEditor?.SelectAll();
                break;
            case MarkdownEditorAction.CopyPlainText:
                _ = CopyPlainTextAsync();
                break;
            case MarkdownEditorAction.ClearFormatting:
                if (activeEditor is { } clear)
                {
                    var text = clear.Text ?? string.Empty;
                    var start = Math.Min(clear.SelectionStart, clear.SelectionEnd);
                    var length = Math.Abs(clear.SelectionStart - clear.SelectionEnd);
                    if (length == 0) { start = 0; length = text.Length; }
                    var plain = MarkdownFormattingCleaner.Clear(text.Substring(start, length));
                    clear.Text = text.Remove(start, length).Insert(start, plain);
                    clear.CaretIndex = start + plain.Length;
                }
                break;
            case MarkdownEditorAction.Bold:
                WrapActive("**", "**");
                break;
            case MarkdownEditorAction.Italic:
                WrapActive("*", "*");
                break;
            case MarkdownEditorAction.Strikethrough:
                WrapActive("~~", "~~"); break;
            case MarkdownEditorAction.Highlight:
                WrapActive("==", "=="); break;
            case MarkdownEditorAction.Superscript:
                WrapActive("^", "^"); break;
            case MarkdownEditorAction.Subscript:
                WrapActive("~", "~"); break;
            case MarkdownEditorAction.InlineCode:
                WrapActive("`", "`");
                break;
            case MarkdownEditorAction.ClearSpanStyles:
                ClearSpanStyles();
                break;
            case MarkdownEditorAction.Link:
                WrapActive("[", $"]({_options.LinkUrlPlaceholder})");
                break;
            case MarkdownEditorAction.Image:
                WrapActive("![", $"]({_options.ImageTargetPlaceholder})");
                break;
            case MarkdownEditorAction.Paragraph:
                ConvertActiveBlock(MarkdownBlockKind.Paragraph, 0);
                break;
            case MarkdownEditorAction.Heading1:
            case MarkdownEditorAction.Heading2:
            case MarkdownEditorAction.Heading3:
            case MarkdownEditorAction.Heading4:
            case MarkdownEditorAction.Heading5:
            case MarkdownEditorAction.Heading6:
                ConvertActiveBlock(MarkdownBlockKind.Heading, (int)action - (int)MarkdownEditorAction.Heading1 + 1);
                break;
            case MarkdownEditorAction.Quote:
                ConvertActiveBlock(MarkdownBlockKind.Quote, 0);
                break;
            case MarkdownEditorAction.UnorderedList:
                ConvertActiveBlock(MarkdownBlockKind.ListItem, 0);
                break;
            case MarkdownEditorAction.OrderedList:
                ConvertActiveBlock(MarkdownBlockKind.ListItem, 0, isOrdered: true);
                break;
            case MarkdownEditorAction.TaskList:
                ConvertActiveBlock(MarkdownBlockKind.ListItem, 0, isTask: true);
                break;
            case MarkdownEditorAction.CodeFence:
                InsertBlock(new MarkdownBlockModel { Kind = MarkdownBlockKind.Code, IsFenced = true, Language = _options.CodeFenceLanguage });
                break;
            case MarkdownEditorAction.Table:
                InsertBlock(new MarkdownBlockModel
                {
                    Kind = MarkdownBlockKind.Table,
                    HasHeader = true,
                    Alignments = [TableCellAlignment.None, TableCellAlignment.None],
                    Cells = [["", ""], ["", ""]]
                });
                break;
            case MarkdownEditorAction.MathBlock:
                InsertBlock(new MarkdownBlockModel { Kind = MarkdownBlockKind.Raw, Raw = "$$\n\n$$" });
                break;
            case MarkdownEditorAction.HorizontalRule:
                InsertBlock(new MarkdownBlockModel { Kind = MarkdownBlockKind.ThematicBreak });
                break;
            case MarkdownEditorAction.Indent:
                ChangeIndent(1);
                break;
            case MarkdownEditorAction.Outdent:
                ChangeIndent(-1);
                break;
            case MarkdownEditorAction.FocusEditor:
                FocusEditor();
                break;
            case MarkdownEditorAction.SmartNewLine:
                if (_activeIndex >= 0 && _activeIndex < _blockViews.Count && FindBlockView(_blockViews[_activeIndex]) is { } current)
                    SplitBlock(current, activeEditor?.CaretIndex ?? current.Model.Text.Length);
                break;
        }
    }

    private bool ChangeHistory(List<MarkdownLiveUndoEntry> from, List<MarkdownLiveUndoEntry> to, bool undo)
    {
        if (from.Count == 0) return false;
        while (from.Count > 0)
        {
            var entry = from[^1];
            if (entry is TextEditEntry textEntry && TryInvertTextEdit(textEntry, to, undo))
            {
                from.RemoveAt(from.Count - 1);
                return true;
            }

            
            from.RemoveAt(from.Count - 1);
            to.Add(new SnapshotEntry(CaptureSnapshot()));
            if (entry is SnapshotEntry snapshotEntry)
            {
                RestoreSnapshot(snapshotEntry.Snapshot);
                _undoSeparate = true;
                _restoringHistory = true;
                try { RaiseChanged(); }
                finally { _restoringHistory = false; }
                return true;
            }
            
        }
        return false;
    }

        private bool TryInvertTextEdit(TextEditEntry entry, List<MarkdownLiveUndoEntry> to, bool undo)
    {
        var index = _models.IndexOf(entry.Model);
        if (index < 0) return false;
        var expected = undo ? entry.NewText : entry.OldText;
        var target = undo ? entry.OldText : entry.NewText;
        if (!string.Equals(GetModelText(entry.Model), expected, StringComparison.Ordinal)) return false;

        SetModelText(entry.Model, target);
        if (index < _blockViews.Count && FindBlockView(_blockViews[index]) is { } view)
        {
            if (view.IsEditing) view.SyncEditorFromModel(0);
            else view.RefreshFromModel();
        }
        _restoringHistory = true;
        try { RaiseChanged(entry.Model, null); }
        finally { _restoringHistory = false; }
        to.Add(entry);
        RestorePosition(undo ? entry.Before : entry.After);
        _undoSeparate = true;
        return true;
    }

        public void ClearSpanStyles()
    {
        if (_documentSelection is null) EnsureActiveBlockEditing();
        if (_documentSelection is { } range && range.Length > 0)
        {
            var (updated, newStart, newEnd) = Shared.Rendering.MarkdownSpanOperations.Clear(Text, range.Start, range.Start + range.Length);
            if (updated == Text)
            {
                return;
            }

            var previous = CaptureSnapshot();
            _restoringHistory = true;
            try { SetText(updated); }
            finally { _restoringHistory = false; }
            _lastSnapshot = previous;
            FocusSourceOffset(newEnd);
            RaiseChanged();
            return;
        }

        if (_activeIndex >= 0 && _activeIndex < _blockViews.Count && FindActiveEditor(_blockViews[_activeIndex]) is { } box)
        {
            var text = box.Text ?? string.Empty;
            var start = Math.Clamp(Math.Min(box.SelectionStart, box.SelectionEnd), 0, text.Length);
            var end = Math.Clamp(Math.Max(box.SelectionStart, box.SelectionEnd), start, text.Length);
            if (start == end)
            {
                return;
            }

            var (updated, newStart, newEnd) = Shared.Rendering.MarkdownSpanOperations.Clear(text, start, end);
            if (updated == text)
            {
                return;
            }

            box.Text = updated;
            box.CaretIndex = newEnd;
            box.SelectionStart = newStart;
            box.SelectionEnd = newEnd;
            if (_models[_activeIndex].Kind is MarkdownBlockKind.Paragraph or MarkdownBlockKind.Heading or MarkdownBlockKind.ListItem or MarkdownBlockKind.Quote)
            {
                _models[_activeIndex].Text = box.Text ?? string.Empty;
            }

            RaiseChanged(_models[_activeIndex], null);
        }
    }

        public string? GetSpanStyle(string property)
    {
        if (_documentSelection is { } range && range.Length > 0)
        {
            return Shared.Rendering.MarkdownSpanOperations.CurrentValue(Text, range.Start, range.Start + range.Length, property);
        }

        if (SelectionTextBox is { } box)
        {
            var text = box.Text ?? string.Empty;
            var start = Math.Clamp(Math.Min(box.SelectionStart, box.SelectionEnd), 0, text.Length);
            var end = Math.Clamp(Math.Max(box.SelectionStart, box.SelectionEnd), start, text.Length);
            return Shared.Rendering.MarkdownSpanOperations.CurrentValue(text, start, end, property);
        }

        return null;
    }

        public void ApplySpanStyle(string property, string value)
    {
        if (_documentSelection is null) EnsureActiveBlockEditing();
        if (_documentSelection is { } range && range.Length > 0)
        {
            var text = Text;
            var (updated, newStart, newEnd) = Shared.Rendering.MarkdownSpanOperations.Wrap(text, range.Start, range.Start + range.Length, property, value);
            if (updated == text)
            {
                return;
            }

            var previous = CaptureSnapshot();
            _restoringHistory = true;
            try { SetText(updated); }
            finally { _restoringHistory = false; }
            _lastSnapshot = previous;
            FocusSourceOffset(newEnd);
            RaiseChanged();
            return;
        }

        WrapActiveSpan(property, value);
    }

    private void WrapActiveSpan(string property, string value)
    {
        if (_activeIndex < 0 || _activeIndex >= _blockViews.Count)
        {
            return;
        }

        if (FindActiveEditor(_blockViews[_activeIndex]) is not { } box)
        {
            return;
        }

        var text = box.Text ?? string.Empty;
        var start = Math.Clamp(Math.Min(box.SelectionStart, box.SelectionEnd), 0, text.Length);
        var end = Math.Clamp(Math.Max(box.SelectionStart, box.SelectionEnd), start, text.Length);
        if (start == end)
        {
            return;
        }

        var (updated, newStart, newEnd) = Shared.Rendering.MarkdownSpanOperations.Wrap(text, start, end, property, value);
        if (updated == text)
        {
            return;
        }

        box.Text = updated;
        box.CaretIndex = newEnd;
        box.SelectionStart = newStart;
        box.SelectionEnd = newEnd;
        if (_models[_activeIndex].Kind is MarkdownBlockKind.Paragraph or MarkdownBlockKind.Heading or MarkdownBlockKind.ListItem or MarkdownBlockKind.Quote)
        {
            _models[_activeIndex].Text = box.Text ?? string.Empty;
        }

        RaiseChanged(_models[_activeIndex], null);
    }

    private void EnsureActiveBlockEditing()
    {
        if (_activeIndex < 0) FocusEditor();
        else if (_activeIndex < _blockViews.Count && FindBlockView(_blockViews[_activeIndex]) is { IsEditing: false } block)
        {
            var input = block.EditingInput;
            var start = input.SelectionStart; var end = input.SelectionEnd;
            block.BeginEdit(input.CaretIndex);
            input.SelectionStart = start; input.SelectionEnd = end;
        }
    }

    private void WrapActive(string prefix, string suffix)
    {
        if (_activeIndex < 0 || _activeIndex >= _blockViews.Count)
        {
            return;
        }

        if (FindActiveEditor(_blockViews[_activeIndex]) is not { } box)
        {
            return;
        }

        var text = box.Text ?? string.Empty;
        var start = Math.Clamp(Math.Min(box.SelectionStart, box.SelectionEnd), 0, text.Length);
        var selectionEnd = Math.Clamp(Math.Max(box.SelectionStart, box.SelectionEnd), start, text.Length);
        var length = selectionEnd - start;
        var selected = length > 0
            ? text.Substring(start, length)
            : prefix == "**" ? _localizer.Get(MarkdownEditorText.BoldPlaceholder) : string.Empty;
        var replacement = prefix + selected + suffix;
        box.Text = text[..start] + replacement + text[(selectionEnd)..];
        box.CaretIndex = start + replacement.Length;
        box.SelectionStart = start + prefix.Length;
        box.SelectionEnd = box.SelectionStart + selected.Length;
        if (_models[_activeIndex].Kind is MarkdownBlockKind.Paragraph or MarkdownBlockKind.Heading or MarkdownBlockKind.ListItem or MarkdownBlockKind.Quote)
        {
            _models[_activeIndex].Text = box.Text ?? string.Empty;
        }

        RaiseChanged(_models[_activeIndex], null);
    }

    private void ConvertActiveBlock(MarkdownBlockKind kind, int headingLevel, bool isTask = false, bool isOrdered = false)
    {
        if (_activeIndex < 0 || _activeIndex >= _models.Count)
        {
            return;
        }

        
        var wasGrouped = IsQuoteGroupedMember(_activeIndex);
        
        if (!_core.ConvertBlock(_activeIndex, kind, headingLevel, isTask, isOrdered))
        {
            return;
        }

        if (wasGrouped) RebuildBlocks(); else RefreshBlockView(_activeIndex);
        RaiseChanged();
    }

    private void ChangeIndent(int delta)
    {
        if (_activeIndex < 0 || _activeIndex >= _models.Count)
        {
            return;
        }

        if (!_core.IndentListItem(_activeIndex, delta))
        {
            return;
        }

        
        RefreshBlockView(_activeIndex);
        RaiseChanged();
    }

    private void InsertBlock(MarkdownBlockModel model)
    {
        var index = _activeIndex < 0 ? _models.Count : Math.Min(_activeIndex + 1, _models.Count);
        _models.Insert(index, model);
        HostInsertModel(index);
        RaiseChanged();
        FocusBlock(index);
    }

    private static MarkdownBlockView? FindBlockView(Control control) => control switch
    {
        LazyLiveBlock lazy => FindBlockView(lazy.Realize()),
        MarkdownTableView table => table.ActiveCell ?? table.FirstCell,
        MarkdownBlockView view => view,
        Panel panel => panel.Children.Select(FindBlockView).FirstOrDefault(view => view is not null),
        Border { Child: Control child } => FindBlockView(child),
        _ => null
    };

    private static MarkdownTableView? FindTableView(Control control) => control switch
    {
        MarkdownTableView table => table,
        LazyLiveBlock lazy => FindTableView(lazy.Realize()),
        Panel panel => panel.Children.Select(FindTableView).FirstOrDefault(table => table is not null),
        Border { Child: Control child } => FindTableView(child),
        _ => null
    };

    private static TextBox? FindActiveEditor(Control control) => FindBlockView(control)?.ActiveEditor;

        private sealed class LazyLiveBlock(Func<Control> factory) : Decorator
    {
        public Control Realize() => Child ??= factory();
        protected override Size MeasureOverride(Size availableSize) { Realize(); return base.MeasureOverride(availableSize); }
    }

    #endregion

    #region 视觉

    private void ApplyThemedVisuals()
    {
        var background = ResolveBrush(EditorBackgroundKey, DefaultEditorBackgroundKey);
        var foreground = ResolveBrush(EditorForegroundKey, DefaultEditorForegroundKey) ?? Brushes.Black;
        var muted = ResolveBrush(MarkdownEditorPalette.QuoteKey, MarkdownEditorPalette.QuoteKey);
        var accent = ResolveBrush(MarkdownEditorPalette.AccentKey, MarkdownEditorPalette.AccentKey);
        var code = ResolveBrush(MarkdownEditorPalette.CodeKey, MarkdownEditorPalette.CodeKey);
        var link = ResolveBrush(MarkdownEditorPalette.LinkKey, MarkdownEditorPalette.LinkKey);
        var codeBackground = ResolveBrush(
            MarkdownEditorPalette.CurrentLineBackgroundKey,
            MarkdownEditorPalette.CurrentLineBackgroundKey);
        var separator = ResolveBrush(MarkdownEditorPalette.SeparatorKey, MarkdownEditorPalette.SeparatorKey);

        _container.Background = background;
        Foreground = foreground;

        
        if (_blockOptions.Apply(foreground, muted, accent, code, link, codeBackground, separator)
            && _models.Count > 0)
        {
            RebuildBlocks();
        }
    }

    private IBrush? ResolveBrush(string key, string fallbackKey)
    {
        if (this.TryFindResource(key, ActualThemeVariant, out var resource)
            && resource is IBrush brush)
        {
            return brush;
        }

        return MarkdownEditorPalette.Resolve(key, ActualThemeVariant)
               ?? MarkdownEditorPalette.Resolve(fallbackKey, ActualThemeVariant);
    }

    #endregion
}

public sealed class AsyncParseEventArgs(int length, bool stale = false) : EventArgs
{
    public int Length { get; } = length;
    public bool Stale { get; } = stale;
}

public partial class MarkdownLiveEditorView
{
        public event EventHandler<AsyncParseEventArgs>? AsyncParseStarted;

        public event EventHandler<AsyncParseEventArgs>? AsyncParseFinished;
}
