using Avalonia;
using global::Avalonia.Controls;
using global::Avalonia.Input;
using global::Avalonia.Input.Platform;
using global::Avalonia.Interactivity;
using global::Avalonia.Media;
using global::Avalonia.Styling;

using AvaloniaEdit;
using AvaloniaEdit.Highlighting;
using AvaloniaEdit.Highlighting.Xshd;
using System.Xml;

using CodeWF.Avalonia.Markdown.Editor.Services;

namespace CodeWF.Avalonia.Markdown.Editor.Controls;

public partial class MarkdownEditorView : UserControl
{
    private const string DefaultEditorBackgroundKey = "CodeWFMarkdownEditorBackgroundBrush";
    private const string DefaultEditorForegroundKey = "CodeWFMarkdownEditorForegroundBrush";
    private const string DefaultCurrentLineBackgroundKey = "CodeWFMarkdownEditorCurrentLineBackgroundBrush";
    private const string DefaultCurrentLineBorderKey = "CodeWFMarkdownEditorCurrentLineBorderBrush";
    private const string DefaultAccentKey = "CodeWFMarkdownEditorAccentBrush";
    private const string DefaultCodeKey = "CodeWFMarkdownEditorCodeBrush";
    private const string DefaultQuoteKey = "CodeWFMarkdownEditorQuoteBrush";
    private const string DefaultLinkKey = "CodeWFMarkdownEditorLinkBrush";
    private const string DefaultImageKey = "CodeWFMarkdownEditorImageBrush";
    private const string DefaultWarningKey = "CodeWFMarkdownEditorWarningBrush";
    private const string DefaultDangerKey = "CodeWFMarkdownEditorDangerBrush";
    private const string DefaultSeparatorKey = "CodeWFMarkdownEditorSeparatorBrush";
    private const string DefaultMarkerKey = "CodeWFMarkdownEditorMarkerBrush";
    private const string DefaultLineNumberKey = "CodeWFMarkdownEditorLineNumberBrush";
    private const string DefaultCurrentLineNumberKey = "CodeWFMarkdownEditorCurrentLineNumberBrush";

    private readonly MarkdownEditorOptions _options;
    private readonly IHighlightingDefinition _codeHighlighting;
    private readonly IMarkdownEditorActionService _actions;

        public void ConfigureHtmlPaste(IMarkdownHtmlPasteConverter converter) =>
        (_actions as MarkdownEditorActionService)?.SetHtmlPasteConverter(converter);
    private readonly IMarkdownEditorSearchService _search;
    private readonly Border _container;
    private readonly TextEditor _editor;
    private MarkdownLineNumberMargin? _lineNumberMargin;
    private readonly double _defaultLineHeightFactor;
    private readonly Border _paneHead;
    private readonly Border _chipHost;
    private readonly TextBlock _paneTitle;
    private bool _suppressChanged;
    private string _lastText = string.Empty;
    private bool _autoPairEnabled = true;

    public Action<string>? LinkActivated { get; set; }

    static MarkdownEditorView()
    {
        HeaderTextProperty.Changed.AddClassHandler<MarkdownEditorView>((view, _) => view.UpdatePaneHead());
        ChipTextProperty.Changed.AddClassHandler<MarkdownEditorView>((view, _) => view.UpdatePaneHead());
        EditorPaddingProperty.Changed.AddClassHandler<MarkdownEditorView>((view, _) =>
        {
            if (view._container is not null) view._container.Padding = view.EditorPadding;
        });
        EditorTextViewMarginProperty.Changed.AddClassHandler<MarkdownEditorView>((view, _) =>
            view._editor.TextArea.TextView.Margin = view.EditorTextViewMargin);
        EditorLineHeightProperty.Changed.AddClassHandler<MarkdownEditorView>((view, _) => view.UpdateEditorLineHeight());
        HighlightCurrentLineProperty.Changed.AddClassHandler<MarkdownEditorView>((view, _) => view.ApplyThemedVisuals());
        LineNumberBrushKeyProperty.Changed.AddClassHandler<MarkdownEditorView>((view, _) => view.ApplyThemedVisuals());
        CurrentLineNumberBrushKeyProperty.Changed.AddClassHandler<MarkdownEditorView>((view, _) => view.ApplyThemedVisuals());
    }

    public MarkdownEditorView()
        : this(new MarkdownEditorOptions(), null, null, null)
    {
    }

    private void OnEditorAreaPointerPressed(object? sender, PointerPressedEventArgs e)
    {
        if ((e.KeyModifiers & KeyModifiers.Control) == 0
            || !e.GetCurrentPoint(_editor.TextArea).Properties.IsLeftButtonPressed
            || _editor.Document is not { } document)
        {
            return;
        }

        var offset = GetOffsetFromMouse(e.GetPosition(_editor.TextArea.TextView));
        if (offset is null || offset < 0 || offset > document.TextLength) return;
        var line = document.GetLineByOffset(offset.Value);
        var url = MarkdownLinkLocator.FindLinkAtColumn(document.GetText(line), offset.Value - line.Offset);
        if (url is null) return;
        LinkActivated?.Invoke(url);
        e.Handled = true;
    }

    private int? GetOffsetFromMouse(Point positionRelativeToTextView)
    {
        var textView = _editor.TextArea.TextView;
        var position = positionRelativeToTextView + textView.ScrollOffset;
        if (textView.GetVisualLineFromVisualTop(position.Y) is not { } visualLine || visualLine.TextLines is null) return null;
        var visualColumn = visualLine.GetVisualColumn(position);
        return visualLine.GetRelativeOffset(visualColumn) + visualLine.FirstDocumentLine.Offset;
    }

    public MarkdownEditorView(
        MarkdownEditorOptions? options = null,
        IMarkdownEditorLocalizer? localizer = null,
        IMarkdownEditorActionService? actionService = null,
        IMarkdownEditorSearchService? searchService = null)
    {
        _options = options ?? new MarkdownEditorOptions();
        _autoPairEnabled = _options.EnableAutoPair;

        var resolvedLocalizer = localizer ?? new MarkdownEditorLocalizer();
        var templates = new MarkdownEditorTemplateService(resolvedLocalizer, _options);
        Localizer = resolvedLocalizer;
        _actions = actionService ?? new MarkdownEditorActionService(templates, new MarkdownEditorMutationService(), _options);
        _search = searchService ?? new MarkdownEditorSearchService(resolvedLocalizer);

        _editor = new TextEditor
        {
            FontFamily = new FontFamily("Cascadia Mono, Consolas, Microsoft YaHei UI"),
            FontSize = _options.FontSize,
            HorizontalScrollBarVisibility = global::Avalonia.Controls.Primitives.ScrollBarVisibility.Disabled,
            VerticalScrollBarVisibility = global::Avalonia.Controls.Primitives.ScrollBarVisibility.Auto,
            WordWrap = true
        };
        _defaultLineHeightFactor = _editor.Options.LineHeightFactor;

        
        _codeHighlighting = LoadHighlighting("CSharp-Mode", HighlightingManager.Instance);
        _editor.SyntaxHighlighting = LoadEditorHighlighting();
        _showLineNumbers = _options.ShowLineNumbers;
        UpdateLineNumberMargin();
        _editor.TextArea.TextEntering += OnTextEntering;
        _editor.TextChanged += (_, _) => RaiseMarkdownChanged();
        _editor.TextArea.Caret.PositionChanged += (_, _) => RaiseSelectionChanged();
        _editor.TextArea.PointerPressed += OnEditorAreaPointerPressed;
        _editor.AddHandler(KeyDownEvent, OnEditorKeyDown, RoutingStrategies.Tunnel);
        InitializeSelectionToolbar();

        _container = new Border
        {
            Padding = new Thickness(6, 28, 34, 28),
            Child = _editor
        };

        BuildPaneHead(out _paneHead, out _chipHost, out _paneTitle);
        UpdatePaneHead();

        Content = BuildContent();
        ActualThemeVariantChanged += (_, _) => ApplyThemedVisuals();
        AttachedToVisualTree += (_, _) =>
        {
            ApplyThemedVisuals();
            UpdateEditorLineHeight();
        };
        ApplyThemedVisuals();
    }

        public event EventHandler<string>? MarkdownChanged;

        public event EventHandler<MarkdownCaretEventArgs>? SelectionChanged;

        public event EventHandler<MarkdownEditorAction>? ActionRequested;

        public event EventHandler<MarkdownEditorSearchResultEventArgs>? SearchResultProduced;

        public event EventHandler<MarkdownCaretEventArgs>? Navigated;

        public IMarkdownEditorLocalizer Localizer { get; }

        public static readonly StyledProperty<string?> HeaderTextProperty =
        AvaloniaProperty.Register<MarkdownEditorView, string?>(nameof(HeaderText));

        public static readonly StyledProperty<string?> ChipTextProperty =
        AvaloniaProperty.Register<MarkdownEditorView, string?>(nameof(ChipText), "Markdown");

    public static readonly StyledProperty<Thickness> EditorPaddingProperty =
        AvaloniaProperty.Register<MarkdownEditorView, Thickness>(nameof(EditorPadding), new Thickness(6, 28, 34, 28));

        public bool WordWrap
    {
        get => _editor.WordWrap;
        set
        {
            _editor.WordWrap = value;
            _editor.HorizontalScrollBarVisibility = value
                ? global::Avalonia.Controls.Primitives.ScrollBarVisibility.Disabled
                : global::Avalonia.Controls.Primitives.ScrollBarVisibility.Auto;
        }
    }

    public Thickness EditorPadding
    {
        get => GetValue(EditorPaddingProperty);
        set => SetValue(EditorPaddingProperty, value);
    }

        public static readonly StyledProperty<Thickness> EditorTextViewMarginProperty =
        AvaloniaProperty.Register<MarkdownEditorView, Thickness>(nameof(EditorTextViewMargin), new Thickness(6, 0, 0, 0));

    public Thickness EditorTextViewMargin
    {
        get => GetValue(EditorTextViewMarginProperty);
        set => SetValue(EditorTextViewMarginProperty, value);
    }

        public static readonly StyledProperty<double> EditorLineHeightProperty =
        AvaloniaProperty.Register<MarkdownEditorView, double>(nameof(EditorLineHeight), double.NaN,
            validate: value => double.IsNaN(value) || double.IsFinite(value) && value > 0);

    public double EditorLineHeight
    {
        get => GetValue(EditorLineHeightProperty);
        set => SetValue(EditorLineHeightProperty, value);
    }

        public static readonly StyledProperty<string> EditorBackgroundKeyProperty =
        AvaloniaProperty.Register<MarkdownEditorView, string>(nameof(EditorBackgroundKey), DefaultEditorBackgroundKey);

        public static readonly StyledProperty<string> EditorForegroundKeyProperty =
        AvaloniaProperty.Register<MarkdownEditorView, string>(nameof(EditorForegroundKey), DefaultEditorForegroundKey);

        public static readonly StyledProperty<string> CurrentLineBackgroundKeyProperty =
        AvaloniaProperty.Register<MarkdownEditorView, string>(nameof(CurrentLineBackgroundKey), DefaultCurrentLineBackgroundKey);

        public static readonly StyledProperty<string> CurrentLineBorderKeyProperty =
        AvaloniaProperty.Register<MarkdownEditorView, string>(nameof(CurrentLineBorderKey), DefaultCurrentLineBorderKey);

    public static readonly StyledProperty<string> LineNumberBrushKeyProperty =
        AvaloniaProperty.Register<MarkdownEditorView, string>(nameof(LineNumberBrushKey), DefaultLineNumberKey);

    public static readonly StyledProperty<string> CurrentLineNumberBrushKeyProperty =
        AvaloniaProperty.Register<MarkdownEditorView, string>(nameof(CurrentLineNumberBrushKey), DefaultCurrentLineNumberKey);

    public static readonly StyledProperty<string> MarkerKeyProperty =
        AvaloniaProperty.Register<MarkdownEditorView, string>(nameof(MarkerKey), DefaultMarkerKey);

        public static readonly StyledProperty<string> AccentKeyProperty =
        AvaloniaProperty.Register<MarkdownEditorView, string>(nameof(AccentKey), DefaultAccentKey);

        public static readonly StyledProperty<string> CodeKeyProperty =
        AvaloniaProperty.Register<MarkdownEditorView, string>(nameof(CodeKey), DefaultCodeKey);

        public static readonly StyledProperty<string> QuoteKeyProperty =
        AvaloniaProperty.Register<MarkdownEditorView, string>(nameof(QuoteKey), DefaultQuoteKey);

        public static readonly StyledProperty<string> LinkKeyProperty =
        AvaloniaProperty.Register<MarkdownEditorView, string>(nameof(LinkKey), DefaultLinkKey);

        public static readonly StyledProperty<string> ImageKeyProperty =
        AvaloniaProperty.Register<MarkdownEditorView, string>(nameof(ImageKey), DefaultImageKey);

        public static readonly StyledProperty<string> WarningKeyProperty =
        AvaloniaProperty.Register<MarkdownEditorView, string>(nameof(WarningKey), DefaultWarningKey);

        public static readonly StyledProperty<string> DangerKeyProperty =
        AvaloniaProperty.Register<MarkdownEditorView, string>(nameof(DangerKey), DefaultDangerKey);

        public static readonly StyledProperty<string> SeparatorKeyProperty =
        AvaloniaProperty.Register<MarkdownEditorView, string>(nameof(SeparatorKey), DefaultSeparatorKey);

        public static readonly StyledProperty<bool> HighlightCurrentLineProperty =
        AvaloniaProperty.Register<MarkdownEditorView, bool>(nameof(HighlightCurrentLine), true);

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

    public string CurrentLineBackgroundKey
    {
        get => GetValue(CurrentLineBackgroundKeyProperty);
        set => SetValue(CurrentLineBackgroundKeyProperty, value);
    }

    public string CurrentLineBorderKey
    {
        get => GetValue(CurrentLineBorderKeyProperty);
        set => SetValue(CurrentLineBorderKeyProperty, value);
    }

    public string LineNumberBrushKey
    {
        get => GetValue(LineNumberBrushKeyProperty);
        set => SetValue(LineNumberBrushKeyProperty, value);
    }

    public string CurrentLineNumberBrushKey
    {
        get => GetValue(CurrentLineNumberBrushKeyProperty);
        set => SetValue(CurrentLineNumberBrushKeyProperty, value);
    }

    public string MarkerKey
    {
        get => GetValue(MarkerKeyProperty);
        set => SetValue(MarkerKeyProperty, value);
    }

    public string AccentKey
    {
        get => GetValue(AccentKeyProperty);
        set => SetValue(AccentKeyProperty, value);
    }

    public string CodeKey
    {
        get => GetValue(CodeKeyProperty);
        set => SetValue(CodeKeyProperty, value);
    }

    public string QuoteKey
    {
        get => GetValue(QuoteKeyProperty);
        set => SetValue(QuoteKeyProperty, value);
    }

    public string LinkKey
    {
        get => GetValue(LinkKeyProperty);
        set => SetValue(LinkKeyProperty, value);
    }

    public string ImageKey
    {
        get => GetValue(ImageKeyProperty);
        set => SetValue(ImageKeyProperty, value);
    }

    public string WarningKey
    {
        get => GetValue(WarningKeyProperty);
        set => SetValue(WarningKeyProperty, value);
    }

    public string DangerKey
    {
        get => GetValue(DangerKeyProperty);
        set => SetValue(DangerKeyProperty, value);
    }

    public string SeparatorKey
    {
        get => GetValue(SeparatorKeyProperty);
        set => SetValue(SeparatorKeyProperty, value);
    }

    public bool HighlightCurrentLine
    {
        get => GetValue(HighlightCurrentLineProperty);
        set => SetValue(HighlightCurrentLineProperty, value);
    }

        public TextEditor Editor => _editor;

    public static readonly DirectProperty<MarkdownEditorView, string> TextProperty =
        AvaloniaProperty.RegisterDirect<MarkdownEditorView, string>(
            nameof(Text), view => view.Text, (view, value) => view.SetText(value),
            defaultBindingMode: global::Avalonia.Data.BindingMode.TwoWay);

    public string Text
    {
        get => _editor.Text ?? string.Empty;
        set => SetText(value);
    }

    private bool _showLineNumbers;

        public bool ShowLineNumbers
    {
        get => _showLineNumbers;
        set
        {
            if (_showLineNumbers == value)
            {
                return;
            }

            _showLineNumbers = value;
            UpdateLineNumberMargin();
        }
    }

        public double EditorFontSize
    {
        get => _editor.FontSize;
        set
        {
            _editor.FontSize = value;
            UpdateEditorLineHeight();
        }
    }

        public bool EnableAutoPair
    {
        get => _autoPairEnabled;
        set => _autoPairEnabled = value;
    }

        public void SetText(string? markdown)
    {
        var normalized = markdown ?? string.Empty;
        if (_editor.Text == normalized)
        {
            return;
        }

        _suppressChanged = true;
        try
        {
            _editor.Text = normalized;
            _editor.CaretOffset = 0;
        }
        finally
        {
            _suppressChanged = false;
        }
        NotifyTextChanged();
    }

        public Task ExecuteAsync(MarkdownEditorAction action)
    {
        ActionRequested?.Invoke(this, action);
        return _actions.ExecuteAsync(_editor, action, RunTextMutation);
    }

        public void InsertTable(string fallbackInsertion) =>
        RunTextMutation(() => new MarkdownEditorMutationService().InsertTable(_editor, fallbackInsertion));

        public void WrapSelection(string prefix, string suffix, string? placeholder = null) =>
        RunTextMutation(() =>
            new MarkdownEditorMutationService().WrapSelection(_editor, prefix, suffix, placeholder ?? string.Empty));

        public void ApplySpanStyle(string property, string value) =>
        _actions.ExecuteSpan(_editor, property, value, RunTextMutation);

        public string? GetSpanStyle(string property)
    {
        var text = _editor.Text ?? string.Empty;
        var start = Math.Clamp(_editor.SelectionStart, 0, text.Length);
        var end = Math.Clamp(_editor.SelectionStart + _editor.SelectionLength, start, text.Length);
        return CodeWF.Avalonia.Markdown.Shared.Rendering.MarkdownSpanOperations.CurrentValue(text, start, end, property);
    }

        public void ApplyExternalEdit(string markdown, int start, int length)
    {
        if (_editor.Document is not { } document)
        {
            return;
        }

        var caret = _editor.CaretOffset;
        var canReplaceInPlace = document.TextLength == markdown.Length
                                && start >= 0
                                && length > 0
                                && start + length <= markdown.Length;

        if (!canReplaceInPlace)
        {
            SetText(markdown);
            RaiseMarkdownChanged();
            return;
        }

        _suppressChanged = true;
        try
        {
            document.Replace(start, length, markdown.Substring(start, length));
            _editor.CaretOffset = Math.Min(caret, document.TextLength);
        }
        finally
        {
            _suppressChanged = false;
        }

        RaiseMarkdownChanged();
    }

        public void InsertText(string text)
    {
        if (_editor.Document is not { } document || string.IsNullOrEmpty(text))
        {
            return;
        }

        var offset = Math.Clamp(_editor.CaretOffset, 0, document.TextLength);
        document.Insert(offset, text);
        _editor.CaretOffset = offset + text.Length;
        RaiseMarkdownChanged();
    }

        public async Task CopyPlainTextAsync()
    {
        var text = _editor.SelectedText;
        if (string.IsNullOrEmpty(text))
        {
            text = _editor.Text ?? string.Empty;
        }

        if (TopLevel.GetTopLevel(_editor)?.Clipboard is { } clipboard)
        {
            await clipboard.SetTextAsync(text);
        }
    }

        public void Search(MarkdownEditorSearchCommand command) =>
        _search.Search(
            _editor,
            command,
            RunTextMutation,
            (message, current, total) => SearchResultProduced?.Invoke(
                this,
                new MarkdownEditorSearchResultEventArgs(message, current, total)));

        public string SelectedText => _editor.SelectedText ?? string.Empty;

        public (int Start, int Length) Selection => (_editor.SelectionStart, _editor.SelectionLength);

        public (int Line, int Column, int LineCount) CaretPosition
    {
        get
        {
            var caret = _editor.TextArea.Caret;
            return (caret.Line, caret.Column, _editor.Document?.LineCount ?? 1);
        }
    }

        public int LineCount => _editor.Document?.LineCount ?? 1;

    public void FocusEditor() => _editor.Focus();

        public void NavigateToLine(int line)
    {
        if (_editor.Document is null)
        {
            return;
        }

        var target = Math.Clamp(line, 1, _editor.Document.LineCount);
        _editor.CaretOffset = _editor.Document.GetLineByNumber(target).Offset;
        _editor.TextArea.Caret.BringCaretToView();
        _editor.Focus();
        RaiseSelectionChanged();
        Navigated?.Invoke(this, new MarkdownCaretEventArgs(target, 1, _editor.Document.LineCount));
    }

        public bool TryHandleAutoPairBackspace()
    {
        if (_editor.Document is not { } document || !_autoPairEnabled)
        {
            return false;
        }

        var result = TextAutoPair.HandleBackspace(
            document.TextLength,
            _editor.SelectionStart,
            _editor.SelectionLength,
            document.GetCharAt);
        if (result is not { } change)
        {
            return false;
        }

        document.Replace(change.Start, change.Length, change.Text);
        _editor.CaretOffset = change.CaretOffset;
        return true;
    }

    #region 视觉

    private Control BuildContent()
    {
        var host = new Grid { RowDefinitions = new RowDefinitions("Auto,*") };

        host.Children.Add(_paneHead);

        Grid.SetRow(_container, 1);
        host.Children.Add(_container);
        return host;
    }

    
    
    private void BuildPaneHead(out Border head, out Border chipHost, out TextBlock title)
    {
        title = new TextBlock
        {
            Classes = { "pane-title" },
            VerticalAlignment = global::Avalonia.Layout.VerticalAlignment.Center
        };

        var icon = new global::Avalonia.Controls.Shapes.Path
        {
            Classes = { "stroke-ico" },
            VerticalAlignment = global::Avalonia.Layout.VerticalAlignment.Center
        };
        icon.SetValue(WidthProperty, 12, global::Avalonia.Data.BindingPriority.Style);
        icon.SetValue(HeightProperty, 12, global::Avalonia.Data.BindingPriority.Style);
        icon.SetValue(global::Avalonia.Controls.Shapes.Path.DataProperty,
            Geometry.Parse("M11 4H4a2 2 0 0 0-2 2v14a2 2 0 0 0 2 2h14a2 2 0 0 0 2-2v-7 M18.5 2.5a2.12 2.12 0 0 1 3 3L12 15l-4 1 1-4z"),
            global::Avalonia.Data.BindingPriority.Style);

        var left = new StackPanel
        {
            Orientation = global::Avalonia.Layout.Orientation.Horizontal,
            Spacing = 8
        };
        left.Children.Add(icon);
        left.Children.Add(title);

        chipHost = new Border { Classes = { "kbd-chip" }, Child = new TextBlock() };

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

        var chip = ChipText ?? string.Empty;
        if (_chipHost.Child is TextBlock chipText)
        {
            chipText.Text = chip;
        }

        _chipHost.IsVisible = !string.IsNullOrEmpty(chip);
    }

    private void UpdateEditorLineHeight()
    {
        if (double.IsNaN(EditorLineHeight))
        {
            _editor.Options.LineHeightFactor = _defaultLineHeightFactor;
            return;
        }

        
        var textHeight = _editor.TextArea.TextView.DefaultLineHeight / _editor.Options.LineHeightFactor;
        _editor.Options.LineHeightFactor = EditorLineHeight / textHeight;
    }

    private void ApplyThemedVisuals()
    {
        _editor.Options.HighlightCurrentLine = HighlightCurrentLine;
        _editor.TextArea.TextView.Margin = EditorTextViewMargin;

        var background = ResolveBrush(EditorBackgroundKey);
        _container.Background = background;
        _editor.Background = background;
        _editor.Foreground = ResolveBrush(EditorForegroundKey);
        _editor.TextArea.TextView.LinkTextForegroundBrush = ResolveBrush(LinkKey);

        _editor.TextArea.TextView.CurrentLineBackground = ResolveBrush(CurrentLineBackgroundKey) ?? Brushes.Transparent;
        _editor.TextArea.TextView.CurrentLineBorder = new Pen(ResolveBrush(CurrentLineBorderKey) ?? Brushes.Transparent, 1);
        UpdateLineNumberMargin();

        ApplyThemedSyntaxHighlighting();
    }

    
    private void UpdateLineNumberMargin()
    {
        if (_showLineNumbers && _lineNumberMargin is null)
        {
            _lineNumberMargin = new MarkdownLineNumberMargin();
            _editor.TextArea.LeftMargins.Insert(0, _lineNumberMargin);
        }
        else if (!_showLineNumbers && _lineNumberMargin is not null)
        {
            _editor.TextArea.LeftMargins.Remove(_lineNumberMargin);
            _lineNumberMargin = null;
        }

        if (_lineNumberMargin is null)
        {
            return;
        }

        _lineNumberMargin.LineNumbersBrush = ResolveBrush(LineNumberBrushKey) ?? ResolveBrush(EditorForegroundKey);
        _lineNumberMargin.CurrentLineBrush = ResolveBrush(CurrentLineNumberBrushKey)
                                             ?? ResolveBrush(AccentKey)
                                             ?? ResolveBrush(EditorForegroundKey);
        _lineNumberMargin.InvalidateMeasure();
        _lineNumberMargin.InvalidateVisual();
    }

    
    private void ApplyThemedSyntaxHighlighting()
    {
        if (_editor.SyntaxHighlighting is not { } definition)
        {
            return;
        }

        SetHighlightingForeground(definition, "Heading", ResolveBrush(AccentKey));
        SetHighlightingForeground(definition, "Marker", ResolveBrush(MarkerKey) ?? ResolveBrush(EditorForegroundKey));
        SetHighlightingForeground(definition, "Strike", ResolveBrush(QuoteKey));
        SetHighlightingForeground(definition, "Url", ResolveBrush(MarkerKey) ?? ResolveBrush(EditorForegroundKey));
        SetHighlightingForeground(definition, "Code", ResolveBrush(CodeKey));
        SetHighlightingForeground(definition, "BlockQuote", ResolveBrush(QuoteKey));
        SetHighlightingForeground(definition, "Link", ResolveBrush(LinkKey));
        SetHighlightingForeground(definition, "Image", ResolveBrush(ImageKey));
        
        SetHighlightingBackground(definition, "LineBreak", ResolveBrush(SeparatorKey));
        ApplyCodeHighlightingColors();
        _editor.TextArea.TextView.Redraw();
    }

    
    
    private void ApplyCodeHighlightingColors()
    {
        var codeDefinition = _codeHighlighting;

        SetHighlightingForeground(codeDefinition, "Comment", ResolveBrush(QuoteKey));
        SetHighlightingForeground(codeDefinition, "Preprocessor", ResolveBrush(QuoteKey));
        SetHighlightingForeground(codeDefinition, "String", ResolveBrush(WarningKey));
        SetHighlightingForeground(codeDefinition, "Char", ResolveBrush(WarningKey));
        SetHighlightingForeground(codeDefinition, "StringInterpolation", ResolveBrush(CodeKey));
        SetHighlightingForeground(codeDefinition, "NumberLiteral", ResolveBrush(WarningKey));
        SetHighlightingForeground(codeDefinition, "Keywords", ResolveBrush(LinkKey));
        SetHighlightingForeground(codeDefinition, "GotoKeywords", ResolveBrush(LinkKey));
        SetHighlightingForeground(codeDefinition, "ValueTypeKeywords", ResolveBrush(DangerKey));
        SetHighlightingForeground(codeDefinition, "ReferenceTypeKeywords", ResolveBrush(DangerKey));
        SetHighlightingForeground(codeDefinition, "NullOrValueKeywords", ResolveBrush(DangerKey));
        SetHighlightingForeground(codeDefinition, "MethodCall", ResolveBrush(CodeKey));
        foreach (var name in new[] { "Visibility", "Modifiers", "ContextKeywords", "TypeKeywords",
            "TrueFalse", "NamespaceKeywords", "GetSetAddRemove", "SemanticKeywords" })
        {
            SetHighlightingForeground(codeDefinition, name, ResolveBrush(LinkKey));
        }
        foreach (var name in new[] { "ExceptionKeywords", "CheckedKeyword", "UnsafeKeywords",
            "OperatorKeywords", "ParameterModifiers" })
        {
            SetHighlightingForeground(codeDefinition, name, ResolveBrush(CodeKey));
        }
    }

    private static void SetHighlightingForeground(IHighlightingDefinition definition, string colorName, IBrush? brush)
    {
        if (brush is not ISolidColorBrush solid)
        {
            return;
        }

        if (FindColor(definition, colorName) is { } color)
        {
            color.Foreground = new SimpleHighlightingBrush(solid.Color);
        }
    }

    private static void SetHighlightingBackground(IHighlightingDefinition definition, string colorName, IBrush? brush)
    {
        if (brush is not ISolidColorBrush solid)
        {
            return;
        }

        if (FindColor(definition, colorName) is { } color)
        {
            color.Background = new SimpleHighlightingBrush(solid.Color);
        }
    }

    
    private IHighlightingDefinition LoadEditorHighlighting()
    {
        using var stream = typeof(MarkdownEditorView).Assembly.GetManifestResourceStream(
            "CodeWF.Avalonia.Markdown.Editor.Highlighting.VexMarkDown-Mode.xshd")
            ?? throw new InvalidOperationException("Missing editor highlighting resource: VexMarkDown-Mode.xshd");
        using var reader = XmlReader.Create(stream);
        return HighlightingLoader.Load(reader, new EditorHighlightingResolver(_codeHighlighting));
    }

    private static HighlightingColor? FindColor(IHighlightingDefinition definition, string colorName) =>
        definition.NamedHighlightingColors.FirstOrDefault(
            candidate => string.Equals(candidate.Name, colorName, StringComparison.OrdinalIgnoreCase));

    private static IHighlightingDefinition LoadHighlighting(string resource, IHighlightingDefinitionReferenceResolver resolver)
    {
        using var stream = typeof(HighlightingManager).Assembly.GetManifestResourceStream(
            $"AvaloniaEdit.Highlighting.Resources.{resource}.xshd")
            ?? throw new InvalidOperationException($"Missing editor highlighting resource: {resource}");
        using var reader = XmlReader.Create(stream);
        return HighlightingLoader.Load(reader, resolver);
    }

    private sealed class EditorHighlightingResolver(IHighlightingDefinition code) : IHighlightingDefinitionReferenceResolver
    {
        public IHighlightingDefinition GetDefinition(string name) => name == "C#"
            ? code : HighlightingManager.Instance.GetDefinition(name);
    }

        private IBrush? ResolveBrush(string key)
    {
        if (this.TryFindResource(key, ActualThemeVariant, out var resource)
            && resource is IBrush brush)
        {
            return brush;
        }

        return MarkdownEditorPalette.Resolve(key, ActualThemeVariant);
    }

    #endregion

    #region 输入

    private void OnEditorKeyDown(object? sender, KeyEventArgs e)
    {
        if (e.Key == Key.V && IsPlainPasteGesture(e.KeyModifiers))
        {
            e.Handled = true;
            _ = ExecuteAsync(MarkdownEditorAction.Paste);
            return;
        }

        if (e.Key == Key.C && e.KeyModifiers == (KeyModifiers.Control | KeyModifiers.Shift))
        {
            e.Handled = true;
            _ = CopyPlainTextAsync();
            return;
        }

        if (e.Key == Key.Back && e.KeyModifiers == KeyModifiers.None && _autoPairEnabled)
        {
            e.Handled = TryHandleAutoPairBackspace();
            return;
        }

        if (e.Key == Key.Enter && e.KeyModifiers == KeyModifiers.None)
        {
            e.Handled = true;
            _ = ExecuteAsync(MarkdownEditorAction.SmartNewLine);
            return;
        }

        if (e.Key != Key.Tab)
        {
            return;
        }

        e.Handled = true;
        _ = ExecuteAsync(e.KeyModifiers.HasFlag(KeyModifiers.Shift)
            ? MarkdownEditorAction.Outdent
            : MarkdownEditorAction.Indent);
    }

    private static bool IsPlainPasteGesture(KeyModifiers modifiers) =>
        OperatingSystem.IsMacOS()
            ? modifiers is KeyModifiers.Meta
            : modifiers is KeyModifiers.Control;

    
    private void OnTextEntering(object? sender, TextInputEventArgs e)
    {
        if (!_autoPairEnabled || string.IsNullOrEmpty(e.Text) || e.Text.Length != 1 || _editor.Document is not { } document)
        {
            return;
        }

        var result = TextAutoPair.HandleTextInput(
            document.TextLength,
            _editor.SelectionStart,
            _editor.SelectionLength,
            e.Text,
            document.GetCharAt,
            document.GetText);
        if (result is not { } change)
        {
            return;
        }

        e.Handled = true;
        if (change.Length > 0 || change.Text.Length > 0)
        {
            document.Replace(change.Start, change.Length, change.Text);
        }

        _editor.CaretOffset = change.CaretOffset;
    }

    #endregion

    #region 变更通知

    private void RunTextMutation(Action mutation)
    {
        _suppressChanged = true;
        try
        {
            mutation();
        }
        finally
        {
            _suppressChanged = false;
        }

        RaiseMarkdownChanged();
    }

    private void RaiseMarkdownChanged()
    {
        if (!_suppressChanged)
        {
            NotifyTextChanged();
            MarkdownChanged?.Invoke(this, _editor.Text ?? string.Empty);
        }
    }

    private void NotifyTextChanged()
    {
        var text = Text;
        var previous = _lastText;
        _lastText = text;
        RaisePropertyChanged(TextProperty, previous, text);
    }

    private void RaiseSelectionChanged()
    {
        var caret = _editor.TextArea.Caret;
        SelectionChanged?.Invoke(
            this,
            new MarkdownCaretEventArgs(caret.Line, caret.Column, _editor.Document?.LineCount ?? 1));
    }

    #endregion
}
