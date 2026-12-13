using System.Globalization;
using System.Text.Json;
using Vex.Core.Models;

namespace Vex.Core.Services;

public sealed class AppSettingsStore : IAppSettingsStore
{
    // 配置位置：用户数据目录（%LOCALAPPDATA%/Vex/settings.json）。不再写入应用目录旁的
    // Vex.dll.config（exe-config 约定会随输出目录分裂、装进系统目录还有写权限问题）。
    // 测试经 ConfigFilePathOverride 重定向到临时目录；不做旧文件迁移。
    internal static string ConfigFilePathOverride { get; set; } = string.Empty;

    internal static string ConfigFilePath =>
        ConfigFilePathOverride.Length > 0 ? ConfigFilePathOverride : Path.Combine(
            Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "Vex", "settings.json");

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
    private const string McpRequireConfirmation = nameof(AppSettings.McpRequireConfirmation);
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
    private const string SyntaxAutoLinks = nameof(AppSettings.SyntaxAutoLinks);
    private const string SyntaxSoftBreaks = nameof(AppSettings.SyntaxSoftBreaks);
    private const string ImageCopy = nameof(AppSettings.ImageCopy);
    private const string ImageRelative = nameof(AppSettings.ImageRelative);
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

    /// <summary>跨进程配置互斥（验收项「配置只有进程内锁」收敛）：多实例并存的读-改-写
    /// 在同一命名互斥体下串行，消除"实例 A 读盘 → 实例 B 写盘 → 实例 A 写盘"丢键窗口。
    /// 互斥体按用户会话命名（配置本就按用户目录存取）；等待超时回落进程内锁路径，
    /// 死锁不会卡住 UI（极小概率的并发竞争最多丢一次更新，与未加锁前一致）。</summary>
    private static readonly Mutex ConfigMutex = new(initiallyOwned: false, @"Local\Vex.AppSettings.Write");

    public AppSettings Update(Func<AppSettings, AppSettings> update)
    {
        lock (_syncRoot)
        {
            // 以磁盘最新配置为基准做读-改-写合并：Update 调用点均为 with{指定键} 的部分更新，
            // 其余键保留磁盘现状。此前以内存快照全量覆盖保存，多实例并存或配置文件被外部
            // 修改后，任一实例退出都会用过期快照覆盖全部键（MCP 开关/Token 因此丢失）。
            Mutex? crossProcess = null;
            try
            {
                crossProcess = ConfigMutex;
                if (!crossProcess.WaitOne(TimeSpan.FromSeconds(2)))
                {
                    crossProcess = null; // 超时不阻塞 UI：退化为进程内锁路径
                }
            }
            catch (AbandonedMutexException ex)
            {
                CodeWF.Toolkit.Logging.Logger.Warn($"[AppSettingsStore] {ex}", ex);
                // 上个持有者异常退出：互斥体已归我们所有，继续正常流程。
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
            AutoSave = Get<bool?>(configuration, AutoSave),
            AutoSaveDelay = Get<int?>(configuration, AutoSaveDelay),
            RecoveryDrafts = Get<bool?>(configuration, RecoveryDrafts),
            DefaultEncoding = Choice(configuration, DefaultEncoding, "utf-8", "utf-8-bom", "GB18030"),
            DefaultNewline = Choice(configuration, DefaultNewline, "system", "LF", "CRLF"),
            BodyFontSize = Get<double?>(configuration, BodyFontSize),
            CodeFontSize = Get<double?>(configuration, CodeFontSize),
            IndentSize = Get<int?>(configuration, IndentSize),
            CodeWrap = Get<bool?>(configuration, CodeWrap),
            BodyFont = Choice(configuration, BodyFont, "system", "serif", "mono"),
            SyntaxMath = Get<bool?>(configuration, SyntaxMath),
            SyntaxChemistry = Get<bool?>(configuration, SyntaxChemistry),
            SyntaxDiagrams = Get<bool?>(configuration, SyntaxDiagrams),
            SyntaxSubscript = Get<bool?>(configuration, SyntaxSubscript),
            SyntaxHighlight = Get<bool?>(configuration, SyntaxHighlight),
            SyntaxAutoLinks = Get<bool?>(configuration, SyntaxAutoLinks),
            SyntaxSoftBreaks = Get<bool?>(configuration, SyntaxSoftBreaks),
            ImageCopy = Get<bool?>(configuration, ImageCopy),
            ImageRelative = Get<bool?>(configuration, ImageRelative),
            ImageFolder = Get<string>(configuration, ImageFolder) ?? "assets",
            WordCountVisible = Get<bool?>(configuration, WordCountVisible),
            ContentZoom = Get<double?>(configuration, ContentZoom),
            MapZoom = Get<double?>(configuration, MapZoom),
            PresentationScale = Get<double?>(configuration, PresentationScale),
            ExportFormat = Choice(configuration, ExportFormat, "HTML", "PDF", "Markdown", "PNG", "Word"),
            ExportFolder = Get<string>(configuration, ExportFolder),
        TemplatesPath = Get<string>(configuration, TemplatesPath),
        GitUserName = Get<string>(configuration, GitUserName),
        GitUserEmail = Get<string>(configuration, GitUserEmail),
            GitAutoCommit = Get<bool?>(configuration, GitAutoCommit),
            GitAutoCommitInterval = Get<int?>(configuration, GitAutoCommitInterval),
            GitAutoCommitMessage = Get<string>(configuration, GitAutoCommitMessage),
            ExportOpen = Get<bool?>(configuration, ExportOpen),
            HtmlStyle = Get<bool?>(configuration, HtmlStyle),
            WatermarkPreview = Get<bool?>(configuration, WatermarkPreview),
            WatermarkText = Get<string?>(configuration, WatermarkText) ?? "维刻 Vex",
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
            McpRequireConfirmation = Get<bool?>(configuration, McpRequireConfirmation),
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
                [SyntaxAutoLinks] = settings.SyntaxAutoLinks,
                [SyntaxSoftBreaks] = settings.SyntaxSoftBreaks,
                [ImageCopy] = settings.ImageCopy,
                [ImageRelative] = settings.ImageRelative,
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
                [McpRequireConfirmation] = settings.McpRequireConfirmation,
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
            // 用户设置保存失败不应打断当前编辑流程，后续可接入统一错误提示。
        }
    }

    /// <summary>读用户目录的 settings.json（UTF-8，平铺键值）。文件缺失或损坏一律回落空表（全默认值）。</summary>
    private static IReadOnlyDictionary<string, string> ReadConfiguration()
    {
        try
        {
            var path = ConfigFilePath;
            if (!File.Exists(path)) return new Dictionary<string, string>();
            return JsonSerializer.Deserialize(File.ReadAllText(path), AppSettingsJsonContext.Default.DictionaryStringString)
                ?? new Dictionary<string, string>(StringComparer.Ordinal);
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or JsonException)
        {
            return new Dictionary<string, string>();
        }
    }

    /// <summary>原子写 settings.json（临时文件 + 替换），值以固定文化序列化（小数点不随区域）。</summary>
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

    /// <summary>MCP 访问令牌静态加密：Windows DPAPI（CurrentUser）/其他平台 Base64 兜底（文件权限即边界，
    /// 与 Git 凭据存储同款策略）。dpapi: 前缀自描述；旧明文在下次保存时自动迁移为密文。</summary>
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
            // 密文损坏（如配置在用户间拷贝）：返回空，令牌需重新生成，避免半截值参与校验。
            return null;
        }
    }

    private static string? SaveSecret(string? plain)
    {
        if (string.IsNullOrEmpty(plain)) return plain;
        if (plain.StartsWith(SecretPrefix, StringComparison.Ordinal)) return plain; // 已是密文（多实例合并回写）
        var bytes = System.Text.Encoding.UTF8.GetBytes(plain);
        var protectedBytes = OperatingSystem.IsWindows()
            ? System.Security.Cryptography.ProtectedData.Protect(bytes, null, System.Security.Cryptography.DataProtectionScope.CurrentUser)
            : bytes;
        return SecretPrefix + Convert.ToBase64String(protectedBytes);
    }
}
