using Avalonia;
using global::Avalonia.Animation;
using global::Avalonia.Animation.Easings;
using global::Avalonia.Automation;
using global::Avalonia.Automation.Peers;
using global::Avalonia.Controls;
using global::Avalonia.Controls.Documents;
using global::Avalonia.Controls.Metadata;
using global::Avalonia.Controls.Primitives;
using global::Avalonia.Data;
using global::Avalonia.Input;
using global::Avalonia.Input.Platform;
using global::Avalonia.Interactivity;
using global::Avalonia.Layout;
using global::Avalonia.Media;
using global::Avalonia.Platform.Storage;
using global::Avalonia.Styling;
using global::Avalonia.Threading;
using global::Avalonia.VisualTree;
using CodeWF.Avalonia.Markdown.Helpers;
using CodeWF.Avalonia.Markdown.Rendering;
using CodeWF.Avalonia.Markdown.Shared.Rendering;
using CodeWF.Toolkit.Lang;
using Markdig;
using Markdig.Extensions.Footnotes;
using Markdig.Extensions.Mathematics;
using Markdig.Extensions.Tables;
using Markdig.Extensions.TaskLists;
using Markdig.Syntax;
using Markdig.Syntax.Inlines;
using System.Text;
using System.Text.RegularExpressions;
using Inline = global::Avalonia.Controls.Documents.Inline;

namespace CodeWF.Avalonia.Markdown.Controls;

public enum MarkdownRenderMode
{
        Incremental,

        Full
}

[TemplatePart(DocumentHostPartName, typeof(Panel), IsRequired = true)]
public partial class MarkdownViewer : TemplatedControl, Rendering.IMarkdownRenderContext
{
    private const string DocumentHostPartName = "PART_DocumentHost";
    private const string DefaultTypographyTheme = "Basic";
    private const string DefaultTypographySize = "Normal";

    internal static readonly MarkdownPipeline Pipeline = new MarkdownPipelineBuilder()
        .UseAdvancedExtensions()
        .UseAlertBlocks()
        .UseYamlFrontMatter()
        .Build();

    private MarkdownPipeline _documentPipeline = Pipeline;
    public static readonly StyledProperty<MarkdownSyntaxOptions?> SyntaxOptionsProperty =
        AvaloniaProperty.Register<MarkdownViewer, MarkdownSyntaxOptions?>(nameof(SyntaxOptions));
    public MarkdownSyntaxOptions? SyntaxOptions { get => GetValue(SyntaxOptionsProperty); set => SetValue(SyntaxOptionsProperty, value); }

        public static readonly StyledProperty<bool> IsDefaultContextMenuEnabledProperty =
        AvaloniaProperty.Register<MarkdownViewer, bool>(nameof(IsDefaultContextMenuEnabled), false);
    public bool IsDefaultContextMenuEnabled
    {
        get => GetValue(IsDefaultContextMenuEnabledProperty);
        set => SetValue(IsDefaultContextMenuEnabledProperty, value);
    }
    private ContextMenu? _defaultContextMenu;

    private readonly List<RenderedBlock> _renderedBlocks = [];
    private readonly List<IDisposable> _currentBlockDisposables = [];
    private readonly MarkdownSelectionController _selectionController = new();
    private Panel? _documentHost;
    private WindowedStackPanel? _virtualizingHost;
    private string _renderedMarkdown = string.Empty;
    private MarkdownDocumentModel _renderedModel = MarkdownDocumentModel.Empty;
    private MarkdownRenderMode _queuedRenderMode = MarkdownRenderMode.Incremental;
    private bool _isRenderQueued;
    private MarkdownPointerSelectionState? _pointerSelectionState;
    private SelectableTextBlock? _nativeSelectionTextBlock;
    private bool _isPointerSelecting;
    private string _selectedText = string.Empty;
    private bool _hasSelection;
    private double _lastScrollOffsetY;

    
    
    
    private const int ChunkedBuildSyncBlocks = 40;
    private const int ChunkedBuildChunkSize = 12;
    private const long ChunkedBuildBoostIntervalMs = 50;
    private int _chunkedBuildGeneration;
    private int _chunkedBuildNextModelIndex;
    private int _chunkedBuildTotalBlocks;
    private bool _chunkedBuildActive;
    private long _chunkedBuildLastBoostTick;

    public static readonly StyledProperty<string?> MarkdownProperty =
        AvaloniaProperty.Register<MarkdownViewer, string?>(nameof(Markdown));

    public static readonly StyledProperty<string?> TypographyThemeProperty =
        AvaloniaProperty.Register<MarkdownViewer, string?>(nameof(TypographyTheme));

    public static readonly StyledProperty<string?> TypographySizeProperty =
        AvaloniaProperty.Register<MarkdownViewer, string?>(nameof(TypographySize));

    public static readonly StyledProperty<string?> ImageBasePathProperty =
        AvaloniaProperty.Register<MarkdownViewer, string?>(nameof(ImageBasePath));

        public static readonly StyledProperty<Func<string, string?>?> ImageSourceResolverProperty =
        AvaloniaProperty.Register<MarkdownViewer, Func<string, string?>?>(nameof(ImageSourceResolver));

        public static readonly StyledProperty<Streaming.MarkdownStreamingDocument?> StreamingSourceProperty =
        AvaloniaProperty.Register<MarkdownViewer, Streaming.MarkdownStreamingDocument?>(nameof(StreamingSource));

        public static readonly StyledProperty<bool> EnableCodeBlockFoldingProperty =
        AvaloniaProperty.Register<MarkdownViewer, bool>(nameof(EnableCodeBlockFolding), true);

        public static readonly StyledProperty<bool> EnableVirtualizationProperty =
        AvaloniaProperty.Register<MarkdownViewer, bool>(nameof(EnableVirtualization), true);

        public static readonly StyledProperty<int> VirtualizationThresholdProperty =
        AvaloniaProperty.Register<MarkdownViewer, int>(nameof(VirtualizationThreshold), 40);

    public bool EnableVirtualization
    {
        get => GetValue(EnableVirtualizationProperty);
        set => SetValue(EnableVirtualizationProperty, value);
    }

    public bool EnableCodeBlockFolding
    {
        get => GetValue(EnableCodeBlockFoldingProperty);
        set => SetValue(EnableCodeBlockFoldingProperty, value);
    }

    public int VirtualizationThreshold
    {
        get => GetValue(VirtualizationThresholdProperty);
        set => SetValue(VirtualizationThresholdProperty, value);
    }

    public static readonly DirectProperty<MarkdownViewer, string> SelectedTextProperty =
        AvaloniaProperty.RegisterDirect<MarkdownViewer, string>(
            nameof(SelectedText),
            viewer => viewer.SelectedText);

    public static readonly DirectProperty<MarkdownViewer, bool> HasSelectionProperty =
        AvaloniaProperty.RegisterDirect<MarkdownViewer, bool>(
            nameof(HasSelection),
            viewer => viewer.HasSelection);

    public static readonly StyledProperty<IBrush?> TextBrushProperty =
        AvaloniaProperty.Register<MarkdownViewer, IBrush?>(nameof(TextBrush), Brushes.Black);

    public static readonly StyledProperty<IBrush?> MutedTextBrushProperty =
        AvaloniaProperty.Register<MarkdownViewer, IBrush?>(nameof(MutedTextBrush), Brushes.Gray);

    public static readonly StyledProperty<IBrush?> AccentBrushProperty =
        AvaloniaProperty.Register<MarkdownViewer, IBrush?>(nameof(AccentBrush), Brushes.DodgerBlue);

        public static readonly StyledProperty<IBrush?> TocForegroundBrushProperty =
        AvaloniaProperty.Register<MarkdownViewer, IBrush?>(nameof(TocForegroundBrush));

        public static readonly StyledProperty<bool> ShowTocNumbersProperty =
        AvaloniaProperty.Register<MarkdownViewer, bool>(nameof(ShowTocNumbers));

    public static readonly StyledProperty<IBrush?> AccentForegroundBrushProperty =
        AvaloniaProperty.Register<MarkdownViewer, IBrush?>(nameof(AccentForegroundBrush), Brushes.White);

    public static readonly StyledProperty<IBrush?> BorderLineBrushProperty =
        AvaloniaProperty.Register<MarkdownViewer, IBrush?>(nameof(BorderLineBrush), Brushes.LightGray);

    public static readonly StyledProperty<IBrush?> QuoteBackgroundBrushProperty =
        AvaloniaProperty.Register<MarkdownViewer, IBrush?>(nameof(QuoteBackgroundBrush), Brushes.Transparent);

    public static readonly StyledProperty<IBrush?> CodeBackgroundBrushProperty =
        AvaloniaProperty.Register<MarkdownViewer, IBrush?>(nameof(CodeBackgroundBrush), Brushes.Transparent);

    public static readonly StyledProperty<IBrush?> InlineCodeBackgroundBrushProperty =
        AvaloniaProperty.Register<MarkdownViewer, IBrush?>(nameof(InlineCodeBackgroundBrush), Brushes.Transparent);

    public static readonly StyledProperty<IBrush?> TableHeaderBackgroundBrushProperty =
        AvaloniaProperty.Register<MarkdownViewer, IBrush?>(nameof(TableHeaderBackgroundBrush), Brushes.Transparent);

        public static readonly StyledProperty<double> HeavyBlockKeepAliveBudgetProperty =
        AvaloniaProperty.Register<MarkdownViewer, double>(nameof(HeavyBlockKeepAliveBudget), 3000d);

        public static readonly StyledProperty<int> HeavyBlockKeepAliveUnknownCountProperty =
        AvaloniaProperty.Register<MarkdownViewer, int>(nameof(HeavyBlockKeepAliveUnknownCount), 6);

    public double HeavyBlockKeepAliveBudget
    {
        get => GetValue(HeavyBlockKeepAliveBudgetProperty);
        set => SetValue(HeavyBlockKeepAliveBudgetProperty, value);
    }

    public int HeavyBlockKeepAliveUnknownCount
    {
        get => GetValue(HeavyBlockKeepAliveUnknownCountProperty);
        set => SetValue(HeavyBlockKeepAliveUnknownCountProperty, value);
    }

    public static readonly StyledProperty<double> ParagraphFontSizeProperty =
        AvaloniaProperty.Register<MarkdownViewer, double>(nameof(ParagraphFontSize), 16);

    public static readonly StyledProperty<double> ParagraphLineHeightProperty =
        AvaloniaProperty.Register<MarkdownViewer, double>(nameof(ParagraphLineHeight), 28);

    public static readonly StyledProperty<double> Heading1FontSizeProperty =
        AvaloniaProperty.Register<MarkdownViewer, double>(nameof(Heading1FontSize), 30);

    public static readonly StyledProperty<double> Heading2FontSizeProperty =
        AvaloniaProperty.Register<MarkdownViewer, double>(nameof(Heading2FontSize), 26);

    public static readonly StyledProperty<double> Heading3FontSizeProperty =
        AvaloniaProperty.Register<MarkdownViewer, double>(nameof(Heading3FontSize), 22);

    public static readonly StyledProperty<double> Heading4FontSizeProperty =
        AvaloniaProperty.Register<MarkdownViewer, double>(nameof(Heading4FontSize), 20);

    public static readonly StyledProperty<double> Heading5FontSizeProperty =
        AvaloniaProperty.Register<MarkdownViewer, double>(nameof(Heading5FontSize), 18);

    public static readonly StyledProperty<double> Heading6FontSizeProperty =
        AvaloniaProperty.Register<MarkdownViewer, double>(nameof(Heading6FontSize), 16);

    public static readonly StyledProperty<double> BlockSpacingProperty =
        AvaloniaProperty.Register<MarkdownViewer, double>(nameof(BlockSpacing), 8);

    public static readonly StyledProperty<double> DocumentBottomPaddingProperty =
        AvaloniaProperty.Register<MarkdownViewer, double>(nameof(DocumentBottomPadding), 64);

    public static readonly StyledProperty<Thickness> ParagraphMarginProperty =
        AvaloniaProperty.Register<MarkdownViewer, Thickness>(nameof(ParagraphMargin), new Thickness(0, 4, 0, 10));

    public static readonly StyledProperty<Thickness> HeadingMarginProperty =
        AvaloniaProperty.Register<MarkdownViewer, Thickness>(nameof(HeadingMargin), new Thickness(0, 18, 0, 10));

    private static readonly FontFamily DefaultContentFontFamily =
        new("Inter, Microsoft YaHei UI, Microsoft YaHei, Segoe UI, PingFang SC, Hiragino Sans GB, Noto Sans CJK SC, Noto Sans SC, sans-serif");

    public static readonly StyledProperty<FontFamily> ContentFontFamilyProperty =
        AvaloniaProperty.Register<MarkdownViewer, FontFamily>(nameof(ContentFontFamily), DefaultContentFontFamily);

    public static readonly StyledProperty<FontFamily> CodeFontFamilyProperty =
        AvaloniaProperty.Register<MarkdownViewer, FontFamily>(
            nameof(CodeFontFamily),
            new FontFamily("Consolas, Cascadia Mono, JetBrains Mono, monospace"));

    public static readonly StyledProperty<double> CodeBlockFontSizeProperty =
        AvaloniaProperty.Register<MarkdownViewer, double>(nameof(CodeBlockFontSize), 13);
    public static readonly StyledProperty<bool> CodeBlockWrapProperty =
        AvaloniaProperty.Register<MarkdownViewer, bool>(nameof(CodeBlockWrap));
    public bool CodeBlockWrap { get => GetValue(CodeBlockWrapProperty); set => SetValue(CodeBlockWrapProperty, value); }

    public static readonly StyledProperty<double> CodeBlockLineHeightProperty =
        AvaloniaProperty.Register<MarkdownViewer, double>(nameof(CodeBlockLineHeight), 20);

    public static readonly StyledProperty<double> CodeLanguageFontSizeProperty =
        AvaloniaProperty.Register<MarkdownViewer, double>(nameof(CodeLanguageFontSize), 12);

        public static readonly StyledProperty<bool> ShowCodeBlockHeaderProperty =
        AvaloniaProperty.Register<MarkdownViewer, bool>(nameof(ShowCodeBlockHeader), true);

        public static readonly StyledProperty<bool> IsDiagramEditingEnabledProperty =
        AvaloniaProperty.Register<MarkdownViewer, bool>(nameof(IsDiagramEditingEnabled), true);

        public static readonly StyledProperty<bool> IsMediaZoomEnabledProperty =
        AvaloniaProperty.Register<MarkdownViewer, bool>(nameof(IsMediaZoomEnabled), true);

        public static readonly StyledProperty<bool> StreamingRevealProperty =
        AvaloniaProperty.Register<MarkdownViewer, bool>(nameof(StreamingReveal));

        public static readonly StyledProperty<TimeSpan> StreamingRevealDurationProperty =
        AvaloniaProperty.Register<MarkdownViewer, TimeSpan>(nameof(StreamingRevealDuration),
            TimeSpan.FromMilliseconds(160));

    public static readonly StyledProperty<double> UnorderedListMarkerWidthProperty =
        AvaloniaProperty.Register<MarkdownViewer, double>(nameof(UnorderedListMarkerWidth), 24);

    public static readonly StyledProperty<double> OrderedListMarkerMinWidthProperty =
        AvaloniaProperty.Register<MarkdownViewer, double>(nameof(OrderedListMarkerMinWidth), 28);

    public static readonly StyledProperty<double> OrderedListMarkerCharacterWidthProperty =
        AvaloniaProperty.Register<MarkdownViewer, double>(nameof(OrderedListMarkerCharacterWidth), 9);

    public static readonly StyledProperty<double> OrderedListMarkerExtraWidthProperty =
        AvaloniaProperty.Register<MarkdownViewer, double>(nameof(OrderedListMarkerExtraWidth), 6);

    public static readonly StyledProperty<Thickness> ListFirstParagraphMarginProperty =
        AvaloniaProperty.Register<MarkdownViewer, Thickness>(nameof(ListFirstParagraphMargin), new Thickness(0, 0, 0, 2));

    public static readonly StyledProperty<Thickness> ListNestedParagraphMarginProperty =
        AvaloniaProperty.Register<MarkdownViewer, Thickness>(nameof(ListNestedParagraphMargin), new Thickness(0, 2, 0, 2));

        public string? Markdown
    {
        get => GetValue(MarkdownProperty);
        set => SetValue(MarkdownProperty, value);
    }

        public Streaming.MarkdownStreamingDocument? StreamingSource
    {
        get => GetValue(StreamingSourceProperty);
        set => SetValue(StreamingSourceProperty, value);
    }

        public bool StreamingReveal
    {
        get => GetValue(StreamingRevealProperty);
        set => SetValue(StreamingRevealProperty, value);
    }

        public TimeSpan StreamingRevealDuration
    {
        get => GetValue(StreamingRevealDurationProperty);
        set => SetValue(StreamingRevealDurationProperty, value);
    }

        public int RevealedBlockCount { get; private set; }

        public string? TypographyTheme
    {
        get => GetValue(TypographyThemeProperty) ?? DefaultTypographyTheme;
        set => SetValue(TypographyThemeProperty, value);
    }

        public string? TypographySize
    {
        get => GetValue(TypographySizeProperty) ?? DefaultTypographySize;
        set => SetValue(TypographySizeProperty, value);
    }

        public string? ImageBasePath
    {
        get => GetValue(ImageBasePathProperty);
        set => SetValue(ImageBasePathProperty, value);
    }

        public Func<string, string?>? ImageSourceResolver
    {
        get => GetValue(ImageSourceResolverProperty);
        set => SetValue(ImageSourceResolverProperty, value);
    }

    public string SelectedText
    {
        get => _selectedText;
        private set => SetAndRaise(SelectedTextProperty, ref _selectedText, value);
    }

    public bool HasSelection
    {
        get => _hasSelection;
        private set => SetAndRaise(HasSelectionProperty, ref _hasSelection, value);
    }

    public IBrush? TextBrush
    {
        get => GetValue(TextBrushProperty);
        set => SetValue(TextBrushProperty, value);
    }

    public IBrush? MutedTextBrush
    {
        get => GetValue(MutedTextBrushProperty);
        set => SetValue(MutedTextBrushProperty, value);
    }

    public IBrush? TocForegroundBrush
    {
        get => GetValue(TocForegroundBrushProperty);
        set => SetValue(TocForegroundBrushProperty, value);
    }

    public bool ShowTocNumbers
    {
        get => GetValue(ShowTocNumbersProperty);
        set => SetValue(ShowTocNumbersProperty, value);
    }

    public IBrush? AccentBrush
    {
        get => GetValue(AccentBrushProperty);
        set => SetValue(AccentBrushProperty, value);
    }

    public IBrush? AccentForegroundBrush
    {
        get => GetValue(AccentForegroundBrushProperty);
        set => SetValue(AccentForegroundBrushProperty, value);
    }

    public IBrush? BorderLineBrush
    {
        get => GetValue(BorderLineBrushProperty);
        set => SetValue(BorderLineBrushProperty, value);
    }

    public IBrush? QuoteBackgroundBrush
    {
        get => GetValue(QuoteBackgroundBrushProperty);
        set => SetValue(QuoteBackgroundBrushProperty, value);
    }

    public IBrush? CodeBackgroundBrush
    {
        get => GetValue(CodeBackgroundBrushProperty);
        set => SetValue(CodeBackgroundBrushProperty, value);
    }

    public IBrush? InlineCodeBackgroundBrush
    {
        get => GetValue(InlineCodeBackgroundBrushProperty);
        set => SetValue(InlineCodeBackgroundBrushProperty, value);
    }

    public IBrush? TableHeaderBackgroundBrush
    {
        get => GetValue(TableHeaderBackgroundBrushProperty);
        set => SetValue(TableHeaderBackgroundBrushProperty, value);
    }

    public double ParagraphFontSize
    {
        get => GetValue(ParagraphFontSizeProperty);
        set => SetValue(ParagraphFontSizeProperty, value);
    }

    public double ParagraphLineHeight
    {
        get => GetValue(ParagraphLineHeightProperty);
        set => SetValue(ParagraphLineHeightProperty, value);
    }

    public double Heading1FontSize
    {
        get => GetValue(Heading1FontSizeProperty);
        set => SetValue(Heading1FontSizeProperty, value);
    }

    public double Heading2FontSize
    {
        get => GetValue(Heading2FontSizeProperty);
        set => SetValue(Heading2FontSizeProperty, value);
    }

    public double Heading3FontSize
    {
        get => GetValue(Heading3FontSizeProperty);
        set => SetValue(Heading3FontSizeProperty, value);
    }

    public double Heading4FontSize
    {
        get => GetValue(Heading4FontSizeProperty);
        set => SetValue(Heading4FontSizeProperty, value);
    }

    public double Heading5FontSize
    {
        get => GetValue(Heading5FontSizeProperty);
        set => SetValue(Heading5FontSizeProperty, value);
    }

    public double Heading6FontSize
    {
        get => GetValue(Heading6FontSizeProperty);
        set => SetValue(Heading6FontSizeProperty, value);
    }

    public double BlockSpacing
    {
        get => GetValue(BlockSpacingProperty);
        set => SetValue(BlockSpacingProperty, value);
    }

    public double DocumentBottomPadding
    {
        get => GetValue(DocumentBottomPaddingProperty);
        set => SetValue(DocumentBottomPaddingProperty, value);
    }

    public Thickness ParagraphMargin
    {
        get => GetValue(ParagraphMarginProperty);
        set => SetValue(ParagraphMarginProperty, value);
    }

    public Thickness HeadingMargin
    {
        get => GetValue(HeadingMarginProperty);
        set => SetValue(HeadingMarginProperty, value);
    }

    public FontFamily ContentFontFamily
    {
        get => GetValue(ContentFontFamilyProperty);
        set => SetValue(ContentFontFamilyProperty, value);
    }

    public FontFamily CodeFontFamily
    {
        get => GetValue(CodeFontFamilyProperty);
        set => SetValue(CodeFontFamilyProperty, value);
    }

    public double CodeBlockFontSize
    {
        get => GetValue(CodeBlockFontSizeProperty);
        set => SetValue(CodeBlockFontSizeProperty, value);
    }

    public double CodeBlockLineHeight
    {
        get => GetValue(CodeBlockLineHeightProperty);
        set => SetValue(CodeBlockLineHeightProperty, value);
    }

    public double CodeLanguageFontSize
    {
        get => GetValue(CodeLanguageFontSizeProperty);
        set => SetValue(CodeLanguageFontSizeProperty, value);
    }

    public bool ShowCodeBlockHeader
    {
        get => GetValue(ShowCodeBlockHeaderProperty);
        set => SetValue(ShowCodeBlockHeaderProperty, value);
    }

        public bool IsDiagramEditingEnabled
    {
        get => GetValue(IsDiagramEditingEnabledProperty);
        set => SetValue(IsDiagramEditingEnabledProperty, value);
    }

        public bool IsMediaZoomEnabled
    {
        get => GetValue(IsMediaZoomEnabledProperty);
        set => SetValue(IsMediaZoomEnabledProperty, value);
    }

    public double UnorderedListMarkerWidth
    {
        get => GetValue(UnorderedListMarkerWidthProperty);
        set => SetValue(UnorderedListMarkerWidthProperty, value);
    }

    public double OrderedListMarkerMinWidth
    {
        get => GetValue(OrderedListMarkerMinWidthProperty);
        set => SetValue(OrderedListMarkerMinWidthProperty, value);
    }

    public double OrderedListMarkerCharacterWidth
    {
        get => GetValue(OrderedListMarkerCharacterWidthProperty);
        set => SetValue(OrderedListMarkerCharacterWidthProperty, value);
    }

    public double OrderedListMarkerExtraWidth
    {
        get => GetValue(OrderedListMarkerExtraWidthProperty);
        set => SetValue(OrderedListMarkerExtraWidthProperty, value);
    }

    public Thickness ListFirstParagraphMargin
    {
        get => GetValue(ListFirstParagraphMarginProperty);
        set => SetValue(ListFirstParagraphMarginProperty, value);
    }

    public Thickness ListNestedParagraphMargin
    {
        get => GetValue(ListNestedParagraphMarginProperty);
        set => SetValue(ListNestedParagraphMarginProperty, value);
    }

    public event EventHandler? CopyClick;

    public event EventHandler? SelectionChanged;

        public event EventHandler<CodeBlockToolRenderEventArgs>? CodeBlockToolRender;

        public event EventHandler<CodeBlockSaveEventArgs>? CodeBlockSaveRequested;

    static MarkdownViewer()
    {
        IsDefaultContextMenuEnabledProperty.Changed.AddClassHandler<MarkdownViewer>((viewer, _) =>
        {
            viewer.UpdateDefaultContextMenu();
            viewer.QueueRenderDocument(MarkdownRenderMode.Full);
        });
        SyntaxOptionsProperty.Changed.AddClassHandler<MarkdownViewer>((viewer, _) =>
        {
            viewer._documentPipeline = viewer.SyntaxOptions?.CreatePipeline() ?? Pipeline;
            viewer.QueueRenderDocument(MarkdownRenderMode.Full);
        });
        MarkdownProperty.Changed.AddClassHandler<MarkdownViewer>((viewer, _) =>
        {
            
            if (viewer.StreamingSource is not null)
            {
                viewer.SetCurrentValue(StreamingSourceProperty, null);
            }

            viewer.QueueRenderDocument(MarkdownRenderMode.Incremental);
        });
        StreamingSourceProperty.Changed.AddClassHandler<MarkdownViewer>(
            (viewer, args) => viewer.OnStreamingSourceChanged(
                args.OldValue as Streaming.MarkdownStreamingDocument,
                args.NewValue as Streaming.MarkdownStreamingDocument));
        TypographyThemeProperty.Changed.AddClassHandler<MarkdownViewer>((viewer, _) => viewer.QueueRenderDocument(MarkdownRenderMode.Full));
        TypographySizeProperty.Changed.AddClassHandler<MarkdownViewer>((viewer, _) => viewer.QueueRenderDocument(MarkdownRenderMode.Full));
        ImageBasePathProperty.Changed.AddClassHandler<MarkdownViewer>((viewer, _) => viewer.QueueRenderDocument(MarkdownRenderMode.Full));
        ImageSourceResolverProperty.Changed.AddClassHandler<MarkdownViewer>((viewer, _) => viewer.QueueRenderDocument(MarkdownRenderMode.Full));
        EnableVirtualizationProperty.Changed.AddClassHandler<MarkdownViewer>((viewer, _) => viewer.QueueRenderDocument(MarkdownRenderMode.Full));
        
        
        ShowTocNumbersProperty.Changed.AddClassHandler<MarkdownViewer>((viewer, _) => viewer.RerenderTocBlocks());
        VirtualizationThresholdProperty.Changed.AddClassHandler<MarkdownViewer>((viewer, _) => viewer.QueueRenderDocument(MarkdownRenderMode.Full));
        
        
        CodeBackgroundBrushProperty.Changed.AddClassHandler<MarkdownViewer>((viewer, _) => viewer.QueueRenderDocument(MarkdownRenderMode.Full));
        CodeBlockFontSizeProperty.Changed.AddClassHandler<MarkdownViewer>((viewer, _) => viewer.QueueRenderDocument(MarkdownRenderMode.Full));
        CodeFontFamilyProperty.Changed.AddClassHandler<MarkdownViewer>((viewer, _) => viewer.QueueRenderDocument(MarkdownRenderMode.Full));
        CodeBlockWrapProperty.Changed.AddClassHandler<MarkdownViewer>((viewer, _) => viewer.QueueRenderDocument(MarkdownRenderMode.Full));
    }

    private MenuItem? _viewerCopyMenuItem;

    private readonly MarkdownBlockRendererPipeline _blockPipeline = CreateDefaultPipeline();

    private static readonly List<Rendering.IMarkdownBlockRenderer> s_externalRenderers = [];

    private static Rendering.MarkdownMathViewFactory? s_mathViewFactory;

    private static Rendering.MarkdownImageControlFactory? s_imageControlFactory;
    private static Action? s_imageCacheInvalidator;

        public static void RegisterImageControlFactory(Rendering.MarkdownImageControlFactory? factory) =>
        s_imageControlFactory = factory;

        public static void RegisterImageCacheInvalidator(Action? invalidator) =>
        s_imageCacheInvalidator = invalidator;

    private static Rendering.MarkdownTableToolsFactory? s_tableToolsFactory;

        public static void RegisterTableToolsFactory(Rendering.MarkdownTableToolsFactory? factory) =>
        s_tableToolsFactory = factory;

        public Rendering.MarkdownTableToolsFactory? TableToolsFactory { get; set; }

        public static void RegisterMathViewFactory(Rendering.MarkdownMathViewFactory? factory) =>
        s_mathViewFactory = factory;
    private static readonly object s_externalRenderersLock = new();

        public static void RegisterBlockRenderer(Rendering.IMarkdownBlockRenderer renderer)
    {
        lock (s_externalRenderersLock)
        {
            s_externalRenderers.Add(renderer);
        }
    }

    private MarkdownInlineRenderer? _inlineRenderer;

    private static Rendering.MarkdownCodeHighlighter? s_codeHighlighter;

        public static void RegisterCodeHighlighter(Rendering.MarkdownCodeHighlighter? highlighter) =>
        s_codeHighlighter = highlighter;

        public Rendering.MarkdownCodeHighlighter? CodeHighlighter { get; set; }

    private MarkdownInlineRenderer InlineRenderer => _inlineRenderer ??= new(this);

    private static MarkdownBlockRendererPipeline CreateDefaultPipeline()
    {
        var pipeline = new MarkdownBlockRendererPipeline();
        lock (s_externalRenderersLock)
        {
            
            
            foreach (var renderer in s_externalRenderers)
            {
                pipeline.Register(renderer);
            }
        }

        pipeline.Register(new SpecialBlockRenderer());
        pipeline.Register(new ParagraphRenderer());
        pipeline.Register(new MathBlockRenderer());
        pipeline.Register(new CodeBlockRenderer());
        pipeline.Register(new ListRenderer());
        pipeline.Register(new Rendering.AlertRenderer());
        pipeline.Register(new Rendering.FrontMatterRenderer());
        pipeline.Register(new QuoteRenderer());
        pipeline.Register(new TableRenderer());
        pipeline.Register(new ThematicBreakRenderer());
        pipeline.Register(new HeadingRenderer());
        pipeline.Register(new FootnoteRenderer());
        pipeline.Register(new HtmlBlockRenderer());
        return pipeline;
    }

    public MarkdownViewer()
    {
        _scheduler = new MarkdownRenderScheduler(ParseMarkdownWithTiming);
        _scheduler.Completed += OnSchedulerParseCompleted;
        _scheduler.Failed += OnSchedulerParseFailed;
        Focusable = true;
        UpdateDefaultContextMenu();
        TextOptions.SetBaselinePixelAlignment(this, BaselinePixelAlignment.Aligned);
        AddHandler(PointerPressedEvent, OnViewerPointerPressed, RoutingStrategies.Tunnel);
        AddHandler(PointerMovedEvent, OnViewerPointerMoved, RoutingStrategies.Tunnel);
        AddHandler(PointerReleasedEvent, OnViewerPointerReleased, RoutingStrategies.Tunnel);
        AddHandler(KeyDownEvent, OnViewerKeyDown, RoutingStrategies.Tunnel);
    }

        protected override AutomationPeer OnCreateAutomationPeer() =>
        new Automation.MarkdownViewerAutomationPeer(this);

        public async Task CopyRenderedTextAsync()
    {
        if (TopLevel.GetTopLevel(this)?.Clipboard is { } clipboard)
        {
            await clipboard.SetTextAsync(HasSelection ? SelectedText : GetRenderedText());
        }
    }

    public async Task CopySelectionAsync()
    {
        if (TopLevel.GetTopLevel(this)?.Clipboard is { } clipboard && HasSelection)
        {
            await clipboard.SetTextAsync(SelectedText);
        }
    }

    public string GetRenderedText()
    {
        return MarkdownParser.Parse(Markdown, _documentPipeline).PlainText;
    }

    public void Rerender()
    {
        QueueRenderDocument(MarkdownRenderMode.Full);
    }

        public void RerenderTocBlocks()
    {
        for (var index = _renderedBlocks.Count - 1; index >= 0; index--)
        {
            var rendered = _renderedBlocks[index];
            if (rendered.Kind != MarkdownBlockKind.Toc) continue;
            var block = _renderedModel.Blocks[index];
            var renderedNew = CreateRenderedBlocks([block], Markdown ?? string.Empty, _renderedModel.Blocks.Count);
            if (renderedNew.Count > 0)
            {
                ReplaceRenderedBlocks(index, index + 1, renderedNew, _renderedModel);
            }
        }
        InvalidateDocumentLayout();
        ReapplySearchIfActive();
    }

    public void RenderIncremental()
    {
        QueueRenderDocument(MarkdownRenderMode.Incremental);
    }

        public bool TryGetSourceLineBounds(int sourceLine, out Rect bounds)
    {
        var text = Markdown ?? string.Empty;
        var offset = GetSourceLineOffset(text, sourceLine);
        return TryGetSourceOffsetBounds(offset, out bounds);
    }

        public bool TryGetSourceOffsetBounds(int sourceOffset, out Rect bounds)
    {
        var text = Markdown ?? string.Empty;
        return TryGetSourceOffsetBoundsNow(Math.Clamp(sourceOffset, 0, text.Length), out bounds);
    }

    protected override void OnApplyTemplate(TemplateAppliedEventArgs e)
    {
        base.OnApplyTemplate(e);

        _documentHost = e.NameScope.Find<Panel>(DocumentHostPartName);
        if (_documentHost is WindowedStackPanel panel)
        {
            if (!ReferenceEquals(_virtualizingHost, panel))
            {
                
                if (_virtualizingHost is { } oldHost)
                {
                    oldHost.RealizedSetChanged -= QueueSelectionBlocksRefresh;
                }

                _virtualizingHost = panel;
                panel.RealizedSetChanged += QueueSelectionBlocksRefresh;
            }

            panel.ScrollHost ??= ResolveScrollHost();
            
            panel.KeepAliveCandidateResolver = IsHeavyBlockAt;
            
            
            panel.KeepAliveBudget = HeavyBlockKeepAliveBudget;
            panel.KeepAliveUnknownCount = HeavyBlockKeepAliveUnknownCount;
            panel.EstimateHeightResolver = EstimateBlockHeightAt;
            panel.HeightStyleStamp = HeightStyleStamp;
            SubscribeViewerScrollHost();
        }

        RenderDocument(MarkdownRenderMode.Full);
    }

    private ScrollViewer? _subscribedViewerScrollHost;

        private void SubscribeViewerScrollHost()
    {
        var host = _virtualizingHost?.ScrollHost ?? ResolveScrollHost();
        if (ReferenceEquals(host, _subscribedViewerScrollHost))
        {
            return;
        }
        if (_subscribedViewerScrollHost is { } old)
        {
            old.ScrollChanged -= OnViewerScrollHostChanged;
        }
        _subscribedViewerScrollHost = host;
        if (host is not null)
        {
            host.ScrollChanged += OnViewerScrollHostChanged;
        }
    }

    protected override void OnAttachedToVisualTree(VisualTreeAttachmentEventArgs e)
    {
        base.OnAttachedToVisualTree(e);
        if (Application.Current is { } app)
        {
            app.ActualThemeVariantChanged += OnActualThemeVariantChanged;
        }

        I18nManager.Instance.CultureChanged += OnCultureChanged;
        I18nManager.Instance.ResourcesChanged += OnCultureChanged;
        
        UpdateDefaultContextMenu();
        
        
        SubscribeViewerScrollHost();
        QueueRenderDocument(MarkdownRenderMode.Full);
    }

    protected override void OnDetachedFromVisualTree(VisualTreeAttachmentEventArgs e)
    {
        
        StoreBlockHeightsToCache();

        
        _chunkedBuildGeneration++;
        _chunkedBuildActive = false;

        if (Application.Current is { } app)
        {
            app.ActualThemeVariantChanged -= OnActualThemeVariantChanged;
        }

        I18nManager.Instance.CultureChanged -= OnCultureChanged;
        I18nManager.Instance.ResourcesChanged -= OnCultureChanged;
        base.OnDetachedFromVisualTree(e);
    }

    protected override async void OnKeyDown(KeyEventArgs e)
    {
        base.OnKeyDown(e);

        if (ReferenceEquals(e.Source, this)
            && e.Key == Key.C
            && (e.KeyModifiers & KeyModifiers.Control) != 0)
        {
            await CopyRenderedTextAsync();
            e.Handled = true;
        }
    }

    private async void OnViewerKeyDown(object? sender, KeyEventArgs e)
    {
        if (e.Key != Key.C || (e.KeyModifiers & KeyModifiers.Control) == 0)
        {
            return;
        }

        
        if (e.Source is TextBox)
        {
            return;
        }

        
        
        
        
        if (HasSelection)
        {
            await CopySelectionAsync();
        }
        else if (this.GetVisualDescendants().OfType<SelectableTextBlock>()
            .FirstOrDefault(block => block.SelectedText.Length > 0) is { } native)
        {
            if (TopLevel.GetTopLevel(this)?.Clipboard is { } clipboard)
            {
                await clipboard.SetTextAsync(native.SelectedText);
            }
        }
        else
        {
            return;
        }

        e.Handled = true;
    }

    private void OnActualThemeVariantChanged(object? sender, EventArgs e)
    {
        
        QueueRenderDocument(MarkdownRenderMode.Full);
    }

    private void OnCultureChanged(object? sender, EventArgs e)
    {
        if (!Dispatcher.UIThread.CheckAccess())
        {
            Dispatcher.UIThread.Post(() => OnCultureChanged(sender, e));
            return;
        }
        UpdateDefaultContextMenu();
        QueueRenderDocument(MarkdownRenderMode.Full);
    }

        private long _lastScrollDiagnosticsTick;

        public static event Action<WindowedStackPanel, string>? ScrollDiagnostics;

    private void OnViewerScrollHostChanged(object? sender, ScrollChangedEventArgs e)
    {
        
        
        
        var now = Environment.TickCount64;
        if (ScrollDiagnostics is not null && now - _lastScrollDiagnosticsTick > 600)
        {
            _lastScrollDiagnosticsTick = now;
            var scrollHost = _virtualizingHost?.ScrollHost;
            if (scrollHost is not null && _virtualizingHost is { } virtualHost)
            {
                ScrollDiagnostics?.Invoke(virtualHost,
                    $"offset={scrollHost.Offset.Y:F0} extent={scrollHost.Extent.Height:F0} viewport={scrollHost.Viewport.Height:F0} " +
                    $"realized={virtualHost.RealizedItemCount}/{virtualHost.ItemCount} 估算基准={virtualHost.EstimatedItemHeight:F0} 虚拟化={virtualHost.IsVirtualizing}");
            }
        }

        
        
        
        
        
        if (_chunkedBuildActive)
        {
            var tick = Environment.TickCount64;
            if (tick - _chunkedBuildLastBoostTick >= ChunkedBuildBoostIntervalMs)
            {
                _chunkedBuildLastBoostTick = tick;
                var generation = _chunkedBuildGeneration;
                Dispatcher.UIThread.Post(() =>
                {
                    if (_chunkedBuildActive && generation == _chunkedBuildGeneration && !_isBuildingChunk)
                    {
                        BuildNextChunk(generation, ChunkedBuildChunkSize);
                    }
                }, DispatcherPriority.Background);
            }
        }

        
        
        if (_virtualizingHost is not { } host || _renderedBlocks.Count == 0 || !host.IsVirtualizing)
        {
            return;
        }

        
        var offsetY = host.ScrollHost?.Offset.Y ?? _lastScrollOffsetY;
        var scrollDown = offsetY > _lastScrollOffsetY;
        _lastScrollOffsetY = offsetY;

        var center = offsetY + Math.Max(0, host.ScrollHost?.Viewport.Height ?? 0) / 2;
        var anchor = host.FindMeasuredItemAtOffset(center);

        var secondary = anchor < 0 ? -1 : anchor + (scrollDown ? 1 : -1);
        host.ReleasePinnedItemsExcept(anchor, secondary);

        foreach (var index in stackalloc[] { anchor, secondary })
        {
            if (index >= 0 && index < host.ItemCount)
            {
                host.PinItem(index);
            }
        }
    }

        private bool IsHeavyBlockAt(int index) =>
        index >= 0 && index < _renderedBlocks.Count && _renderedBlocks[index].IsHeavy;

        private const double EstimateFallbackWidth = 960d;

        private static readonly double[] s_headingHeightFactors = [0d, 2.47, 3.57, 2.61, 2.13, 1.69, 1.69];

    
    
    private MarkdownDocumentModel? _estimateCacheModel;
    private double[] _estimateCache = [];
    private double _estimateCacheWidth = double.NaN;
    private int _estimateCacheStyle;

        private double EstimateBlockHeightAt(int index, double width)
    {
        if (index < 0 || index >= _renderedModel.Blocks.Count)
        {
            return double.NaN;
        }

        var style = HeightStyleStamp;
        if (!ReferenceEquals(_estimateCacheModel, _renderedModel))
        {
            _estimateCacheModel = _renderedModel;
            _estimateCache = new double[_renderedModel.Blocks.Count];
        }
        else if (_estimateCacheWidth != width || _estimateCacheStyle != style)
        {
            Array.Clear(_estimateCache);
        }

        _estimateCacheWidth = width;
        _estimateCacheStyle = style;
        ref var cached = ref _estimateCache[index];
        if (cached == 0d)
        {
            cached = EstimateBlockHeightCore(_renderedModel.Blocks[index], width);
        }

        return cached;
    }

        private double EstimateBlockHeightCore(MarkdownDocumentBlock block, double width)
    {
        if (!(width > 1))
        {
            width = EstimateFallbackWidth;
        }

        var syntax = block.SyntaxBlock;
        var sourceLength = Math.Max(0, block.SourceSpan.End - block.SourceSpan.Start);
        var paragraphChrome = ParagraphMargin.Top + ParagraphMargin.Bottom;
        switch (block.Kind)
        {
            case MarkdownBlockKind.Heading:
            {
                var level = syntax is HeadingBlock heading ? Math.Clamp(heading.Level, 1, 6) : 1;
                var fontSize = level switch
                {
                    1 => Heading1FontSize,
                    2 => Heading2FontSize,
                    3 => Heading3FontSize,
                    4 => Heading4FontSize,
                    5 => Heading5FontSize,
                    _ => Heading6FontSize,
                };
                return s_headingHeightFactors[level] * fontSize
                    + (EstimateTextLines(syntax, width, fontSize) - 1) * fontSize * 1.3;
            }

            case MarkdownBlockKind.Code:
            {
                
                
                var lines = syntax is FencedCodeBlock { Lines.Count: > 0 } fenced
                    ? fenced.Lines.Count
                    : Math.Max(1, sourceLength / 50);
                return 70 + lines * CodeBlockLineHeight;
            }

            case MarkdownBlockKind.Table:
            {
                var rows = syntax is Table { Count: > 0 } table ? table.Count : Math.Max(1, sourceLength / 80);
                var cellChars = 0;
                if (syntax is Table source)
                {
                    foreach (var cell in source.Descendants<TableCell>())
                    {
                        
                        cellChars += Math.Max(0, cell.Span.End - cell.Span.Start + 1 - 2);
                    }
                }

                
                return 30 + rows * 40 + cellChars * 40 * ParagraphFontSize / width;
            }

            case MarkdownBlockKind.Image:
                return 340;

            case MarkdownBlockKind.Math:
                return 80;

            case MarkdownBlockKind.Toc:
                
                return _renderedModel.Blocks.Count(item => item.Kind == MarkdownBlockKind.Heading
                        && item.SyntaxBlock is HeadingBlock { Level: >= 1 and <= 3 })
                    * ParagraphFontSize * 1.4;

            case MarkdownBlockKind.FootnoteGroup:
                return EstimateFootnoteGroupHeight(syntax, width);

            case MarkdownBlockKind.ThematicBreak:
                return 33;

            case MarkdownBlockKind.Slide:
                return 420;

            case MarkdownBlockKind.LinkReference:
                return 0;

            case MarkdownBlockKind.Quote:
                
                return 69 + syntax.Descendants<ParagraphBlock>().Sum(paragraph =>
                    paragraphChrome + EstimateTextLines(paragraph, width, ParagraphFontSize) * ParagraphLineHeight);

            case MarkdownBlockKind.List:
            {
                var items = 0;
                var lines = 0;
                if (syntax is ListBlock list)
                {
                    
                    foreach (var item in list.Descendants<ListItemBlock>())
                    {
                        items++;
                        foreach (var paragraph in item.OfType<ParagraphBlock>())
                        {
                            lines += EstimateTextLines(paragraph, width - 48, ParagraphFontSize);
                        }
                    }
                }

                return items == 0
                    ? paragraphChrome + Math.Max(1, sourceLength / 60) * ParagraphLineHeight
                    : items * ParagraphLineHeight * 1.3 + (lines - items) * ParagraphLineHeight * .9;
            }

            default:
                return paragraphChrome + EstimateTextLines(syntax, width, ParagraphFontSize) * ParagraphLineHeight;
        }
    }

        private int EstimateTextLines(Block? block, double width, double fontSize)
    {
        if (block is null || !(width > 1) || !(fontSize > 0))
        {
            return 1;
        }

        var softBreaks = SyntaxOptions is { SoftBreaks: true };

        var lines = 0;
        foreach (var leaf in block is LeafBlock ? new[] { block } : block.Descendants<Block>().ToArray())
        {
            if (leaf is not LeafBlock { Inline: not null } text)
            {
                continue;
            }

            var em = 0d;
            var count = 0;
            void CloseSegment()
            {
                count += Math.Max(1, (int)Math.Ceiling(em * fontSize / width));
                em = 0;
            }

            void Visit(Markdig.Syntax.Inlines.Inline? inline)
            {
                for (var node = inline; node is not null; node = node.NextSibling)
                {
                    switch (node)
                    {
                        case Markdig.Syntax.Inlines.LinkInline { IsImage: true }:
                            break;
                        case Markdig.Syntax.Inlines.LinkInline link:
                            Visit(link.FirstChild);
                            break;
                        case Markdig.Syntax.Inlines.LiteralInline literal:
                            AddTextWidth(literal.Content.ToString(), ref em);
                            break;
                        case Markdig.Syntax.Inlines.CodeInline code:
                            AddTextWidth(code.Content, ref em);
                            break;
                        case Markdig.Syntax.Inlines.LineBreakInline lineBreak:
                            if (lineBreak.IsHard || softBreaks)
                            {
                                CloseSegment();
                            }
                            else
                            {
                                em += .25;
                            }

                            break;
                        case Markdig.Syntax.Inlines.AutolinkInline autolink:
                            AddTextWidth(autolink.Url, ref em);
                            break;
                        case Markdig.Syntax.Inlines.ContainerInline container:
                            Visit(container.FirstChild);
                            break;
                        default:
                            
                            
                            
                            em += node is Markdig.Extensions.Footnotes.FootnoteLink ? .75 : 1;
                            break;
                    }
                }
            }

            Visit(text.Inline);
            CloseSegment();
            lines += count;
        }

        return Math.Max(1, lines);
    }

    private static void AddTextWidth(string? text, ref double em)
    {
        foreach (var c in text ?? string.Empty)
        {
            if (c >= 0x2E80)
            {
                em += 1;
            }
            else if (char.IsWhiteSpace(c))
            {
                em += .25;
            }
            else if (c < 0x80)
            {
                em += .5;
            }
            else
            {
                em += .6;
            }
        }
    }

        private double EstimateFootnoteGroupHeight(Block? syntaxBlock, double width)
    {
        if (syntaxBlock is not FootnoteGroup group)
        {
            return ParagraphLineHeight + 52;
        }

        
        var height = 40d;
        foreach (var footnote in group.OfType<Footnote>())
        {
            height += EstimateTextLines(footnote, width - 80, ParagraphFontSize) * ParagraphLineHeight + 44;
        }

        return height;
    }

    private void QueueRenderDocument(MarkdownRenderMode mode)
    {
        if (mode == MarkdownRenderMode.Full)
        {
            _queuedRenderMode = MarkdownRenderMode.Full;
        }

        if (_documentHost is null)
        {
            return;
        }

        if (_isRenderQueued)
        {
            return;
        }

        _isRenderQueued = true;
        Dispatcher.UIThread.Post(() =>
        {
            _isRenderQueued = false;

            var queuedMode = _queuedRenderMode;
            _queuedRenderMode = MarkdownRenderMode.Incremental;
            RenderDocument(queuedMode);
        }, DispatcherPriority.Render);
    }

    private void RenderDocument(MarkdownRenderMode mode)
    {
        if (_documentHost is null)
        {
            return;
        }

        ScheduleRender(mode);
    }

        private bool IsAppendOnlyStreamingUpdate(string text) =>
        StreamingSource is not null
        && StreamingSource.Latest.Generation == _streamingGeneration
        && text.StartsWith(_renderedMarkdown ?? string.Empty, StringComparison.Ordinal);

    private void RenderDocumentFull(string text, MarkdownDocumentModel? parsedModel = null)
    {
        if (_documentHost is null)
        {
            return;
        }

        
        var preserveBlockStates = _preserveBlockStatesOnNextFullRender;
        
        
        var sameDocument = string.Equals(text, _renderedMarkdown, StringComparison.Ordinal);

        
        StoreBlockHeightsToCache();

        foreach (var block in _renderedBlocks)
        {
            block.Cleanup();
        }
        DisposePendingBlockDisposables(0);
        
        _virtualizingHost?.DetachAllPinned();
        
        
        
        
        if (!preserveBlockStates
            && !string.Equals(text, _renderedMarkdown, StringComparison.Ordinal)
            && !IsAppendOnlyStreamingUpdate(text))
        {
            _blockStates.Clear();
        }

        _preserveBlockStatesOnNextFullRender = false;

        ClearBlockControls();
        _renderedBlocks.Clear();
        _renderedMarkdown = text;
        
        _renderedModel = parsedModel ?? _scheduler.ParseNow(text, out _lastParseDuration);

        _lastRenderMode = MarkdownRenderMode.Full;
        _pointerSelectionState = null;
        _nativeSelectionTextBlock = null;
        _isPointerSelecting = false;
        if (!sameDocument)
        {
            _selectionController.Clear();
        }

        if (string.IsNullOrWhiteSpace(text))
        {
            InvalidateDocumentLayout();
            return;
        }

        
        
        var totalBlocks = _renderedModel.Blocks.Count;
        var useChunkedBuild = !sameDocument
            && totalBlocks > ChunkedBuildSyncBlocks
            && (_virtualizingHost is null || !_virtualizingHost.IsVirtualizing);
        if (useChunkedBuild)
        {
            _chunkedBuildGeneration++;
            _chunkedBuildNextModelIndex = 0;
            _chunkedBuildTotalBlocks = totalBlocks;
            _chunkedBuildActive = true;
            BuildNextChunk(_chunkedBuildGeneration, Math.Min(ChunkedBuildSyncBlocks, totalBlocks));
            return;
        }

        foreach (var renderedBlock in CreateRenderedBlocks(_renderedModel.Blocks, text))
        {
            AddBlockControl(renderedBlock.Control);
            RegisterHeightHint(renderedBlock);
            _renderedBlocks.Add(renderedBlock);
            ApplyBlockStyleContext(renderedBlock.Control, _renderedBlocks.Count - 1, _renderedModel);
        }

        RefreshSelectionBlocks(preserveSelection: sameDocument);
        
        
        QueueSelectionBlocksRefresh();
        InvalidateDocumentLayout();
        ReapplySearchIfActive();
    }

        internal static IReadOnlyList<AvaloniaProperty> HeightStyleProperties() =>
    [
        TypographyThemeProperty, TypographySizeProperty, SyntaxOptionsProperty,
        ContentFontFamilyProperty, CodeFontFamilyProperty,
        ParagraphFontSizeProperty, ParagraphLineHeightProperty, ParagraphMarginProperty,
        Heading1FontSizeProperty, Heading2FontSizeProperty, Heading3FontSizeProperty,
        Heading4FontSizeProperty, Heading5FontSizeProperty, Heading6FontSizeProperty, HeadingMarginProperty,
        BlockSpacingProperty,
        CodeBlockFontSizeProperty, CodeBlockLineHeightProperty, CodeBlockWrapProperty, CodeLanguageFontSizeProperty,
        ShowCodeBlockHeaderProperty, EnableCodeBlockFoldingProperty,
        UnorderedListMarkerWidthProperty, OrderedListMarkerMinWidthProperty,
        OrderedListMarkerCharacterWidthProperty, OrderedListMarkerExtraWidthProperty,
        ListFirstParagraphMarginProperty, ListNestedParagraphMarginProperty,
        ShowTocNumbersProperty,
    ];

        internal static IReadOnlyList<AvaloniaProperty> HeightStyleIgnoredProperties() =>
    [
        MarkdownProperty, ImageBasePathProperty, ImageSourceResolverProperty, StreamingSourceProperty,
        TextBrushProperty, MutedTextBrushProperty, AccentBrushProperty, AccentForegroundBrushProperty,
        TocForegroundBrushProperty, BorderLineBrushProperty, QuoteBackgroundBrushProperty,
        CodeBackgroundBrushProperty, InlineCodeBackgroundBrushProperty, TableHeaderBackgroundBrushProperty,
        SearchHighlightBrushProperty, SearchCurrentBrushProperty, SelectedTextProperty, HasSelectionProperty,
        DocumentBottomPaddingProperty,
        EnableVirtualizationProperty, VirtualizationThresholdProperty,
        HeavyBlockKeepAliveBudgetProperty, HeavyBlockKeepAliveUnknownCountProperty,
        IsDefaultContextMenuEnabledProperty, IsDiagramEditingEnabledProperty, IsMediaZoomEnabledProperty,
        IsTaskEditingEnabledProperty, StreamingRevealProperty, StreamingRevealDurationProperty,
    ];

    private int _heightStyleStamp;
    private bool _heightStyleStampValid;

        private int HeightStyleStamp
    {
        get
        {
            if (!_heightStyleStampValid)
            {
                var hash = new HashCode();
                foreach (var property in HeightStyleProperties())
                {
                    hash.Add(GetValue(property));
                }

                _heightStyleStamp = hash.ToHashCode();
                _heightStyleStampValid = true;
                if (_virtualizingHost is { } host)
                {
                    host.HeightStyleStamp = _heightStyleStamp;
                }
            }

            return _heightStyleStamp;
        }
    }

    protected override void OnPropertyChanged(AvaloniaPropertyChangedEventArgs change)
    {
        base.OnPropertyChanged(change);
        
        _heightStyleStampValid = false;
        _ = HeightStyleStamp;
    }

        private void RegisterHeightHint(RenderedBlock renderedBlock)
    {
        _virtualizingHost?.SetItemHeightHint(_renderedBlocks.Count, renderedBlock.ContentHash, HeightStyleStamp);
    }

        private void StoreBlockHeightsBeforeReplacing(string text)
    {
        if (!string.Equals(text, _renderedMarkdown, StringComparison.Ordinal))
        {
            StoreBlockHeightsToCache();
        }
    }

        private void StoreBlockHeightsToCache()
    {
        if (_virtualizingHost is not { } host)
        {
            return;
        }

        var count = Math.Min(_renderedBlocks.Count, host.ItemCount);
        for (var i = 0; i < count; i++)
        {
            if (host.TryGetMeasuredItemHeight(i, out var height, out var width, out var style))
            {
                WindowedStackPanel.CacheItemHeight(_renderedBlocks[i].ContentHash, style, width, height);
            }
        }
    }

        private bool _isBuildingChunk;

    private void BuildNextChunk(int generation, int modelBlockCount)
    {
        if (generation != _chunkedBuildGeneration || _documentHost is null || _isBuildingChunk)
        {
            return;
        }

        _isBuildingChunk = true;
        try
        {
            BuildNextChunkCore(generation, modelBlockCount);
        }
        finally
        {
            _isBuildingChunk = false;
        }
    }

    private void BuildNextChunkCore(int generation, int modelBlockCount)
    {

        var take = Math.Min(modelBlockCount, _chunkedBuildTotalBlocks - _chunkedBuildNextModelIndex);
        if (take <= 0)
        {
            FinishChunkedBuild();
            return;
        }

        var slice = _renderedModel.Blocks.Skip(_chunkedBuildNextModelIndex).Take(take);
        foreach (var renderedBlock in CreateRenderedBlocks(slice, _renderedMarkdown, _chunkedBuildTotalBlocks))
        {
            AddBlockControl(renderedBlock.Control);
            RegisterHeightHint(renderedBlock);
            _renderedBlocks.Add(renderedBlock);
            ApplyBlockStyleContext(renderedBlock.Control, _renderedBlocks.Count - 1, _renderedModel);
        }
        _chunkedBuildNextModelIndex += take;
        
        
        
        InvalidateDocumentLayout();
        ReapplySearchIfActive();

        if (_chunkedBuildNextModelIndex >= _chunkedBuildTotalBlocks)
        {
            
            
            FinishChunkedBuild();
            return;
        }
        var next = Math.Min(ChunkedBuildChunkSize, _chunkedBuildTotalBlocks - _chunkedBuildNextModelIndex);
        Dispatcher.UIThread.Post(() => BuildNextChunk(generation, next), DispatcherPriority.Background);
    }

        private void FinishChunkedBuild()
    {
        _chunkedBuildActive = false;
        RefreshSelectionBlocks(preserveSelection: false);
        
        
        
        QueueSelectionBlocksRefresh();
        InvalidateDocumentLayout();
        ReapplySearchIfActive();
    }

    private bool TryRenderIncremental(string text, MarkdownDocumentModel? parsedModel, MarkdownTextSpan? dirtySpan)
    {
        if (_documentHost is null)
        {
            return false;
        }

        if (text == _renderedMarkdown)
        {
            return true;
        }

        if (string.IsNullOrWhiteSpace(text) || string.IsNullOrEmpty(_renderedMarkdown) || _renderedBlocks.Count == 0)
        {
            return false;
        }

        var newModel = parsedModel ?? MarkdownParser.Parse(text, _documentPipeline);
        var diff = dirtySpan is { Length: > 0 } span
            ? MarkdownDiffService.TryCompareWithinDirtySpan(_renderedModel, newModel, span)
              ?? MarkdownDiffService.Compare(_renderedModel, newModel)
            : MarkdownDiffService.Compare(_renderedModel, newModel);
        if (diff.RequiresFullRender)
        {
            return false;
        }

        if (diff.OldRemoveCount == 0 && diff.NewInsertCount == 0)
        {
            ApplyExtraInvalidatedBlocks(diff.ExtraKeys, newModel, text, diff);
            _renderedMarkdown = text;
            _renderedModel = newModel;
            _lastRenderMode = MarkdownRenderMode.Incremental;
            return true;
        }

        
        
        
        if (!IsAppendOnlyStreamingUpdate(text))
        {
            foreach (var block in _renderedModel.Blocks.Skip(diff.ReplaceStartIndex).Take(diff.OldRemoveCount))
            {
                _blockStates.RemoveBlock(block.SourceSpan.Start);
            }

            foreach (var block in newModel.Blocks.Skip(diff.NewStartIndex).Take(diff.NewInsertCount))
            {
                _blockStates.RemoveBlock(block.SourceSpan.Start);
            }
        }

        if (TryUpdateStreamingTailCodeBlock(diff, newModel, text))
        {
            _renderedMarkdown = text;
            _renderedModel = newModel;
            _lastRenderMode = MarkdownRenderMode.Incremental;
            return true;
        }

        var renderedNewBlocks = CreateRenderedBlocks(
            newModel.Blocks.Skip(diff.NewStartIndex).Take(diff.NewInsertCount),
            text, newModel.Blocks.Count);
        ReplaceRenderedBlocks(diff.ReplaceStartIndex, diff.ReplaceEndIndex, renderedNewBlocks, newModel);
        ApplyExtraInvalidatedBlocks(diff.ExtraKeys, newModel, text, diff);

        _renderedMarkdown = text;
        _renderedModel = newModel;
        _lastRenderMode = MarkdownRenderMode.Incremental;
        return true;
    }

        private void ApplyExtraInvalidatedBlocks(IReadOnlyList<int> keys, MarkdownDocumentModel newModel, string text, MarkdownRenderDiff diff)
    {
        if (keys.Count == 0)
        {
            return;
        }

        var replaceStart = diff.ReplaceStartIndex;
        var replaceEnd = diff.ReplaceEndIndex;
        var anyReplaced = false;
        foreach (var key in keys)
        {
            var index = -1;
            for (var i = 0; i < newModel.Blocks.Count; i++)
            {
                if (newModel.Blocks[i].SourceSpan.Start == key)
                {
                    index = i;
                    break;
                }
            }

            if (index < 0 || (index >= replaceStart && index < replaceEnd))
            {
                continue;
            }

            _blockStates.RemoveBlock(key);
            var renderedNew = CreateRenderedBlocks([newModel.Blocks[index]], text, newModel.Blocks.Count);
            if (renderedNew.Count > 0)
            {
                ReplaceRenderedBlocks(index, index + 1, renderedNew, newModel);
                anyReplaced = true;
            }
        }

        if (anyReplaced)
        {
            InvalidateDocumentLayout();
            ReapplySearchIfActive();
        }
    }

        private bool TryUpdateStreamingTailCodeBlock(
        MarkdownRenderDiff diff,
        MarkdownDocumentModel newModel,
        string text)
    {
        if (!IsAppendOnlyStreamingUpdate(text)
            || diff.OldRemoveCount != 1
            || diff.NewInsertCount < 1
            || diff.ReplaceStartIndex != diff.NewStartIndex
            || diff.ReplaceStartIndex != _renderedBlocks.Count - 1
            || diff.ReplaceStartIndex >= newModel.Blocks.Count
            || _renderedBlocks[diff.ReplaceStartIndex].Kind != MarkdownBlockKind.Code
            || _renderedBlocks[diff.ReplaceStartIndex].Control is not IStreamingCodeBlock streamingBlock
            || newModel.Blocks[diff.ReplaceStartIndex].SyntaxBlock is not CodeBlock codeBlock
            || !streamingBlock.TryUpdateStreaming(codeBlock, this))
        {
            return false;
        }

        var index = diff.ReplaceStartIndex;
        _renderedBlocks[index] = _renderedBlocks[index].WithModel(newModel.Blocks[index]);

        var extraCount = diff.NewInsertCount - 1;
        if (extraCount > 0)
        {
            var extraBlocks = CreateRenderedBlocks(
                newModel.Blocks.Skip(index + 1).Take(extraCount), text, newModel.Blocks.Count);
            var reveal = StreamingReveal && StreamingSource is not null;
            for (var i = 0; i < extraBlocks.Count; i++)
            {
                AddBlockControl(index + 1 + i, extraBlocks[i].Control);
                _renderedBlocks.Insert(index + 1 + i, extraBlocks[i]);
                if (reveal)
                {
                    RevealBlock(extraBlocks[i].Control);
                }
            }
        }

        for (var i = 0; i < _renderedBlocks.Count && i < newModel.Blocks.Count; i++)
        {
            _renderedBlocks[i] = _renderedBlocks[i].WithModel(newModel.Blocks[i]);
            ApplyBlockStyleContext(_renderedBlocks[i].Control, i, newModel);
        }

        
        RefreshSelectionBlocks(preserveSelection: true);
        InvalidateDocumentLayout();
        ReapplySearchIfActive();
        return true;
    }

        private static void ApplyBlockStyleContext(Control control, int index, MarkdownDocumentModel model)
    {
        var beforeHeading = index + 1 < model.Blocks.Count
            && model.Blocks[index + 1].SyntaxBlock is HeadingBlock { Level: <= 4 };
        var afterQuote = index > 0 && model.Blocks[index - 1].SyntaxBlock is QuoteBlock;
        control.Classes.Set("MdBeforeHeading", beforeHeading);
        control.Classes.Set("MdAfterQuote", afterQuote);
        if (control is DeferredMarkdownBlock { Child: { } child })
        {
            child.Classes.Set("MdBeforeHeading", beforeHeading);
            child.Classes.Set("MdAfterQuote", afterQuote);
        }
    }

    private IReadOnlyList<RenderedBlock> CreateRenderedBlocks(IEnumerable<MarkdownDocumentBlock> modelBlocks, string markdown, int? documentBlockCount = null)
    {
        var renderedBlocks = new List<RenderedBlock>();
        foreach (var modelBlock in modelBlocks)
        {
            
            if (_virtualizingHost is { EnableVirtualization: true }
                && ((documentBlockCount ?? _renderedModel.Blocks.Count) >= Math.Max(1, VirtualizationThreshold)
                    || modelBlock.SyntaxBlock is FencedCodeBlock fenced && string.Equals(fenced.Info?.Trim(), "mermaid", StringComparison.OrdinalIgnoreCase)))
            {
                var deferred = new DeferredMarkdownBlock(() => CreateBlockContent(modelBlock, markdown));
                renderedBlocks.Add(RenderedBlock.FromModel(modelBlock, deferred, null,
                    ContainsRemoteImage(modelBlock), TryGetTaskMarkerOffset(markdown, modelBlock)));
                continue;
            }
            var (control, blockDisposables) = CreateBlockContent(modelBlock, markdown);
            renderedBlocks.Add(RenderedBlock.FromModel(modelBlock, control, blockDisposables,
                ContainsRemoteImage(modelBlock), TryGetTaskMarkerOffset(markdown, modelBlock)));
        }

        return renderedBlocks;
    }

    private (Control Control, List<IDisposable>? Bindings) CreateBlockContent(MarkdownDocumentBlock modelBlock, string markdown)
    {
            
            
            var syntaxStart = Math.Max(modelBlock.SyntaxBlock.Span.Start, 0);
            _currentBlockOrigin = Math.Max(modelBlock.SourceSpan.Start - syntaxStart, 0);
            var previousDisposableCount = _currentBlockDisposables.Count;
            var control = ConvertBlock(modelBlock.SyntaxBlock, markdown);
            if (control is null)
            {
                DisposePendingBlockDisposables(previousDisposableCount);
                
                control = new Border { Height = 0, IsHitTestVisible = false };
            }

            var blockDisposables = ExtractCurrentBlockDisposables(previousDisposableCount);
            return (control, blockDisposables);
    }

        private sealed class DeferredMarkdownBlock(Func<(Control Control, List<IDisposable>? Bindings)> create) : Decorator, IDisposable
    {
        private List<IDisposable>? _bindings;
        private bool _disposed;
        protected override Size MeasureOverride(Size availableSize)
        {
            if (Child is null && !_disposed)
            {
                var content = create(); _bindings = content.Bindings; Child = content.Control;
                Child.Classes.Set("MdBeforeHeading", Classes.Contains("MdBeforeHeading"));
                Child.Classes.Set("MdAfterQuote", Classes.Contains("MdAfterQuote"));
            }
            return base.MeasureOverride(availableSize);
        }
        protected override void OnDetachedFromLogicalTree(global::Avalonia.LogicalTree.LogicalTreeAttachmentEventArgs e)
        {
            base.OnDetachedFromLogicalTree(e); ReleaseContent();
        }
        private void ReleaseContent()
        {
            if (_bindings is not null) { foreach (var binding in _bindings) binding.Dispose(); _bindings = null; }
            Child = null;
        }
        public void Dispose() { _disposed = true; ReleaseContent(); }
    }

    private List<IDisposable>? ExtractCurrentBlockDisposables(int startIndex)
    {
        var count = _currentBlockDisposables.Count - startIndex;
        if (count <= 0)
        {
            return null;
        }

        var blockDisposables = _currentBlockDisposables.GetRange(startIndex, count);
        _currentBlockDisposables.RemoveRange(startIndex, count);
        return blockDisposables;
    }

    private void DisposePendingBlockDisposables(int startIndex)
    {
        for (var i = _currentBlockDisposables.Count - 1; i >= startIndex; i--)
        {
            _currentBlockDisposables[i].Dispose();
            _currentBlockDisposables.RemoveAt(i);
        }
    }

    private void ReplaceRenderedBlocks(
        int replaceStartIndex,
        int replaceEndIndex,
        IReadOnlyList<RenderedBlock> newBlocks,
        MarkdownDocumentModel newModel)
    {
        if (_documentHost is null)
        {
            return;
        }

        var removeCount = replaceEndIndex - replaceStartIndex;
        
        var previousBlockCount = _renderedBlocks.Count;
        var revealNewBlocks = StreamingReveal
            && StreamingSource is not null
            && newModel.Source.StartsWith(_renderedMarkdown ?? string.Empty, StringComparison.Ordinal);
        for (var i = 0; i < removeCount; i++)
        {
            _renderedBlocks[replaceStartIndex].Cleanup();
            RemoveBlockControlAt(replaceStartIndex);
            _renderedBlocks.RemoveAt(replaceStartIndex);
        }

        for (var i = 0; i < newBlocks.Count; i++)
        {
            var renderedBlock = newBlocks[i];
            AddBlockControl(replaceStartIndex + i, renderedBlock.Control);
            _renderedBlocks.Insert(replaceStartIndex + i, renderedBlock);
            if (revealNewBlocks && replaceStartIndex + i >= previousBlockCount)
            {
                RevealBlock(renderedBlock.Control);
            }
        }

        for (var i = 0; i < _renderedBlocks.Count && i < newModel.Blocks.Count; i++)
        {
            _renderedBlocks[i] = _renderedBlocks[i].WithModel(newModel.Blocks[i]);
            ApplyBlockStyleContext(_renderedBlocks[i].Control, i, newModel);
        }

        
        RefreshSelectionBlocks(preserveSelection: true);
        InvalidateDocumentLayout();
        ReapplySearchIfActive();
    }

        private void RevealBlock(Control control)
    {
        var duration = StreamingRevealDuration;
        if (duration <= TimeSpan.Zero)
        {
            control.Opacity = 1;
            return;
        }

        
        control.Opacity = 1;
        var animation = new Animation
        {
            Duration = duration,
            Easing = new CubicEaseOut(),
            FillMode = FillMode.Backward,
            Children =
            {
                new KeyFrame
                {
                    Cue = new Cue(0d),
                    Setters = { new Setter(Visual.OpacityProperty, 0d) },
                },
                new KeyFrame
                {
                    Cue = new Cue(1d),
                    Setters = { new Setter(Visual.OpacityProperty, 1d) },
                },
            },
        };
        _ = animation.RunAsync(control);
        RevealedBlockCount++;
    }

    private void ReplaceRenderedBlocks(
        int replaceStartIndex,
        int replaceEndIndex,
        IReadOnlyList<RenderedBlock> newBlocks,
        int delta)
    {
        if (_documentHost is null)
        {
            return;
        }

        var removeCount = replaceEndIndex - replaceStartIndex;
        for (var i = 0; i < removeCount; i++)
        {
            _renderedBlocks[replaceStartIndex].Cleanup();
            RemoveBlockControlAt(replaceStartIndex);
            _renderedBlocks.RemoveAt(replaceStartIndex);
        }

        for (var i = 0; i < newBlocks.Count; i++)
        {
            var renderedBlock = newBlocks[i];
            AddBlockControl(replaceStartIndex + i, renderedBlock.Control);
            _renderedBlocks.Insert(replaceStartIndex + i, renderedBlock);
        }

        for (var i = replaceStartIndex + newBlocks.Count; i < _renderedBlocks.Count; i++)
        {
            _renderedBlocks[i] = _renderedBlocks[i].Shift(delta);
        }

        InvalidateDocumentLayout();
    }

    private void InvalidateDocumentLayout()
    {
        _documentHost?.InvalidateMeasure();
        _documentHost?.InvalidateArrange();
        _virtualizingHost?.InvalidateMeasure();
        _virtualizingHost?.InvalidateArrange();
        InvalidateMeasure();
        InvalidateArrange();
    }

    private RenderedBlock? FindRenderedBlockBySourceOffset(int sourceOffset)
    {
        if (_renderedBlocks.Count == 0)
        {
            return null;
        }

        foreach (var block in _renderedBlocks)
        {
            if (sourceOffset >= block.Start && sourceOffset <= block.End)
            {
                return block;
            }

            if (sourceOffset < block.Start)
            {
                return block;
            }
        }

        return _renderedBlocks[^1];
    }

    private static int GetSourceLineOffset(string text, int sourceLine)
    {
        if (sourceLine <= 1 || string.IsNullOrEmpty(text))
        {
            return 0;
        }

        var line = 1;
        for (var i = 0; i < text.Length; i++)
        {
            if (text[i] != '\n')
            {
                continue;
            }

            line++;
            if (line == sourceLine)
            {
                return Math.Min(i + 1, text.Length);
            }
        }

        return text.Length;
    }

    private int FindReplaceStartIndex(int oldChangeStart)
    {
        if (_renderedBlocks.Count == 0)
        {
            return -1;
        }

        for (var i = 0; i < _renderedBlocks.Count; i++)
        {
            var block = _renderedBlocks[i];
            if (oldChangeStart <= block.End)
            {
                return i > 0 && oldChangeStart <= block.Start ? i - 1 : i;
            }
        }

        return _renderedBlocks.Count - 1;
    }

    private int FindReplaceEndIndex(TextChange change, int replaceStartIndex)
    {
        var boundary = Math.Max(change.OldEnd, change.OldStart);
        var endIndex = replaceStartIndex;
        while (endIndex < _renderedBlocks.Count && _renderedBlocks[endIndex].Start < boundary)
        {
            endIndex++;
        }

        if (endIndex == replaceStartIndex)
        {
            endIndex++;
        }

        if (change.OldStart == change.OldEnd
            && endIndex < _renderedBlocks.Count
            && _renderedBlocks[endIndex].Start == change.OldStart)
        {
            endIndex++;
        }

        return Math.Min(endIndex, _renderedBlocks.Count);
    }

    private static TextRange GetBlockRange(Block block, int sourceOffset, int markdownLength)
    {
        var start = block.Span.Start >= 0 ? block.Span.Start : 0;
        var end = block.Span.End >= start ? block.Span.End + 1 : markdownLength;

        start = Math.Clamp(start, 0, markdownLength);
        end = Math.Clamp(end, start, markdownLength);

        return new TextRange(sourceOffset + start, sourceOffset + end);
    }

    private static TextChange CalculateTextChange(string oldText, string newText)
    {
        var prefixLength = 0;
        var minLength = Math.Min(oldText.Length, newText.Length);
        while (prefixLength < minLength && oldText[prefixLength] == newText[prefixLength])
        {
            prefixLength++;
        }

        var suffixLength = 0;
        while (suffixLength < oldText.Length - prefixLength
               && suffixLength < newText.Length - prefixLength
               && oldText[oldText.Length - suffixLength - 1] == newText[newText.Length - suffixLength - 1])
        {
            suffixLength++;
        }

        return new TextChange(
            prefixLength,
            oldText.Length - suffixLength,
            prefixLength,
            newText.Length - suffixLength,
            newText.Length - oldText.Length);
    }

    private static bool ShouldFullRender(TextChange change, int oldLength, int newLength)
    {
        var preservedLength = change.OldStart + oldLength - change.OldEnd;
        if (oldLength > 0 && preservedLength < oldLength / 2)
        {
            return true;
        }

        var newChangedLength = change.NewEnd - change.NewStart;
        return newLength > 4096 && newChangedLength > Math.Max(4096, newLength * 9 / 10);
    }

    private static int MapOldStartOffsetToNew(int oldOffset, TextChange change)
    {
        if (oldOffset <= change.OldStart)
        {
            return oldOffset;
        }

        if (oldOffset >= change.OldEnd)
        {
            return oldOffset + change.Delta;
        }

        return change.NewStart;
    }

    private static int MapOldEndOffsetToNew(int oldOffset, TextChange change)
    {
        if (oldOffset < change.OldStart)
        {
            return oldOffset;
        }

        if (oldOffset >= change.OldEnd)
        {
            return oldOffset + change.Delta;
        }

        return change.NewEnd;
    }

    private Control? ConvertBlock(Block block, string? sourceMarkdown = null)
    {
        
        if (_blockPipeline.Render(block, sourceMarkdown, this) is { } pipelineBlock)
        {
            return pipelineBlock;
        }

        if (block is LinkReferenceDefinitionGroup or LinkReferenceDefinition)
        {
            return null;
        }

        return block switch
        {
            LinkReferenceDefinitionGroup => null,
            LinkReferenceDefinition => null,
            _ => CreateUnknownBlock(block, sourceMarkdown)
        };
    }

        private bool ResolveCodeBlockIsDark()
    {
        if (GetValue(CodeBackgroundBrushProperty) is ISolidColorBrush solid
            && solid.Color.A > 0)
        {
            return GetPerceivedLuminance(ResolveVisibleCodeBackground(solid)) < 0.5;
        }

        
        
        if (TryGetResource(MarkdownStyleKeys.CodeBackgroundBrushResource, ActualThemeVariant, out var resource)
            && resource is ISolidColorBrush themeBrush)
        {
            return GetPerceivedLuminance(ResolveVisibleCodeBackground(themeBrush)) < 0.5;
        }

        return true;
    }

        private Color ResolveVisibleCodeBackground(ISolidColorBrush codeBrush)
    {
        static Color Over(Color foreground, Color background, double opacity = 1)
        {
            var alpha = foreground.A / 255d * opacity;
            var backAlpha = background.A / 255d * (1 - alpha);
            var total = alpha + backAlpha;
            if (total <= 0) return Colors.Transparent;
            byte Channel(byte first, byte second) => (byte)Math.Round((first * alpha + second * backAlpha) / total);
            return Color.FromArgb((byte)Math.Round(total * 255), Channel(foreground.R, background.R),
                Channel(foreground.G, background.G), Channel(foreground.B, background.B));
        }

        var background = Colors.Transparent;
        foreach (var ancestor in this.GetVisualAncestors().Prepend(this))
        {
            var brush = ancestor switch
            {
                Border border => border.Background,
                Panel panel => panel.Background,
                TemplatedControl control => control.Background,
                _ => null
            };
            if (brush is ISolidColorBrush solid)
                background = Over(background, Over(solid.Color, Colors.Transparent, solid.Opacity));
            if (background.A == 255) break;
        }
        
        var variant = ActualThemeVariant;
        while (variant?.InheritVariant is { } inherited) variant = inherited;
        var canvas = variant == ThemeVariant.Dark ? Colors.Black : Colors.White;
        background = Over(background, canvas);
        return Over(codeBrush.Color, background, codeBrush.Opacity);
    }

    private static double GetPerceivedLuminance(Color color)
    {
        return (0.299 * color.R + 0.587 * color.G + 0.114 * color.B) / 255.0;
    }

    private SelectableTextBlock CreateFallbackText(string text, string className)
    {
        var textBlock = CreateSelectableText(className);
        textBlock.Text = text;
        BindTheme(textBlock, SelectableTextBlock.ForegroundProperty, MutedTextBrushProperty);
        BindTheme(textBlock, SelectableTextBlock.FontFamilyProperty, ContentFontFamilyProperty);
        BindTheme(textBlock, SelectableTextBlock.FontSizeProperty, ParagraphFontSizeProperty);
        BindTheme(textBlock, SelectableTextBlock.LineHeightProperty, ParagraphLineHeightProperty);
        return textBlock;
    }

    private Control? CreateUnknownBlock(Block block, string? sourceMarkdown)
    {
        var text = block.ToString() ?? string.Empty;
        if (MarkdownPlainTextExtractor.IsTypeNameFallback(text, block.GetType()))
        {
            
            if (sourceMarkdown is null || block.Span.Start < 0 || block.Span.End < block.Span.Start
                || block.Span.End >= sourceMarkdown.Length)
            {
                return null;
            }

            text = sourceMarkdown[block.Span.Start..(block.Span.End + 1)];
        }

        return CreateFallbackText(text, MarkdownStyleKeys.UnknownBlock);
    }

    private static SelectableTextBlock? FindSelectableTextBlock(Visual? source)
    {
        for (var current = source; current is not null; current = current.GetVisualParent())
        {
            if (current is SelectableTextBlock textBlock)
            {
                return textBlock;
            }
        }

        return null;
    }

    private SelectableTextBlock CreateSelectableText(params string[] classes)
    {
        var textBlock = new MarkdownSelectableTextBlock
        {
            Inlines = new InlineCollection(),
            TextWrapping = TextWrapping.Wrap,
            
            ContextFlyout = null
        };
        TextOptions.SetBaselinePixelAlignment(textBlock, BaselinePixelAlignment.Aligned);
        AddMarkdownClass(textBlock, classes);
        if (IsDefaultContextMenuEnabled)
            textBlock.ContextMenu = CreateSelectableTextContextMenu(textBlock);
        return textBlock;
    }

    private void UpdateDefaultContextMenu()
    {
        
        if (ContextMenu is not null && !ReferenceEquals(ContextMenu, _defaultContextMenu)) return;
        _defaultContextMenu?.Close();
        _defaultContextMenu = IsDefaultContextMenuEnabled ? CreateViewerContextMenu() : null;
        ContextMenu = _defaultContextMenu;
    }

    private ContextMenu CreateViewerContextMenu()
    {
        
        
        
        if (_viewerCopyMenuItem is null)
        {
            _viewerCopyMenuItem = new MenuItem();
            _viewerCopyMenuItem.Click += async (_, _) =>
            {
                if (HasSelection)
                {
                    await CopySelectionAsync();
                }
                else if (this.GetVisualDescendants().OfType<SelectableTextBlock>()
                    .FirstOrDefault(block => block.SelectedText.Length > 0) is { } native)
                {
                    if (TopLevel.GetTopLevel(this)?.Clipboard is { } clipboard)
                    {
                        await clipboard.SetTextAsync(native.SelectedText);
                    }
                }
            };
        }
        _viewerCopyMenuItem.Header = MarkdownLocalization.GetResource(MarkdownL.CopySelectedText);
        return new ContextMenu { ItemsSource = new[] { _viewerCopyMenuItem } };
    }

    private ContextMenu CreateSelectableTextContextMenu(SelectableTextBlock textBlock)
    {
        var copySelectionItem = new MenuItem
        {
            Header = MarkdownLocalization.GetResource(MarkdownL.CopySelectedText)
        };
        copySelectionItem.Click += async (_, _) =>
        {
            if (HasSelection)
            {
                await CopySelectionAsync();
            }
            else
            {
                textBlock.Copy();
            }
        };

        
        
        return new ContextMenu { ItemsSource = new[] { copySelectionItem } };
    }

    private void AddMarkdownClass(Control control, params string[] classes)
    {
        foreach (var className in classes.Where(name => !string.IsNullOrWhiteSpace(name)))
        {
            control.Classes.Add(className);
        }
    }

    private static bool TryGetSingleTextLink(ContainerInline? container, out string? url)
    {
        url = null;
        if (container?.FirstChild is LinkInline { IsImage: false } link
            && link.NextSibling is null
            && !string.IsNullOrWhiteSpace(link.Url))
        {
            url = link.Url;
            return true;
        }

        return false;
    }

    private IDisposable BindTheme<T>(
        AvaloniaObject target,
        AvaloniaProperty<T> targetProperty,
        StyledProperty<T> sourceProperty,
        BindingPriority priority = BindingPriority.LocalValue)
    {
        var disposable = target.Bind(targetProperty, this.GetObservable(sourceProperty), priority);
        _currentBlockDisposables.Add(disposable);
        return disposable;
    }

    IDisposable Rendering.IMarkdownRenderContext.BindTheme<T>(
        AvaloniaObject target,
        AvaloniaProperty<T> targetProperty,
        StyledProperty<T> sourceProperty) => BindTheme(target, targetProperty, sourceProperty);

    IDisposable Rendering.IMarkdownRenderContext.BindTheme<T>(AvaloniaObject target,
        AvaloniaProperty<T> targetProperty, StyledProperty<T> sourceProperty, BindingPriority priority) =>
        BindTheme(target, targetProperty, sourceProperty, priority);

    SelectableTextBlock Rendering.IMarkdownRenderContext.CreateSelectableText(params string[] classes) =>
        CreateSelectableText(classes);

    void Rendering.IMarkdownRenderContext.AddMarkdownClass(Control control, params string[] classes) =>
        AddMarkdownClass(control, classes);

    IBrush? Rendering.IMarkdownRenderContext.TocForegroundBrush => TocForegroundBrush;

    bool Rendering.IMarkdownRenderContext.ShowTocNumbers => ShowTocNumbers;

    Rendering.MarkdownMathViewFactory? Rendering.IMarkdownRenderContext.MathViewFactory => s_mathViewFactory;

    Rendering.MarkdownImageControlFactory? Rendering.IMarkdownRenderContext.ImageControlFactory => s_imageControlFactory;

    Control? Rendering.IMarkdownRenderContext.CreateImageControl(string source, string altText) =>
        s_imageControlFactory?.Invoke(this, source, altText);

    Control Rendering.IMarkdownRenderContext.DecorateTable(Border table, Rendering.MarkdownTableData data) =>
        (TableToolsFactory ?? s_tableToolsFactory)?.Invoke(this, data) is { } tools
            ? new MarkdownTableBlock(table, tools, data) : table;

    Control? Rendering.IMarkdownRenderContext.CreateMathView(string latex, double fontSize, Rendering.MarkdownMathLineStyle lineStyle) =>
        s_mathViewFactory?.Invoke(this, latex, fontSize, lineStyle);

    Control Rendering.IMarkdownRenderContext.CreateFallbackText(string text, string className) =>
        CreateFallbackText(text, className);

    Rendering.MarkdownCodeHighlighter? Rendering.IMarkdownRenderContext.CodeHighlighter => CodeHighlighter ?? s_codeHighlighter;

    bool Rendering.IMarkdownRenderContext.CodeBlockIsDark => ResolveCodeBlockIsDark();

    FontFamily Rendering.IMarkdownRenderContext.CodeFontFamily => CodeFontFamily;

    double Rendering.IMarkdownRenderContext.CodeBlockFontSize => CodeBlockFontSize;

    double Rendering.IMarkdownRenderContext.CodeBlockLineHeight => CodeBlockLineHeight;

    bool Rendering.IMarkdownRenderContext.HasSelection => HasSelection;

    void Rendering.IMarkdownRenderContext.CopyCodeToClipboard(string code)
    {
        CopyClick?.Invoke(this, EventArgs.Empty);
        if (TopLevel.GetTopLevel(this)?.Clipboard is { } clipboard)
        {
            _ = clipboard.SetTextAsync(code);
        }
    }

    Task Rendering.IMarkdownRenderContext.CopySelectionAsync() => CopySelectionAsync();

    void Rendering.IMarkdownRenderContext.RaiseCodeBlockToolRender(StackPanel header, StackPanel content, CodeBlock codeBlock) =>
        CodeBlockToolRender?.Invoke(this, new CodeBlockToolRenderEventArgs(header, content, codeBlock));

    Control? Rendering.IMarkdownRenderContext.ConvertBlock(Block block, string? sourceMarkdown) =>
        ConvertBlock(block, sourceMarkdown);

    Control Rendering.IMarkdownRenderContext.CreateParagraph(ParagraphBlock paragraph, bool stripTaskPrefix, Thickness? marginOverride) =>
        ParagraphRenderer.CreateParagraph(paragraph, stripTaskPrefix, marginOverride, this);

    Rendering.MarkdownTextSegmentView Rendering.IMarkdownRenderContext.CreateTextSegment(params string[] classes)
    {
        var segment = new Rendering.MarkdownTextSegmentView();
        AddMarkdownClass(segment, classes);
        TextOptions.SetBaselinePixelAlignment(segment, BaselinePixelAlignment.Aligned);
        return segment;
    }

    private System.Collections.Generic.IEnumerable<global::Avalonia.Controls.Documents.Inline> ConvertInlines(
        Markdig.Syntax.Inlines.ContainerInline? container,
        bool stripTaskPrefix = false) => InlineRenderer.ConvertInlines(container, stripTaskPrefix);

    System.Collections.Generic.IEnumerable<global::Avalonia.Controls.Documents.Inline> Rendering.IMarkdownRenderContext.ConvertInlines(
        Markdig.Syntax.Inlines.ContainerInline? container,
        bool stripTaskPrefix) => ConvertInlines(container, stripTaskPrefix);

    void Rendering.IMarkdownRenderContext.AttachLinkInteraction(
        SelectableTextBlock textBlock,
        Markdig.Syntax.Inlines.ContainerInline? container,
        bool stripTaskPrefix) =>
        MarkdownLinkInteraction.AttachLinkInteraction(textBlock, MarkdownLinkInteraction.ExtractLinkSpans(container, stripTaskPrefix), this);

        public event EventHandler<MarkdownLinkClickEventArgs>? LinkClicked;

    void Rendering.IMarkdownRenderContext.RaiseLinkClicked(MarkdownLinkClickEventArgs args) =>
        LinkClicked?.Invoke(this, args);

        public event EventHandler<MarkdownLinkContextEventArgs>? LinkContextRequested;

    void Rendering.IMarkdownRenderContext.RaiseLinkContextRequested(MarkdownLinkContextEventArgs args) =>
        LinkContextRequested?.Invoke(this, args);

        public event EventHandler<int>? TocEntryClicked;

    void Rendering.IMarkdownRenderContext.RaiseTocEntryClicked(int line) =>
        TocEntryClicked?.Invoke(this, line);

    
    
    
    private readonly MarkdownBlockStateStore _blockStates = new();

        public bool IsCodeBlockFolded(int blockKey) =>
        EnableCodeBlockFolding
        && _blockStates.TryGet(blockKey, MarkdownBlockStateStore.CodeBlockFolded, out bool folded)
        && folded;

        public void SetCodeBlockFolded(int blockKey, bool folded)
    {
        _blockStates.Set(blockKey, MarkdownBlockStateStore.CodeBlockFolded, folded);

        var index = _renderedBlocks.FindIndex(
            rendered => rendered.Start == blockKey && rendered.Kind == MarkdownBlockKind.Code);
        if (index < 0 || _documentHost is null || _renderedModel.Blocks.Count <= index)
        {
            return;
        }

        var renderedNew = CreateRenderedBlocks(
            [_renderedModel.Blocks[index]], Markdown ?? string.Empty, _renderedModel.Blocks.Count);
        if (renderedNew.Count > 0)
        {
            ReplaceRenderedBlocks(index, index + 1, renderedNew, _renderedModel);
        }
    }

    bool Rendering.IMarkdownRenderContext.IsCodeBlockFolded(int blockKey) => IsCodeBlockFolded(blockKey);

    void Rendering.IMarkdownRenderContext.SetCodeBlockFolded(int blockKey, bool folded) =>
        SetCodeBlockFolded(blockKey, folded);

    bool Rendering.IMarkdownRenderContext.EnableCodeBlockFolding => EnableCodeBlockFolding;

        public bool IsCodeBlockWrapped(int blockKey) =>
        _blockStates.TryGet(blockKey, MarkdownBlockStateStore.CodeBlockWrapped, out bool wrapped)
            ? wrapped
            : CodeBlockWrap;

    void Rendering.IMarkdownRenderContext.PersistCodeBlockWrap(int blockKey, bool wrapped) =>
        _blockStates.Set(blockKey, MarkdownBlockStateStore.CodeBlockWrapped, wrapped);

    void Rendering.IMarkdownRenderContext.PersistCodeBlockFolded(int blockKey, bool folded) =>
        _blockStates.Set(blockKey, MarkdownBlockStateStore.CodeBlockFolded, folded);

    async Task Rendering.IMarkdownRenderContext.SaveCodeBlockAsync(string code, string? language, string? path)
    {
        var args = new CodeBlockSaveEventArgs(
            code, language, path, Rendering.MarkdownCodeFileNames.Suggest(language, path));
        CodeBlockSaveRequested?.Invoke(this, args);
        if (args.Handled)
        {
            return;
        }

        if (TopLevel.GetTopLevel(this)?.StorageProvider is not { CanSave: true } storage)
        {
            return;
        }

        var file = await storage.SaveFilePickerAsync(new FilePickerSaveOptions
        {
            SuggestedFileName = args.SuggestedFileName
        });
        if (file is null)
        {
            return;
        }

        await using var stream = await file.OpenWriteAsync();
        await using var writer = new StreamWriter(stream, new UTF8Encoding(false));
        await writer.WriteAsync(args.Code);
    }

    
    
        public void ApplySnapshot(string? text)
    {
        text ??= string.Empty;
        if (!string.Equals(text, _renderedMarkdown, StringComparison.Ordinal))
        {
            var edit = Streaming.MarkdownSnapshotEdit.Compare(_renderedMarkdown, text);
            if (!edit.IsIdentity)
            {
                
                
                var newModel = MarkdownParser.Parse(text, _documentPipeline);
                RemapBlockStates(_renderedModel, newModel, edit);
                
                _preserveBlockStatesOnNextFullRender = true;
            }
        }

        Markdown = text;
    }

        private bool _preserveBlockStatesOnNextFullRender;

        private void RemapBlockStates(
        MarkdownDocumentModel oldModel,
        MarkdownDocumentModel newModel,
        Streaming.MarkdownSnapshotEdit edit)
    {
        if (_blockStates.Count == 0)
        {
            return;
        }

        
        var blockMap = AlignBlocksByHash(oldModel.Blocks, newModel.Blocks);

        _blockStates.Remap(oldOffset =>
            
            blockMap.TryGetValue(oldOffset, out var sameBlock) ? sameBlock
            : blockMap.Count == 0 && edit.MapOffset(oldOffset) is { } shifted ? shifted
            : null);
    }

        private static Dictionary<int, int> AlignBlocksByHash(
        IReadOnlyList<MarkdownDocumentBlock> oldBlocks,
        IReadOnlyList<MarkdownDocumentBlock> newBlocks)
    {
        var map = new Dictionary<int, int>();
        if (oldBlocks.Count == 0 || newBlocks.Count == 0)
        {
            return map;
        }

        var width = newBlocks.Count + 1;
        if ((long)(oldBlocks.Count + 1) * width > 400_000)
        {
            return map;
        }

        var table = new int[(oldBlocks.Count + 1) * width];
        for (var i = oldBlocks.Count - 1; i >= 0; i--)
        {
            for (var j = newBlocks.Count - 1; j >= 0; j--)
            {
                table[i * width + j] = oldBlocks[i].ContentHash == newBlocks[j].ContentHash
                    ? table[(i + 1) * width + j + 1] + 1
                    : Math.Max(table[(i + 1) * width + j], table[i * width + j + 1]);
            }
        }

        var x = 0;
        var y = 0;
        while (x < oldBlocks.Count && y < newBlocks.Count)
        {
            if (oldBlocks[x].ContentHash == newBlocks[y].ContentHash)
            {
                map[oldBlocks[x].SourceSpan.Start] = newBlocks[y].SourceSpan.Start;
                x++;
                y++;
            }
            else if (table[(x + 1) * width + y] >= table[x * width + y + 1])
            {
                x++;
            }
            else
            {
                y++;
            }
        }

        return map;
    }

    
    private int _currentBlockOrigin;

    int Rendering.IMarkdownRenderContext.CurrentBlockOrigin => _currentBlockOrigin;

    Rendering.MarkdownCodeHighlightSession? Rendering.IMarkdownRenderContext.GetCodeHighlightSession(int blockKey) =>
        _blockStates.GetOrAdd(blockKey, MarkdownBlockStateStore.CodeBlockHighlight,
            static () => new Rendering.MarkdownCodeHighlightSession());

    string? Rendering.IMarkdownRenderContext.MarkdownText => Markdown;

    string? Rendering.IMarkdownRenderContext.ImageBasePath => ImageBasePath;

    Func<string, string?>? Rendering.IMarkdownRenderContext.ImageSourceResolver => ImageSourceResolver;

    private sealed record RenderedBlock(
        int Start,
        int End,
        int PlainTextStart,
        int PlainTextEnd,
        string PlainText,
        MarkdownBlockKind Kind,
        MarkdownDependencyFlags DependencyFlags,
        ulong ContentHash,
        Control Control,
        List<IDisposable>? Bindings,
        bool HasRemoteImage,
        int TaskMarkerOffset,
        bool IsHeavy)
    {
        public static RenderedBlock FromModel(
            MarkdownDocumentBlock modelBlock,
            Control control,
            List<IDisposable>? bindings,
            bool hasRemoteImage = false,
            int taskMarkerOffset = -1)
        {
            return new RenderedBlock(
                modelBlock.SourceSpan.Start,
                modelBlock.SourceSpan.End,
                modelBlock.PlainTextSpan.Start,
                modelBlock.PlainTextSpan.End,
                modelBlock.PlainText,
                modelBlock.Kind,
                modelBlock.DependencyFlags,
                modelBlock.ContentHash,
                control,
                bindings,
                hasRemoteImage,
                taskMarkerOffset,
                modelBlock.IsHeavy);
        }

        public void Cleanup()
        {
            if (Control is DeferredMarkdownBlock deferred) deferred.Dispose();
            if (Bindings is not null)
            {
                foreach (var d in Bindings)
                {
                    d.Dispose();
                }
                Bindings.Clear();
            }
        }

        public RenderedBlock WithModel(MarkdownDocumentBlock modelBlock)
        {
            return this with
            {
                Start = modelBlock.SourceSpan.Start,
                End = modelBlock.SourceSpan.End,
                PlainTextStart = modelBlock.PlainTextSpan.Start,
                PlainTextEnd = modelBlock.PlainTextSpan.End,
                PlainText = modelBlock.PlainText,
                Kind = modelBlock.Kind,
                DependencyFlags = modelBlock.DependencyFlags,
                ContentHash = modelBlock.ContentHash,
                IsHeavy = modelBlock.IsHeavy
            };
        }

        public RenderedBlock Shift(int delta)
        {
            return this with
            {
                Start = Start + delta,
                End = End + delta
            };
        }
    }

    private readonly record struct TextRange(int Start, int End);

    private readonly record struct TextChange(int OldStart, int OldEnd, int NewStart, int NewEnd, int Delta);

        private void AddBlockControl(Control control)
    {
        if (_virtualizingHost is { } host)
        {
            host.AddItem(control);
            return;
        }

        _documentHost?.Children.Add(control);
    }

    private void AddBlockControl(int index, Control control)
    {
        if (_virtualizingHost is { } host)
        {
            host.InsertItem(index, control);
            return;
        }

        _documentHost?.Children.Insert(index, control);
    }

    private void RemoveBlockControlAt(int index)
    {
        if (_virtualizingHost is { } host)
        {
            host.RemoveAt(index);
            return;
        }

        _documentHost?.Children.RemoveAt(index);
    }

        private static bool IsAlwaysRealized(MarkdownDocumentBlock block) => block.IsHeavy;

    private void ReplaceBlockControl(int index, Control control)
    {
        RemoveBlockControlAt(index);
        AddBlockControl(index, control);
    }

    private void ClearBlockControls()
    {
        if (_virtualizingHost is { } host)
        {
            host.ClearItems();
            return;
        }

        _documentHost?.Children.Clear();
    }
}

