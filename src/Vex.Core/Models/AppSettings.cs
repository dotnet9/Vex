namespace Vex.Core.Models;

public sealed record AppSettings
{
    public string? WorkbenchView { get; init; }
    public string? WorkspaceLayout { get; init; }
    public string? EditMode { get; init; }
        public bool? InstantEditOptIn { get; init; }
    public int? MindMapSummaryLength { get; init; }
    public bool? MindMapShowParagraphs { get; init; }
    public bool? MindMapShowCode { get; init; }
    public bool? MindMapShowTables { get; init; }
    public bool? MindMapShowLists { get; init; }
    public string? ThemeKey { get; init; }

        public string? PaletteKey { get; init; }

    public string? TypographyKey { get; init; }

        public string? UiDensity { get; init; }

        public string? MdSize { get; init; }

    public bool? IsCompactLayout { get; init; }

    public string? CultureName { get; init; }

        public bool? HasExplicitLanguageSelection { get; init; }

    public bool? IsSidebarVisible { get; init; }

        public double? SidebarWidth { get; init; }

    public bool? IsOutlineVisible { get; init; }
    public double? OutlineWidth { get; init; }

        public bool? ShowOutlineNumbers { get; init; }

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

        public bool? EnableAutoPair { get; init; }

    public bool? HasSeenOnboardingGuide { get; init; }

    public string? LastWorkspaceFolderPath { get; init; }
    public string? LastDocumentPath { get; init; }
    public string? ShortcutOverrides { get; init; }

        public IReadOnlyList<string>? WorkspaceExtraFolders { get; init; }

    public double? WindowWidth { get; init; }

    public double? WindowHeight { get; init; }

        public double? WindowX { get; init; }

        public double? WindowY { get; init; }

    public bool? IsWindowMaximized { get; init; }

    public bool? IsMcpServerEnabled { get; init; }

    public string? McpServerHost { get; init; }

    public int? McpServerPort { get; init; }

    public string? McpAuthorizationToken { get; init; }

    public string? McpAccessScope { get; init; }

    public string? McpAllowedWorkspacePath { get; init; }
    public string? McpAllowedRoots { get; init; }

    public bool? McpRequireConfirmation { get; init; }

    public string? AiProviders { get; init; }

    public string? AiActiveProvider { get; init; }

    public string? AiActiveModel { get; init; }

    public double? AiTemperature { get; init; }

    public string? AiPermissionMode { get; init; }

    public string? EditorFontFamily { get; init; }

    public string? WorkbenchLayout { get; init; }

    public IReadOnlyList<string>? WorkspaceRoots { get; init; }

    public string? WorkspaceAssignments { get; init; }
    public string? WorkspaceSorts { get; init; }

    public IReadOnlyList<string>? ExpandedFolders { get; init; }

    public string? FileListKey { get; init; }

    public string? LinkOpenMode { get; init; }
    public string? LinkDirectoryAction { get; init; }

    public string? ExternalEditorPath { get; init; }

    public string? ImagePasteMode { get; init; }

    public bool? MindMapShowBlocks { get; init; }

        public string? MotionMode { get; init; }

        public string? RadiusMode { get; init; }

        public bool? IsFocusMode { get; init; }

        public bool? IsTypewriterMode { get; init; }

    
    public bool? RestoreWorkspace { get; init; }
    public bool? AutoCheckUpdates { get; init; }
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
    public bool? SourceHighlight { get; init; }
    public bool? SyntaxAutoLinks { get; init; }
    public bool? SyntaxSoftBreaks { get; init; }

    public bool? ImageCopy { get; init; }
    public bool? ImageRelative { get; init; }
    public bool? MediaZoom { get; init; }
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
        public double? MapZoom { get; init; }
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
        public string? TemplatesPath { get; init; }
        public string? GitUserName { get; init; }
        public string? GitUserEmail { get; init; }

        public bool? GitAutoCommit { get; init; }

        public int? GitAutoCommitInterval { get; init; }

        public string? GitAutoCommitMessage { get; init; }

    public IReadOnlyList<string>? GitRecentRepos { get; init; }

    public IReadOnlyList<string>? GitRecentBranches { get; init; }

    public double? GitLeftWidth { get; init; }

    public double? GitFilesWidth { get; init; }
}
