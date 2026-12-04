using Avalonia.Threading;
using CodeWF.Avalonia.Markdown.Editor.Controls;
using CodeWF.Avalonia.Markdown.Editor.Services;
using CodeWF.Avalonia.MindView.Markdown;
using CodeWF.Toolkit.EventBus;
using ReactiveUI;
using Vex.Core.Messaging;
using Vex.Core.Services;
using Vex.Core.Models;

namespace Vex.Modules.Shell.ViewModels;

/// <summary>文档始终保存在 Workspace 状态中，三个视图只改变呈现和交互方式。</summary>
public sealed partial class ShellWorkbenchViewModel : ReactiveObject
{
    private readonly IWorkspaceDocumentState _document;
    public EditorPreferences Preferences { get; }
    private readonly IAppSettingsStore _settings;
    private readonly IEditorAppearanceState _appearance;
    private readonly IEditorDisplayState _display;
    private readonly ShellWindowLayoutViewModel _layout;
    private readonly IAppLocalizer _localizer;
    private readonly Modules.Shell.Services.IShellToastPublisher _toastPublisher;
    private string _view;
    private string _edit;
    private string _workspaceLayout = WorkbenchLayoutKeys.Instant;
    private bool _showLayouts;
    private int _summaryLength;
    private bool _showParagraphs;
    private bool _showCode;
    private bool _showTables;
    private bool _showLists;
    private bool _showMapSource;
    private bool _showMapSettings;
    private bool _showTypography;
    private MarkdownMindMapNode? _root;
    private MarkdownMindMapNode? _selected;
    private MarkdownLiveEditorView? _live;
    private string? _liveDocumentPath;
    private MarkdownLiveEditorState? _detachedLiveState;
    private bool _syncingLive;
    private bool _livePublishing;
    private int _mapVersion;
    private string? _mapDocumentPath;
    private string? _mapMarkdown;
    private int _visibleNodeCount;
    private bool _isPresenting;
    private bool _reportedPresentationMap;
    private double _presentationZoom = 1.5;
    private double _presentationInitialZoom = 1.5;
    private double _presentationMapScale = 1;
    private string _mindMapLayout = "right";
    private string _mindMapStyle = "quiet";
    private (string View, string Edit, Avalonia.Controls.WindowState WindowState, MarkdownLiveEditorState? LiveState)? _presentationSnapshot;

    public ShellWorkbenchViewModel(IWorkspaceDocumentState document, IAppSettingsStore settings,
        IEditorAppearanceState appearance, ShellWindowLayoutViewModel layout, IEditorDisplayState display, EditorPreferences preferences,
        IAppLocalizer localizer, Modules.Shell.Services.IShellToastPublisher toastPublisher)
    {
        Preferences = preferences;
        preferences.PreferencesChanged += (_, _) => ApplyLiveAppearance();
        _document = document; _settings = settings; _appearance = appearance; _layout = layout; _display = display;
        _localizer = localizer; _toastPublisher = toastPublisher;
        // 排版主题/尺寸档变化要即时重放到实时编辑器，而不是只在挂载时应用一次。
        appearance.Changed += (_, _) => ApplyLiveAppearance();
        display.Changed += (_, _) => { if (_live is { } live) live.EnableAutoPair = display.EnableAutoPair; };
        _view = settings.Current.WorkbenchView is WorkbenchLayoutKeys.Read or WorkbenchLayoutKeys.ViewMindMap ? settings.Current.WorkbenchView : WorkbenchLayoutKeys.ViewEdit;
        // 2026-12-02 缺省反转迁移：旧缺省把未显式选择过的用户写成 instant（含持久化布局）；
        // 未认领（InstantEditOptIn≠true）的即时一律视为未配置回落源码。用户此后在界面切到
        // 即时布局会落盘 optIn 标记，此后永久尊重。
        var unclaimedInstant = settings.Current.InstantEditOptIn != true;
        var savedWorkspaceLayout = settings.Current.WorkspaceLayout;
        _edit = WorkbenchLayoutKeys.ResolveEditMode(
            settings.Current.EditMode == WorkbenchLayoutKeys.Instant && unclaimedInstant
                ? null
                : settings.Current.EditMode);
        _workspaceLayout = WorkbenchLayoutOption.All.Any(option => option.Id == savedWorkspaceLayout)
            && !(unclaimedInstant && (savedWorkspaceLayout == WorkbenchLayoutKeys.Instant || savedWorkspaceLayout == WorkbenchLayoutKeys.InstantMap))
                ? savedWorkspaceLayout! : _view == WorkbenchLayoutKeys.ViewMindMap ? WorkbenchLayoutKeys.Map : _view == WorkbenchLayoutKeys.Read ? WorkbenchLayoutKeys.Read : _edit;
        if (LayoutOption.Editor is { } initialMode) _edit = initialMode;
        _summaryLength = Math.Clamp(settings.Current.MindMapSummaryLength ?? 30, 1, 120);
        _mindMapLayout = settings.Current.MindMapLayout is { } savedLayout && MindMapLayoutKeys.Contains(savedLayout) ? savedLayout : "right";
        _mindMapStyle = settings.Current.MindMapStyle is { } savedStyle && MindMapStyleKeys.Contains(savedStyle) ? savedStyle : "quiet";
        // 原型默认（workbench.js §settings）：段落与列表摘要默认开，富块（代码/表格）默认关。
        _showParagraphs = settings.Current.MindMapShowParagraphs ?? true;
        _showCode = settings.Current.MindMapShowCode ?? false;
        _showTables = settings.Current.MindMapShowTables ?? false;
        _showLists = settings.Current.MindMapShowLists ?? true;
        History.Reset(document.Markdown);
        _presentationZoom = Preferences.PresentationScale;
        // 右栏显隐由布局模型掌握，这里只转发一个开关：右下角悬浮件据此在 12 与 31 之间让位。
        layout.PropertyChanged += (_, e) =>
        {
            if (e.PropertyName == nameof(ShellWindowLayoutViewModel.ShowOutlineSidebar))
            {
                this.RaisePropertyChanged(nameof(ShowOutlineSidebar));
                this.RaisePropertyChanged(nameof(MapDockMargin));
            }
            // 大纲列宽按窗宽 25% 现算，窗口拖动时整套演示悬浮件要跟着重排。
            if (e.PropertyName == nameof(ShellWindowLayoutViewModel.WorkspaceWidth))
            {
                this.RaisePropertyChanged(nameof(DeckNavWidth));
                this.RaisePropertyChanged(nameof(DeckChromeMargin));
                this.RaisePropertyChanged(nameof(DeckDockMargin));
                this.RaisePropertyChanged(nameof(DeckOutlineToggleMargin));
                this.RaisePropertyChanged(nameof(WorkspaceContentMargin));
            }
        };
        document.DocumentChanged += (_, _) =>
        {
            // 即时编辑拥有自己的撤销栈；宿主只保留进入即时模式前的基线，退出时合并为一条。
            if (_livePublishing || _live is not null && IsInstantEditing) History.InvalidateRedo();
            else History.Observe(document.Markdown);
            if (_detachedLiveState?.Current.Text != document.Markdown) _detachedLiveState = null;
            SynchronizeLive(); QueueMap();
            if (IsPresenting)
            {
                // 演示期间外部打开文件或更新正文，退出时不能重放旧文档的编辑快照。
                if (_presentationSnapshot is { } snapshot) _presentationSnapshot = (snapshot.View, snapshot.Edit, snapshot.WindowState, null);
                BuildPresentation(); NotifyPresentation();
            }
        };
        appearance.Changed += (_, _) => ApplyLiveAppearance();
        CodeWF.Toolkit.Lang.I18nManager.Instance.CultureChanged += OnCultureChanged;
        ApplyLayout(); QueueMap();
    }

    /// <summary>工作区绑定会同步修改编辑器，语言通知必须在 UI 线程发布。</summary>
    private void OnCultureChanged(object? sender, EventArgs args)
    {
        if (!Dispatcher.UIThread.CheckAccess())
        {
            Dispatcher.UIThread.Post(() => OnCultureChanged(sender, args));
            return;
        }

        foreach (var name in new[] { nameof(ViewLabel), nameof(LayoutName), nameof(EditingHint), nameof(InstantHint), nameof(MapSummaryLabel), nameof(MapCountLabel), nameof(SelectedSourceLabel), nameof(SelectedKindLabel), nameof(SummaryPreview), nameof(MindMapLayoutLabel), nameof(MindMapStyleLabel), nameof(MoreSegmentLabel) })
            this.RaisePropertyChanged(name);
    }

    public Avalonia.Thickness ViewIndicatorMargin => new(IsReading ? 88 : IsMindMap ? 176 : 0, 0, 0, 0);
    public bool IsEditing => _view == WorkbenchLayoutKeys.ViewEdit;
    public bool IsReading => _view == WorkbenchLayoutKeys.Read;
    public bool IsMindMap => _view == WorkbenchLayoutKeys.ViewMindMap;
    public string WorkspaceLayout => _workspaceLayout;

    /// <summary>即时编辑与源码共用编辑标签，组合布局由布局入口标示。</summary>
    public bool IsEditSegmentActive => _workspaceLayout is WorkbenchLayoutKeys.Source or WorkbenchLayoutKeys.Instant;
    public bool IsReadSegmentActive => _workspaceLayout == WorkbenchLayoutKeys.Read;
    public bool IsMapSegmentActive => _workspaceLayout == WorkbenchLayoutKeys.Map;

    /// <summary>「更多」段：组合布局时显示当前布局名并高亮，否则回落为「更多」。</summary>
    public bool IsMoreSegmentActive => !IsEditSegmentActive && !IsReadSegmentActive && !IsMapSegmentActive;
    public string MoreSegmentLabel => string.Format(WorkbenchText.Get("LayoutCurrentFormat"), LayoutOption.Name);
    public void ShowEditorView() => SelectLayout(_edit);
    public string LayoutName => LayoutOption.Name;
    public WorkbenchLayoutOption LayoutOption => WorkbenchLayoutOption.All.First(option => option.Id == _workspaceLayout);
    public bool HasEditor => !IsPresenting && LayoutOption.Editor is not null;
    public bool IsCombined => !IsPresenting && (LayoutOption.Render && LayoutOption.Map || HasEditor && (LayoutOption.Render || LayoutOption.Map));
    public bool IsMapVisible => IsPresenting ? PresentationMap : LayoutOption.Map;
    public bool ShowLayouts { get => _showLayouts; set => this.RaiseAndSetIfChanged(ref _showLayouts, value); }
    public bool IsInstantEditing => HasEditor && _edit == WorkbenchLayoutKeys.Instant;
    public bool IsSourceEditing => HasEditor && _edit == WorkbenchLayoutKeys.Source;
    public bool IsSourceVisible => IsSourceEditing;
    public int MapColumn => IsMindMap && ShowMapSource ? 2 : 0;
    public int MapSpan => ShowMapSource ? 1 : 3;
    public bool HasSelectedNode => SelectedNode is not null;
    public bool IsPreviewVisible => IsPresenting ? PresentationDocument : LayoutOption.Render;
    public bool IsPresenting => _isPresenting;
    public bool ShowEditorOptions => HasEditor && !IsPresenting;

    public double PresentationZoom => _presentationZoom;
    public bool CanIncreasePresentationText => PresentationZoom < 2.5;
    public bool CanDecreasePresentationText => PresentationZoom > 1;

    /// <summary>原型 .map-controls：主窗体导图缩放坞读数（1–200 百分比），随偏好持久化。</summary>
    public double MapZoomPercent
    {
        get => Preferences.MapZoom;
        set
        {
            var percent = Math.Round(Math.Clamp(value, 1, 200));
            if (Math.Abs(Preferences.MapZoom - percent) < .5) return;
            Preferences.MapZoom = percent;
            this.RaisePropertyChanged();
        }
    }

    /// <summary>原型 [data-deck="scale"] 在导图档换成 0.15–3 倍率；演示内不持久化，翻页会重新聚焦。</summary>
    public double PresentationMapScale
    {
        get => _presentationMapScale;
        set
        {
            var scale = Math.Clamp(value, .15, 3);
            if (Math.Abs(_presentationMapScale - scale) < .005) return;
            _presentationMapScale = scale;
            this.RaisePropertyChanged();
            this.RaisePropertyChanged(nameof(DeckScale));
        }
    }

    /// <summary>画布量程随场景切换：原型主窗体走到 1%，演示导图走到 300%。</summary>
    public double MapZoomFloor => IsPresenting ? .15 : .01;
    public double MapZoomCeiling => IsPresenting ? 3 : 2;

    /// <summary>原型 .app-window:has(.structure-sidebar.collapsed) .map-controls{right:31px}。</summary>
    public Avalonia.Thickness MapDockMargin => new(0, 0, ShowOutlineSidebar ? 12 : 31, 0);

    /// <summary>原型 .app-window:has(.structure-sidebar.collapsed)：右栏收起后折叠钮贴到窗边，右下角悬浮件要给它让位。</summary>
    public bool ShowOutlineSidebar => _layout.ShowOutlineSidebar;

    /// <summary>演示字号拖动条的双向绑定：取值经 SetPresentationZoom 收敛到 0.1 步长。</summary>
    public double PresentationZoomValue { get => PresentationZoom; set => SetPresentationZoom(value); }
    public string PresentationZoomText => $"{Math.Round(PresentationZoom * 100)}%";
    /// <summary>临时进入全屏阅读；编辑状态、布局及偏好保留原值。</summary>
    public void StartPresentation()
    {
        if (IsPresenting) return;
        _presentationSnapshot = (_view, _edit, _layout.CurrentWindowState, IsInstantEditing ? _live?.CaptureState() : null);
        _layout.IsPresentationMode = true;
        _isPresenting = true;
        _presentationMap = _view == WorkbenchLayoutKeys.ViewMindMap;
        BuildPresentation();
        // 原型 deck 在宽屏默认展开大纲（outline = !narrow），本实现只按桌面档处理。
        _presentationOutline = true;
        _view = WorkbenchLayoutKeys.Read;
        ShowTypography = false; ShowMapSettings = false; ShowLayouts = false; CloseInspector();
        _presentationZoom = Preferences.PresentationScale;
        _presentationInitialZoom = _presentationZoom;
        _presentationMapScale = 1;
        _layout.CurrentWindowState = Avalonia.Controls.WindowState.FullScreen;
        // 先暂停副窗口，再通知布局变化，避免布局整理把原副窗口直接关闭。
        NotifyPresentation(true); NotifyModes();
    }
    public void StopPresentation()
    {
        if (_presentationSnapshot is not { } snapshot) return;
        _presentationSnapshot = null;
        _view = snapshot.View; _edit = snapshot.Edit; _isPresenting = false;
        NotifyModes();
        _layout.CurrentWindowState = snapshot.WindowState;
        _layout.IsPresentationMode = false;
        NotifyPresentation(true);
        _presentationDocument = null;
        _presentationMarkdown = string.Empty;
        this.RaisePropertyChanged(nameof(PresentationSections));
        if (snapshot.LiveState is { } liveState && _live is { } live) live.RestoreState(liveState);
        else if (IsInstantEditing) SynchronizeLive();
        else if (IsSourceEditing) CodeWF.Toolkit.EventBus.EventBus.Default.Publish(new EditorActionCommand(EditorActionKind.FocusEditor));
    }
    public void IncreasePresentationText() => SetPresentationZoom(PresentationZoom + .1);
    public void DecreasePresentationText() => SetPresentationZoom(PresentationZoom - .1);
    private void SetPresentationZoom(double value)
    {
        var zoom = Math.Round(Math.Clamp(value, 1, 2.5), 1);
        if (Math.Abs(_presentationZoom - zoom) < .001) return;
        _presentationZoom = zoom;
        // 演示字号跨会话保留（原型每次进入重置 1.5，这里按需求持久化）。
        Preferences.PresentationScale = zoom;
        NotifyPresentation();
    }
    private void NotifyPresentation(bool modeChanged = false)
    {
        if (modeChanged) this.RaisePropertyChanged(nameof(IsPresenting));
        if (_reportedPresentationMap != PresentationMap) { _reportedPresentationMap = PresentationMap; this.RaisePropertyChanged(nameof(PresentationMap)); }
        foreach (var name in new[] { nameof(ShowEditorOptions), nameof(PresentationZoom), nameof(PresentationZoomText), nameof(PresentationMapScale), nameof(DeckScale), nameof(DeckZoomMin), nameof(DeckZoomMax), nameof(DeckZoomStep), nameof(DeckZoomLabel), nameof(DeckResetLabel), nameof(DeckNavWidth), nameof(DeckChromeMargin), nameof(DeckDockMargin), nameof(DeckOutlineToggleMargin), nameof(MapZoomFloor), nameof(MapZoomCeiling), nameof(CanIncreasePresentationText), nameof(CanDecreasePresentationText), nameof(PresentationMarkdown), nameof(PresentationIndex), nameof(PresentationProgress), nameof(PresentationProgressValue), nameof(PresentationOutline), nameof(PresentationDocument), nameof(WorkspaceContentMargin), nameof(CanPreviousPresentation), nameof(CanNextPresentation), nameof(IsMapVisible), nameof(IsPreviewVisible) }) this.RaisePropertyChanged(name);
    }
    private static string L(string key) => CodeWF.Toolkit.Lang.I18nManager.Instance.GetResource(key) ?? string.Empty;
    public string EditingHint => L(IsInstantEditing ? VexL.WBInstantDescription : IsReading ? VexL.WBReadDescription : VexL.WBSourceDescription);
    public string InstantHint => L(VexL.WBInstantHint);
    // 原型：段落/列表/富块全关时，设置按钮显示「仅标题」，否则显示摘要长度。
    public string MapSummaryLabel => !ShowParagraphs && !ShowLists && !ShowRichBlocks
        ? L(VexL.WSHeadingsOnly)
        : string.Format(L(VexL.WBSummaryFormat), SummaryLength);
    public int VisibleNodeCount { get => _visibleNodeCount; set { this.RaiseAndSetIfChanged(ref _visibleNodeCount, value); this.RaisePropertyChanged(nameof(MapCountLabel)); } }
    public string MapCountLabel => string.Format(L(VexL.WBNodeCountFormat), VisibleNodeCount);
    public string SummaryPreview => MarkdownMindMapDocument.Summarize(Flatten(Root).FirstOrDefault(n => n.Kind == MarkdownMindMapNodeKind.Paragraph)?.FullText ?? L(VexL.WBSummarySample), SummaryLength);
    public string SelectedTitle => SelectedNode?.Title ?? string.Empty;
    public string SelectedKindLabel => SelectedNode is { } n ? n.Kind == MarkdownMindMapNodeKind.Heading ? $"H{n.HeadingLevel} · {L(VexL.WBHeadingNode)}" : L(n.Kind == MarkdownMindMapNodeKind.Document ? VexL.WBHeadingNode : VexL.WBContentNode) : string.Empty;
    private static IEnumerable<MarkdownMindMapNode> Flatten(MarkdownMindMapNode? node)
    { if (node is null) yield break; yield return node; foreach (var c in node.Children) foreach (var n in Flatten(c)) yield return n; }
    public void CloseInspector() => SelectedNode = null;
    // 原型 reset-settings（workbench.js:1048）：回到段落/列表开、富块关的默认。
    public void ResetMapSettings()
    { SummaryLength = 30; ShowParagraphs = true; ShowLists = true; ShowCode = false; ShowTables = false; }

    public Avalonia.Controls.GridLength SourceColumnWidth => !IsReading ? new(1, Avalonia.Controls.GridUnitType.Star) : new(0);
    public Avalonia.Controls.GridLength PreviewColumnWidth => IsPreviewVisible || IsMindMap && ShowMapSource ? new(IsMindMap ? 1.94 : 1.22, Avalonia.Controls.GridUnitType.Star) : new(0);
    public Avalonia.Controls.GridLength SplitterWidth => IsMindMap && ShowMapSource ? new(1) : new(0);
    public string View => _view;
    public string EditMode => _edit;
    public string ViewLabel => CodeWF.Toolkit.Lang.I18nManager.Instance.GetResource(IsReading ? VexL.WBRead : IsMindMap ? VexL.WBMap : IsInstantEditing ? VexL.WBInstant : VexL.WBSource) ?? string.Empty;
    public string? ImageBasePath => _document.FilePath;
    public MarkdownMindMapNode? Root { get => _root; private set => this.RaiseAndSetIfChanged(ref _root, value); }
    public MarkdownMindMapNode? SelectedNode
    {
        get => _selected;
        set { this.RaiseAndSetIfChanged(ref _selected, value); this.RaisePropertyChanged(nameof(HasSelectedNode)); this.RaisePropertyChanged(nameof(SelectedFullText)); this.RaisePropertyChanged(nameof(SelectedSourceLabel)); this.RaisePropertyChanged(nameof(SelectedKindLabel)); this.RaisePropertyChanged(nameof(SelectedTitle)); NotifyChapter(); }
    }
    public string SelectedFullText => SelectedNode?.FullText ?? string.Empty;
    public string SelectedSourceLabel => SelectedNode is { } node ? string.Format(L(VexL.WBSourceLineFormat), node.SourceLine) : string.Empty;
    public bool ShowMapSource { get => _showMapSource; set { if (value != _showMapSource) SelectLayout(value ? WorkbenchLayoutKeys.SourceMap : WorkbenchLayoutKeys.Map); } }

    public static readonly string[] MindMapLayoutKeys = ["right", "balanced", "radial", "down", "outline", "fishbone"];
    public static readonly string[] MindMapStyleKeys = ["quiet", "colorful", "outline", "capsule", "underline", "mono"];

    /// <summary>导图布局（right/balanced/radial/down/outline/fishbone），随设置持久化。</summary>
    public string MindMapLayout
    {
        get => _mindMapLayout;
        set
        {
            if (!MindMapLayoutKeys.Contains(value) || value == _mindMapLayout) return;
            _mindMapLayout = value;
            this.RaisePropertyChanged(nameof(MindMapLayout));
            this.RaisePropertyChanged(nameof(MapLayoutKind));
            _settings.Update(s => s with { MindMapLayout = value });
        }
    }

    /// <summary>导图样式（quiet/colorful/frame/capsule/vein/mono），随设置持久化。</summary>
    public string MindMapStyle
    {
        get => _mindMapStyle;
        set
        {
            if (!MindMapStyleKeys.Contains(value) || value == _mindMapStyle) return;
            _mindMapStyle = value;
            this.RaisePropertyChanged(nameof(MindMapStyle));
            this.RaisePropertyChanged(nameof(MapStyleKind));
            _settings.Update(s => s with { MindMapStyle = value });
        }
    }

    public CodeWF.Avalonia.MindView.MindMapLayoutKind MapLayoutKind =>
        Enum.TryParse(_mindMapLayout, true, out CodeWF.Avalonia.MindView.MindMapLayoutKind kind) ? kind : CodeWF.Avalonia.MindView.MindMapLayoutKind.Right;
    public CodeWF.Avalonia.MindView.MindMapStyleKind MapStyleKind =>
        Enum.TryParse(_mindMapStyle, true, out CodeWF.Avalonia.MindView.MindMapStyleKind style) ? style : CodeWF.Avalonia.MindView.MindMapStyleKind.Quiet;
    public string MindMapLayoutLabel => MindMapLayoutKeyLabel(_mindMapLayout);
    public string MindMapStyleLabel => MindMapStyleKeyLabel(_mindMapStyle);
    public static string MindMapLayoutKeyLabel(string key) => L(key switch
    {
        "balanced" => VexL.LayoutBalanced, "radial" => VexL.LayoutRadial, "down" => VexL.LayoutDown,
        "outline" => VexL.LayoutOutline, "fishbone" => VexL.LayoutFishbone, _ => VexL.LayoutRight,
    });
    public static string MindMapStyleKeyLabel(string key) => L(key switch
    {
        "colorful" => VexL.StyleColorful, "outline" => VexL.StyleFrame, "capsule" => VexL.StyleCapsule,
        "underline" => VexL.StyleVein, "mono" => VexL.StyleMono, _ => VexL.StyleQuiet,
    });
    /// <summary>风格卡的一行说明（原型 .map-choice-purpose）：名称只说形状说不清差别，靠这行补。</summary>
    public static string MindMapStyleKeyPurpose(string key) => L(key switch
    {
        "colorful" => VexL.StyleColorfulPurpose, "outline" => VexL.StyleFramePurpose, "capsule" => VexL.StyleCapsulePurpose,
        "underline" => VexL.StyleVeinPurpose, "mono" => VexL.StyleMonoPurpose, _ => VexL.StyleQuietPurpose,
    });
    public bool ShowMapSettings { get => _showMapSettings; set { this.RaiseAndSetIfChanged(ref _showMapSettings, value); if (value) CloseInspector(); } }
    public bool ShowTypography { get => _showTypography; set => this.RaiseAndSetIfChanged(ref _showTypography, value); }

    /// <summary>标题栏「外观」弹出层的开合状态，由 ShellAppearanceMenuView 回写；引导门控据此判定展开完成。</summary>
    public bool IsAppearanceMenuOpen { get => _isAppearanceMenuOpen; set => this.RaiseAndSetIfChanged(ref _isAppearanceMenuOpen, value); }

    /// <summary>引导「继续」代点：请求打开外观弹出层，实际显示由视图完成。</summary>
    public event EventHandler? AppearanceMenuRequested;
    public void RequestAppearanceMenu() => AppearanceMenuRequested?.Invoke(this, EventArgs.Empty);
    private bool _isAppearanceMenuOpen;
    public int SummaryLength { get => _summaryLength; set { var length = Math.Clamp(value, 1, 120); if (_summaryLength == length) return; this.RaiseAndSetIfChanged(ref _summaryLength, length); UpdateMapOptions(); } }
    public bool ShowParagraphs { get => _showParagraphs; set { this.RaiseAndSetIfChanged(ref _showParagraphs, value); UpdateMapOptions(); } }
    public bool ShowCode { get => _showCode; set { this.RaiseAndSetIfChanged(ref _showCode, value); this.RaisePropertyChanged(nameof(ShowRichBlocks)); UpdateMapOptions(); } }
    public bool ShowTables { get => _showTables; set { this.RaiseAndSetIfChanged(ref _showTables, value); this.RaisePropertyChanged(nameof(ShowRichBlocks)); UpdateMapOptions(); } }
    public bool ShowRichBlocks { get => ShowCode && ShowTables; set { ShowCode = value; ShowTables = value; } }
    public bool ShowContentNodes => ShowParagraphs || ShowCode || ShowTables || ShowLists;
    public bool ShowLists { get => _showLists; set { this.RaiseAndSetIfChanged(ref _showLists, value); UpdateMapOptions(); } }
    public MarkdownLiveEditorView? LiveEditor => _live;
    public event EventHandler<MarkdownMindMapNode>? SourceNavigationRequested;
    public event EventHandler? GuideExitRequested;
    public void ExitGuide() => GuideExitRequested?.Invoke(this, EventArgs.Empty);
    public bool IsGuiding { get; set; }
    public int GuideStep { get; set; }

    public void ShowEdit() => SelectView(WorkbenchLayoutKeys.ViewEdit);
    public void ShowRead() => SelectView(WorkbenchLayoutKeys.Read);
    public void ShowMindMap() => SelectView(WorkbenchLayoutKeys.ViewMindMap);
    public void ShowInstant() => SelectLayout(IsMapVisible ? WorkbenchLayoutKeys.InstantMap : WorkbenchLayoutKeys.Instant);
    public void ToggleSourceEditing() { if (IsSourceEditing) ShowInstant(); else ShowSource(); }
    public void ShowSource() => SelectLayout(IsMapVisible ? IsPreviewVisible ? WorkbenchLayoutKeys.Three : WorkbenchLayoutKeys.SourceMap : IsPreviewVisible && !IsReading ? WorkbenchLayoutKeys.SourceRender : WorkbenchLayoutKeys.Source);
    public void ToggleMapSource() => SelectLayout(HasEditor ? WorkbenchLayoutKeys.Map : WorkbenchLayoutKeys.SourceMap);
    public void ToggleLayouts() => ShowLayouts = !ShowLayouts;
    public void SelectLayout(string id)
    {
        var option = WorkbenchLayoutOption.All.FirstOrDefault(option => option.Id == id);
        if (option is null) return;
        if (IsInstantEditing && option.Editor != WorkbenchLayoutKeys.Instant)
            History.Observe(_document.Markdown);
        History.BreakGroup();
        _workspaceLayout = id;
        if (option.Editor is { } mode) _edit = mode;
        _view = option.Editor is not null ? WorkbenchLayoutKeys.ViewEdit : option.Map ? WorkbenchLayoutKeys.ViewMindMap : WorkbenchLayoutKeys.Read;
        _showMapSource = option.Map && option.Editor == WorkbenchLayoutKeys.Source;
        if (IsInstantEditing) SynchronizeLive();
        NotifyModes();
        // 显式选过即时布局的用户落盘认领标记：缺省反转后只有认领过的 instant 在下次启动被尊重。
        _settings.Update(s => s with
        {
            WorkspaceLayout = id,
            WorkbenchView = _view,
            EditMode = _edit,
            InstantEditOptIn = _edit == WorkbenchLayoutKeys.Instant ? true : s.InstantEditOptIn
        });
        AutoCollapseNavForReading(_view);
        MakeRoomForThreeViewsOnNarrowWindow(id);
    }

    /// <summary>
    /// 评审修订（原型 C2）：阅读模式做减法——进入阅读自动收起文件导航，回到编辑/导图恢复原状。
    /// 只记录「本次阅读由我们收起」的标记：阅读中用户手动展开过（或此前本来就收着），都不再代管。
    /// </summary>
    private bool _readCollapsedNav;

    private void AutoCollapseNavForReading(string view)
    {
        if (view == WorkbenchLayoutKeys.Read)
        {
            if (_layout.IsSidebarVisible)
            {
                _readCollapsedNav = true;
                _layout.CollapseSidebarForLayout();
            }
        }
        else if (_readCollapsedNav)
        {
            _readCollapsedNav = false;
            if (!_layout.IsSidebarVisible) _layout.ToggleSidebar();
        }
    }

    /// <summary>
    /// 原型 workspace.js 的 setLayout：进三视图时若窗口窄于 1250 且文件导航还开着，就替用户收起它并提示一声。
    /// 只在切进 three 的这一刻判定，不盯窗口尺寸——拖窗到 1250 以下不该把用户正在用的导航吃掉。
    /// </summary>
    private void MakeRoomForThreeViewsOnNarrowWindow(string id)
    {
        if (id != WorkbenchLayoutKeys.Three || _layout.WorkspaceWidth >= NarrowThreeViewWindowWidth || !_layout.IsSidebarVisible) return;
        _layout.CollapseSidebarForLayout();
        _toastPublisher.Publish(_localizer.Get(VexL.ToastFileNavCollapsed));
    }

    /// <summary>原型 workspace.js 里三视图让位给内容区的窗口宽度下限。</summary>
    private const double NarrowThreeViewWindowWidth = 1250;
    public void ToggleMapSettings() => ShowMapSettings = !ShowMapSettings;
    public void OpenMapSettings() { ShowMindMap(); ShowMapSettings = true; }
    public void ToggleTypography() => ShowTypography = !ShowTypography;
    public void LocateSelectedSource() { if (SelectedNode is { } node) LocateSource(node); }
    public void LocateSource(MarkdownMindMapNode node)
    {
        ShowSource(); SourceNavigationRequested?.Invoke(this, node);
    }
    public void RestorePreferences(Vex.Core.Models.AppSettings? settings, string view, string edit)
    {
        _edit = edit;
        _summaryLength = Math.Clamp(settings?.MindMapSummaryLength ?? 30, 1, 120);
        _showParagraphs = settings?.MindMapShowParagraphs ?? true;
        _showCode = settings?.MindMapShowCode ?? false;
        _showTables = settings?.MindMapShowTables ?? false;
        _showLists = settings?.MindMapShowLists ?? true;
        foreach (var name in new[] { nameof(SummaryLength), nameof(ShowParagraphs), nameof(ShowCode), nameof(ShowTables), nameof(ShowRichBlocks), nameof(ShowLists) }) this.RaisePropertyChanged(name);
        SelectLayout(settings?.WorkspaceLayout ?? (view == WorkbenchLayoutKeys.Read ? WorkbenchLayoutKeys.Read : view == WorkbenchLayoutKeys.ViewMindMap ? WorkbenchLayoutKeys.Map : edit)); QueueMap();
    }
    private void SelectView(string view)
    {
        ShowTypography = false;
        SelectLayout(view == WorkbenchLayoutKeys.Read ? WorkbenchLayoutKeys.Read : view == WorkbenchLayoutKeys.ViewMindMap ? WorkbenchLayoutKeys.Map : _edit);
    }
    private void NotifyModes()
    {
        foreach (var name in new[] { nameof(WorkspaceLayout), nameof(LayoutOption), nameof(HasEditor), nameof(IsCombined), nameof(IsMapVisible), nameof(ShowMapSource), nameof(EditingHint), nameof(ViewIndicatorMargin), nameof(View), nameof(EditMode), nameof(ViewLabel), nameof(LayoutName), nameof(IsEditing), nameof(IsReading), nameof(IsMindMap), nameof(IsInstantEditing), nameof(IsSourceEditing), nameof(IsSourceVisible), nameof(IsPreviewVisible), nameof(MapColumn), nameof(MapSpan), nameof(SourceColumnWidth), nameof(PreviewColumnWidth), nameof(SplitterWidth), nameof(ShowEditorOptions), nameof(IsEditSegmentActive), nameof(IsReadSegmentActive), nameof(IsMapSegmentActive), nameof(IsMoreSegmentActive), nameof(MoreSegmentLabel) }) this.RaisePropertyChanged(name);
        ApplyLayout();
    }
    private void ApplyLayout()
    {
        _layout.IsThreeViewLayout = WorkspaceLayout == WorkbenchLayoutKeys.Three;
        _layout.IsSourceMode = IsSourceVisible;
        _layout.IsPreviewVisible = IsPreviewVisible;
    }
    private void UpdateMapOptions()
    {
        _settings.Update(s => s with { MindMapSummaryLength = SummaryLength, MindMapShowParagraphs = ShowParagraphs, MindMapShowCode = ShowCode, MindMapShowTables = ShowTables, MindMapShowLists = ShowLists });
        this.RaisePropertyChanged(nameof(MapSummaryLabel));
        this.RaisePropertyChanged(nameof(SummaryPreview));
        this.RaisePropertyChanged(nameof(ShowContentNodes));
        QueueMap();
    }
    private async void QueueMap()
    {
        var version = ++_mapVersion;
        var markdown = _document.Markdown;
        var documentPath = _document.FilePath;
        var title = _document.FilePath is { } path ? Path.GetFileNameWithoutExtension(path) : L(VexL.UntitledDocument);
        var options = new MarkdownMindMapOptions { SummaryLength = SummaryLength, ShowParagraphs = ShowParagraphs, ShowCode = ShowCode, ShowTables = ShowTables, ShowLists = ShowLists };
        // 合并连续输入；AST 在后台构造，结果过期后不进入当前文档。
        await Task.Delay(140);
        if (version != _mapVersion) return;
        var root = await Task.Run(() => MarkdownMindMapDocument.Parse(markdown, title, options));
        await Dispatcher.UIThread.InvokeAsync(() =>
        {
            if (version != _mapVersion) return;
            var sameDocument = _mapDocumentPath == documentPath;
            var selected = sameDocument ? MarkdownMindMapDocument.FindCorrespondingNode(Root, root, SelectedNode) : null;
            if (!sameDocument) Root = null;
            _mapDocumentPath = documentPath;
            _mapMarkdown = markdown;
            Root = root;
            SelectedNode = _pendingChapterStart is { } start ? Flatten(root).FirstOrDefault(node => node.Kind == MarkdownMindMapNodeKind.Heading && node.SourceStart == start) : selected;
            _pendingChapterStart = null;
            this.RaisePropertyChanged(nameof(ImageBasePath));
            this.RaisePropertyChanged(nameof(SummaryPreview));
        }, DispatcherPriority.Background);
    }
    private void RefreshChapterMap()
    {
        ++_mapVersion;
        var markdown = _document.Markdown;
        var title = _document.FilePath is { } path ? Path.GetFileNameWithoutExtension(path) : WorkbenchText.Get("Untitled");
        _mapMarkdown = markdown; _mapDocumentPath = _document.FilePath;
        var root = MarkdownMindMapDocument.Parse(markdown, title, new MarkdownMindMapOptions
        { SummaryLength = SummaryLength, ShowParagraphs = ShowParagraphs, ShowCode = ShowCode, ShowTables = ShowTables, ShowLists = ShowLists });
        var selected = MarkdownMindMapDocument.FindCorrespondingNode(Root, root, SelectedNode);
        Root = root;
        SelectedNode = _pendingChapterStart is { } start ? Flatten(root).FirstOrDefault(node => node.Kind == MarkdownMindMapNodeKind.Heading && node.SourceStart == start) : selected;
        _pendingChapterStart = null;
    }
    /// <summary>即时编辑器挂接通知：宿主模块可在此对编辑器补装能力（如剪贴板图片落盘委托）。</summary>
    public event Action<MarkdownLiveEditorView>? LiveEditorAttached;

    public void AttachLiveEditor(MarkdownLiveEditorView editor)
    {
        if (ReferenceEquals(_live, editor)) return;
        if (_live is not null) { _live.MarkdownChanged -= LiveChanged; _live.SelectionChanged -= LiveSelectionChanged; }
        _live = editor; editor.MarkdownChanged += LiveChanged;
        editor.SelectionChanged += LiveSelectionChanged;
        editor.EnableAutoPair = _display.EnableAutoPair;
        if (_detachedLiveState is { } state && state.Current.Text == _document.Markdown)
        {
            editor.RestoreState(state);
            _liveDocumentPath = _document.FilePath;
        }
        else
        {
            SynchronizeLive();
        }
        _detachedLiveState = null;
        ApplyLiveAppearance();
        LiveEditorAttached?.Invoke(editor);
    }
    public void DetachLiveEditor(MarkdownLiveEditorView editor)
    {
        if (!ReferenceEquals(_live, editor)) return;
        _detachedLiveState = editor.CaptureState();
        editor.MarkdownChanged -= LiveChanged; editor.SelectionChanged -= LiveSelectionChanged; _live = null;
    }
    private void LiveChanged(object? sender, string markdown)
    {
        if (_syncingLive) return;
        var lines = markdown.Count(c => c == '\n') + 1;
        _livePublishing = true;
        try { EventBus.Default.Publish(new MarkdownTextChangedCommand(markdown, 1, 1, lines)); }
        finally { _livePublishing = false; }
    }
    private void LiveSelectionChanged(object? sender, MarkdownCaretEventArgs e)
    {
        if (!_syncingLive && IsInstantEditing && _live is { } live)
            EventBus.Default.Publish(new MarkdownTextChangedCommand(live.Text, e.Line, e.Column, e.LineCount));
    }
    private void SynchronizeLive()
    {
        if (_live is null || !IsInstantEditing) return;
        var sameText = _live.Text == _document.Markdown;
        if (sameText && string.Equals(_live.ImageBasePath, _document.FilePath, StringComparison.Ordinal)) return;
        _syncingLive = true;
        try
        {
            if (sameText) _live.ImageBasePath = _document.FilePath;
            // 空文档必须走整篇重置：空白文档的「光标就位、直接可输」契约挂在 SetText
            // （_pendingBlankFocus → FocusBlock），对齐式改写刻意不抢焦点（预览勾选回写
            // 语义），清空后 active=-1、焦点优雅丢失，直接回车无响应（fix-regression 2.8 钉）。
            // 任务勾选回写的文档永远非空，对齐路径不受影响。
            else if (_document.Markdown.Length > 0 && _liveDocumentPath == _document.FilePath)
                _live.ApplyExternalEdit(_document.Markdown, 0, _live.Text.Length);
            else
                _live.SetText(_document.Markdown, _document.FilePath);
            _liveDocumentPath = _document.FilePath;
        }
        finally { _syncingLive = false; }
    }
    private void ApplyLiveAppearance()
    {
        if (_live is null) return;
        _live.SyntaxOptions = Preferences.SyntaxOptions;
        // 即时视图没有可整篇施加布局缩放的包裹层，库内实时编辑器的行高、标题、块距都按字号派生，
        // 所以这里乘进字号等价于原型的 zoom；阅读窗格相反，行高是绝对值，必须走布局缩放。
        _live.CodeFontSize = Preferences.CodeFontSize * Preferences.ContentZoomFactor;
        _live.CodeWrap = Preferences.CodeWrap;
        _live.EditorFontSize = Preferences.ResolveBodyFontSize(_appearance.TypographyTheme) * Preferences.ContentZoomFactor;
        _live.FontFamily = Preferences.ContentFontFamily;
        _live.TypographyTheme = _appearance.TypographyTheme;
        _live.TypographySize = _appearance.TypographySize;
        _live.DocumentBlockSpacing = 0;
    }
}
