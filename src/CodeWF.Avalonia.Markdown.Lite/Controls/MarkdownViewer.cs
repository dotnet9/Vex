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
    /// <summary>
    /// 尽量复用已渲染块，只替换文本变化影响到的区段。
    /// </summary>
    Incremental,

    /// <summary>
    /// 丢弃现有渲染块并从 Markdown 文本完整重建文档。
    /// </summary>
    Full
}

/// <summary>
/// 将 Markdown 文本渲染为 Avalonia 控件树的只读预览控件。
/// </summary>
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

    /// <summary>是否提供内置复制菜单（「复制选中文本」单项）；默认关闭——
    /// 此前默认菜单含「复制渲染文本」（一键把整篇渲染文本压进剪贴板并覆盖原内容），
    /// 误触代价过高已退役；Ctrl+C 级联（跨块选区 → 块内原生选择）承担复制主路径，
    /// <see cref="CopyRenderedTextAsync"/> 保留为公开 API 供纯渲染消费者显式调用。</summary>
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

    // 换文档的分帧建块：首屏同步建前 ChunkedBuildSyncBlocks 块保首屏，其余按 Background
    // 优先级分帧续建（Avalonia 布局随子项追加自然增长），滚动逼近未建区时在滚动事件里
    // 同步插队补一块。世代号作废挂起的续建帧；同文档重渲染（主题/字号/缩放）不走分帧。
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

    /// <summary>
    /// 图片源解析回调：对 http(s) 图片源在远程获取前调用，返回本地文件路径即
    /// 离线加载（CDN URL 反查本地文件），返回 null 按原样远程获取。
    /// </summary>
    public static readonly StyledProperty<Func<string, string?>?> ImageSourceResolverProperty =
        AvaloniaProperty.Register<MarkdownViewer, Func<string, string?>?>(nameof(ImageSourceResolver));

    /// <summary>
    /// 流式文档源：设置后 Viewer 持续应用其快照（追加型输入只解析增量），
    /// 适合 AI 输出、文件下载等逐片到达的场景；此后对 <see cref="Markdown"/>
    /// 赋值会解除流式绑定并回退到整串渲染。
    /// </summary>
    public static readonly StyledProperty<Streaming.MarkdownStreamingDocument?> StreamingSourceProperty =
        AvaloniaProperty.Register<MarkdownViewer, Streaming.MarkdownStreamingDocument?>(nameof(StreamingSource));

    /// <summary>
    /// 启用代码块折叠：可折叠长代码块在头部显示折叠按钮，状态按块键保留
    /// （重新渲染、虚拟化回收、明暗主题切换后不丢失，更换文档时重置）。
    /// </summary>
    public static readonly StyledProperty<bool> EnableCodeBlockFoldingProperty =
        AvaloniaProperty.Register<MarkdownViewer, bool>(nameof(EnableCodeBlockFolding), true);

    /// <summary>
    /// 文档宿主的块虚拟化开关；默认开启——大文档是本控件的常态场景，整篇物化在
    /// 巨文档上是「打开/切换卡死」级体验（同步建块数秒且不可中断）。块数低于
    /// <see cref="VirtualizationThreshold"/> 时自动按普通面板渲染，小文档不付额外开销。
    /// </summary>
    public static readonly StyledProperty<bool> EnableVirtualizationProperty =
        AvaloniaProperty.Register<MarkdownViewer, bool>(nameof(EnableVirtualization), true);

    /// <summary>
    /// 启用虚拟化的最小块数量；低于该值时按普通面板渲染，避免小文档付出额外开销。
    /// </summary>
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

    /// <summary>
    /// [TOC] 条目前景色：语义 = 文档导航链接（Typora 同款蓝色链接观感）。默认跟随
    /// <see cref="AccentBrush"/>；宿主可显式设置应用级链接色（如 VexAccentBrush）
    /// 以与正文行内链接区分。配置 UI 的应用主题切换需同时刷新此值。
    /// </summary>
    public static readonly StyledProperty<IBrush?> TocForegroundBrushProperty =
        AvaloniaProperty.Register<MarkdownViewer, IBrush?>(nameof(TocForegroundBrush));

    /// <summary>[TOC] 条目是否带层级章节序号（与大纲面板序号同源同偏好）。</summary>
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

    /// <summary>
    /// 重块（代码块、表格、图片、公式、Mermaid 图表）滚动离屏后的保留预算（设备无关像素高度）。
    /// 面板按「从大到小」保留离屏重块的控件，避免滚动时反复重建（重新高亮、重新解码、重新光栅化）。
    /// 0 表示不保留。
    /// </summary>
    public static readonly StyledProperty<double> HeavyBlockKeepAliveBudgetProperty =
        AvaloniaProperty.Register<MarkdownViewer, double>(nameof(HeavyBlockKeepAliveBudget), 3000d);

    /// <summary>
    /// 重块「尺寸未定」时的额外保留数量：按滚动方向优先保住接下来要滚回来的那一侧。
    /// 变高块在离屏状态下若被解体，尺寸会退回估算值，回来时会造成视口跳动，
    /// 因此这里额外给未测量过的重块留出配额。
    /// </summary>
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

    /// <summary>是否显示代码块顶部的语言与工具栏；专注阅读和即时编辑可关闭。</summary>
    public static readonly StyledProperty<bool> ShowCodeBlockHeaderProperty =
        AvaloniaProperty.Register<MarkdownViewer, bool>(nameof(ShowCodeBlockHeader), true);

    /// <summary>
    /// 是否启用图表/媒体的原位源码编辑总开关：Mermaid 图表（含徽标入口）与独立成段图片的
    /// 「图上方源码框」交互都受它控制；写作/即时编辑预览默认开启，纯阅读视图可关闭——
    /// 纯阅读下点击图表/图片弹出放大查看对话框（纯查看，与 Typora 一致），不再出现源码输入。
    /// </summary>
    public static readonly StyledProperty<bool> IsDiagramEditingEnabledProperty =
        AvaloniaProperty.Register<MarkdownViewer, bool>(nameof(IsDiagramEditingEnabled), true);

    /// <summary>
    /// 阅读态媒体放大总开关：纯阅读（IsDiagramEditingEnabled=false）下点击块级图片或
    /// Mermaid 图表弹出放大查看对话框。嵌入预览（即时编辑块内预览等）需要保持纯渲染、
    /// 让点击继续走宿主的块编辑流程时可关闭本属性。
    /// </summary>
    public static readonly StyledProperty<bool> IsMediaZoomEnabledProperty =
        AvaloniaProperty.Register<MarkdownViewer, bool>(nameof(IsMediaZoomEnabled), true);

    /// <summary>
    /// 流式渐显：流式源 append-only 增长时，新出现的块以淡入入场（旧块不动、不改透明度）。
    /// 与 <see cref="MarkdownStreamPacer"/> 的显示时刻登记配合——节奏器决定「何时出现」，本属性决定「怎么出现」。
    /// </summary>
    public static readonly StyledProperty<bool> StreamingRevealProperty =
        AvaloniaProperty.Register<MarkdownViewer, bool>(nameof(StreamingReveal));

    /// <summary>流式渐显时长（默认 160ms，逼近 Motion 的 Fast 档）。</summary>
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

    /// <summary>
    /// Markdown 原文；控件只暴露这一处文本输入入口。与 <see cref="StreamingSource"/>
    /// 互斥：后设置的生效，赋值本属性会解除流式绑定。
    /// </summary>
    public string? Markdown
    {
        get => GetValue(MarkdownProperty);
        set => SetValue(MarkdownProperty, value);
    }

    /// <summary>流式文档源；语义见 <see cref="StreamingSourceProperty"/>。</summary>
    public Streaming.MarkdownStreamingDocument? StreamingSource
    {
        get => GetValue(StreamingSourceProperty);
        set => SetValue(StreamingSourceProperty, value);
    }

    /// <summary>流式渐显开关；语义见 <see cref="StreamingRevealProperty"/>。</summary>
    public bool StreamingReveal
    {
        get => GetValue(StreamingRevealProperty);
        set => SetValue(StreamingRevealProperty, value);
    }

    /// <summary>流式渐显时长。</summary>
    public TimeSpan StreamingRevealDuration
    {
        get => GetValue(StreamingRevealDurationProperty);
        set => SetValue(StreamingRevealDurationProperty, value);
    }

    /// <summary>本实例累计触发渐显的块数（测试与宿主诊断用）。</summary>
    public int RevealedBlockCount { get; private set; }

    /// <summary>
    /// 单个 MarkdownViewer 的排版主题 Key；未设置或设置为空时使用全局 MarkdownThemes 资源，默认行为为 Basic。
    /// </summary>
    public string? TypographyTheme
    {
        get => GetValue(TypographyThemeProperty) ?? DefaultTypographyTheme;
        set => SetValue(TypographyThemeProperty, value);
    }

    /// <summary>
    /// 单个 MarkdownViewer 的排版尺寸 Key；未设置或设置为空时使用全局 MarkdownThemes 资源，默认行为为 Normal。
    /// </summary>
    public string? TypographySize
    {
        get => GetValue(TypographySizeProperty) ?? DefaultTypographySize;
        set => SetValue(TypographySizeProperty, value);
    }

    /// <summary>
    /// Base file or directory path used to resolve relative Markdown image URLs.
    /// </summary>
    public string? ImageBasePath
    {
        get => GetValue(ImageBasePathProperty);
        set => SetValue(ImageBasePathProperty, value);
    }

    /// <summary>图片源解析回调（http(s) 源反查本地文件离线显示），经渲染上下文传给图片能力包。</summary>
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

    /// <summary>Mermaid 图表点击展开源码编辑开关；语义见 <see cref="IsDiagramEditingEnabledProperty"/>。</summary>
    public bool IsDiagramEditingEnabled
    {
        get => GetValue(IsDiagramEditingEnabledProperty);
        set => SetValue(IsDiagramEditingEnabledProperty, value);
    }

    /// <summary>纯阅读点击块级图片/Mermaid 弹放大查看对话框的开关；语义见 <see cref="IsMediaZoomEnabledProperty"/>。</summary>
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

    /// <summary>
    /// 在代码块工具栏创建完成后触发，调用方可追加自定义按钮。
    /// </summary>
    public event EventHandler<CodeBlockToolRenderEventArgs>? CodeBlockToolRender;

    /// <summary>
    /// 代码块下载请求：未置 <see cref="CodeBlockSaveEventArgs.Handled" /> 时由 Viewer
    /// 弹出系统保存对话框写入代码。
    /// </summary>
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
            // 整串赋值优先：解除流式绑定，回退编辑驱动渲染。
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
        // [TOC] 序号开关翻动：属性到位即定向重建 TOC 块（不依赖宿主通知链——
        // 偏好开关写 ShellOutlineViewModel/settingsStore，EditorPreferences 实例收不到通知）。
        ShowTocNumbersProperty.Changed.AddClassHandler<MarkdownViewer>((viewer, _) => viewer.RerenderTocBlocks());
        VirtualizationThresholdProperty.Changed.AddClassHandler<MarkdownViewer>((viewer, _) => viewer.QueueRenderDocument(MarkdownRenderMode.Full));
        // 高亮 token 的颜色在生成时固定；代码背景资源变更也需重建，
        // 防止主题切换后仍保留与新底色相反的 token 配色。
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

    /// <summary>
    /// 注册全局图片控件工厂（CodeWF.Avalonia.Markdown.Images 包注册）；
    /// 未注册时图片由 Core 降级为替代文本渲染。
    /// </summary>
    public static void RegisterImageControlFactory(Rendering.MarkdownImageControlFactory? factory) =>
        s_imageControlFactory = factory;

    /// <summary>注册显式刷新远程图片时清除内存与磁盘缓存的能力包回调。</summary>
    public static void RegisterImageCacheInvalidator(Action? invalidator) =>
        s_imageCacheInvalidator = invalidator;

    private static Rendering.MarkdownTableToolsFactory? s_tableToolsFactory;

    /// <summary>注册应用级表格工具；在创建 Viewer 前设置，返回 null 使用默认表格。</summary>
    public static void RegisterTableToolsFactory(Rendering.MarkdownTableToolsFactory? factory) =>
        s_tableToolsFactory = factory;

    /// <summary>覆盖此 Viewer 的表格工具工厂；在设置文档前赋值。</summary>
    public Rendering.MarkdownTableToolsFactory? TableToolsFactory { get; set; }

    /// <summary>
    /// 注册全局数学视图工厂（CodeWF.Avalonia.Markdown.Math 包注册）；
    /// 未注册时数学公式由 Core 降级为原文渲染。
    /// </summary>
    public static void RegisterMathViewFactory(Rendering.MarkdownMathViewFactory? factory) =>
        s_mathViewFactory = factory;
    private static readonly object s_externalRenderersLock = new();

    /// <summary>
    /// 注册外部块级渲染器（能力包扩展点）：注册后创建的所有 Viewer 实例都会
    /// 优先尝试该渲染器，未受理再走内置渲染器（能力包可覆盖内置行为，
    /// 未安装能力包时由内置实现降级）。典型用法见 CodeWF.Avalonia.Markdown.Mermaid 包。
    /// </summary>
    public static void RegisterBlockRenderer(Rendering.IMarkdownBlockRenderer renderer)
    {
        lock (s_externalRenderersLock)
        {
            s_externalRenderers.Add(renderer);
        }
    }

    private MarkdownInlineRenderer? _inlineRenderer;

    private static Rendering.MarkdownCodeHighlighter? s_codeHighlighter;

    /// <summary>
    /// 注册全局代码高亮能力（CodeWF.Avalonia.Markdown.Highlighting 包注册）；
    /// 未注册时代码块由 Core 降级为单色等宽渲染。实例属性可按实例覆盖。
    /// </summary>
    public static void RegisterCodeHighlighter(Rendering.MarkdownCodeHighlighter? highlighter) =>
        s_codeHighlighter = highlighter;

    /// <summary>
    /// 代码高亮能力实例覆盖；为 null 时回退到全局注册的能力。
    /// </summary>
    public Rendering.MarkdownCodeHighlighter? CodeHighlighter { get; set; }

    private MarkdownInlineRenderer InlineRenderer => _inlineRenderer ??= new(this);

    private static MarkdownBlockRendererPipeline CreateDefaultPipeline()
    {
        var pipeline = new MarkdownBlockRendererPipeline();
        lock (s_externalRenderersLock)
        {
            // 能力包渲染器优先（如 Mermaid 接管 mermaid 围栏块），内置渲染器兜底：
            // 未安装能力包时由内置代码块渲染器降级显示，符合能力降级契约。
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

    /// <summary>
    /// 根自动化 peer：文档角色 + 纯文本名称（能力边界见
    /// <see cref="Automation.MarkdownViewerAutomationPeer"/>）。
    /// </summary>
    protected override AutomationPeer OnCreateAutomationPeer() =>
        new Automation.MarkdownViewerAutomationPeer(this);

    /// <summary>
    /// 复制当前渲染结果的纯文本，作为跨多个渲染块选择时的兜底复制方式。
    /// </summary>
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

    /// <summary>
    /// 定向重建全部 [TOC] 块：序号/前景等 TOC 偏好翻动时文本未变，增量渲染会被
    /// diff 短路——按 Kind 定位 TOC 块，走 SetCodeBlockFolded 同款定向重建模式。
    /// 偏好每 200ms 节流一次，多开关连点不会风暴。
    /// </summary>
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

    /// <summary>
    /// Try to locate the rendered block that contains the specified 1-based Markdown source line.
    /// </summary>
    public bool TryGetSourceLineBounds(int sourceLine, out Rect bounds)
    {
        var text = Markdown ?? string.Empty;
        var offset = GetSourceLineOffset(text, sourceLine);
        return TryGetSourceOffsetBounds(offset, out bounds);
    }

    /// <summary>
    /// Try to locate the rendered block that contains the specified Markdown source offset.
    /// The returned bounds are relative to this <see cref="MarkdownViewer"/>.
    /// 同步返回最近一块已物化块的边界；后台解析尚未完成时不会强制同步解析。
    /// </summary>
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
                // 模板重应用换宿主：先退订旧宿主的物化通知，防双订阅重复刷新。
                if (_virtualizingHost is { } oldHost)
                {
                    oldHost.RealizedSetChanged -= QueueSelectionBlocksRefresh;
                }

                _virtualizingHost = panel;
                panel.RealizedSetChanged += QueueSelectionBlocksRefresh;
            }

            panel.ScrollHost ??= ResolveScrollHost();
            // 只有重块参与离屏保留：轻量段落照常解体，内存占用最小。
            panel.KeepAliveCandidateResolver = IsHeavyBlockAt;
            // 预算必须一并接线：预算为 0 时重块离屏即解体，Mermaid/图片滚回就重放
            // 「占位→异步到位」的高度生长（extent 摆动 + 高度振荡的直接来源）。
            panel.KeepAliveBudget = HeavyBlockKeepAliveBudget;
            panel.KeepAliveUnknownCount = HeavyBlockKeepAliveUnknownCount;
            panel.EstimateHeightResolver = EstimateBlockHeightAt;
            panel.HeightStyleStamp = HeightStyleStamp;
            SubscribeViewerScrollHost();
        }

        RenderDocument(MarkdownRenderMode.Full);
    }

    private ScrollViewer? _subscribedViewerScrollHost;

    /// <summary>
    /// 订阅滚动宿主的 ScrollChanged（滚动驱动：虚拟化窗口跟随、阅读采样、分帧插队）。
    /// 幂等：宿主变化时先退订旧宿主。attach/detach 对称，布局切换重挂后恢复订阅——
    /// 旧实现 detach 一刀切取消且永不恢复，切换几次后滚动驱动全灭。
    /// </summary>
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
        // 控件离开界面期间语言可能已改变，重新挂载时同步菜单文案。
        UpdateDefaultContextMenu();
        // 重挂时恢复滚动订阅：旧实现只在 OnApplyTemplate 订阅一次、detach 时一刀切取消，
        // 布局切换/窗格隐藏再显示后永不恢复——滚动驱动全灭（滚动条不随内容）。
        SubscribeViewerScrollHost();
        QueueRenderDocument(MarkdownRenderMode.Full);
    }

    protected override void OnDetachedFromVisualTree(VisualTreeAttachmentEventArgs e)
    {
        // 离树后条目可能随下一次整篇重建被清掉：先把真实量测结果留在跨切换高度缓存里。
        StoreBlockHeightsToCache();

        // 作废挂起的分帧续建：控件离树后不再往已分离的宿主追加块。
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

        // 焦点在可编辑框（Mermaid 源码编辑等）时让位：框内原生复制优先。
        if (e.Source is TextBox)
        {
            return;
        }

        // 复制级联：跨块选择 → 块内原生选择。Tunnel 只在焦点落在本控件子树内时
        // 被路由到（点击阅读区时已收编焦点，见 Selection.cs）。无选区时不动作——
        // 此前的「整篇渲染文本」兜底让误点一下再按 Ctrl+C 就复制整篇，体感失控；
        // 整篇复制走右键菜单的「复制渲染文本」。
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
        // 代码高亮颜色由 TextMate 直接生成，明暗主题变化时需要重建。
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

    /// <summary>
    /// 滚动时把「最靠近视口、沿滚动方向尚未到来」的 1-2 个已量测块固定物化，
    /// 并解除上一次的固定。这样滚动方向的窗口外边界始终留着一个尺寸已知的驻留块，
    /// 变高块（图片、图表、公式）量测带来的高度变化不会让视口内容整体跳动。
    /// </summary>
    private long _lastScrollDiagnosticsTick;

    /// <summary>滚动诊断输出钩子（宿主注入，如应用侧接 Logger）；参数=宿主、诊断行。</summary>
    public static event Action<WindowedStackPanel, string>? ScrollDiagnostics;

    private void OnViewerScrollHostChanged(object? sender, ScrollChangedEventArgs e)
    {
        // 滚动仪表（节流 600ms）：offset/extent/viewport/已物化/估算基准——
        // 用于定位「滚动条不随内容滚动」的脱节机理（extent 失真/锚点补偿）。
        // 先看有没有订阅者再构建字符串：诊断断流期间零成本。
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

        // 分帧建块进行中：滚动事件插队补一块（游标即互斥，不会重复或乱序），
        // 让已建区追上滚动位置，用户不会滚进未建的空白区。
        // 必须延后到下一帧：本处理器会在布局提交（RaiseScrollChanged）中被同步调用，
        // 而导航定位（TryGetSourceOffsetBoundsNow）的 UpdateLayout 又会重入布局——
        // 在布局内同步建块曾撞出 SVG transform 集合越界与主线程死锁（AOT 门禁实锤）。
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

        // 锚点固定只属于虚拟化宿主：全量物化下 Pin/Unpin 只会平白触发整篇重量测
        // （巨文档拖动每步一次全量布局，正是默认模式的卡顿来源之一）。
        if (_virtualizingHost is not { } host || _renderedBlocks.Count == 0 || !host.IsVirtualizing)
        {
            return;
        }

        // 直接读宿主偏移，而不是累加 OffsetDelta：事件合并时会丢增量，累加值会漂移。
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

    /// <summary>块序号是否为重块（保留候选），供面板决定离屏后是否保留控件。</summary>
    private bool IsHeavyBlockAt(int index) =>
        index >= 0 && index < _renderedBlocks.Count && _renderedBlocks[index].IsHeavy;

    /// <summary>量测宽度未知（首帧之前被问到）时的估高宽度，取常见阅读列宽。</summary>
    private const double EstimateFallbackWidth = 960d;

    /// <summary>
    /// 标题字号 → 块高的经验系数（含主题的边距、边框与内边距），按 Simple/Normal 排版实测：
    /// 32→79、22.4→80、18.4→48、16→34、16→27、16→27。下标是标题级别。
    /// </summary>
    private static readonly double[] s_headingHeightFactors = [0d, 2.47, 3.57, 2.61, 2.13, 1.69, 1.69];

    // 估高缓存：估高要遍历 inline 量文本宽度，而未量测条目每轮布局都会被问到几次，逐次重算不划算。
    // 按「文档模型 + 量测宽度 + 高度样式签名」整体失效；0 与 NaN 表示未算过/无意见。
    private MarkdownDocumentModel? _estimateCacheModel;
    private double[] _estimateCache = [];
    private double _estimateCacheWidth = double.NaN;
    private int _estimateCacheStyle;

    /// <summary>
    /// 按块类型的未量测估高（借鉴 StreamMark 的按类型 Estimate）：虚拟化 extent 的
    /// 首帧精度直接决定滚动条比例与锚点补偿次数，全局平均估高在块型混杂的巨文档上
    /// 偏差一半以上。无意见返回 NaN，面板回落平均值。
    /// </summary>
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

    /// <summary>
    /// 各类型的估高公式。常数不靠拍：<c>ScrollDragProbe</c>（scroll-drag）把全块实测高度落成
    /// block-heights.csv 画像，每个分支对着画像校准——32.5 万字符、1602 块的样本上各主要类型的
    /// 合计偏差在 ±5% 内、全文 −3%。正文类按「渲染文本宽度 ÷ 可用宽度」折行，换窗幅、换字号仍成立。
    /// </summary>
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
                // 图表围栏（mermaid 等）渲染成图，高度与行数弱相关，但按行数估仍比固定常数准：
                // 画像里 4 行的图多数 120px、6 行的 535px，单独给常数两头都不讨好。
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
                        // 单元格 Span 含两侧竖线与留白，各扣一个字符。
                        cellChars += Math.Max(0, cell.Span.End - cell.Span.Start + 1 - 2);
                    }
                }

                // 单行行高 40，另按单元格字符量计折行：文本越多行越高，折行成本与字号成正比、与宽度成反比。
                return 30 + rows * 40 + cellChars * 40 * ParagraphFontSize / width;
            }

            case MarkdownBlockKind.Image:
                return 340;

            case MarkdownBlockKind.Math:
                return 80;

            case MarkdownBlockKind.Toc:
                // 目录只收 1～3 级标题（同 SpecialBlockRenderer），一行高约为正文字号的 1.4 倍。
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
                // 提示块/引用：容器留白 69 + 若干段落。
                return 69 + syntax.Descendants<ParagraphBlock>().Sum(paragraph =>
                    paragraphChrome + EstimateTextLines(paragraph, width, ParagraphFontSize) * ParagraphLineHeight);

            case MarkdownBlockKind.List:
            {
                var items = 0;
                var lines = 0;
                if (syntax is ListBlock list)
                {
                    // 列表项含嵌套层；缩进让可用宽度少约 48px。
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

    /// <summary>
    /// 渲染文本的折行数：按「全角 1em、ASCII 0.5em、空白 0.25em」量 inline 文本宽度，除以可用宽度；
    /// 硬换行（及开启软换行时的换行）各起一行。图片的替代文本不渲染，不计。容器块按其中的叶块逐个累加。
    /// </summary>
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
                            // 其余行内节点（任务复选框、公式、脚注回链…）各按一个全角字符计。
                            // 不能退回 ToString()：Markdig 的 Inline.ToString() 返回的是类型全名，
                            // 一个被多处引用的脚注带着几十个回链，量出来的就是几十串类型名。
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

    /// <summary>
    /// 脚注组估高按「几条脚注、每条几行」算，不能按源码长度：Markdig 给脚注组的 SourceSpan
    /// 覆盖整篇文档（定义散落各处，渲染时统一挂在文末），按长度估会把一篇 32 万字符的文档
    /// 估出十三万像素的脚注——实测不到两百像素，一块就占掉首帧 extent 的三成。
    /// </summary>
    private double EstimateFootnoteGroupHeight(Block? syntaxBlock, double width)
    {
        if (syntaxBlock is not FootnoteGroup group)
        {
            return ParagraphLineHeight + 52;
        }

        // 分割线 + 组外边距 40；每条脚注一行正文加条目间距 44，长脚注按序号列让出的宽度折行。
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

    /// <summary>
    /// 流式 append-only 更新判定：绑定流式源且新文本以当前渲染文本为前缀——
    /// 是同一文档在生长而非替换（规格：源码缓冲只追加）。此场景下块键绝对
    /// 稳定，用户状态（折叠、高亮会话）跨快照保留。
    /// </summary>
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

        // 即时编辑快照：块状态已由 ApplySnapshot 按行级对齐搬好，整篇重绘时保留。
        var preserveBlockStates = _preserveBlockStatesOnNextFullRender;
        // 选区坐标是块键 + 纯文本偏移：同一文档重绘（主题/字号）控件换了也能按键恢复；
        // 文本真的变了则块键不再可信，交由下方清空。
        var sameDocument = string.Equals(text, _renderedMarkdown, StringComparison.Ordinal);

        // 条目马上要被清掉：先把它们的真实量测结果留在跨切换高度缓存里。
        StoreBlockHeightsToCache();

        foreach (var block in _renderedBlocks)
        {
            block.Cleanup();
        }
        DisposePendingBlockDisposables(0);
        // 整篇重建后块序号全部失效，先清掉上一次的滚动锚点固定。
        _virtualizingHost?.DetachAllPinned();
        // 换文档时折叠状态/高亮会话（按绝对源码偏移键控）随之失效；同文档重渲染
        //（主题/字号）保留；流式 append-only 增长同样保留——块键绝对稳定，
        // 新文本以旧文本为前缀说明是同一文档在生长而非替换。
        // 即时编辑快照（ApplySnapshot）已经按行级对齐把键搬到新偏移，这里不再清。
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
        // 全文重绘也推进调度快照，避免 A → B → 全文 A → B 被误判为未变更。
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

        // 换文档且块数超阈值且宿主未开虚拟化：首屏同步建前若干块，其余分帧续建——
        // 消除一次性重建整篇控件树的切换顿挫；同文档重渲染（主题/字号/缩放）保持同步整建。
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
        // 虚拟化渲染此刻注册的是惰性空壳（DeferredMarkdownBlock 未量测、无子树），
        // 全是整块兜底或空表——等下一拍布局物化后再重建注册表（与物化通知共用排队）。
        QueueSelectionBlocksRefresh();
        InvalidateDocumentLayout();
        ReapplySearchIfActive();
    }

    /// <summary>
    /// 参与高度样式签名的属性：它们决定块的量测高度。跨切换高度缓存按签名分桶，换排版主题、
    /// 字号、行高、字体之后，旧样式下的高度不会被预填进新排版。新增度量相关的 StyledProperty
    /// 必须归入本表或 <see cref="HeightStyleIgnoredProperties"/>，单测逐个核对全部登记属性。
    /// 延迟构建：静态数组若写成字段初始化，会受各 partial 文件里属性的初始化先后牵制。
    /// </summary>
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

    /// <summary>与块高度无关的属性：颜色画刷、行为开关、文档内容本身、选区与搜索状态、虚拟化与保留预算。</summary>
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

    /// <summary>当前高度样式签名；失效时重算并推给面板（面板把它记在每一轮量测的条目上）。</summary>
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
        // 任何属性变化都重算一次高度样式签名并推给面板：逐个归类再决定算不算，比重算本身还贵。
        _heightStyleStampValid = false;
        _ = HeightStyleStamp;
    }

    /// <summary>块指纹连同样式签名登记高度缓存线索：量测宽度确定后由面板预填真实高度
    /// （切回已读文档 extent 首帧即准确）。调用点先挂面板后登记 _renderedBlocks，条目下标即当前块数。</summary>
    private void RegisterHeightHint(RenderedBlock renderedBlock)
    {
        _virtualizingHost?.SetItemHeightHint(_renderedBlocks.Count, renderedBlock.ContentHash, HeightStyleStamp);
    }

    /// <summary>文本要变、部分块控件即将被增量替换之前：把现有条目的真实量测结果落缓存。</summary>
    private void StoreBlockHeightsBeforeReplacing(string text)
    {
        if (!string.Equals(text, _renderedMarkdown, StringComparison.Ordinal))
        {
            StoreBlockHeightsToCache();
        }
    }

    /// <summary>
    /// 把条目的真实量测结果写入跨切换高度缓存。必须在条目被清掉之前调用——切文档时这是
    /// 上一份文档的高度落缓存的唯一时机。估值、预填、零宽度首帧由面板那边筛掉。
    /// </summary>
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

    /// <summary>
    /// 分帧续建一个切片：按模型块游标取切片渲染并追加（模型块与渲染块一一对应，含不可见占位），
    /// 每帧刷新选区块表、布局与搜索；还有剩余时按 Background 优先级排下一帧，建完收尾。
    /// 游标即互斥——滚动插队与挂起续建帧各自推进游标，不会重复或乱序。
    /// </summary>
    /// <summary>建块重入守卫：布局重入期间（ScrollChanged 同步链）再入会撞出集合越界/死锁。</summary>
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
        // 每帧只做布局失效让 extent 增长；选区块表重建是 O(当前块数) 的全量投影，
        // 逐帧调用累计 O(n²)（1600 块 ≈ 数秒的后台忙碌）——收尾一次性做。
        // 搜索重放自带 _searchText 空守卫（未开查找零成本），保留逐帧。
        InvalidateDocumentLayout();
        ReapplySearchIfActive();

        if (_chunkedBuildNextModelIndex >= _chunkedBuildTotalBlocks)
        {
            // 此前这里直接 return：最后一帧绕过下方 take<=0 的收尾分支，选区块表从未注册
            //（分帧长文档上点选/拖选全无响应，直到下一次整篇重渲染才“复活”）。
            FinishChunkedBuild();
            return;
        }
        var next = Math.Min(ChunkedBuildChunkSize, _chunkedBuildTotalBlocks - _chunkedBuildNextModelIndex);
        Dispatcher.UIThread.Post(() => BuildNextChunk(generation, next), DispatcherPriority.Background);
    }

    /// <summary>分帧续建收尾（唯一出口）：清活动标志并一次性重建选区块表。</summary>
    private void FinishChunkedBuild()
    {
        _chunkedBuildActive = false;
        RefreshSelectionBlocks(preserveSelection: false);
        // 虚拟化分帧时注册的是惰性空壳（DeferredMarkdownBlock 未量测、无子树）——
        // 等下一拍布局物化后再重建注册表；非虚拟化分帧是真实控件，本拍注册已正确，
        // 补拍由 QueueSelectionBlocksRefresh 的虚拟化判定自然短路。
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

        // 被替换的源码块不再沿用旧折叠状态；未变更的块保留用户操作。
        // 流式 append-only 增长例外：被替换的尾块是同一逻辑块在生长（块键绝对
        // 稳定），用户的折叠操作必须跨快照保留。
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

    /// <summary>
    /// 应用引用反向索引的散点失效（标题集变化→TOC、脚注编号漂移→引用块、链接引用
    /// 定义变化→使用块）：逐 key 定位新模型块索引，走 SetCodeBlockFolded/RerenderTocBlocks
    /// 同款单块定向重建。key=SourceSpan.Start（与 _blockStates 块键同约定）。
    /// </summary>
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

    /// <summary>
    /// 流式追加时在旧尾块控件上原地更新代码：不重建 ScrollViewer，横向偏移与块内选区
    /// 保持；只有新代码以旧代码为前缀（同一代码块在生长）时才走此路径，否则返回 false
    /// 由调用方按普通替换处理。围栏刚闭合时多出的新块接在尾块之后插入。
    /// </summary>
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

        // 控件实例未变：保留块级选中的块集合与块内的文本选区。
        RefreshSelectionBlocks(preserveSelection: true);
        InvalidateDocumentLayout();
        ReapplySearchIfActive();
        return true;
    }

    /// <summary>结构上下文属于模型相邻关系；增量复用的旧控件也必须同步。</summary>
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
            // 增量更新时当前快照仍是旧文档；从短节恢复全文须按新模型决定延迟创建。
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
            // 块键原点：解析输入（分段/尾部文本）的绝对起始 = 模型块绝对起点 - 其相对 Span 起点。
            // 代码块渲染器用它把 Markdig 的相对 Span 平移回原始源码坐标（规格：块键 = 原始源码起始偏移）。
            var syntaxStart = Math.Max(modelBlock.SyntaxBlock.Span.Start, 0);
            _currentBlockOrigin = Math.Max(modelBlock.SourceSpan.Start - syntaxStart, 0);
            var previousDisposableCount = _currentBlockDisposables.Count;
            var control = ConvertBlock(modelBlock.SyntaxBlock, markdown);
            if (control is null)
            {
                DisposePendingBlockDisposables(previousDisposableCount);
                // 差分和源位置映射使用模型索引；不可见块也必须保留对应的控件槽位。
                control = new Border { Height = 0, IsHitTestVisible = false };
            }

            var blockDisposables = ExtractCurrentBlockDisposables(previousDisposableCount);
            return (control, blockDisposables);
    }

    /// <summary>长文档只为视口内的块建立高亮、表格与公式控件，回收时释放绑定与子树。</summary>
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
        // 渐显判定要在摘除之前取：旧块数之后的位置才是「这次新出现的块」。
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

        // 选区按块键重新定位：只有被选中的块本身消失时才落空。
        RefreshSelectionBlocks(preserveSelection: true);
        InvalidateDocumentLayout();
        ReapplySearchIfActive();
    }

    /// <summary>
    /// 流式新块入场：从透明淡入到不透明（时长取 <see cref="StreamingRevealDuration"/>）。
    /// 只动新出现的块——已显示内容的透明度全程不变，避免整篇「呼吸」。
    /// </summary>
    private void RevealBlock(Control control)
    {
        var duration = StreamingRevealDuration;
        if (duration <= TimeSpan.Zero)
        {
            control.Opacity = 1;
            return;
        }

        // 以完全不透明作为稳定值，结束后移除动画；Forward 填充在掉帧时可能保留末次插值。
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
        // 管线渲染器优先（特殊块/数学/代码/排版块等），未受理再走内置兜底。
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

    /// <summary>
    /// 决定代码块 token 配色是否使用深色主题：
    /// 以实际生效的代码块背景（排版主题按变体提供的 <see cref="TextBlockCodeBackground"/> 或
    /// 显式设置的 <see cref="CodeBackgroundBrush"/>）的感知亮度为准。
    /// 此前按 <c>ActualThemeVariant == ThemeVariant.Dark</c> 判定，自定义主题变体
    /// （Desert/NightSky 等，基座为 Light/Dark 但变体本身不等于 Dark）恒判为浅色，
    /// 导致深色代码块底上渲染浅色主题的深色 token（键名/标点不可读）。
    /// </summary>
    private bool ResolveCodeBlockIsDark()
    {
        if (GetValue(CodeBackgroundBrushProperty) is ISolidColorBrush solid
            && solid.Color.A > 0)
        {
            return GetPerceivedLuminance(ResolveVisibleCodeBackground(solid)) < 0.5;
        }

        // 排版主题未定义代码背景资源（如 Simple）时解析失败，默认按深色底处理：
        // 内置排版主题的代码块底色即为深色系，DarkPlus token 在其上可读。
        if (TryGetResource(MarkdownStyleKeys.CodeBackgroundBrushResource, ActualThemeVariant, out var resource)
            && resource is ISolidColorBrush themeBrush)
        {
            return GetPerceivedLuminance(ResolveVisibleCodeBackground(themeBrush)) < 0.5;
        }

        return true;
    }

    /// <summary>将半透明代码底色与实际文档背景合成，避免浅底透明黑被误判为深色。</summary>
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
        // 尚未附加到可视树时仍依据主题基座选择画布，不以透明色 RGB 判断明暗。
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
            // 扩展块（如 ::: warning）的 ToString() 可能只返回类型名，回退到实际源码。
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
            // 复制菜单由 Viewer 或宿主提供，避免主题附带的菜单先处理上下文请求。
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
        // 宿主声明的菜单不能被语言切换或重新挂载覆盖。
        if (ContextMenu is not null && !ReferenceEquals(ContextMenu, _defaultContextMenu)) return;
        _defaultContextMenu?.Close();
        _defaultContextMenu = IsDefaultContextMenuEnabled ? CreateViewerContextMenu() : null;
        ContextMenu = _defaultContextMenu;
    }

    private ContextMenu CreateViewerContextMenu()
    {
        // 宿主显式开启（IsDefaultContextMenuEnabled=true）时提供的是选区复制：
        // 跨块选区 → CopySelectionAsync；块内原生选择 → 原生 SelectedText；
        // 无选区不动作。整篇复制仍走 CopyRenderedTextAsync 公开 API。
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

        // 「复制渲染文本」不再进默认菜单：一键整篇覆盖剪贴板的误触代价过高，
        // 整篇复制走公开 API CopyRenderedTextAsync（宿主可自行加项）。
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

    /// <summary>
    /// 链接被点击（打开之前触发）：<see cref="MarkdownLinkClickEventArgs.RequiresConfirmation"/>
    /// 为 true 时建议宿主先弹确认框（防钓鱼），置 <see cref="MarkdownLinkClickEventArgs.Cancel"/>
    /// 可阻止打开。未订阅时链接按白名单策略直接打开。
    /// </summary>
    public event EventHandler<MarkdownLinkClickEventArgs>? LinkClicked;

    void Rendering.IMarkdownRenderContext.RaiseLinkClicked(MarkdownLinkClickEventArgs args) =>
        LinkClicked?.Invoke(this, args);

    /// <summary>TOC 条目被点击（标题所在源码行，1 起始）；宿主订阅后滚动定位。</summary>
    public event EventHandler<int>? TocEntryClicked;

    void Rendering.IMarkdownRenderContext.RaiseTocEntryClicked(int line) =>
        TocEntryClicked?.Invoke(this, line);

    // 块绑定的视图状态（折叠、换行、高亮会话）：键 = 块源码起始偏移。
    // 存放在 Viewer 而非控件上，因此虚拟化回收、块重建、主题切换（同文档全量重渲染）
    // 都不丢状态；整篇刷新时按块身份把键搬到新偏移（见 RemapBlockStates）。
    private readonly MarkdownBlockStateStore _blockStates = new();

    /// <summary>查询折叠状态（宿主与渲染器共用；未折叠过返回 false）。</summary>
    public bool IsCodeBlockFolded(int blockKey) =>
        EnableCodeBlockFolding
        && _blockStates.TryGet(blockKey, MarkdownBlockStateStore.CodeBlockFolded, out bool folded)
        && folded;

    /// <summary>切换折叠状态并就地位刷新该代码块。</summary>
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

    /// <summary>查询某代码块是否按块换行（未单独切换过时取 <see cref="CodeBlockWrap" />）。</summary>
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

    // 代码块高亮行级缓存会话：流式增长场景下同一代码块跨快照复用会话，未变行不重算；
    // 换文档时随折叠状态一起清理（见 RenderDocumentFull）。
    /// <summary>
    /// 整篇快照赋值（即时编辑的 450ms 防抖路径）：与直接赋值 <see cref="Markdown"/> 的区别是
    /// 先做行级对齐，把折叠状态与高亮会话按「行存活」搬到新偏移上，再赋值渲染。
    /// 行被删除或被替换时对应状态丢弃——那是真的换了内容，不该继承。
    /// </summary>
    public void ApplySnapshot(string? text)
    {
        text ??= string.Empty;
        if (!string.Equals(text, _renderedMarkdown, StringComparison.Ordinal))
        {
            var edit = Streaming.MarkdownSnapshotEdit.Compare(_renderedMarkdown, text);
            if (!edit.IsIdentity)
            {
                // 行级对齐给出「位置怎么搬」，块级哈希给出「这个块还是不是原来那个块」：
                // 行内改一个字也要让折叠状态失效，所以两者都要过一遍。
                var newModel = MarkdownParser.Parse(text, _documentPipeline);
                RemapBlockStates(_renderedModel, newModel, edit);
                // 键已经搬到新偏移，随后的整篇重绘不能再按「换文档」清空它们。
                _preserveBlockStatesOnNextFullRender = true;
            }
        }

        Markdown = text;
    }

    /// <summary>下一次整篇重绘是否保留块状态（由 <see cref="ApplySnapshot"/> 置位，重绘时消费）。</summary>
    private bool _preserveBlockStatesOnNextFullRender;

    /// <summary>
    /// 按快照编辑把以源码偏移为键的块状态搬到新偏移：位置走行级映射，
    /// 身份走块内容哈希——内容变了（Replaced）的块不继承状态，整块消失（Deleted）同理。
    /// </summary>
    private void RemapBlockStates(
        MarkdownDocumentModel oldModel,
        MarkdownDocumentModel newModel,
        Streaming.MarkdownSnapshotEdit edit)
    {
        if (_blockStates.Count == 0)
        {
            return;
        }

        // 旧块起点 → 新块起点（内容哈希相同且保持先后顺序）。
        var blockMap = AlignBlocksByHash(oldModel.Blocks, newModel.Blocks);

        _blockStates.Remap(oldOffset =>
            // 块级身份优先；块对齐不可用（超大文档）时退回行级映射。
            blockMap.TryGetValue(oldOffset, out var sameBlock) ? sameBlock
            : blockMap.Count == 0 && edit.MapOffset(oldOffset) is { } shifted ? shifted
            : null);
    }

    /// <summary>
    /// 旧块 → 新块起点映射：对块哈希做 LCS（顺序保持），只配对内容完全相同的块。
    /// 块数过大（远端超长文档）时返回空表，调用方退回行级映射。
    /// </summary>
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

    // 当前顶层块解析输入坐标系的原点（见 IMarkdownRenderContext.CurrentBlockOrigin）。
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

    /// <summary>
    /// 追加块控件：宿主为虚拟化面板时按块序号登记，否则退回普通面板行为。
    /// </summary>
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

    /// <summary>重块（代码块 / 表格 / 图片 / 公式 / 图表）由面板按保留预算决定去留，见 <see cref="RenderedBlock.IsHeavy"/>。</summary>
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

