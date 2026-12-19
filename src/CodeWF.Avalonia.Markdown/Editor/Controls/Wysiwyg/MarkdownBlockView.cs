using Avalonia;
using CodeWF.Avalonia.Markdown.Core.Blocks;
using global::Avalonia.Controls;
using global::Avalonia.Input;
using global::Avalonia.Input.Platform;
using global::Avalonia.Interactivity;
using global::Avalonia.Layout;
using global::Avalonia.Media;
using global::Avalonia.VisualTree;
using CodeWF.Avalonia.Markdown.Controls;
using CodeWF.Toolkit.Lang;
using global::Avalonia.Threading;
using global::Avalonia.Controls.Templates;
using global::Avalonia.Controls.Presenters;
using global::Avalonia.Data;
using CodeWF.Avalonia.Markdown.Mermaid;

namespace CodeWF.Avalonia.Markdown.Editor.Controls.Wysiwyg;

internal class MarkdownInputTextBox : TextBox
{
    protected override Type StyleKeyOverride => typeof(TextBox);
    public Action<TextInputEventArgs>? BeforeTextInput { get; set; }
    protected override void OnTextInput(TextInputEventArgs e)
    {
        BeforeTextInput?.Invoke(e);
        if (!e.Handled) base.OnTextInput(e);
    }

        public override void Render(DrawingContext context)
    {
        base.Render(context);
        foreach (var presenter in this.GetVisualDescendants().OfType<MarkdownInlinePresenter>())
            presenter.DrawImageOverlays(context, this);
    }
}

internal sealed class MarkdownBlockView : UserControl
{
    private readonly MarkdownRichTextView _richText = new();
    private MarkdownInputTextBox _editor;
    private readonly TextBox? _codeLanguage;
    private readonly Border _root;
    private readonly Grid _layer = new();
    private readonly Canvas _editingLayer = new() { IsVisible = false };
    private readonly Canvas _searchHighlightLayer = new() { IsHitTestVisible = false, IsVisible = false };
    private IReadOnlyList<(int Start, int Length, IBrush Brush)> _searchHighlights = [];
    private SelectableTextBlock? _searchOverlayTarget;
    private bool _searchOverlayPaintQueued;
    private Control? _editingText;
    private bool _inlineEditing;
    private MarkdownViewer? _preview;
    private readonly bool _isCode;
    private readonly bool _isTableCell;
    private readonly MarkdownBlockViewOptions _options;
    private TopLevel? _diagramOwner;
    private bool IsDiagram => _isCode && string.Equals(Model.Language, "mermaid", StringComparison.OrdinalIgnoreCase);

        private bool HasImageSyntax => !_isCode && !_isTableCell && Model.Kind != MarkdownBlockKind.Raw
        && ModelText.Contains("![", StringComparison.Ordinal);
    private bool IsSourceOverlay => IsDiagram;

    private double _runFontSize = 15;

    private bool _editing;
    private bool _syncingText;
    private Button? _grip;
    private IPointer? _selectionPointer;
    private int _pointerSelectionAnchor;
    private string _editOriginalText = string.Empty;
    private string _editOriginalLanguage = string.Empty;
    private int _stableSelectionStart;
    private int _stableSelectionEnd;

    public MarkdownBlockView(MarkdownBlockModel model, bool isCode, MarkdownBlockViewOptions options, bool isTableCell = false)
    {
        Model = model;
        _isCode = isCode;
        _isTableCell = isTableCell;
        _options = options;
        _editor = IsSourceOverlay ? new MermaidSourceInput() : new MarkdownInputTextBox();
        ApplyHeadingAlignment();

        if (isCode && !IsDiagram)
        {
            
            _layer.RowDefinitions = new RowDefinitions("Auto,20");
            Grid.SetRowSpan(_editingLayer, 2);
            
            
            _codeLanguage = new TextBox
            {
                Classes = { "MdCodeLanguageInput" }, Width = 180, Height = 24, MinHeight = 0,
                Padding = new Thickness(8, 2), FontSize = 12, TextAlignment = TextAlignment.Center, PlaceholderText = "text",
                Background = options.CodeBackgroundBrush, Foreground = options.TextBrush,
                BorderBrush = options.SeparatorBrush, BorderThickness = new Thickness(1),
                CornerRadius = new CornerRadius(3), IsReadOnly = true, Cursor = new Cursor(StandardCursorType.Hand)
            };
            _codeLanguage.PointerPressed += (_, e) =>
            {
                if (!_editing) return;
                _codeLanguage.IsReadOnly = false;
                _codeLanguage.Focus();
                e.Handled = true;
            };
            _codeLanguage.LostFocus += (_, _) =>
            {
                _codeLanguage.IsReadOnly = true;
                CommitIfFocusLeft();
            };
            _codeLanguage.TextChanged += (_, _) =>
            {
                if (!_editing || _syncingText) return;
                var language = (_codeLanguage.Text ?? string.Empty).Trim().Replace("`", string.Empty);
                if (Model.Language == language) return;
                Model.Language = language; UpdateRichText(); TextCommitted?.Invoke(this, ModelText, null);
            };
            _codeLanguage.KeyDown += (_, e) =>
            {
                if (e.Key == Key.Enter) { _editor.Focus(); _codeLanguage.IsReadOnly = true; e.Handled = true; }
                else if (e.Key == Key.Escape) { CancelEdit(); e.Handled = true; }
            };
            _editingLayer.Children.Add(_codeLanguage);
        }

        ConfigureSourceInput();

        _editingLayer.Children.Add(_editor);
        _layer.Children.Add(_richText); _layer.Children.Add(_editingLayer);
        _layer.Children.Add(_searchHighlightLayer);
        
        _grip = new Button
        {
            Classes = { "md-block-grip" },
            Content = new TextBlock { Text = "⠿", FontSize = 11, FontWeight = FontWeight.Bold },
            Focusable = false,
            Width = 18, Height = 18, MinWidth = 0, MinHeight = 0,
            Padding = new Thickness(0),
            HorizontalAlignment = HorizontalAlignment.Right,
            VerticalAlignment = VerticalAlignment.Top,
            Margin = new Thickness(0, 2, 2, 0),
            IsVisible = false,
            Cursor = new Cursor(StandardCursorType.SizeAll),
        };
        
        
        ToolTip.SetTip(_grip, MarkdownLocalization.GetResource(MarkdownL.EditorReorderGripToolTip));
        
        
        
        
        _grip.AddHandler(Button.PointerPressedEvent, (_, args) =>
        {
            if (args.GetCurrentPoint(_grip).Properties.IsLeftButtonPressed && !_editing)
            {
                ReorderDragStarted?.Invoke(this, args);
                args.Handled = true;
            }
        }, RoutingStrategies.Bubble, handledEventsToo: true);
        _layer.Children.Add(_grip);
        PropertyChanged += (_, args) =>
        {
            if (args.Property.Name == nameof(IsPointerOver)) UpdateGripVisibility();
        };
        _root = new Border { Child = _layer };
        Content = _root;

        
        
        AddHandler(PointerPressedEvent, OnPointerPressed, RoutingStrategies.Tunnel);
        AddHandler(PointerMovedEvent, OnPointerMoved, RoutingStrategies.Tunnel);
        AddHandler(PointerReleasedEvent, OnPointerReleased, RoutingStrategies.Tunnel);
        PointerCaptureLost += (_, _) => _selectionPointer = null;
        UpdateRichText();
        LayoutUpdated += (_, _) =>
        {
            if (_inlineEditing) PositionInlineEditor();


            if (_editing && _inlineEditing) UpdateInlineImageHost();
            if (_searchOverlayTarget is not null && _searchHighlights.Count > 0) QueueSearchOverlayPaint(_searchOverlayTarget);
        };
        DetachedFromVisualTree += (_, _) => StopWatchingDiagramPointer();
    }

        private void ApplyHeadingAlignment()
    {
        if (Model.Kind != MarkdownBlockKind.Heading || Model.HeadingLevel is < 1 or > 6) return;
        if (CodeWF.Avalonia.Markdown.Themes.ArticleTypographyResolver.Find(_options.TypographyTheme)
            is not { } article || Model.HeadingLevel > article.Headings.Length) return;
        if (Enum.TryParse<TextAlignment>(article.Headings[Model.HeadingLevel - 1].Alignment, out var alignment))
        {
            _editor.TextAlignment = alignment;
            _richText.TextAlignment = alignment;
        }
    }

    private void ConfigureSourceInput()
    {
        _editor.AcceptsReturn = true;
        _editor.ClearSelectionOnLostFocus = false;
        _editor.TextWrapping = TextWrapping.Wrap;
        _editor.FontFamily = _isCode || IsSourceOverlay ? _options.CodeFontFamily : _options.ContentFontFamily;
        if (_isCode) _editor.TextWrapping = _options.CodeWrap ? TextWrapping.Wrap : TextWrapping.NoWrap;
        _editor.FontSize = _runFontSize;
        _editor.Foreground = _options.TextBrush;
        _editor.CaretBrush = _options.AccentBrush;
        _editor.HorizontalAlignment = HorizontalAlignment.Stretch;
        _editor.Text = ModelText;
        if (IsSourceOverlay)
        {
            _layer.RowDefinitions = new RowDefinitions("Auto,Auto");
            _editor.Margin = new Thickness(0, 0, 0, 10);
            _editor.Background = _options.CodeBackgroundBrush;
            _editor.BorderBrush = _options.SeparatorBrush;
            if (!IsDiagram)
            {
                
                _editor.MinHeight = 0;
            }
        }
        else
        {
            _editor.Padding = new Thickness(0);
            _editor.BorderThickness = new Thickness(0);
            _editor.Background = Brushes.Transparent;
            
            
            
            _editor.MinWidth = 160;
            _editor.MinHeight = _runFontSize * 1.6;
            
            
            _layer.MinHeight = _editor.MinHeight;
            _editor.Template = new FuncControlTemplate<TextBox>((box, scope) =>
            {
                
                
                
                var presenter = new IncrementalTextPresenter { Name = "PART_TextPresenter" };
                scope.Register("PART_TextPresenter", presenter);
                foreach (var (boxProperty, presenterProperty) in new (AvaloniaProperty, AvaloniaProperty)[]
                         {
                             (TextBox.TextProperty, IncrementalTextPresenter.TextProperty),
                             (TextBox.CaretIndexProperty, IncrementalTextPresenter.CaretIndexProperty),
                             (TextBox.SelectionStartProperty, IncrementalTextPresenter.SelectionStartProperty),
                             (TextBox.SelectionEndProperty, IncrementalTextPresenter.SelectionEndProperty),
                             (TextBox.FontFamilyProperty, global::Avalonia.Controls.Documents.TextElement.FontFamilyProperty),
                             (TextBox.FontSizeProperty, global::Avalonia.Controls.Documents.TextElement.FontSizeProperty),
                             (TextBox.FontWeightProperty, global::Avalonia.Controls.Documents.TextElement.FontWeightProperty),
                             (TextBox.FontStyleProperty, global::Avalonia.Controls.Documents.TextElement.FontStyleProperty),
                             (TextBox.ForegroundProperty, global::Avalonia.Controls.Documents.TextElement.ForegroundProperty),
                             (TextBox.CaretBrushProperty, IncrementalTextPresenter.CaretBrushProperty),
                             (TextBox.SelectionBrushProperty, IncrementalTextPresenter.SelectionBrushProperty),
                             (TextBox.TextWrappingProperty, IncrementalTextPresenter.TextWrappingProperty),
                             (TextBox.LineHeightProperty, IncrementalTextPresenter.LineHeightProperty),
                             (TextBox.LineHeightProperty, IncrementalTextPresenter.ParagraphLineHeightProperty),
                             (TextBox.TextAlignmentProperty, IncrementalTextPresenter.TextAlignmentProperty),
                         })
                {
                    presenter.Bind(presenterProperty, box.GetObservable(boxProperty));
                }



                var searchUnderlay = new MarkdownSearchHighlightUnderlay(presenter);
                presenter.HighlightUnderlay = searchUnderlay;
                var scroll = new ScrollViewer { Name = "PART_ScrollViewer", Content = new Grid { Children = { searchUnderlay, presenter } },
                    HorizontalScrollBarVisibility = global::Avalonia.Controls.Primitives.ScrollBarVisibility.Disabled,
                    VerticalScrollBarVisibility = global::Avalonia.Controls.Primitives.ScrollBarVisibility.Disabled };
                scope.Register("PART_ScrollViewer", scroll); return scroll;
            });
        }
        _editor.TextChanged += (_, _) =>
        {
            if (!_editing || _syncingText) return;
            var text = _editor.Text ?? string.Empty;
            if (string.Equals(ModelText, text, StringComparison.Ordinal)) return;
            var previous = ModelText;
            ModelText = text;
            UpdateRichText();
            TextCommitted?.Invoke(this, ModelText, previous);
            _stableSelectionStart = _editor.SelectionStart;
            _stableSelectionEnd = _editor.SelectionEnd;
        };
        
        _editor.AddHandler(PointerPressedEvent, OnEditorPointerPressed, RoutingStrategies.Tunnel);
        _editor.LostFocus += (_, _) => CommitIfFocusLeft();
        _editor.AddHandler(KeyDownEvent, OnEditorKeyDown, RoutingStrategies.Tunnel);
        _editor.PropertyChanged += (_, e) =>
        {
            if (_editing && e.Property.Name is "CaretIndex" or "SelectionStart" or "SelectionEnd")
            {
                if (!_syncingText && string.Equals(_editor.Text, ModelText, StringComparison.Ordinal))
                {
                    _stableSelectionStart = _editor.SelectionStart;
                    _stableSelectionEnd = _editor.SelectionEnd;
                }
                EditorSelectionChanged?.Invoke();
            }
        };
    }

    private void EnsureSourceInput()
    {
        if (IsSourceOverlay == (_editor is MermaidSourceInput)) return;
        var wasEditing = _editing;
        var caret = _editor.CaretIndex;
        var originalText = _editOriginalText;
        var originalLanguage = _editOriginalLanguage;
        var textEntering = _editor.BeforeTextInput;
        _editing = false;
        UpdateGripVisibility();
        EndInlineEditor();
        _editingLayer.Children.Remove(_editor);
        _editor = IsSourceOverlay ? new MermaidSourceInput() : new MarkdownInputTextBox();
        ConfigureSourceInput();
        _editor.BeforeTextInput = textEntering;
        _editingLayer.Children.Add(_editor);
        _layer.RowDefinitions = new RowDefinitions(IsSourceOverlay ? "Auto,Auto" : "Auto,20");
        if (wasEditing)
        {
            BeginEdit(caret);
            _editOriginalText = originalText;
            _editOriginalLanguage = originalLanguage;
        }
    }

        public Action<MarkdownBlockView, string, string?>? TextCommitted { get; set; }

        public Action<int>? NavigateRequested { get; set; }
    public Func<int, double?, bool>? BoundaryNavigateRequested { get; set; }
    public Func<int, bool>? MergeRequested { get; set; }
    public Action<int>? IndentRequested { get; set; }

        public Action<MarkdownBlockView>? EditingStarted { get; set; }
        public Action? EditorSelectionChanged { get; set; }
        internal Action<TextInputEventArgs>? TextEntering { get => _editor.BeforeTextInput; set => _editor.BeforeTextInput = value; }

        public Func<MarkdownBlockView, bool>? FenceCompleted { get; set; }

        public Func<Task<bool>>? PasteFromClipboard { get; set; }

        public event EventHandler<PointerPressedEventArgs>? ReorderDragStarted;

    private async Task RunClipboardPasteAsync(Func<Task<bool>> handler)
    {
        try
        {
            if (await handler()) return;
        }
        catch (Exception ex)
        {
            CodeWF.Toolkit.Logging.Logger.Warn($"[MarkdownBlockView] {ex}", ex);
            
        }
        if (_editing)
        {
            if (_isTableCell) await PasteTableCellTextAsync();
            else _editor.Paste();
        }
    }

    private async Task PasteTableCellTextAsync()
    {
        var clipboard = TopLevel.GetTopLevel(_editor)?.Clipboard;
        if (clipboard is null) return;
        var text = await clipboard.TryGetTextAsync();
        if (!string.IsNullOrEmpty(text)) InsertText(MarkdownTableCellText.Normalize(text));
    }

        public Action<MarkdownBlockView, int>? SplitRequested { get; set; }

    public Action<Shared.Rendering.MarkdownLinkClickEventArgs>? LinkActivated { get; set; }

    public MarkdownBlockModel Model { get; }

    private bool _renderQuoteAsParagraph;
    internal bool RenderQuoteAsParagraph
    {
        get => _renderQuoteAsParagraph;
        set { _renderQuoteAsParagraph = value; UpdateRichText(); }
    }

        public double RunFontSize
    {
        get => _runFontSize;
        set
        {
            _runFontSize = value;
            _editor.FontSize = value;
            UpdateRichText();
        }
    }

    internal double RunLineHeight
    {
        get => _richText.LineHeight;
        set { _richText.LineHeight = value; _editor.LineHeight = value; }
    }

        public void NotifyModelChanged()
    {
        RefreshFromModel();
        TextCommitted?.Invoke(this, Model.Text, null);
    }

    public bool IsEditing => _editing;

    public void InsertText(string text)
    {
        if (!_editing) BeginEditAtEnd();
        var start = Math.Min(_editor.SelectionStart, _editor.SelectionEnd);
        var length = Math.Abs(_editor.SelectionEnd - _editor.SelectionStart);
        _editor.Text = CurrentText.Remove(start, length).Insert(start, text);
        _editor.CaretIndex = start + text.Length;
    }

        internal TextBox? ActiveEditor => _editing ? _editor : null;
    internal TextBox EditingInput => _editor;
    internal (int Start, int End) SelectionBeforeTextChange => (_stableSelectionStart, _stableSelectionEnd);

        internal string CurrentText => _editing ? _editor.Text ?? string.Empty : ModelText;

    private string ModelText
    {
        get => Model.Kind == MarkdownBlockKind.Raw ? Model.Raw : Model.Text;
        set { if (Model.Kind == MarkdownBlockKind.Raw) Model.Raw = value; else Model.Text = value; }
    }

        public void BeginEditAtEnd() => BeginEdit(ModelText.Length);

        public void BeginEdit(int caretIndex)
    {
        if (_editing)
        {
            _editor.CaretIndex = Math.Clamp(caretIndex, 0, _editor.Text?.Length ?? 0);
            _stableSelectionStart = _stableSelectionEnd = _editor.CaretIndex;
            _editor.Focus();
            return;
        }

        _editOriginalText = ModelText;
        _editOriginalLanguage = Model.Language;
        _syncingText = true;
        _editor.Text = ModelText;
        if (_codeLanguage is not null) _codeLanguage.Text = Model.Language;
        _syncingText = false;
        _editing = true;
        UpdateRichText();
        UpdateGripVisibility();
        _inlineEditing = !IsSourceOverlay && (_isCode || Model.Kind != MarkdownBlockKind.Raw);
        if (IsSourceOverlay)
        {
            _editor.IsVisible = true;
            _editingLayer.Children.Remove(_editor);
            SetDisplay(_preview!);
            _diagramOwner = TopLevel.GetTopLevel(this);
            _diagramOwner?.AddHandler(PointerPressedEvent, OnDiagramOutsidePointer, RoutingStrategies.Tunnel, handledEventsToo: true);
        }
        else if (_inlineEditing)
        {
            _editingLayer.IsVisible = true;
            PositionInlineEditor();
        }
        else
        {
            _editingLayer.Children.Remove(_editor);
            _root.Child = _editor;
        }
        var focusGranted = _editor.Focus();
        CodeWF.Toolkit.Logging.Logger.Debug($"beginedit focus={focusGranted} immediate={_editor.IsFocused} " +
            $"editorAttached={_editor.IsAttachedToVisualTree()} visible={IsEffectivelyVisible} layerVisible={_editingLayer.IsVisible} inline={_inlineEditing}");
        _editor.CaretIndex = Math.Clamp(caretIndex, 0, _editor.Text?.Length ?? 0);
        _stableSelectionStart = _stableSelectionEnd = _editor.CaretIndex;
        EditingStarted?.Invoke(this);
        ApplySearchHighlightsToDisplay();
        if (!_editor.IsFocused)
        {
            
            
            var retryCaret = Math.Clamp(caretIndex, 0, _editor.Text?.Length ?? 0);
            Dispatcher.UIThread.Post(() =>
            {
                if (_editing && !_editor.IsFocused && IsEffectivelyVisible)
                {
                    _editor.Focus();
                    _editor.CaretIndex = Math.Clamp(retryCaret, 0, _editor.Text?.Length ?? 0);
                    _editor.SelectionStart = _editor.SelectionEnd = _editor.CaretIndex;
                }
            }, DispatcherPriority.Background);
        }
    }

        public void CommitAndRender()
    {
        if (!_editing)
        {
            return;
        }

        _editing = false;
        UpdateGripVisibility();
        EndInlineEditor();
        var text = _editor.Text ?? string.Empty;
        if (!string.Equals(text, ModelText, StringComparison.Ordinal))
        {
            var previous = ModelText;
            ModelText = text;
            TextCommitted?.Invoke(this, text, previous);
        }
        UpdateRichText();
        if (IsSourceOverlay) _editor.IsVisible = false;
        ApplySearchHighlightsToDisplay();
    }

        public bool IsPureText =>
        !_isCode && !_isTableCell && !IsDiagram
        && Model.Kind is MarkdownBlockKind.Paragraph or MarkdownBlockKind.Heading
            or MarkdownBlockKind.ListItem or MarkdownBlockKind.Quote;

        public bool IsPersistentEdit => IsPureText || (_isCode && !IsDiagram);

    private void CommitIfFocusLeft() => Dispatcher.UIThread.Post(() =>
    {
        if (IsPersistentEdit) return;
        if (!_editor.IsKeyboardFocusWithin && _codeLanguage?.IsKeyboardFocusWithin != true) CommitAndRender();
    }, DispatcherPriority.Input);

    private void OnDiagramOutsidePointer(object? sender, PointerPressedEventArgs args)
    {
        if (args.Source is Visual source && (source == this || source.GetVisualAncestors().Contains(this))) return;
        CommitAndRender();
    }

    private void StopWatchingDiagramPointer()
    {
        _diagramOwner?.RemoveHandler(PointerPressedEvent, OnDiagramOutsidePointer);
        _diagramOwner = null;
    }

    private void CancelEdit()
    {
        var previousText = ModelText;
        var previousLanguage = Model.Language;
        _syncingText = true;
        _editor.Text = _editOriginalText;
        if (_codeLanguage is not null) _codeLanguage.Text = _editOriginalLanguage;
        _syncingText = false;
        Model.Language = _editOriginalLanguage;
        ModelText = _editOriginalText;
        UpdateRichText();
        _editor.CaretIndex = Math.Clamp(_editor.CaretIndex, 0, _editor.Text?.Length ?? 0);
        _editor.SelectionStart = _editor.SelectionEnd = _editor.CaretIndex;
        _stableSelectionStart = _stableSelectionEnd = _editor.CaretIndex;
        if (!string.Equals(previousText, _editOriginalText, StringComparison.Ordinal)
            || !string.Equals(previousLanguage, _editOriginalLanguage, StringComparison.Ordinal))
        {
            TextCommitted?.Invoke(this, ModelText, previousText);
        }
    }

        public void RefreshFromModel()
    {
        if (_editing)
        {
            return;
        }

        UpdateRichText();
    }

        public void SyncEditorFromModel(int caretIndex)
    {
        if (!_editing)
        {
            UpdateRichText();
            return;
        }

        _syncingText = true;
        _editor.Text = ModelText;
        if (_codeLanguage is not null) _codeLanguage.Text = Model.Language;
        _syncingText = false;
        UpdateRichText();
        if (_inlineEditing) PositionInlineEditor();
        _editor.CaretIndex = Math.Clamp(caretIndex, 0, _editor.Text?.Length ?? 0);
        _editor.SelectionStart = _editor.SelectionEnd = _editor.CaretIndex;
        _stableSelectionStart = _stableSelectionEnd = _editor.CaretIndex;
    }

    private void OnPointerPressed(object? sender, PointerPressedEventArgs e)
    {
        if (e.Source is Visual interactive && IsInteractiveChild(interactive)) return;
        if (e.Source is Visual languageSource && _codeLanguage is not null && (languageSource == _codeLanguage || languageSource.GetVisualAncestors().Contains(_codeLanguage))) return;
        if (_editing || !e.GetCurrentPoint(this).Properties.IsLeftButtonPressed)
        {
            return;
        }

        var offset = GetPointerTextOffset(e);
        BeginEdit(offset);
        _pointerSelectionAnchor = offset;
        _editor.SelectionStart = _editor.SelectionEnd = offset;
        
        _selectionPointer = e.Pointer;
        e.Pointer.Capture(this);
        e.Handled = true;
    }

    internal static bool IsInteractiveChild(Visual source) => source.GetVisualAncestors().Prepend(source)
        .Any(element => element is global::Avalonia.Controls.Primitives.ScrollBar or Button);

        private void OnEditorPointerPressed(object? sender, PointerPressedEventArgs e)
    {
        if (!IsPureText) return;
        var point = e.GetCurrentPoint(_editor);
        if (!point.Properties.IsLeftButtonPressed || (e.KeyModifiers & KeyModifiers.Control) == 0) return;
        var offset = GetPointerTextOffset(e);
        var url = MarkdownTextRunParser.Parse(ModelText)
            .Where(run => run.LinkUrl is not null
                && offset >= run.SourceStart && offset < run.SourceStart + run.Text.Length)
            .Select(run => (Url: run.LinkUrl, Text: run.Text))
            .FirstOrDefault();
        if (url.Url is null) return;
        var args = new Shared.Rendering.MarkdownLinkClickEventArgs
        {
            Url = url.Url,
            LinkText = url.Text,
            RequiresConfirmation = Shared.Rendering.MarkdownUrlPolicy.IsMisleadingLinkText(url.Text, url.Url),
        };
        LinkActivated?.Invoke(args);
        if (!args.Cancel) Shared.Rendering.MarkdownUrlPolicy.Open(args.Url);
        e.Handled = true;
    }

    internal int GetPointerTextOffset(PointerEventArgs e) => GetPositionTextOffset(e.GetPosition(this));

        internal int GetPositionTextOffset(Point position)
    {
        if (_editing && _editor.GetVisualDescendants().OfType<TextPresenter>().FirstOrDefault() is { } presenter)
        {
            var presenterPosition = this.TranslatePoint(position, presenter) ?? default;
            return Math.Clamp(presenter.TextLayout.HitTestPoint(presenterPosition).TextPosition, 0, ModelText.Length);
        }
        var offset = _preview is null
            ? MarkdownTextRunParser.GetSourceOffset(ModelText, _richText.GetTextOffset(position))
            : ModelText.Length;
        if (_preview is not null)
        {
            var text = _preview.GetVisualDescendants().OfType<SelectableTextBlock>()
                .FirstOrDefault(block => !_isCode || block.Classes.Contains("MdCodeBlockText"));
            if (text?.TextLayout is { } layout)
            {
                var textPosition = this.TranslatePoint(position, text) ?? default;
                var visible = layout.HitTestPoint(textPosition).TextPosition;
                offset = _isCode || Model.Kind == MarkdownBlockKind.Raw ? visible
                    : MarkdownTextRunParser.GetSourceOffset(ModelText, visible);
            }
            else
            {
                
                
                var segment = _preview.GetVisualDescendants()
                    .OfType<global::CodeWF.Avalonia.Markdown.Rendering.MarkdownTextSegmentView>()
                    .FirstOrDefault(block => !_isCode || block.Classes.Contains("MdCodeBlockText"));
                if (segment is CodeWF.Avalonia.Markdown.Shared.Rendering.IMarkdownTextSelectionVisual visual
                    && this.TranslatePoint(position, segment) is { } local)
                {
                    var visible = visual.HitTestOffset(local);
                    offset = _isCode || Model.Kind == MarkdownBlockKind.Raw ? visible
                        : MarkdownTextRunParser.GetSourceOffset(ModelText, visible);
                }
            }
        }
        return Math.Clamp(offset, 0, ModelText.Length);
    }

    internal void SetTextSelection(int start, int end)
    {
        start = Math.Clamp(start, 0, ModelText.Length); end = Math.Clamp(end, 0, ModelText.Length);
        if (_editing)
        {
            _editor.CaretIndex = end; _editor.SelectionStart = start; _editor.SelectionEnd = end;
            return;
        }
        if (_preview is null) return;
        var text = _preview.GetVisualDescendants().OfType<SelectableTextBlock>()
            .FirstOrDefault(block => !_isCode || block.Classes.Contains("MdCodeBlockText"));
        if (text is null)
        {
            
            
            
            var segment = _preview.GetVisualDescendants()
                .OfType<global::CodeWF.Avalonia.Markdown.Rendering.MarkdownTextSegmentView>()
                .FirstOrDefault(block => !_isCode || block.Classes.Contains("MdCodeBlockText"));
            if (segment is null) return;
            if (start == 0 && end == 0)
            {
                ((CodeWF.Avalonia.Markdown.Shared.Rendering.IMarkdownTextSelectionVisual)segment).ClearSelection();
                return;
            }

            var visibleStart = _isCode || Model.Kind == MarkdownBlockKind.Raw ? start : MarkdownTextRunParser.GetTextOffset(ModelText, start);
            var visibleEnd = _isCode || Model.Kind == MarkdownBlockKind.Raw ? end : MarkdownTextRunParser.GetTextOffset(ModelText, end);
            ((CodeWF.Avalonia.Markdown.Shared.Rendering.IMarkdownTextSelectionVisual)segment).ApplySelection(visibleStart, visibleEnd);
            return;
        }
        text.SelectionStart = _isCode || Model.Kind == MarkdownBlockKind.Raw ? start : MarkdownTextRunParser.GetTextOffset(ModelText, start);
        text.SelectionEnd = _isCode || Model.Kind == MarkdownBlockKind.Raw ? end : MarkdownTextRunParser.GetTextOffset(ModelText, end);
    }

    internal Rect? GetTextBounds(int offset)
    {
        Visual? text;
        global::Avalonia.Media.TextFormatting.TextLayout? layout;
        int textLength;
        int visibleOffset;
        if (_editing)
        {
            if (_editor.GetVisualDescendants().OfType<TextPresenter>().FirstOrDefault() is not { } presenter) return null;
            text = presenter;
            layout = presenter.TextLayout;
            textLength = _editor.Text?.Length ?? 0;
            visibleOffset = offset;
        }
        else
        {
            var previewText = _preview?.GetVisualDescendants().OfType<SelectableTextBlock>()
                .FirstOrDefault(block => !_isCode || block.Classes.Contains("MdCodeBlockText"));
            if (previewText is not null)
            {
                text = previewText;
                layout = previewText.TextLayout;
                textLength = previewText.Text?.Length ?? 0;
                visibleOffset = _isCode || Model.Kind == MarkdownBlockKind.Raw
                    ? offset
                    : MarkdownTextRunParser.GetTextOffset(ModelText, offset);
            }
            else if (_preview?.GetVisualDescendants()
                .OfType<global::CodeWF.Avalonia.Markdown.Rendering.MarkdownTextSegmentView>()
                .FirstOrDefault(candidate => !_isCode || candidate.Classes.Contains("MdCodeBlockText")) is { } segment
                && segment.GetTextBounds(_isCode || Model.Kind == MarkdownBlockKind.Raw
                    ? offset : MarkdownTextRunParser.GetTextOffset(ModelText, offset)) is { } segmentBounds)
            {
                var segmentOrigin = segment.TranslatePoint(segmentBounds.TopLeft, this);
                return segmentOrigin is { } point ? new Rect(point, segmentBounds.Size) : null;
            }
            else return null;
        }

        var position = layout.HitTestTextPosition(Math.Clamp(visibleOffset, 0, textLength));
        return text.TranslatePoint(position.TopLeft, this) is { } origin ? new Rect(origin, position.Size) : null;
    }

    public void ApplySearchHighlights(IReadOnlyList<(int Start, int Length, IBrush Brush)> highlights)
    {
        _searchHighlights = highlights;
        ApplySearchHighlightsToDisplay();
    }

    public void ClearSearchHighlights() => ApplySearchHighlights([]);

    internal IReadOnlyList<(int Start, int Length, IBrush Brush)> CurrentSearchHighlights => _searchHighlights;

    private void ApplySearchHighlightsToDisplay()
    {
        var presenter = _editor.GetVisualDescendants().OfType<IncrementalTextPresenter>().FirstOrDefault();
        if (_editing)
        {
            HideSearchOverlay();
            presenter?.ApplySearchHighlights(_searchHighlights);
            return;
        }
        presenter?.ApplySearchHighlights([]);
        if (_preview is null)
        {
            HideSearchOverlay();
            return;
        }

        var segment = _preview.GetVisualDescendants()
            .OfType<global::CodeWF.Avalonia.Markdown.Rendering.MarkdownTextSegmentView>()
            .FirstOrDefault(candidate => !_isCode || candidate.Classes.Contains("MdCodeBlockText"));
        if (segment is global::CodeWF.Avalonia.Markdown.Shared.Rendering.IMarkdownSearchHighlightVisual visual)
        {
            visual.ApplySearchHighlights(ConvertSearchHighlights());
            HideSearchOverlay();
            return;
        }

        var text = _preview.GetVisualDescendants().OfType<SelectableTextBlock>()
            .FirstOrDefault(block => !_isCode || block.Classes.Contains("MdCodeBlockText"));
        if (text is null)
        {
            HideSearchOverlay();
            return;
        }
        QueueSearchOverlayPaint(text);
    }

    private List<(int Start, int Length, IBrush Brush)> ConvertSearchHighlights()
    {
        if (_isCode || Model.Kind == MarkdownBlockKind.Raw)
        {
            return _searchHighlights.Select(item => (item.Start, item.Length, item.Brush)).ToList();
        }

        var result = new List<(int Start, int Length, IBrush Brush)>();
        foreach (var item in _searchHighlights)
        {
            var from = Math.Clamp(item.Start, 0, ModelText.Length);
            var to = Math.Clamp(item.Start + item.Length, from, ModelText.Length);
            if (to <= from) continue;
            var visibleFrom = MarkdownTextRunParser.GetTextOffset(ModelText, from);
            var visibleTo = MarkdownTextRunParser.GetTextOffset(ModelText, to);
            if (visibleTo > visibleFrom) result.Add((visibleFrom, visibleTo - visibleFrom, item.Brush));
        }
        return result;
    }

    private void QueueSearchOverlayPaint(SelectableTextBlock text)
    {
        if (_searchHighlights.Count == 0)
        {
            HideSearchOverlay();
            return;
        }
        _searchOverlayTarget = text;
        _searchHighlightLayer.IsVisible = true;
        if (_searchOverlayPaintQueued) return;
        _searchOverlayPaintQueued = true;
        Dispatcher.UIThread.Post(() =>
        {
            _searchOverlayPaintQueued = false;
            if (_searchOverlayTarget is { } target && _searchHighlights.Count > 0) RepaintSearchOverlay(target);
        }, DispatcherPriority.Background);
    }

    private void RepaintSearchOverlay(SelectableTextBlock text)
    {
        if (text.TextLayout is not { } layout)
        {
            HideSearchOverlay();
            return;
        }
        var textLength = text.Text?.Length ?? 0;
        _searchHighlightLayer.Children.Clear();
        foreach (var (start, length, brush) in ConvertSearchHighlights())
        {
            if (length <= 0 || brush is null) continue;
            var from = Math.Clamp(start, 0, textLength);
            var to = Math.Clamp(start + length, from, textLength);
            if (to <= from) continue;
            foreach (var rect in layout.HitTestTextRange(from, to - from))
            {
                if (text.TranslatePoint(rect.TopLeft, _searchHighlightLayer) is not { } point) continue;
                var shape = new global::Avalonia.Controls.Shapes.Rectangle
                {
                    Fill = brush,
                    Width = Math.Max(1, rect.Width),
                    Height = Math.Max(1, rect.Height),
                    RadiusX = 2,
                    RadiusY = 2,
                };
                Canvas.SetLeft(shape, point.X);
                Canvas.SetTop(shape, point.Y);
                _searchHighlightLayer.Children.Add(shape);
            }
        }
    }

    private void HideSearchOverlay()
    {
        _searchOverlayTarget = null;
        _searchHighlightLayer.Children.Clear();
        _searchHighlightLayer.IsVisible = false;
    }

    private void OnPointerMoved(object? sender, PointerEventArgs e)
    {
        if (_selectionPointer != e.Pointer || !e.GetCurrentPoint(this).Properties.IsLeftButtonPressed) return;
        var offset = GetPointerTextOffset(e);
        _editor.CaretIndex = offset;
        _editor.SelectionStart = _pointerSelectionAnchor;
        _editor.SelectionEnd = offset;
        e.Handled = true;
    }

    private void OnPointerReleased(object? sender, PointerReleasedEventArgs e)
    {
        if (_selectionPointer != e.Pointer) return;
        _selectionPointer = null;
        e.Pointer.Capture(null);
        e.Handled = true;
    }

    private void OnEditorKeyDown(object? sender, KeyEventArgs e)
    {
        
        
        if (e.Key == Key.V && e.KeyModifiers == KeyModifiers.Control && PasteFromClipboard is { } paste)
        {
            e.Handled = true;
            _ = RunClipboardPasteAsync(paste);
            return;
        }
        
        
        var key = e.Key == Key.ImeProcessed
            ? e.PhysicalKey switch
            {
                PhysicalKey.Enter => Key.Enter,
                PhysicalKey.Backspace => Key.Back,
                PhysicalKey.Delete => Key.Delete,
                PhysicalKey.Escape => Key.Escape,
                PhysicalKey.Tab => Key.Tab,
                PhysicalKey.ArrowLeft => Key.Left,
                PhysicalKey.ArrowRight => Key.Right,
                PhysicalKey.ArrowUp => Key.Up,
                PhysicalKey.ArrowDown => Key.Down,
                _ => e.Key
            }
            : e.Key;
        CodeWF.Toolkit.Logging.Logger.Debug("block keydown " + e.Key + " -> " + key);
        if (e.KeyModifiers == KeyModifiers.None && _editor.SelectionStart == _editor.SelectionEnd)
        {
            var caret = _editor.CaretIndex;
            var length = CurrentText.Length;
            var direction = key is Key.Left or Key.Up or Key.Back ? -1 : 1;
            if (key is Key.Left or Key.Right && (direction < 0 ? caret == 0 : caret == length)
                && BoundaryNavigateRequested?.Invoke(direction, null) == true) { e.Handled = true; return; }
            if (key is Key.Up or Key.Down && _editor.GetVisualDescendants().OfType<TextPresenter>().FirstOrDefault() is { } presenter)
            {
                var rect = presenter.TextLayout.HitTestTextPosition(caret);
                if ((direction < 0 ? rect.Top < rect.Height : rect.Bottom >= presenter.TextLayout.Height - .5)
                    && BoundaryNavigateRequested?.Invoke(direction, rect.X) == true) { e.Handled = true; return; }
            }
            if (key is Key.Back or Key.Delete && (direction < 0 ? caret == 0 : caret == length)
                && MergeRequested?.Invoke(direction) == true) { e.Handled = true; return; }
        }
        switch (key)
        {
            case Key.Escape:
                CancelEdit();
                e.Handled = true;
                break;

            case Key.Enter when e.KeyModifiers == KeyModifiers.Control:
                CommitAndRender(); e.Handled = true; break;

            case Key.Enter when !_isCode && !HasImageSyntax && Model.Kind != MarkdownBlockKind.Raw && e.KeyModifiers == KeyModifiers.None:
                
                
                e.Handled = true;
                
                if (FenceCompleted?.Invoke(this) == true) return;
                var enterText = _editor.Text ?? string.Empty;
                var enterStart = Math.Clamp(Math.Min(_editor.SelectionStart, _editor.SelectionEnd), 0, enterText.Length);
                var enterEnd = Math.Clamp(Math.Max(_editor.SelectionStart, _editor.SelectionEnd), enterStart, enterText.Length);
                if (enterEnd > enterStart)
                {
                    _editor.Text = enterText.Remove(enterStart, enterEnd - enterStart);
                    _editor.CaretIndex = enterStart;
                }
                CommitAndRender();
                SplitRequested?.Invoke(this, _editor.CaretIndex);
                break;

            case Key.Enter when HasImageSyntax && e.KeyModifiers == KeyModifiers.None:
                
                CommitAndRender(); e.Handled = true; break;

            case Key.Enter when e.KeyModifiers == KeyModifiers.Shift:
                var start = Math.Min(_editor.SelectionStart, _editor.SelectionEnd);
                var length = Math.Abs(_editor.SelectionEnd - _editor.SelectionStart);
                var insertion = _isTableCell ? "<br>" : _isCode ? "\n" : "  \n";
                _editor.Text = CurrentText.Remove(start, length).Insert(start, insertion);
                _editor.CaretIndex = start + insertion.Length;
                e.Handled = true;
                break;

            case Key.Tab:
                e.Handled = true;
                
                
                if (Model.Kind == MarkdownBlockKind.ListItem)
                {
                    IndentRequested?.Invoke(e.KeyModifiers.HasFlag(KeyModifiers.Shift) ? -1 : 1);
                    break;
                }
                if (_isCode)
                {
                    var unit = "    ";
                    var codeStart = Math.Min(_editor.SelectionStart, _editor.SelectionEnd);
                    var codeEnd = Math.Max(_editor.SelectionStart, _editor.SelectionEnd);
                    var codeText = _editor.Text ?? string.Empty;
                    if (e.KeyModifiers.HasFlag(KeyModifiers.Shift))
                    {
                        
                        var lineBegin = codeText.LastIndexOf('\n', Math.Max(0, codeStart - 1)) + 1;
                        var blockStart = codeText.IndexOf('\n', codeEnd) is { } stop && stop >= 0 ? stop : codeText.Length;
                        var segment = codeText[lineBegin..blockStart];
                        var replaced = segment.Replace("\n    ", "\n");
                        replaced = replaced.Length >= 4 && replaced.StartsWith("    ")
                            ? replaced[4..]
                            : replaced.TrimStart(' ').Length < segment.TrimStart(' ').Length ? replaced.TrimStart(' ') : replaced;
                        if (replaced == segment) break;
                        _editor.Text = codeText[..lineBegin] + replaced + codeText[blockStart..];
                        _editor.CaretIndex = codeStart;
                        _editor.SelectionStart = _editor.SelectionEnd = codeStart;
                        break;
                    }
                    var selection = codeEnd - codeStart;
                    if (selection == 0)
                    {
                        _editor.Text = codeText[..codeStart] + unit + codeText[codeStart..];
                        _editor.CaretIndex = codeStart + unit.Length;
                        _editor.SelectionStart = _editor.SelectionEnd = _editor.CaretIndex;
                        break;
                    }
                    
                    var selBegin = codeText.LastIndexOf('\n', Math.Max(0, codeStart - 1)) + 1;
                    var indented = codeText[selBegin..codeEnd].Replace("\n", "\n" + unit);
                    _editor.Text = codeText[..selBegin] + unit + indented + codeText[codeEnd..];
                    var addedUnits = 1 + (indented.Length - (codeEnd - selBegin)) / unit.Length;
                    _editor.CaretIndex = codeStart + unit.Length;
                    _editor.SelectionStart = codeStart + unit.Length;
                    _editor.SelectionEnd = codeEnd + addedUnits * unit.Length;
                    break;
                }
                CommitAndRender();
                NavigateRequested?.Invoke(e.KeyModifiers.HasFlag(KeyModifiers.Shift) ? -1 : 1);
                break;
        }
    }

    private void UpdateGripVisibility()
    {
        if (_grip is null) return;
        _grip.IsVisible = !_editing && IsPointerOver && !IsDiagram;
    }

    private void UpdateRichText()
    {
        if (_isCode) EnsureSourceInput();
        if (_editing && !_inlineEditing && !IsSourceOverlay) return;
        if (IsDiagram)
        {
            _editor.Foreground = _options.TextBrush;
            _editor.Background = _options.CodeBackgroundBrush;
            _editor.BorderBrush = _options.SeparatorBrush;
        }
        var useViewer = !_isTableCell || ModelText.Contains("![", StringComparison.Ordinal) || ModelText.Contains('$');
        if (useViewer)
        {
            
            
            
            if (_editing && _inlineEditing && !_isCode) return;
            var preview = _preview ??= CreatePreview();
            preview.Classes.Set("MdLiveListContent", Model.Kind == MarkdownBlockKind.ListItem);
            preview.Classes.Set("MdBeforeHeading", Classes.Contains("MdBeforeHeading"));

            preview.SyntaxOptions = _options.SyntaxOptions;
            preview.ImageBasePath = _options.ImageBasePath;
            preview.TypographyTheme = _options.TypographyTheme;
            preview.TypographySize = _options.TypographySize;
            preview.ContentFontFamily = _options.ContentFontFamily;
            preview.ParagraphFontSize = _isTableCell ? _runFontSize : _options.FontSize;
            preview.CodeBlockFontSize = _options.CodeFontSize;
            preview.CodeBlockWrap = _options.CodeWrap;
            preview.Markdown = Model.Kind == MarkdownBlockKind.ListItem || RenderQuoteAsParagraph
                ? Model.Text : MarkdownBlockParser.WriteCanonical([Model]);
            SetDisplay(preview);
            return;
        }

        _richText.BindPalette(_options);
        _richText.FontWeight = Model.HeadingLevel > 0 ? FontWeight.Bold : FontWeight.Normal;
        _richText.RunFontSize = _runFontSize;
        _richText.SetRuns(_isCode
            ? MarkdownTextRunParser.Plain(Model.Text, code: true)
            : MarkdownTextRunParser.Parse(Model.Text, _options.SyntaxOptions));
        SetDisplay(_richText);
    }

    private void SetDisplay(Control display)
    {
        if (!_layer.Children.Contains(display))
        {
            _layer.Children.Clear();
            _layer.Children.Add(display);
            _layer.Children.Add(_editingLayer);
            _layer.Children.Add(_searchHighlightLayer);



            if (_grip is not null) _layer.Children.Add(_grip);
        }
        Grid.SetRow(display, IsSourceOverlay ? 1 : 0);
        if (IsSourceOverlay)
        {
            if (_editing && !_layer.Children.Contains(_editor))
            {
                _editingLayer.Children.Remove(_editor);
                _layer.Children.Add(_editor);
            }
        }
        if (!ReferenceEquals(_root.Child, _layer)) _root.Child = _layer;
    }
    private void PositionInlineEditor()
    {
        
        
        
        HideDisplaySurfaces();
        
        
        
        
        
        
        var text = _preview?.GetVisualDescendants().OfType<Control>()
            .FirstOrDefault(block => (!_isCode || block.Classes.Contains("MdCodeBlockText"))
                && (block is SelectableTextBlock or global::CodeWF.Avalonia.Markdown.Rendering.MarkdownTextSegmentView));
        if (text is not null && text.TranslatePoint(default, _layer) is { } point)
        {
            if (_editingText is not null && !ReferenceEquals(_editingText, text)) _editingText.Opacity = 1;
            _editingText = text; text.Opacity = _isCode ? 1 : 0;
            
            if (_isCode && text is SelectableTextBlock codeText) codeText.SelectionStart = codeText.SelectionEnd = 0;
            Canvas.SetLeft(_editor, point.X); Canvas.SetTop(_editor, point.Y);
            
            
            
            var segmentStyle = text as global::CodeWF.Avalonia.Markdown.Rendering.MarkdownTextSegmentView;
            var previewFontSize = segmentStyle?.FontSize ?? text.GetValue(TextBlock.FontSizeProperty);
            var previewFontWeight = segmentStyle?.FontWeight ?? text.GetValue(TextBlock.FontWeightProperty);
            var previewFontStyle = segmentStyle?.FontStyle ?? text.GetValue(TextBlock.FontStyleProperty);
            var previewFontFamily = text.GetValue(TextBlock.FontFamilyProperty);
            var previewLineHeight = segmentStyle?.LineHeight ?? text.GetValue(TextBlock.LineHeightProperty);
            
            
            
            if (double.IsNaN(previewLineHeight) && _preview is not null)
            {
                previewLineHeight = _preview.GetValue(MarkdownViewer.ParagraphLineHeightProperty);
            }

            if (_isCode)
            {
                
                _editor.Width = Math.Max(1, text.Bounds.Width);
                _editor.TextWrapping = TextWrapping.NoWrap;
                _editor.Foreground = Brushes.Transparent;
                _editor.FontSize = previewFontSize; _editor.FontWeight = previewFontWeight; _editor.FontStyle = previewFontStyle; _editor.FontFamily = previewFontFamily;
                _editor.LineHeight = previewLineHeight;
                if (text.GetVisualAncestors().OfType<ScrollViewer>().FirstOrDefault() is { } codeScroll)
                {
                    
                    var clip = new Rect(text.Bounds.Size);
                    if (codeScroll.GetVisualDescendants().OfType<ScrollContentPresenter>().FirstOrDefault() is { } viewport
                        && viewport.TranslatePoint(default, text) is { } viewportOrigin)
                        clip = clip.Intersect(new Rect(viewportOrigin, viewport.Bounds.Size));
                    foreach (var bar in codeScroll.GetVisualDescendants().OfType<global::Avalonia.Controls.Primitives.ScrollBar>().Where(bar => bar.IsVisible))
                    {
                        if (bar.TranslatePoint(default, text) is not { } origin) continue;
                        if (bar.Orientation == Orientation.Horizontal)
                            clip = clip.Intersect(new Rect(clip.X, clip.Y, clip.Width, Math.Max(0, origin.Y - clip.Y)));
                    }
                    _editor.Clip = new RectangleGeometry(clip);
                }
            }
            else
            {
                
                
                
                
                
                
                HideDisplaySurfaces();
                
                
                
                
                _editor.Width = Math.Max(120, _layer.Bounds.Width - point.X - 8);
                _editor.TextWrapping = TextWrapping.Wrap;
                _editor.Foreground = text.GetValue(TextBlock.ForegroundProperty);
                _editor.FontSize = previewFontSize; _editor.FontWeight = previewFontWeight; _editor.FontStyle = previewFontStyle; _editor.FontFamily = previewFontFamily;
                _editor.LineHeight = previewLineHeight;
                
                
                
                
                _editor.TextAlignment = text.GetValue(TextBlock.TextAlignmentProperty);
                if (!double.IsNaN(previewLineHeight) && previewLineHeight > 0)
                {
                    _editor.MinHeight = previewLineHeight;
                }
                else
                {
                    _editor.MinHeight = Math.Max(text.Bounds.Height, previewFontSize * 1.4);
                }
                _editingLayer.MinHeight = Math.Max(0, _editor.Bounds.Bottom + 4);
            }

            if (_codeLanguage is not null && text.GetVisualAncestors().OfType<Border>().FirstOrDefault(border => border.Classes.Contains("MdCodeBlock")) is { } frame
                && frame.TranslatePoint(new Point(frame.Bounds.Width, frame.Bounds.Height), _layer) is { } bottom)
            {
                Canvas.SetLeft(_codeLanguage, Math.Max(0, bottom.X - _codeLanguage.Width));
                Canvas.SetTop(_codeLanguage, bottom.Y + 3);
            }
        }
        else
        {
            
            
            
            _richText.Opacity = 0;
            _editor.Width = Math.Max(1, _layer.Bounds.Width > 1 ? _layer.Bounds.Width : _richText.Bounds.Width);
            Canvas.SetLeft(_editor, 0);
            Canvas.SetTop(_editor, 0);
            _editor.FontSize = Math.Max(_options.FontSize, 15);
            _editor.FontFamily = _options.ContentFontFamily;
            _editor.Foreground = _options.TextBrush;
            _editingLayer.IsVisible = true;
        }
    }
    private void EndInlineEditor()
    {
        StopWatchingDiagramPointer();
        _layer.Children.Remove(_editor);
        _editor.Clip = null;
        _inlineEditing = false; _editingLayer.IsVisible = false;
        RestoreDisplaySurfaces();
        if (ReferenceEquals(_root.Child, _editor)) _root.Child = null;
        if (!_editingLayer.Children.Contains(_editor)) _editingLayer.Children.Add(_editor);
        if (_editingText is not null) _editingText.Opacity = 1;
        _editingText = null;
        ApplySearchHighlightsToDisplay();

        if (_inlineImageHost is not null)
        {
            _editingLayer.Children.Remove(_inlineImageHost);
            _inlineImageHost = null;
        }
    }

        private Image? _inlineImageHost;

    private void UpdateInlineImageHost()
    {
        var presenter = _editor.GetVisualDescendants().OfType<IncrementalTextPresenter>().FirstOrDefault();
        
        
        
        var sourceText = _editing ? (_editor.Text ?? ModelText) : ModelText;
        var match = System.Text.RegularExpressions.Regex.Match(sourceText, @"!\[([^\]]*)\]\(([^)]+)\)");
        if (!match.Success)
        {
            if (_inlineImageHost is not null)
            {
                _editingLayer.Children.Remove(_inlineImageHost);
                _inlineImageHost = null;
            }

            if (presenter is not null && presenter.ImageUrl is not null)
            {
                presenter.ImageUrl = null;
                presenter.ImageBasePath = null;
                presenter.RefreshExternalInputs();
            }

            return;
        }

        var imageUrl = match.Groups[2].Value;
        if (presenter is not null
            && (!string.Equals(presenter.ImageUrl, imageUrl, StringComparison.Ordinal)
                || !string.Equals(presenter.ImageBasePath, _options.ImageBasePath, StringComparison.Ordinal)))
        {
            
            if (_inlineImageHost is not null)
            {
                _editingLayer.Children.Remove(_inlineImageHost);
                _inlineImageHost = null;
            }

            presenter.ImageUrl = imageUrl;
            presenter.ImageBasePath = _options.ImageBasePath;
            presenter.RefreshExternalInputs();
        }
        var rect = presenter?.GetImagePlaceholderRect();
        var bitmap = presenter?.ResolvedImage;
        if (rect is not { } target || bitmap is null)
        {
            if (_inlineImageHost is not null)
            {
                _editingLayer.Children.Remove(_inlineImageHost);
                _inlineImageHost = null;
            }
            return;
        }

        if (_inlineImageHost is null)
        {
            _inlineImageHost = new Image { IsHitTestVisible = false };
            _editingLayer.Children.Add(_inlineImageHost);
        }
        if (!ReferenceEquals(_inlineImageHost.Source, bitmap)) _inlineImageHost.Source = bitmap;
        
        
        if (presenter!.TranslatePoint(target.Position, _editingLayer) is { } mapped)
        {
            Canvas.SetLeft(_inlineImageHost, mapped.X);
            Canvas.SetTop(_inlineImageHost, mapped.Y);
            _inlineImageHost.Width = target.Width;
            _inlineImageHost.Height = target.Height;
            _inlineImageHost.IsVisible = true;
        }
    }

        private void HideDisplaySurfaces()
    {
        if (_isCode) return;
        foreach (var child in _layer.Children)
        {
            if (!ReferenceEquals(child, _editingLayer)) child.Opacity = 0;
        }
    }

    private void RestoreDisplaySurfaces()
    {
        foreach (var child in _layer.Children)
        {
            if (!ReferenceEquals(child, _editingLayer)) child.Opacity = 1;
        }
    }

    
    
    private MarkdownViewer CreatePreview() => new()
    {
        DocumentBottomPadding = 0,
        IsTaskEditingEnabled = false,
        ShowCodeBlockHeader = false,
        CodeFontFamily = _options.CodeFontFamily,
        IsDefaultContextMenuEnabled = _options.IsDefaultContextMenuEnabled,
        
        
        IsDiagramEditingEnabled = false,
        IsMediaZoomEnabled = false
    };
}
