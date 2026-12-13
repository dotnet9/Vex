namespace Vex.Core.Models;

public sealed record AppSettings
{
    public string? WorkbenchView { get; init; }
    public string? WorkspaceLayout { get; init; }
    public string? EditMode { get; init; }
    /// <summary>用户在界面上显式选过「即时」编辑形态。2026-12-02 编辑缺省反转为源码后，
    /// 该标记用于区分存量盘上被旧缺省写入的 instant 与用户真实偏好：未认领的 instant 视为未配置。</summary>
    public bool? InstantEditOptIn { get; init; }
    public int? MindMapSummaryLength { get; init; }
    public bool? MindMapShowParagraphs { get; init; }
    public bool? MindMapShowCode { get; init; }
    public bool? MindMapShowTables { get; init; }
    public bool? MindMapShowLists { get; init; }
    public string? ThemeKey { get; init; }

    /// <summary>配色独立于浅色、深色与跟随系统模式。</summary>
    public string? PaletteKey { get; init; }

    public string? TypographyKey { get; init; }

    /// <summary>界面密度三档（compact/normal/relaxed），对应原型 data-density。</summary>
    public string? UiDensity { get; init; }

    /// <summary>Markdown 渲染密度三档（基准正文 13/15/17），对应原型 data-mdsize。</summary>
    public string? MdSize { get; init; }

    public bool? IsCompactLayout { get; init; }

    public string? CultureName { get; init; }

    /// <summary>是否由用户明确选择过界面语言；用于识别旧版本按系统 UI 语言自动写入的 ja-JP。</summary>
    public bool? HasExplicitLanguageSelection { get; init; }

    public bool? IsSidebarVisible { get; init; }

    /// <summary>侧栏宽度（可拖分隔条调整并记忆）。</summary>
    public double? SidebarWidth { get; init; }

    public bool? IsOutlineVisible { get; init; }
    public double? OutlineWidth { get; init; }

    /// <summary>大纲条目前的层级章节序号（1.1、1.1.1）。默认不显示——大纲与正文标题原文一致，
    /// 文章自带序号时不重复；未手写序号的文章可在设置里打开。</summary>
    public bool? ShowOutlineNumbers { get; init; }

    /// <summary>视图分屏比例，按「预设/轴向」记档（原型 vex-design-split-ratio）。</summary>
    public string? ViewSplitRatios { get; init; }
    public bool? FileListView { get; init; }
    public double? FileListFontSize { get; init; }
    public string FileSortKey { get; init; } = "group";
    public string? CollapsedFolders { get; init; }
    public string? CollapsedOutlineSections { get; init; }


    public bool? IsPreviewVisible { get; init; }

    public bool? IsSourceMode { get; init; }

    public bool? IsAlwaysOnTop { get; init; }

    public int? SelectedSidebarTabIndex { get; init; }

    public bool? ShowLineNumbers { get; init; }

    /// <summary>自动配对输入（成对符号插入 / 选区包裹 / 空配对退格删除）。</summary>
    public bool? EnableAutoPair { get; init; }

    public bool? HasSeenOnboardingGuide { get; init; }

    public string? LastWorkspaceFolderPath { get; init; }

    /// <summary>FR-15 多文件夹工作区：附加根路径（首根之外）。</summary>
    public IReadOnlyList<string>? WorkspaceExtraFolders { get; init; }

    public double? WindowWidth { get; init; }

    public double? WindowHeight { get; init; }

    /// <summary>上次正常态窗口左上角（设备像素）；null 时启动居中。</summary>
    public double? WindowX { get; init; }

    /// <summary>上次正常态窗口左上角（设备像素）；null 时启动居中。</summary>
    public double? WindowY { get; init; }

    public bool? IsWindowMaximized { get; init; }

    public bool? IsMcpServerEnabled { get; init; }

    public string? McpServerHost { get; init; }

    public int? McpServerPort { get; init; }

    public string? McpAuthorizationToken { get; init; }

    public string? McpAccessScope { get; init; }

    public string? McpAllowedWorkspacePath { get; init; }

    public bool? McpRequireConfirmation { get; init; }

    /// <summary>界面动效三档（full/reduced/off），对应原型 data-motion；off 即所有过渡立即到位。</summary>
    public string? MotionMode { get; init; }

    /// <summary>界面圆角三档（standard/compact/square），对应原型 data-radius；只缩放控件圆角，不影响尺寸。</summary>
    public string? RadiusMode { get; init; }

    /// <summary>专注模式：隐藏侧栏与状态栏。</summary>
    public bool? IsFocusMode { get; init; }

    /// <summary>打字机模式：光标行垂直居中。</summary>
    public bool? IsTypewriterMode { get; init; }

    // 统一偏好设置；空值沿用升级前默认行为。
    public bool? RestoreWorkspace { get; init; }
    public bool? AutoSave { get; init; }
    public int? AutoSaveDelay { get; init; }
    public bool? RecoveryDrafts { get; init; }
    public string? DefaultEncoding { get; init; }
    public string? DefaultNewline { get; init; }
    public double? BodyFontSize { get; init; }
    public double? CodeFontSize { get; init; }
    public int? IndentSize { get; init; }
    public bool? CodeWrap { get; init; }
    public string? BodyFont { get; init; }
    public bool? SyntaxMath { get; init; }
    public bool? SyntaxChemistry { get; init; }
    public bool? SyntaxDiagrams { get; init; }
    public bool? SyntaxSubscript { get; init; }
    public bool? SyntaxHighlight { get; init; }
    public bool? SyntaxAutoLinks { get; init; }
    public bool? SyntaxSoftBreaks { get; init; }

    public bool? ImageCopy { get; init; }
    public bool? ImageRelative { get; init; }
    public string? ImageFolder { get; init; }
    public bool? WordCountVisible { get; init; }
    public bool? PinEditorToolbar { get; init; }
    public bool? PinReadingToolbar { get; init; }
    public bool? PinMapToolbar { get; init; }
    public string? CustomPalettes { get; init; }
    public string? MindMapLayout { get; init; }
    public string? MindMapStyle { get; init; }
    public string? CustomTypographies { get; init; }
    public double? ContentZoom { get; init; }
    /// <summary>主窗体导图缩放坞的百分比读数（原型 .map-controls，1–200）。</summary>
    public double? MapZoom { get; init; }
    /// <summary>演示正文缩放坞的字号倍率（原型 [data-deck="scale"]，1–2.5）。</summary>
    public double? PresentationScale { get; init; }
    public string? ExportFormat { get; init; }
    public string? ExportFolder { get; init; }
    public bool? ExportOpen { get; init; }
    public bool? HtmlStyle { get; init; }
    public bool? WatermarkPreview { get; init; }
    public string? WatermarkText { get; init; }
    public double? WatermarkOpacity { get; init; }
    public double? WatermarkFontSize { get; init; }
    public string? WatermarkColor { get; init; }
    public int? WatermarkWeight { get; init; }
    public string? PdfSize { get; init; }
    public double? PdfMargin { get; init; }
    /// <summary>用户模板目录；空值用默认 %LocalAppData%/Vex/Templates。</summary>
    public string? TemplatesPath { get; init; }
    /// <summary>Git 提交身份（用户名），提交时补配仓库级 user.name。</summary>
    public string? GitUserName { get; init; }
    /// <summary>Git 提交身份（邮箱）。</summary>
    public string? GitUserEmail { get; init; }

    /// <summary>Git 定时自动提交开关（默认关，原型偏好 Git 页）。</summary>
    public bool? GitAutoCommit { get; init; }

    /// <summary>Git 自动提交间隔（分钟，5~120，默认 30）。</summary>
    public int? GitAutoCommitInterval { get; init; }

    /// <summary>Git 自动提交信息模板，{date} 占位当前时间。</summary>
    public string? GitAutoCommitMessage { get; init; }
}
