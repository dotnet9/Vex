using System.Globalization;
using System.Text.Json;
using Vex.Core.Models;

namespace Vex.Core.Services;

public sealed class AppSettingsStore : IAppSettingsStore
{
    
    
    
    internal static string ConfigFilePathOverride { get; set; } = string.Empty;

    internal static string ConfigFilePath =>
        ConfigFilePathOverride.Length > 0 ? ConfigFilePathOverride : Path.Combine(VexData.Root, "settings.json");

    private const string ThemeKey = nameof(AppSettings.ThemeKey);
    private const string PaletteKey = nameof(AppSettings.PaletteKey);
    private const string TypographyKey = nameof(AppSettings.TypographyKey);
    private const string UiDensity = nameof(AppSettings.UiDensity);
    private const string MdSize = nameof(AppSettings.MdSize);
    private const string IsCompactLayout = nameof(AppSettings.IsCompactLayout);
    private const string CultureName = nameof(AppSettings.CultureName);
    private const string HasExplicitLanguageSelection = nameof(AppSettings.HasExplicitLanguageSelection);
    private const string IsSidebarVisible = nameof(AppSettings.IsSidebarVisible);
    private const string SidebarWidth = nameof(AppSettings.SidebarWidth);
    private const string IsPreviewVisible = nameof(AppSettings.IsPreviewVisible);
    private const string IsSourceMode = nameof(AppSettings.IsSourceMode);
    private const string IsAlwaysOnTop = nameof(AppSettings.IsAlwaysOnTop);
    private const string SelectedSidebarTabIndex = nameof(AppSettings.SelectedSidebarTabIndex);
    private const string ShowLineNumbers = nameof(AppSettings.ShowLineNumbers);
    private const string HasSeenOnboardingGuide = nameof(AppSettings.HasSeenOnboardingGuide);
    private const string LastWorkspaceFolderPath = nameof(AppSettings.LastWorkspaceFolderPath);
    private const string WorkspaceExtraFolders = nameof(AppSettings.WorkspaceExtraFolders);
    private const string WindowWidth = nameof(AppSettings.WindowWidth);
    private const string WindowHeight = nameof(AppSettings.WindowHeight);
    private const string IsWindowMaximized = nameof(AppSettings.IsWindowMaximized);
    private const string WindowX = nameof(AppSettings.WindowX);
    private const string WindowY = nameof(AppSettings.WindowY);
    private const string IsMcpServerEnabled = nameof(AppSettings.IsMcpServerEnabled);
    private const string McpServerHost = nameof(AppSettings.McpServerHost);
    private const string McpServerPort = nameof(AppSettings.McpServerPort);
    private const string McpAuthorizationToken = nameof(AppSettings.McpAuthorizationToken);
    private const string McpAccessScope = nameof(AppSettings.McpAccessScope);
    private const string McpAllowedWorkspacePath = nameof(AppSettings.McpAllowedWorkspacePath);
    private const string McpAllowedRoots = nameof(AppSettings.McpAllowedRoots);
    private const string McpRequireConfirmation = nameof(AppSettings.McpRequireConfirmation);
    private const string AiProviders = nameof(AppSettings.AiProviders);
    private const string AiActiveProvider = nameof(AppSettings.AiActiveProvider);
    private const string AiActiveModel = nameof(AppSettings.AiActiveModel);
    private const string AiTemperature = nameof(AppSettings.AiTemperature);
    private const string AiPermissionMode = nameof(AppSettings.AiPermissionMode);
    private const string WorkbenchView = nameof(AppSettings.WorkbenchView);
    private const string WorkspaceLayout = nameof(AppSettings.WorkspaceLayout);
    private const string EditMode = nameof(AppSettings.EditMode);
    private const string InstantEditOptIn = nameof(AppSettings.InstantEditOptIn);
    private const string MindMapSummaryLength = nameof(AppSettings.MindMapSummaryLength);
    private const string MindMapShowParagraphs = nameof(AppSettings.MindMapShowParagraphs);
    private const string MindMapShowCode = nameof(AppSettings.MindMapShowCode);
    private const string MindMapShowTables = nameof(AppSettings.MindMapShowTables);
    private const string MindMapShowLists = nameof(AppSettings.MindMapShowLists);
    private const string EnableAutoPair = nameof(AppSettings.EnableAutoPair);
    private const string MotionMode = nameof(AppSettings.MotionMode);
    private const string RadiusMode = nameof(AppSettings.RadiusMode);
    private const string IsFocusMode = nameof(AppSettings.IsFocusMode);
    private const string IsTypewriterMode = nameof(AppSettings.IsTypewriterMode);
    private const string IsOutlineVisible = nameof(AppSettings.IsOutlineVisible);
    private const string OutlineWidth = nameof(AppSettings.OutlineWidth);
    private const string ShowOutlineNumbers = nameof(AppSettings.ShowOutlineNumbers);
    private const string ViewSplitRatios = nameof(AppSettings.ViewSplitRatios);
    private const string FileListView = nameof(AppSettings.FileListView);
    private const string FileListFontSize = nameof(AppSettings.FileListFontSize);
    private const string FileSortKey = nameof(AppSettings.FileSortKey);
    private const string CollapsedFolders = nameof(AppSettings.CollapsedFolders);
    private const string CollapsedOutlineSections = nameof(AppSettings.CollapsedOutlineSections);

    private const string RestoreWorkspace = nameof(AppSettings.RestoreWorkspace);
    private const string AutoCheckUpdates = nameof(AppSettings.AutoCheckUpdates);
    private const string LastDocumentPath = nameof(AppSettings.LastDocumentPath);
    private const string ShortcutOverrides = nameof(AppSettings.ShortcutOverrides);
    private const string AutoSave = nameof(AppSettings.AutoSave);
    private const string AutoSaveDelay = nameof(AppSettings.AutoSaveDelay);
    private const string RecoveryDrafts = nameof(AppSettings.RecoveryDrafts);
    private const string DefaultEncoding = nameof(AppSettings.DefaultEncoding);
    private const string DefaultNewline = nameof(AppSettings.DefaultNewline);
    private const string BodyFontSize = nameof(AppSettings.BodyFontSize);
    private const string CodeFontSize = nameof(AppSettings.CodeFontSize);
    private const string IndentSize = nameof(AppSettings.IndentSize);
    private const string CodeWrap = nameof(AppSettings.CodeWrap);
    private const string BodyFont = nameof(AppSettings.BodyFont);
    private const string SyntaxMath = nameof(AppSettings.SyntaxMath);
    private const string SyntaxChemistry = nameof(AppSettings.SyntaxChemistry);
    private const string SyntaxDiagrams = nameof(AppSettings.SyntaxDiagrams);
    private const string SyntaxSubscript = nameof(AppSettings.SyntaxSubscript);
    private const string SyntaxHighlight = nameof(AppSettings.SyntaxHighlight);
    private const string SourceHighlight = nameof(AppSettings.SourceHighlight);
    private const string SyntaxAutoLinks = nameof(AppSettings.SyntaxAutoLinks);
    private const string SyntaxSoftBreaks = nameof(AppSettings.SyntaxSoftBreaks);
    private const string ImageCopy = nameof(AppSettings.ImageCopy);
    private const string ImageRelative = nameof(AppSettings.ImageRelative);
    private const string MediaZoom = nameof(AppSettings.MediaZoom);
    private const string ImageFolder = nameof(AppSettings.ImageFolder);
    private const string WordCountVisible = nameof(AppSettings.WordCountVisible);
    private const string ContentZoom = nameof(AppSettings.ContentZoom);
    private const string MapZoom = nameof(AppSettings.MapZoom);
    private const string PresentationScale = nameof(AppSettings.PresentationScale);
    private const string ExportFormat = nameof(AppSettings.ExportFormat);
    private const string ExportFolder = nameof(AppSettings.ExportFolder);
    private const string TemplatesPath = nameof(AppSettings.TemplatesPath);
    private const string GitUserName = nameof(AppSettings.GitUserName);
    private const string GitUserEmail = nameof(AppSettings.GitUserEmail);
    private const string GitAutoCommit = nameof(AppSettings.GitAutoCommit);
    private const string GitAutoCommitInterval = nameof(AppSettings.GitAutoCommitInterval);
    private const string GitAutoCommitMessage = nameof(AppSettings.GitAutoCommitMessage);
    private const string GitRecentRepos = nameof(AppSettings.GitRecentRepos);
    private const string GitRecentBranches = nameof(AppSettings.GitRecentBranches);
    private const string GitLeftWidth = nameof(AppSettings.GitLeftWidth);
    private const string GitFilesWidth = nameof(AppSettings.GitFilesWidth);
    private const string ExportOpen = nameof(AppSettings.ExportOpen);
    private const string HtmlStyle = nameof(AppSettings.HtmlStyle);
    private const string WatermarkPreview = nameof(AppSettings.WatermarkPreview);
    private const string WatermarkText = nameof(AppSettings.WatermarkText);
    private const string WatermarkOpacity = nameof(AppSettings.WatermarkOpacity);
    private const string WatermarkFontSize = nameof(AppSettings.WatermarkFontSize);
    private const string WatermarkColor = nameof(AppSettings.WatermarkColor);
    private const string WatermarkWeight = nameof(AppSettings.WatermarkWeight);
    private const string CustomPalettes = nameof(AppSettings.CustomPalettes);
    private const string MindMapLayout = nameof(AppSettings.MindMapLayout);
    private const string MindMapStyle = nameof(AppSettings.MindMapStyle);
    private const string CustomTypographies = nameof(AppSettings.CustomTypographies);
    private const string PdfSize = nameof(AppSettings.PdfSize);
    private const string PdfMargin = nameof(AppSettings.PdfMargin);
    private const string EditorFontFamily = nameof(AppSettings.EditorFontFamily);
    private const string WorkbenchLayout = nameof(AppSettings.WorkbenchLayout);
    private const string WorkspaceRoots = nameof(AppSettings.WorkspaceRoots);
    private const string WorkspaceAssignments = nameof(AppSettings.WorkspaceAssignments);
    private const string WorkspaceSorts = nameof(AppSettings.WorkspaceSorts);
    private const string ExpandedFolders = nameof(AppSettings.ExpandedFolders);
    private const string FileListKey = nameof(AppSettings.FileListKey);
    private const string LinkOpenMode = nameof(AppSettings.LinkOpenMode);
    private const string LinkDirectoryAction = nameof(AppSettings.LinkDirectoryAction);
    private const string ExternalEditorPath = nameof(AppSettings.ExternalEditorPath);
    private const string ImagePasteMode = nameof(AppSettings.ImagePasteMode);
    private const string MindMapShowBlocks = nameof(AppSettings.MindMapShowBlocks);

    public static AppSettingsStore Shared { get; } = new();

    internal static void ResetForTests() => Shared._settings = null;

    private readonly object _syncRoot = new();
    private AppSettings? _settings;

    public AppSettings Current
    {
        get
        {
            lock (_syncRoot)
            {
                _settings ??= Load();
                return _settings;
            }
        }
    }

        private static readonly Mutex ConfigMutex = new(initiallyOwned: false, @"Local\Vex.AppSettings.Write");

    public AppSettings Update(Func<AppSettings, AppSettings> update)
    {
        lock (_syncRoot)
        {
            
            
            
            Mutex? crossProcess = null;
            try
            {
                crossProcess = ConfigMutex;
                if (!crossProcess.WaitOne(TimeSpan.FromSeconds(2)))
                {
                    crossProcess = null; 
                }
            }
            catch (AbandonedMutexException ex)
            {
                CodeWF.Toolkit.Logging.Logger.Warn($"[AppSettingsStore] {ex}", ex);
                
            }
            try
            {
                var latest = Load();
                _settings = update(latest);
                Save(_settings);
                return _settings;
            }
            finally
            {
                crossProcess?.ReleaseMutex();
            }
        }
    }

    private static AppSettings Load()
    {
        var configuration = ReadConfiguration();
        return new AppSettings
        {
            IsOutlineVisible = Get<bool?>(configuration, IsOutlineVisible),
            OutlineWidth = Get<double?>(configuration, OutlineWidth),
            ShowOutlineNumbers = Get<bool?>(configuration, ShowOutlineNumbers),
            ViewSplitRatios = Get<string>(configuration, ViewSplitRatios),
            FileListView = Get<bool?>(configuration, FileListView),
            FileListFontSize = Get<double?>(configuration, FileListFontSize),
            FileSortKey = Get<string>(configuration, FileSortKey) ?? "group",
            CollapsedFolders = Get<string>(configuration, CollapsedFolders),
            CollapsedOutlineSections = Get<string>(configuration, CollapsedOutlineSections),
            RestoreWorkspace = Get<bool?>(configuration, RestoreWorkspace),
            AutoCheckUpdates = Get<bool?>(configuration, AutoCheckUpdates),
            LastDocumentPath = Get<string>(configuration, LastDocumentPath),
            ShortcutOverrides = Get<string>(configuration, ShortcutOverrides),
            AutoSave = Get<bool?>(configuration, AutoSave),
            AutoSaveDelay = Get<int?>(configuration, AutoSaveDelay),
            RecoveryDrafts = Get<bool?>(configuration, RecoveryDrafts),
            DefaultEncoding = Choice(configuration, DefaultEncoding, "utf-8", "utf-8-bom", "GB18030", "gbk"),
            DefaultNewline = Choice(configuration, DefaultNewline, "system", "LF", "CRLF", "lf", "crlf"),
            BodyFontSize = Get<double?>(configuration, BodyFontSize),
            CodeFontSize = Get<double?>(configuration, CodeFontSize),
            IndentSize = Get<int?>(configuration, IndentSize),
            CodeWrap = Get<bool?>(configuration, CodeWrap),
            BodyFont = FontFamilyChoice(configuration, BodyFont),
            SyntaxMath = Get<bool?>(configuration, SyntaxMath),
            SyntaxChemistry = Get<bool?>(configuration, SyntaxChemistry),
            SyntaxDiagrams = Get<bool?>(configuration, SyntaxDiagrams),
            SyntaxSubscript = Get<bool?>(configuration, SyntaxSubscript),
            SyntaxHighlight = Get<bool?>(configuration, SyntaxHighlight),
            SourceHighlight = Get<bool?>(configuration, SourceHighlight),
            SyntaxAutoLinks = Get<bool?>(configuration, SyntaxAutoLinks),
            SyntaxSoftBreaks = Get<bool?>(configuration, SyntaxSoftBreaks),
            ImageCopy = Get<bool?>(configuration, ImageCopy),
            ImageRelative = Get<bool?>(configuration, ImageRelative),
            MediaZoom = Get<bool?>(configuration, MediaZoom),
            ImageFolder = Get<string>(configuration, ImageFolder) ?? "assets",
            WordCountVisible = Get<bool?>(configuration, WordCountVisible),
            ContentZoom = Get<double?>(configuration, ContentZoom),
            MapZoom = Get<double?>(configuration, MapZoom),
            PresentationScale = Get<double?>(configuration, PresentationScale),
            ExportFormat = Choice(configuration, ExportFormat, "HTML", "HTML", "PDF", "Markdown", "PNG", "Word", "PPTX", "EPUB"),
            ExportFolder = Get<string>(configuration, ExportFolder),
        TemplatesPath = Get<string>(configuration, TemplatesPath),
        GitUserName = Get<string>(configuration, GitUserName),
        GitUserEmail = Get<string>(configuration, GitUserEmail),
            GitAutoCommit = Get<bool?>(configuration, GitAutoCommit),
            GitAutoCommitInterval = Get<int?>(configuration, GitAutoCommitInterval),
            GitAutoCommitMessage = Get<string>(configuration, GitAutoCommitMessage),
            GitRecentRepos = GetList<string>(configuration, GitRecentRepos),
            GitRecentBranches = GetList<string>(configuration, GitRecentBranches),
            GitLeftWidth = Get<double?>(configuration, GitLeftWidth),
            GitFilesWidth = Get<double?>(configuration, GitFilesWidth),
            ExportOpen = Get<bool?>(configuration, ExportOpen),
            HtmlStyle = Get<bool?>(configuration, HtmlStyle),
            WatermarkPreview = Get<bool?>(configuration, WatermarkPreview),
            WatermarkText = Get<string?>(configuration, WatermarkText) ?? Lang.T(Lang.Export.BrandName),
            WatermarkOpacity = Get<double?>(configuration, WatermarkOpacity),
            WatermarkFontSize = Get<double?>(configuration, WatermarkFontSize),
            WatermarkColor = Get<string?>(configuration, WatermarkColor),
            WatermarkWeight = Get<int?>(configuration, WatermarkWeight),
            CustomPalettes = Get<string?>(configuration, CustomPalettes),
            MindMapLayout = Get<string?>(configuration, MindMapLayout),
            MindMapStyle = Get<string?>(configuration, MindMapStyle),
            CustomTypographies = Get<string?>(configuration, CustomTypographies),
            PdfSize = Choice(configuration, PdfSize, "A4", "Letter", "A5"),
            PdfMargin = Get<double?>(configuration, PdfMargin),
            ThemeKey = Get<string>(configuration, ThemeKey),
            PaletteKey = Get<string>(configuration, PaletteKey),
            TypographyKey = Get<string>(configuration, TypographyKey),
            UiDensity = Choice(configuration, UiDensity, "normal", "compact", "normal", "relaxed"),
            MdSize = Choice(configuration, MdSize, "normal", "compact", "normal", "relaxed"),
            IsCompactLayout = Get<bool?>(configuration, IsCompactLayout),
            CultureName = Get<string>(configuration, CultureName),
            HasExplicitLanguageSelection = Get<bool?>(configuration, HasExplicitLanguageSelection),
            IsSidebarVisible = Get<bool?>(configuration, IsSidebarVisible),
            SidebarWidth = Get<double?>(configuration, SidebarWidth),
            IsPreviewVisible = Get<bool?>(configuration, IsPreviewVisible),
            IsSourceMode = Get<bool?>(configuration, IsSourceMode),
            IsAlwaysOnTop = Get<bool?>(configuration, IsAlwaysOnTop),
            SelectedSidebarTabIndex = Get<int?>(configuration, SelectedSidebarTabIndex),
            ShowLineNumbers = Get<bool?>(configuration, ShowLineNumbers),
            HasSeenOnboardingGuide = Get<bool?>(configuration, HasSeenOnboardingGuide),
            LastWorkspaceFolderPath = Get<string>(configuration, LastWorkspaceFolderPath),
            WorkspaceExtraFolders = GetList<string>(configuration, WorkspaceExtraFolders),
            WindowWidth = Get<double?>(configuration, WindowWidth),
            WindowHeight = Get<double?>(configuration, WindowHeight),
            IsWindowMaximized = Get<bool?>(configuration, IsWindowMaximized),
            WindowX = Get<double?>(configuration, WindowX),
            WindowY = Get<double?>(configuration, WindowY),
            IsMcpServerEnabled = Get<bool?>(configuration, IsMcpServerEnabled),
            McpServerHost = Get<string>(configuration, McpServerHost),
            McpServerPort = Get<int?>(configuration, McpServerPort),
            McpAuthorizationToken = LoadSecret(Get<string>(configuration, McpAuthorizationToken)),
            McpAccessScope = Get<string>(configuration, McpAccessScope),
            McpAllowedWorkspacePath = Get<string>(configuration, McpAllowedWorkspacePath),
            McpAllowedRoots = Get<string>(configuration, McpAllowedRoots),
            McpRequireConfirmation = Get<bool?>(configuration, McpRequireConfirmation),
            AiProviders = LoadSecret(Get<string>(configuration, AiProviders)),
            AiActiveProvider = Get<string>(configuration, AiActiveProvider),
            AiActiveModel = Get<string>(configuration, AiActiveModel),
            AiTemperature = Get<double?>(configuration, AiTemperature),
            AiPermissionMode = Get<string>(configuration, AiPermissionMode),
            EditorFontFamily = Get<string>(configuration, EditorFontFamily),
            WorkbenchLayout = Get<string>(configuration, WorkbenchLayout),
            WorkspaceRoots = GetList<string>(configuration, WorkspaceRoots),
            WorkspaceAssignments = Get<string>(configuration, WorkspaceAssignments),
            WorkspaceSorts = Get<string>(configuration, WorkspaceSorts),
            ExpandedFolders = GetList<string>(configuration, ExpandedFolders),
            FileListKey = Get<string>(configuration, FileListKey),
            LinkOpenMode = Get<string>(configuration, LinkOpenMode) ?? Get<string>(configuration, "LinkFileAction") switch
            {
                "inapp" => "app",
                var mode => mode
            },
            LinkDirectoryAction = Get<string>(configuration, LinkDirectoryAction),
            ExternalEditorPath = Get<string>(configuration, ExternalEditorPath) ?? Get<string>(configuration, "LinkExternalEditorPath"),
            ImagePasteMode = Get<string>(configuration, ImagePasteMode),
            MindMapShowBlocks = Get<bool?>(configuration, MindMapShowBlocks),
            WorkbenchView = Get<string>(configuration, WorkbenchView),
            WorkspaceLayout = Get<string>(configuration, WorkspaceLayout),
            EditMode = Get<string>(configuration, EditMode),
            InstantEditOptIn = Get<bool?>(configuration, InstantEditOptIn),
            MindMapSummaryLength = Get<int?>(configuration, MindMapSummaryLength),
            MindMapShowParagraphs = Get<bool?>(configuration, MindMapShowParagraphs),
            MindMapShowCode = Get<bool?>(configuration, MindMapShowCode),
            MindMapShowTables = Get<bool?>(configuration, MindMapShowTables),
            MindMapShowLists = Get<bool?>(configuration, MindMapShowLists),
            EnableAutoPair = Get<bool?>(configuration, EnableAutoPair),
            MotionMode = Choice(configuration, MotionMode, "full", "full", "reduced", "off"),
            RadiusMode = Choice(configuration, RadiusMode, "standard", "standard", "compact", "square"),
            IsFocusMode = Get<bool?>(configuration, IsFocusMode),
            IsTypewriterMode = Get<bool?>(configuration, IsTypewriterMode)
        };
    }

    private static void Save(AppSettings settings)
    {
        try
        {
            Persist(new Dictionary<string, object?>
            {
                [IsOutlineVisible] = settings.IsOutlineVisible,
                [OutlineWidth] = settings.OutlineWidth,
                [ShowOutlineNumbers] = settings.ShowOutlineNumbers,
                [ViewSplitRatios] = settings.ViewSplitRatios,
                [FileListView] = settings.FileListView,
                [FileListFontSize] = settings.FileListFontSize,
                [FileSortKey] = settings.FileSortKey,
                [CollapsedFolders] = settings.CollapsedFolders,
                [CollapsedOutlineSections] = settings.CollapsedOutlineSections,
                [RestoreWorkspace] = settings.RestoreWorkspace,
                [AutoCheckUpdates] = settings.AutoCheckUpdates,
                [LastDocumentPath] = settings.LastDocumentPath,
                [ShortcutOverrides] = settings.ShortcutOverrides,
                [AutoSave] = settings.AutoSave,
                [AutoSaveDelay] = settings.AutoSaveDelay,
                [RecoveryDrafts] = settings.RecoveryDrafts,
                [DefaultEncoding] = settings.DefaultEncoding,
                [DefaultNewline] = settings.DefaultNewline,
                [BodyFontSize] = settings.BodyFontSize,
                [CodeFontSize] = settings.CodeFontSize,
                [IndentSize] = settings.IndentSize,
                [CodeWrap] = settings.CodeWrap,
                [BodyFont] = settings.BodyFont,
                [SyntaxMath] = settings.SyntaxMath,
                [SyntaxChemistry] = settings.SyntaxChemistry,
                [SyntaxDiagrams] = settings.SyntaxDiagrams,
                [SyntaxSubscript] = settings.SyntaxSubscript,
                [SyntaxHighlight] = settings.SyntaxHighlight,
                [SourceHighlight] = settings.SourceHighlight,
                [SyntaxAutoLinks] = settings.SyntaxAutoLinks,
                [SyntaxSoftBreaks] = settings.SyntaxSoftBreaks,
                [ImageCopy] = settings.ImageCopy,
                [ImageRelative] = settings.ImageRelative,
                [MediaZoom] = settings.MediaZoom,
                [ImageFolder] = settings.ImageFolder,
                [WordCountVisible] = settings.WordCountVisible,
                [ContentZoom] = settings.ContentZoom,
                [MapZoom] = settings.MapZoom,
                [PresentationScale] = settings.PresentationScale,
                [ExportFormat] = settings.ExportFormat,
                [ExportFolder] = settings.ExportFolder,
        [TemplatesPath] = settings.TemplatesPath,
        [GitUserName] = settings.GitUserName,
        [GitUserEmail] = settings.GitUserEmail,
                [GitAutoCommit] = settings.GitAutoCommit,
                [GitAutoCommitInterval] = settings.GitAutoCommitInterval,
                [GitAutoCommitMessage] = settings.GitAutoCommitMessage,
                [GitRecentRepos] = settings.GitRecentRepos is { } repos ? string.Join(";", repos) : null,
                [GitRecentBranches] = settings.GitRecentBranches is { } branches ? string.Join(";", branches) : null,
                [GitLeftWidth] = settings.GitLeftWidth,
                [GitFilesWidth] = settings.GitFilesWidth,
                [ExportOpen] = settings.ExportOpen,
                [HtmlStyle] = settings.HtmlStyle,
                [WatermarkPreview] = settings.WatermarkPreview,
                [WatermarkText] = settings.WatermarkText,
                [WatermarkOpacity] = settings.WatermarkOpacity,
                [WatermarkFontSize] = settings.WatermarkFontSize,
                [WatermarkColor] = settings.WatermarkColor,
                [WatermarkWeight] = settings.WatermarkWeight,
                [CustomPalettes] = settings.CustomPalettes,
                [MindMapLayout] = settings.MindMapLayout,
                [MindMapStyle] = settings.MindMapStyle,
                [CustomTypographies] = settings.CustomTypographies,
                [PdfSize] = settings.PdfSize,
                [PdfMargin] = settings.PdfMargin,
                [ThemeKey] = settings.ThemeKey,
                [PaletteKey] = settings.PaletteKey,
                [TypographyKey] = settings.TypographyKey,
                [UiDensity] = settings.UiDensity,
                [MdSize] = settings.MdSize,
                [IsCompactLayout] = settings.IsCompactLayout,
                [CultureName] = settings.CultureName,
                [HasExplicitLanguageSelection] = settings.HasExplicitLanguageSelection,
                [IsSidebarVisible] = settings.IsSidebarVisible,
                [SidebarWidth] = settings.SidebarWidth,
                [IsPreviewVisible] = settings.IsPreviewVisible,
                [IsSourceMode] = settings.IsSourceMode,
                [IsAlwaysOnTop] = settings.IsAlwaysOnTop,
                [SelectedSidebarTabIndex] = settings.SelectedSidebarTabIndex,
                [ShowLineNumbers] = settings.ShowLineNumbers,
                [HasSeenOnboardingGuide] = settings.HasSeenOnboardingGuide,
                [LastWorkspaceFolderPath] = settings.LastWorkspaceFolderPath,
                [WorkspaceExtraFolders] = settings.WorkspaceExtraFolders,
                [WindowWidth] = settings.WindowWidth,
                [WindowHeight] = settings.WindowHeight,
                [IsWindowMaximized] = settings.IsWindowMaximized,
                [WindowX] = settings.WindowX,
                [WindowY] = settings.WindowY,
                [IsMcpServerEnabled] = settings.IsMcpServerEnabled,
                [McpServerHost] = settings.McpServerHost,
                [McpServerPort] = settings.McpServerPort,
                [McpAuthorizationToken] = SaveSecret(settings.McpAuthorizationToken),
                [McpAccessScope] = settings.McpAccessScope,
                [McpAllowedWorkspacePath] = settings.McpAllowedWorkspacePath,
                [McpAllowedRoots] = settings.McpAllowedRoots,
                [McpRequireConfirmation] = settings.McpRequireConfirmation,
                [AiProviders] = SaveSecret(settings.AiProviders),
                [AiActiveProvider] = settings.AiActiveProvider,
                [AiActiveModel] = settings.AiActiveModel,
                [AiTemperature] = settings.AiTemperature,
                [AiPermissionMode] = settings.AiPermissionMode,
                [EditorFontFamily] = settings.EditorFontFamily,
                [WorkbenchLayout] = settings.WorkbenchLayout,
                [WorkspaceRoots] = settings.WorkspaceRoots is { } roots ? string.Join(";", roots) : null,
                [WorkspaceAssignments] = settings.WorkspaceAssignments,
                [WorkspaceSorts] = settings.WorkspaceSorts,
                [ExpandedFolders] = settings.ExpandedFolders is { } folders ? string.Join(";", folders) : null,
                [FileListKey] = settings.FileListKey,
                [LinkOpenMode] = settings.LinkOpenMode,
                [LinkDirectoryAction] = settings.LinkDirectoryAction,
                [ExternalEditorPath] = settings.ExternalEditorPath,
                [ImagePasteMode] = settings.ImagePasteMode,
                [MindMapShowBlocks] = settings.MindMapShowBlocks,
                [WorkbenchView] = settings.WorkbenchView,
                [WorkspaceLayout] = settings.WorkspaceLayout,
                [EditMode] = settings.EditMode,
                [InstantEditOptIn] = settings.InstantEditOptIn,
                [MindMapSummaryLength] = settings.MindMapSummaryLength,
                [MindMapShowParagraphs] = settings.MindMapShowParagraphs,
                [MindMapShowCode] = settings.MindMapShowCode,
                [MindMapShowTables] = settings.MindMapShowTables,
                [MindMapShowLists] = settings.MindMapShowLists,
                [EnableAutoPair] = settings.EnableAutoPair,
                [MotionMode] = settings.MotionMode,
                [RadiusMode] = settings.RadiusMode,
                [IsFocusMode] = settings.IsFocusMode,
                [IsTypewriterMode] = settings.IsTypewriterMode
            });
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or JsonException or NotSupportedException)
        {
            CodeWF.Toolkit.Logging.Logger.Warn($"[Settings.Save] {ex.Message}", ex);
        }
    }

        private static IReadOnlyDictionary<string, string> ReadConfiguration()
    {
        var path = ConfigFilePath;
        if (!File.Exists(path)) return new Dictionary<string, string>();
        for (var attempt = 0; ; attempt++)
        {
            try
            {
                return JsonSerializer.Deserialize(File.ReadAllText(path), AppSettingsJsonContext.Default.DictionaryStringString)
                    ?? new Dictionary<string, string>(StringComparer.Ordinal);
            }
            catch (Exception ex) when (attempt < 4 && ex is IOException or UnauthorizedAccessException)
            {
                System.Threading.Thread.Sleep(40 * (attempt + 1));
            }
            catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or JsonException)
            {
                Quarantine(path);
                CodeWF.Toolkit.Logging.Logger.Warn($"[Settings.Load] 读取失败，已隔离原文件并回退默认配置：{ex.Message}", ex);
                return new Dictionary<string, string>();
            }
        }
    }

    private static void Quarantine(string path)
    {
        try
        {
            var quarantine = path + ".recovery-" + DateTime.Now.ToString("yyyyMMddHHmmss", System.Globalization.CultureInfo.InvariantCulture) + ".json";
            File.Copy(path, quarantine, overwrite: true);
            CodeWF.Toolkit.Logging.Logger.Warn($"[Settings.Load] 原文件已备份至 {quarantine}");
        }
        catch (Exception copyError)
        {
            CodeWF.Toolkit.Logging.Logger.Warn($"[Settings.Load] 损坏文件备份失败：{copyError.Message}", copyError);
        }
    }

        private static void Persist(Dictionary<string, object?> values)
    {
        var path = ConfigFilePath;
        Directory.CreateDirectory(Path.GetDirectoryName(path)!);
        var payload = new Dictionary<string, string>(values.Count, StringComparer.Ordinal);
        foreach (var (key, value) in values)
        {
            if (value is null) continue;
            payload[key] = Convert.ToString(value, CultureInfo.InvariantCulture) ?? string.Empty;
        }

        var temporary = path + ".tmp";
        File.WriteAllText(temporary, JsonSerializer.Serialize(payload, AppSettingsJsonContext.Default.DictionaryStringString));
        File.Move(temporary, path, overwrite: true);
    }

    private static string Choice(IReadOnlyDictionary<string, string> configuration, string key, string fallback, params string[] values)
    {
        var value = Get<string>(configuration, key);
        return value is not null && values.Contains(value, StringComparer.Ordinal) ? value : fallback;
    }

    private static string FontFamilyChoice(IReadOnlyDictionary<string, string> configuration, string key)
    {
        var value = Get<string>(configuration, key);
        if (string.IsNullOrWhiteSpace(value)) return "system";
        var normalized = value.Trim().Trim('\'', '"');
        return normalized is "system" or "serif" or "mono" ? normalized : normalized;
    }

    private static IReadOnlyList<T>? GetList<T>(IReadOnlyDictionary<string, string> configuration, string key)
    {
        var raw = Get<string>(configuration, key);
        if (string.IsNullOrWhiteSpace(raw)) return null;
        return raw.Split(new[] { ";" }, StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries).Cast<T>().ToList();
    }
    private static T? Get<T>(IReadOnlyDictionary<string, string> configuration, string key)
    {
        if (!configuration.TryGetValue(key, out var raw) || raw.Length == 0) return default;
        try
        {
            if (typeof(T) == typeof(bool?)) return (T?)(object?)(bool.TryParse(raw, out var flag) ? flag : null);
            if (typeof(T) == typeof(int?)) return (T?)(object?)(int.TryParse(raw, NumberStyles.Integer, CultureInfo.InvariantCulture, out var number) ? number : null);
            if (typeof(T) == typeof(double?)) return (T?)(object?)(double.TryParse(raw, NumberStyles.Float, CultureInfo.InvariantCulture, out var real) ? real : null);
            if (typeof(T) == typeof(string)) return (T?)(object)raw;
        }
        catch (FormatException ex)
        {
            CodeWF.Toolkit.Logging.Logger.Debug($"[AppSettingsStore] {ex}");
            return default;
        }

        return default;
    }

        private const string SecretPrefix = "dpapi:";

    private static string? LoadSecret(string? stored)
    {
        if (string.IsNullOrEmpty(stored)) return stored;
        if (!stored.StartsWith(SecretPrefix, StringComparison.Ordinal)) return stored;
        try
        {
            var bytes = Convert.FromBase64String(stored[SecretPrefix.Length..]);
            return System.Text.Encoding.UTF8.GetString(
                OperatingSystem.IsWindows()
                    ? System.Security.Cryptography.ProtectedData.Unprotect(bytes, null, System.Security.Cryptography.DataProtectionScope.CurrentUser)
                    : bytes);
        }
        catch (Exception ex)
        {
            CodeWF.Toolkit.Logging.Logger.Warn($"[AppSettingsStore] {ex}", ex);
            
            return null;
        }
    }

    private static string? SaveSecret(string? plain)
    {
        if (string.IsNullOrEmpty(plain)) return plain;
        if (plain.StartsWith(SecretPrefix, StringComparison.Ordinal)) return plain; 
        var bytes = System.Text.Encoding.UTF8.GetBytes(plain);
        var protectedBytes = OperatingSystem.IsWindows()
            ? System.Security.Cryptography.ProtectedData.Protect(bytes, null, System.Security.Cryptography.DataProtectionScope.CurrentUser)
            : bytes;
        return SecretPrefix + Convert.ToBase64String(protectedBytes);
    }
}
