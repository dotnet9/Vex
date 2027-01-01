using System;
using System.Collections.Generic;
using System.Linq;
using System.IO;
using System.Text;
using System.Threading;
using System.Threading.Tasks;
using AwAUI.Mvvm;
using CodeWF.Toolkit.EventBus;
using Vex.Core.Messaging;
using Vex.Core.Export;
using Vex.Core.FrontMatter;
using Vex.Core.Outline;
using Vex.Core.Services;
using Vex.Export;
using Vex.Modules.Appearance.Services;
using Vex.Modules.Help.Services;
using Vex.Modules.Workspace.Services;
using Vex.Services;

namespace Vex.Modules.Workspace.ViewModels;

public sealed class WorkbenchViewModel : ObservableObject
{
    private string BrandName => _i18n.Culture.StartsWith("zh-", StringComparison.Ordinal)
        ? T(Lang.WorkbenchViewModel.ChineseName) + " " + T(Lang.WorkbenchViewModel.AppName) : T(Lang.WorkbenchViewModel.AppName);

    private readonly FileTreeService _fileTree;
    private readonly I18nService _i18n;
    private readonly RecentFilesService _recentFiles;
    private readonly RecentFolderStore _recentFolders;
    private readonly ReadingPositionStore _readingPositions;
    private readonly DocumentHistoryStore _documentHistory;
    private readonly System.Threading.Timer _historyTimer;
    private readonly object _historyGate = new();
    private DateTime _lastHistorySnapshotAt = DateTime.UtcNow;
    private int? _pendingReadingOffset;
    private string? _lastHistoryContent;
    private readonly AutoSaveDraftService _drafts;
    private readonly WorkspaceRootsService _rootsService;
    private readonly TypographyService _typographyService;
    private readonly AttachmentService _attachmentService;
    private readonly ThemeService _themeService;
    private readonly WorkspaceGitStatusService _gitStatusService;
    private DateTime _gitStatusLastRefresh = DateTime.MinValue;

    private FileNode? _treeRoot;
    private string? _rootPath;
    private string _statusText;
    private string _titleText;
    private readonly Dictionary<string, WorkspaceFileWatcher> _watchers = new(StringComparer.OrdinalIgnoreCase);

    public IReadOnlyList<WorkspaceRoot> MountedRoots => _rootsService.WorkspaceTrees();

    public bool IsWorkspaceRoot(string path) => _rootsService.IsMounted(path);

    public int RootsVersion { get; private set; }

    public int GitStatusVersion { get; private set; }

    public string? GitBadgeFor(string filePath) => _gitStatusService.BadgeFor(filePath);

    public void RefreshGitStatus(bool force = false)
    {
        if (force is false && DateTime.UtcNow - _gitStatusLastRefresh < TimeSpan.FromSeconds(3))
        {
            return;
        }
        _gitStatusLastRefresh = DateTime.UtcNow;
        Task.Run(() => _gitStatusService.Refresh(MountedRootPaths)).ContinueWith(_ =>
        {
            GitStatusVersion++;
            RaisePropertyChanged(nameof(GitStatusVersion));
        });
    }

    public string? ActiveRoot => _rootsService.ActiveRootPath;
    public IReadOnlyDictionary<string, string> WorkspaceSorts => _rootsService.Sorts;
    public void RestoreSorts(IReadOnlyDictionary<string, string> sorts)
    {
        foreach (var path in MountedRootPaths)
            if (sorts.TryGetValue(path, out var sort)) _rootsService.SetSort(path, sort);
    }

    public IReadOnlyList<string> MountedRootPaths => _rootsService.Roots.Select(r => r.Path).ToList();

    public string RootNameFor(string filePath) => _rootsService.OwnerOf(filePath)?.Name ?? string.Empty;

    public Dictionary<string, string> WorkspaceAssignments => _rootsService.Assignments;

    public void RestoreAssignments(IReadOnlyDictionary<string, string> assignments)
    {
        foreach (var (path, target) in assignments)
            if (File.Exists(path) && Directory.Exists(target)) _rootsService.Assign(path, target);
        RaisePropertyChanged(nameof(MountedRoots));
    }
    public void MountRoot(string path)
    {
        if (IsWorkspaceRoot(path)) return;
        var root = _rootsService.Mount(path);
        EnsureWatcher(root.Path);
        NotifyRootsChanged();
    }

    private void NotifyRootsChanged()
    {
        RootsVersion++;
        RaisePropertyChanged(nameof(MountedRootPaths));
        RaisePropertyChanged(nameof(MountedRoots));
        RaisePropertyChanged(nameof(ActiveRoot));
        RaisePropertyChanged(nameof(RootsVersion));
        RefreshGitStatus(force: true);
    }

    public void RemoveRoot(string path, bool discardChanges = false)
    {
        path = WorkspaceRootsService.Normalize(path);
        if (!IsWorkspaceRoot(path) || (!discardChanges && HasUnsavedDocumentsUnder(path))) return;
        var close = WorkspaceRootsService.ContainsFile(path, FilePath)
            && !_rootsService.Roots.Any(other => !string.Equals(other.Path, path, StringComparison.OrdinalIgnoreCase)
                && WorkspaceRootsService.ContainsFile(other.Path, FilePath));
        if (!_rootsService.Remove(path)) return;
        if (_mcpRoots.Remove(path)) RaisePropertyChanged(nameof(McpAccessScope));
        if (_watchers.Remove(path, out var watcher)) watcher.Dispose();
        if (close) NewDocument();
        if (string.Equals(path, RootPath, StringComparison.OrdinalIgnoreCase))
        {
            RootPath = _rootsService.ActiveRootPath;
            TreeRoot = RootPath is null ? null : _fileTree.LoadTree(RootPath, _rootsService.SortFor(RootPath));
        }
        NotifyRootsChanged();
    }

    public void ActivateWorkspaceRoot(string path) => OpenFolder(path);

    public void RequestFolder(string path)
    {
        if (FolderRequested is { } handler) handler(path);
        else ReplaceWorkspace(path);
    }

    public event Action<string>? FolderRequested;

    public bool WouldCloseDocument(string path) => Store.HasPath && !WorkspaceRootsService.ContainsFile(path, FilePath);

    public void ReplaceWorkspace(string path, bool discardChanges = false)
    {
        if (IsGuiding || WouldCloseDocument(path) && IsDirty && !discardChanges) return;
        var target = WorkspaceRootsService.Normalize(path);
        if (!Directory.Exists(target)) throw new DirectoryNotFoundException(path);
        MountRoot(target);
        if (WouldCloseDocument(target))
            NewDocument();
        foreach (var root in MountedRootPaths)
            if (!string.Equals(root, target, OperatingSystem.IsWindows() ? StringComparison.OrdinalIgnoreCase : StringComparison.Ordinal))
                RemoveRoot(root, true);
        OpenFolder(target);
    }

    public void MountWorkspaceFolder(string path)
    {
        MountRoot(path);
        _recentFiles.Record(path);
        if (!Store.HasPath) OpenFolder(path);
    }

    public void RemoveWorkspaceRoot(string path) => RemoveRoot(path);

    public void ActivateRoot(string path) => OpenFolder(path);
    private readonly SemaphoreSlim _draftGate = new(1, 1);

    public WorkbenchViewModel(DocumentStore store, FileTreeService fileTree, I18nService i18n,
        RecentFilesService recentFiles, AutoSaveDraftService drafts, ThemeService themeService,
        WorkspaceRootsService rootsService, TypographyService typographyService, AttachmentService attachmentService,
        WorkspaceGitStatusService? gitStatusService = null, RecentFolderStore? recentFolders = null,
        ReadingPositionStore? readingPositions = null, DocumentHistoryStore? documentHistory = null,
        Vex.Core.Services.QuickNoteService? quickNotes = null)
    {
        Store = store;
        _fileTree = fileTree;
        _i18n = i18n;
        _recentFiles = recentFiles;
        _recentFolders = recentFolders ?? new RecentFolderStore();
        _readingPositions = readingPositions ?? new ReadingPositionStore();
        _documentHistory = documentHistory ?? new DocumentHistoryStore(Path.Combine(Vex.Core.Services.VexData.Root, "history"));
        QuickNotes = quickNotes ?? new Vex.Core.Services.QuickNoteService(Path.Combine(Vex.Core.Services.VexData.Root, "quick-notes.md"));
        _historyTimer = new System.Threading.Timer(_ => MaybeSnapshotPeriodicHistory(DateTime.UtcNow),
            null, TimeSpan.FromMinutes(1), TimeSpan.FromMinutes(1));
        _drafts = drafts;
        _themeService = themeService;
        _rootsService = rootsService;
        _typographyService = typographyService;
        _attachmentService = attachmentService;
        _gitStatusService = gitStatusService ?? new WorkspaceGitStatusService();
        Git = new GitViewModel(i18n);
        _statusText = T(Lang.WorkbenchViewModel.WorkbenchReady);
        _titleText = BuildTitle();
        i18n.LanguageChanged += OnLanguageChanged;
        Shortcuts.Changed += RefreshCommands;
        Detachment.Changed += OnDetachmentChanged;
        EventBus.Default.Subscribe(this);
        Ai = new AiViewModel(this, Vex.Core.Services.AppSettingsStore.Shared);
        Ai.CommandRunner = key =>
        {
            RunCommand(key);
            return true;
        };
    }

    public GitViewModel Git { get; }

    public AiViewModel Ai { get; }

    public WorkbenchViewModel CreateWindowSession()
    {
        var store = new DocumentStore();
        var files = new FileTreeService(store);
        var child = new WorkbenchViewModel(store, files, _i18n, _recentFiles, _drafts.CreateSession(),
            _themeService, new WorkspaceRootsService(files), _typographyService, new AttachmentService(),
            recentFolders: _recentFolders, readingPositions: _readingPositions, documentHistory: _documentHistory);
        child.SetEditorPreferences(EditorFontSize, EditorFontFamily);
        child.ConfigureWriting(Writing);
        child.SetDocumentDefaults(DefaultEncoding, DefaultNewline);
        child.SetAutoSave(AutoSaveEnabled, AutoSaveDelayMilliseconds);
        child.SetRecoveryDrafts(RecoveryDrafts);
        child.SetTypography(TypographyKey);
        child.SetImagePasteMode(ImagePasteMode);
        child.SetExportDefaults(DefaultExportFormat, DefaultExportDirectory, ExportOpenAfter);
        child.SetPdfPage(PdfSize, PdfMargin);
        return child;
    }

    internal void EndWindowSession()
    {
        StopWatching();
        _i18n.LanguageChanged -= OnLanguageChanged;
        EventBus.Default.Unsubscribe(this);
    }

    public bool IsFocusMode { get; private set; }

    public bool IsTypewriterMode { get; private set; }

    public bool IsAlwaysOnTop { get; private set; }

    public int FocusVersion { get; private set; }

    public void ToggleFocusMode()
    {
        IsFocusMode = !IsFocusMode;
        FocusVersion++;
        RaisePropertyChanged(nameof(IsFocusMode));
        RaisePropertyChanged(nameof(FocusVersion));
    }

    public string DefaultEncoding { get; private set; } = "utf-8";

    public string DefaultNewline { get; private set; } = "system";

    public string DefaultExportFormat { get; private set; } = "html";

    public string DefaultExportDirectory { get; private set; } = string.Empty;

    public bool ExportOpenAfter { get; private set; }

    public string ImagePasteMode { get; private set; } = "file";

    public int PreferencesVersion { get; private set; }

    public void SetDocumentDefaults(string encoding, string newline)
    {
        DefaultEncoding = encoding switch
        {
            "utf-8-bom" => encoding,
            "gbk" or "GB18030" => "GB18030",
            _ => "utf-8",
        };
        DefaultNewline = newline.ToLowerInvariant() switch
        {
            "lf" => "lf",
            "crlf" => "crlf",
            _ => "system",
        };
        Store.NewlineMode = DefaultNewline;
        PreferencesVersion++;
        RaisePropertyChanged(nameof(DefaultEncoding));
        RaisePropertyChanged(nameof(DefaultNewline));
        RaisePropertyChanged(nameof(PreferencesVersion));
    }

    public string PdfSize { get; private set; } = "A4";
    public double PdfMargin { get; private set; } = 10;
    public void SetPdfPage(string size, double margin)
    {
        PdfSize = size is "Letter" or "A5" ? size : "A4";
        PdfMargin = double.IsFinite(margin) ? Math.Clamp(Math.Round(margin), 10, 30) : 10;
        PreferencesVersion++;
        RaisePropertyChanged(nameof(PreferencesVersion));
    }

    public void SetFileListMode(string mode)
    {
        Vex.Core.Services.AppSettingsStore.Shared.Update(settings => settings with { FileListKey = mode });
    }

    public void SetSidebarWidth(float width)
    {
        Vex.Core.Services.AppSettingsStore.Shared.Update(settings => settings with { SidebarWidth = width });
    }

    public void SetSidebarVisible(bool visible)
    {
        Vex.Core.Services.AppSettingsStore.Shared.Update(settings => settings with { IsSidebarVisible = visible });
    }

    public void PersistExpansion(IReadOnlyCollection<string> folders)
    {
        Vex.Core.Services.AppSettingsStore.Shared.Update(settings => settings with
        {
            ExpandedFolders = folders.ToList(),
            WorkspaceRoots = MountedRootPaths.ToList(),
        });
    }

    public void SetLinkOpenMode(string key)
    {
        Vex.Core.Services.AppSettingsStore.Shared.Update(s => s with { LinkOpenMode = key });
    }

    public void SetLinkDirectoryAction(string key)
    {
        Vex.Core.Services.AppSettingsStore.Shared.Update(s => s with { LinkDirectoryAction = key });
    }

    public void SetExternalEditorPath(string path)
    {
        Vex.Core.Services.AppSettingsStore.Shared.Update(s => s with { ExternalEditorPath = path });
    }

    public void SetExportDefaults(string format, string directory, bool openAfter)
    {
        DefaultExportFormat = format is "html" or "pdf" or "png" or "docx" or "md" or "pptx" or "epub" ? format : "html";
        DefaultExportDirectory = directory is not null && Directory.Exists(directory) ? directory : string.Empty;
        ExportOpenAfter = openAfter;
        PreferencesVersion++;
        RaisePropertyChanged(nameof(DefaultExportFormat));
        RaisePropertyChanged(nameof(DefaultExportDirectory));
        RaisePropertyChanged(nameof(ExportOpenAfter));
        RaisePropertyChanged(nameof(PreferencesVersion));
    }

    public bool HtmlTypographyExport => Vex.Core.Services.AppSettingsStore.Shared.Current.HtmlStyle ?? true;

    public void SetHtmlTypographyExport(bool enabled)
    {
        Vex.Core.Services.AppSettingsStore.Shared.Update(s => s with { HtmlStyle = enabled });
        PreferencesVersion++;
        RaisePropertyChanged(nameof(HtmlTypographyExport));
        RaisePropertyChanged(nameof(PreferencesVersion));
    }

    public void SetImagePasteMode(string mode)
    {
        ImagePasteMode = mode is "file" or "base64" or "skip" ? mode : "file";
        PreferencesVersion++;
        RaisePropertyChanged(nameof(ImagePasteMode));
        RaisePropertyChanged(nameof(PreferencesVersion));
    }

    public Encoding ResolveSaveEncoding() => DefaultEncoding switch
    {
        "utf-8-bom" => new UTF8Encoding(true),
        "GB18030" => Encoding.GetEncoding("GB18030"),
        _ => new UTF8Encoding(false),
    };

    public int GitSettingsVersion { get; private set; }

    public void SetGitAutoCommit(bool enabled, int intervalMinutes, string messageTemplate)
    {
        Git.SetAutoCommitSettings(enabled, intervalMinutes, messageTemplate);
        GitSettingsVersion++;
        RaisePropertyChanged(nameof(GitSettingsVersion));
    }

    public void ToggleAlwaysOnTop() => SetAlwaysOnTop(!IsAlwaysOnTop);

    public void SetAlwaysOnTop(bool on)
    {
        if (IsAlwaysOnTop == on) return;
        IsAlwaysOnTop = on;
        RaisePropertyChanged(nameof(IsAlwaysOnTop));
    }

    public void ToggleTypewriterMode()
    {
        IsTypewriterMode = !IsTypewriterMode;
        FocusVersion++;
        RaisePropertyChanged(nameof(IsTypewriterMode));
        RaisePropertyChanged(nameof(FocusVersion));
    }

    public bool IsGitVisible { get; private set; }

    public event Action<string>? GitActionRequested;

    public bool IsGitActionEnabled(string action) => action switch
    {
        "pull" or "push" or "fetch" or "create" or "merge" or "branches" or "tag" or "push-tag" => Git.HasRepo,
        "init" => !Git.HasRepo && Git.Folder is not null,
        "remote" => Git.Folder is not null,
        _ => true,
    };

    private string? _pendingGitAction;

    public void RequestGitAction(string action)
    {
        if (!IsGitVisible)
        {
            ToggleGit();
            if (action is "history" or "changes") Git.SetTab(action);
            else _pendingGitAction = action;
            return;
        }
        GitActionRequested?.Invoke(action);
    }

    internal string? ConsumePendingGitAction()
    {
        var action = _pendingGitAction;
        _pendingGitAction = null;
        return action;
    }

    public void ToggleGit()
    {
        IsGitVisible = !IsGitVisible;
        if (IsGitVisible)
        {
            Git.Open(RootPath ?? ActiveRoot ?? Path.GetDirectoryName(FilePath));
        }
        RaisePropertyChanged(nameof(IsGitVisible));
    }

    public int LanguageVersion { get; private set; }
    public bool LanguageManagerUnsaved { get; set; }

    public string LanguageName => _i18n.DisplayName;

    private void OnLanguageChanged()
    {
        Update.ChangelogLanguage = _i18n.Culture;
        Update.ChangelogMarkers = Vex.Modules.Help.Services.ChangelogMarkers.For(_i18n);
        LanguageVersion++;
        UpdatePaletteQuery(_paletteQuery);
        RaisePropertyChanged(nameof(LanguageVersion));
        RaisePropertyChanged(nameof(LanguageName));
        RefreshIdentity();
        StatusText = T(Lang.WorkbenchViewModel.WorkbenchReady);
        MapVersion++;
        RaisePropertyChanged(nameof(MapVersion));
    }

    public Task ExportHtmlAsync(string outputPath) => ExportAsync("html", outputPath);

    public Task ExportHtmlWithTypographyAsync(string outputPath, bool dark) => ExportAsync("html", outputPath, dark);

    public Task ExportMarkdownAsync(string outputPath) => ExportAsync("md", outputPath);

    public Task WriteExportAsync(string format, string outputPath, bool? dark = null, PptxExportMode pptxMode = PptxExportMode.Image)
    {
        var document = new MarkdownExportDocument(Store.Markdown, Store.FilePath);
        var isDark = dark ?? ThemeService.IsDark;
        var css = format == "html" && HtmlTypographyExport ? _typographyService.BuildExportCss(TypographyKey, isDark) : null;
        var (metricsSize, metricsLeading) = _typographyService.ReadingMetrics(TypographyKey, ThemeService.MarkdownDensity);
        var markdownStyle = format is "png" or "pdf" or "pptx"
            ? _typographyService.BuildMarkdownStyle(TypographyKey, isDark, metricsSize, metricsLeading)
            : null;
        return ExportService.ExportAsync(document, format, outputPath, css, BuildExportStyle(dark), WatermarkExport(), pptxMode, markdownStyle, isDark);
    }

    private MarkdownExportStyle BuildExportStyle(bool? dark)
    {
        var isDark = dark ?? ThemeService.Theme == "dark";
        return (isDark
                ? MarkdownExportStyle.Resolve(TypographyKey, ThemeService.MarkdownDensity)
                : _typographyService.BuildPlatformExportStyle(TypographyKey, ThemeService.MarkdownDensity)) with
        {
            PdfSize = PdfSize,
            PdfMargin = PdfMargin
        };
    }

    private MarkdownWatermarkOptions? WatermarkExport() =>
        Writing.ShowWatermark
            ? new MarkdownWatermarkOptions(WatermarkText, Writing.Opacity, Writing.Size, Writing.Weight, Writing.Color)
            : null;

    public async Task ExportAsync(string format, string outputPath, bool? dark = null, PptxExportMode pptxMode = PptxExportMode.Image)
    {
        await WriteExportAsync(format, outputPath, dark, pptxMode);
        SetStatus(T(Lang.WorkbenchViewModel.WorkbenchExportedFormat, Path.GetFileName(outputPath)));
    }

    public async Task PrintDocumentAsync()
    {
        var folder = Path.Combine(Path.GetTempPath(), "Vex", "PrintPreview");
        Directory.CreateDirectory(folder);
        var untitled = T(Lang.WorkbenchViewModel.WorkbenchUntitledTitle);
        var stem = SanitizePrintFileName(Store.FilePath is null ? untitled : Path.GetFileNameWithoutExtension(Store.FilePath));
        var path = Path.Combine(folder, stem + "-" + Guid.NewGuid().ToString("N").Substring(0, 8) + ".html");
        var css = HtmlTypographyExport ? _typographyService.BuildExportCss(TypographyKey, ThemeService.Theme == "dark") : null;
        var title = OutlineService.Extract(Store.Markdown).FirstOrDefault()?.Title ?? untitled;
        var footer = Store.FilePath ?? stem;
        await ExportService.ExportPrintAsync(new MarkdownExportDocument(Store.Markdown, Store.FilePath),
            path, title, footer, css, BuildExportStyle(ThemeService.Theme == "dark"), WatermarkExport());
        if (System.Diagnostics.Process.Start(new System.Diagnostics.ProcessStartInfo(path) { UseShellExecute = true }) is null)
        {
            SetStatus(T(Lang.WorkbenchViewModel.ErrorMessageCannotPrintFormat, stem));
            return;
        }
        SetStatus(T(Lang.WorkbenchViewModel.Print));
    }

    private static string SanitizePrintFileName(string stem)
    {
        var builder = new System.Text.StringBuilder(stem.Length);
        foreach (var character in stem.Trim())
        {
            builder.Append(Array.IndexOf(Path.GetInvalidFileNameChars(), character) >= 0 ? '_' : character);
        }
        var sanitized = builder.ToString();
        return sanitized.Length == 0 ? "VexPrintPreview" : sanitized;
    }

    public void OpenBundledDocument(string fileName)
    {
        var docsDirectory = Path.Combine(AppContext.BaseDirectory, "docs");
        var target = Path.Combine(docsDirectory, fileName);
        if (File.Exists(target) is false)
        {
            StatusText = fileName;
            RaisePropertyChanged(nameof(StatusText));
            return;
        }
        var executable = Environment.ProcessPath;
        if (string.IsNullOrEmpty(executable))
        {
            return;
        }
        var startInfo = new System.Diagnostics.ProcessStartInfo
        {
            FileName = executable,
            ArgumentList = { target },
            UseShellExecute = false,
        };
        System.Diagnostics.Process.Start(startInfo);
    }

    public async Task<string?> SaveImageAsync(byte[] imageBytes, string suggestedName)
    {
        if (Store.HasPath is false)
        {
            return null;
        }
        var relative = await _attachmentService.SaveImageAsync(Store.FilePath!, imageBytes, suggestedName);
        return relative;
    }

    public async Task<string> SaveImageReferenceAsync(string sourceImagePath)
    {
        if (!Store.HasPath || !Writing.ImageCopy)
        {
            return new Uri(Path.GetFullPath(sourceImagePath)).AbsoluteUri;
        }
        var relative = await _attachmentService.CopyImageFileAsync(Store.FilePath!, sourceImagePath);
        if (!Writing.ImageRelative)
        {
            var full = Path.Combine(
                Path.GetDirectoryName(Path.GetFullPath(Store.FilePath!))!,
                relative.Replace('/', Path.DirectorySeparatorChar));
            return new Uri(full).AbsoluteUri;
        }
        return Vex.Core.Paste.ImageFiles.EscapeRelativePath(relative);
    }

    public void InsertImage(string relativePath, string? altText = null)
    {
        var markdown = Store.Markdown;
        var insert = "\n\n![" + (altText ?? T(Lang.WorkbenchViewModel.PasteLossImage)) + "](" + relativePath + ")\n";
        var offset = markdown.Length;
        Store.CommitContent(markdown + insert);
        SelectEditorRange(offset, insert.Length);
    }

    public void WrapLink(int start, int length)
    {
        var markdown = Store.Markdown;
        if (start < 0 || length <= 0 || start + length > markdown.Length)
        {
            return;
        }
        var selected = markdown.Substring(start, length);
        var replaced = "[" + selected + "](https://example.com)";
        Store.CommitContent(markdown[..start] + replaced + markdown[(start + length)..]);
        SelectEditorRange(start, replaced.Length);
    }

    public void WrapAtSelection(string marker)
    {
        var selection = EditorSelection();
        WrapSelection(selection.StartOffset, selection.Length, marker);
    }

    public void WrapSelection(int start, int length, string marker)
    {
        var markdown = Store.Markdown;
        if (start < 0 || length < 0 || start + length > markdown.Length)
        {
            return;
        }
        var selected = markdown.Substring(start, length);
        var already = selected.StartsWith(marker) && selected.EndsWith(marker) && selected.Length >= marker.Length * 2;
        var replaced = already ? selected[marker.Length..^marker.Length] : marker + selected + marker;
        Store.CommitContent(markdown[..start] + replaced + markdown[(start + length)..]);
        SelectEditorRange(start, replaced.Length);
    }

    public void ToggleHeading(int start, int length, int level)
    {
        var markdown = Store.Markdown;
        if (start < 0 || start + length > markdown.Length)
        {
            return;
        }
        var lineStart = markdown.AsSpan(0, start).LastIndexOf('\n') + 1;
        var lineEnd = markdown.IndexOf('\n', start);
        if (lineEnd < 0)
        {
            lineEnd = markdown.Length;
        }
        var line = markdown[lineStart..lineEnd];
        var stripped = line.TrimStart('#').TrimStart();
        var updated = level <= 0 ? stripped : new string('#', level) + " " + stripped;
        Store.CommitContent(markdown[..lineStart] + updated + markdown[lineEnd..]);
        SelectEditorRange(lineStart, updated.Length);
    }

    public void ToggleQuote(int start) => ToggleLinePrefix(start, "> ");

    public void ToggleUnorderedList(int start) => ToggleLinePrefix(start, "- ");

    public void ToggleOrderedList(int start) => ToggleLinePrefix(start, "1. ");

    public void ClearFormatting(int start, int length)
    {
        var markdown = Store.Markdown;
        if (start < 0 || length < 0 || start + length > markdown.Length)
        {
            return;
        }
        var selected = markdown.Substring(start, length);
        var stripped = selected.Replace("\r\n", "\n").Split('\n').Select(line => System.Text.RegularExpressions.Regex
                .Replace(line, "^(\\s*)(?:#{1,6}\\s+|>\\s?|(?:[-+*]|\\d+[.)])\\s+(?:\\[[ xX]\\]\\s*)?)", "$1"))
            .Select(line => System.Text.RegularExpressions.Regex
                .Replace(line, "\\*\\*([^*]+)\\*\\*|\\*([^*]+)\\*|`([^`]+)`|~~([^~]+)~~|==([^=]+)==", "$1$2$3$4$5"))
            .ToArray();
        var replaced = string.Join("\n", stripped);
        Store.CommitContent(markdown[..start] + replaced + markdown[(start + length)..]);
        SelectEditorRange(start, replaced.Length);
    }

    public void ToggleTaskList(int start) => ToggleLinePrefix(start, "- [ ] ");

    public EditorSelectionInfo EditorSelection()
    {
        var request = new EditorSelectionQuery { Owner = this };
        EventBus.Default.Query(request);
        return request.Result;
    }

    public event Action<int, int>? InlineStyleApplied;

    public event Action? RemoteImagesRefreshRequested;

    public event Action? UpdateWindowRequested;

    public void RequestUpdateWindow() => UpdateWindowRequested?.Invoke();

    public void RequestRemoteImagesRefresh() => RemoteImagesRefreshRequested?.Invoke();

    public bool ApplyInlineStyle(EditorSelectionInfo selection, string property, string value)
    {
        var markdown = Markdown;
        if (MarkdownInlineStyle.Change(markdown, selection, property, value) is not { } edit) return false;
        var after = markdown[..edit.StartOffset] + edit.Text + markdown[(edit.StartOffset + edit.Length)..];
        if (after == markdown) return false;
        Store.CommitContent(after);
        InlineStyleApplied?.Invoke(edit.StartOffset, edit.Text.Length);
        return true;
    }

    public bool EditTableCell(InstantBlock block, int row, int column, string value)
    {
        var source = Markdown;
        if (block.Table is not { } table || block.Start < 0 || block.End > source.Length
            || !source.AsSpan(block.Start, block.End - block.Start).SequenceEqual(block.Raw)) return false;
        var next = DocumentTableOperations.EditCell(table, row, column, value);
        if (next is null) return false;
        Store.CommitContent(source[..block.Start] + next + source[block.End..]);
        return true;
    }

    public bool InsertTable(EditorSelectionInfo selection, TableDimensions size)
    {
        var markdown = Markdown;
        var start = selection.StartOffset;
        if (!size.IsValid || start < 0 || start > markdown.Length || selection.Length != selection.Text.Length
            || !markdown.AsSpan(start).StartsWith(selection.Text, StringComparison.Ordinal)) return false;
        var table = MarkdownTableInsertion.Create(size, number => T(Lang.WorkbenchViewModel.TableColumnTitle, number));
        var insert = MarkdownTableInsertion.AtSelection(markdown, start, selection.Length, table);
        Store.CommitContent(markdown[..start] + insert + markdown[(start + selection.Length)..]);
        SelectEditorRange(start + insert.IndexOf('|') + 2, T(Lang.WorkbenchViewModel.TableColumnTitle, 1).Length);
        return true;
    }

    public event Action<string, string>? LinkConfirmationRequested;

    public bool OpenLinkAt(int offset)
    {
        if (LinkResolver.AtOffset(Markdown, offset) is not { } link) return false;
        OpenMarkdownLink(link.Url, link.Label);
        return true;
    }

    public void OpenMarkdownLink(string url, string? label = null, bool requiresConfirmation = false, string? documentPath = null)
    {
        if (IsGuiding) return;
        if (url.StartsWith("wiki:", StringComparison.Ordinal))
        {
            OpenWikiLink(Uri.UnescapeDataString(url["wiki:".Length..]));
            return;
        }
        var resolved = LinkResolver.Resolve(url, documentPath ?? Store.FilePath);
        var settings = AppSettingsStore.Shared.Current;
        try
        {
            switch (resolved.Kind)
            {
                case ResolvedLinkKind.Web:
                    if (requiresConfirmation || LinkResolver.DomainMismatch(label, resolved.Path))
                        LinkConfirmationRequested?.Invoke(label ?? string.Empty, resolved.Path);
                    else LinkLauncher.Open(resolved.Path);
                    return;
                case ResolvedLinkKind.Directory:
                    if (settings.LinkDirectoryAction == "tree") MountWorkspaceFolder(resolved.Path);
                    else if (settings.LinkDirectoryAction == "editor") LinkLauncher.OpenEditor(settings.ExternalEditorPath, resolved.Path);
                    else LinkLauncher.Reveal(resolved.Path);
                    return;
                case ResolvedLinkKind.OpenInApp:
                case ResolvedLinkKind.File:
                    if (settings.LinkOpenMode == "editor") LinkLauncher.OpenEditor(settings.ExternalEditorPath, resolved.Path);
                    else if (settings.LinkOpenMode == "explorer") LinkLauncher.Reveal(resolved.Path);
                    else if (resolved.Kind == ResolvedLinkKind.OpenInApp) RequestOpen(resolved.Path);
                    else if (Path.GetExtension(resolved.Path).ToLowerInvariant() is ".pdf" or ".png" or ".jpg" or ".jpeg" or ".gif" or ".webp" or ".docx")
                        LinkLauncher.Open(resolved.Path);
                    else LinkLauncher.Reveal(resolved.Path);
                    return;
                default:
                    SetStatus(T(Lang.WorkbenchView.ErrorMessageCannotOpenLocationFormat));
                    break;
            }
        }
        catch (Exception error)
        {
            CodeWF.Toolkit.Logging.Logger.Warn($"[Link] {error}", error);
            SetStatus(T(Lang.WorkbenchView.ErrorMessageActionFailed));
        }
    }

    private void OpenWikiLink(string target)
    {
        var roots = MountedRootPaths.ToList();
        var resolved = Vex.Core.Services.WikiLinkResolver.Resolve(target, Store.FilePath, roots);
        if (resolved is null)
        {
            SetStatus(T(Lang.WorkbenchView.WikiLinkMissingFormat, target));
            return;
        }
        if (DocumentRequested is { } request)
        {
            request(resolved);
            return;
        }
        _ = OpenWikiPathSafeAsync(resolved);
    }

    private async Task OpenWikiPathSafeAsync(string resolved)
    {
        try
        {
            await OpenPathAsync(resolved);
        }
        catch (Exception error)
        {
            CodeWF.Toolkit.Logging.Logger.Warn($"[WikiLink] {Path.GetFileName(resolved)}: {error.Message}", error);
            SetStatus(T(Lang.WorkbenchView.ErrorMessageActionFailed));
        }
    }

    public void InsertLinkAtSelection()
    {
        var selection = EditorSelection();
        var start = selection.StartOffset;
        var selected = selection.Length > 0 ? Markdown.Substring(start, selection.Length) : T(Lang.McpContractTools.SnippetLink);
        var insert = $"[{selected}](https://example.com)";
        Store.CommitContent(Markdown[..start] + insert + Markdown[(start + selection.Length)..]);
        InlineStyleApplied?.Invoke(start, insert.Length);
    }

    private readonly Vex.Core.Paste.HtmlPasteConverter _pasteConverter = new();

    public async Task<bool> PasteSmartAsync(AwAUI.Platform.Clipboard clipboard)
    {
        if (await PasteImageFromClipboardAsync(clipboard)) return true;
        return await PasteHtmlFromClipboardAsync(clipboard);
    }

    private async Task<bool> PasteImageFromClipboardAsync(AwAUI.Platform.Clipboard clipboard)
    {
        try
        {
            var image = await clipboard.GetImageAsync();
            if (image is null) return false;
            byte[]? bytes;
            try
            {
                bytes = AwAUI.Imaging.PngCodec.Encode(image);
            }
            catch (Exception error)
            {
                CodeWF.Toolkit.Logging.Logger.Warn($"[PasteImage] {error}", error);
                return false;
            }
            var suggested = T(Lang.WorkbenchView.PasteImagePrefix) + "-" + DateTime.Now.ToString("yyyyMMdd-HHmmss", System.Globalization.CultureInfo.InvariantCulture) + ".png";
            var relative = await SaveImageAsync(bytes, suggested);
            if (relative is null) return false;
            InsertImage(relative);
            return true;
        }
        catch (Exception error)
        {
            CodeWF.Toolkit.Logging.Logger.Warn($"[PasteImage] {error}", error);
            return false;
        }
    }

    private async Task<bool> PasteHtmlFromClipboardAsync(AwAUI.Platform.Clipboard clipboard)
    {
        try
        {
            var html = await clipboard.GetHtmlAsync();
            if (string.IsNullOrWhiteSpace(html)) return false;
            var result = _pasteConverter.Analyze(html);
            if (string.IsNullOrWhiteSpace(result.Markdown)) return false;
            InsertAt(EditorSelection().StartOffset, result.Markdown);
            SetStatus(result.HasLoss
                ? T(Lang.WorkbenchView.WorkbenchPasteLossFormat, result.LostImages, result.LostColors)
                : T(Lang.WorkbenchView.WorkbenchPasteConverted));
            return true;
        }
        catch (Exception error)
        {
            CodeWF.Toolkit.Logging.Logger.Warn($"[PasteHtml] {error}", error);
            return false;
        }
    }

    public void InsertAt(int offset, string snippet)
    {
        var markdown = Store.Markdown;
        if (offset < 0 || offset > markdown.Length)
        {
            return;
        }
        Store.CommitContent(markdown[..offset] + snippet + markdown[offset..]);
        SelectEditorRange(offset, snippet.Length);
    }

    public void DeleteRange(int start, int length)
    {
        var markdown = Store.Markdown;
        if (start < 0 || length <= 0 || start + length > markdown.Length)
        {
            return;
        }
        Store.CommitContent(markdown[..start] + markdown[(start + length)..]);
        SelectEditorRange(start, 0);
    }

    public bool InTableAtCaret() => MarkdownElementOperations.FindTableAt(Store.Markdown, EditorSelection().StartOffset) is not null;

    public bool ApplyBlockTableAction(InstantBlock block, MarkdownTableAction action)
    {
        var source = Markdown;
        if (block.Start < 0 || block.End > source.Length || block.Start > block.End
            || !source.AsSpan(block.Start, block.End - block.Start).SequenceEqual(block.Raw)) return false;
        if (MarkdownElementOperations.ParseTable(block.Raw) is not { } parsed) return false;
        var row = Math.Min(1, parsed.Rows.Length - 1);
        if (MarkdownElementOperations.ChangeTable(parsed, action, row, 0) is not { } changed) return false;
        Store.CommitContent(source[..block.Start] + changed.Raw + source[block.End..]);
        return true;
    }

    public bool ResizeBlockTableColumn(InstantBlock block, int column, int dashes)
    {
        var source = Store.Markdown;
        if (block.Start < 0 || block.End > source.Length || block.Start > block.End
            || !source.AsSpan(block.Start, block.End - block.Start).SequenceEqual(block.Raw)) return false;
        if (DocumentTable.TryParse(source.Substring(block.Start, block.End - block.Start)) is not { } parsed) return false;
        if (parsed.ResizeColumn(column, dashes) is not { } raw) return false;
        Store.CommitContent(source[..block.Start] + raw + source[block.End..]);
        return true;
    }

    public bool ApplyTableAction(MarkdownTableAction action)
    {
        var markdown = Store.Markdown;
        if (MarkdownElementOperations.FindTableAt(markdown, EditorSelection().StartOffset) is not { } hit
            || MarkdownElementOperations.ParseTable(hit.Raw) is not { } parsed
            || MarkdownElementOperations.ChangeTable(parsed, action, hit.Row, hit.Column) is not { } changed)
        {
            return false;
        }
        Store.CommitContent(markdown[..hit.Start] + changed.Raw + markdown[(hit.Start + hit.Length)..]);
        SelectEditorRange(hit.Start + MarkdownElementOperations.CellOffset(changed.Raw, changed.Row, changed.Column), 0);
        return true;
    }

    public bool ConvertBlockAtCaret(string kind)
    {
        var markdown = Store.Markdown;
        var (start, length) = MarkdownElementOperations.FindBlockAt(markdown, EditorSelection().StartOffset);
        if (length <= 0)
        {
            return false;
        }
        var raw = markdown.Substring(start, length);
        var updated = MarkdownElementOperations.ConvertBlock(raw, kind);
        if (updated == raw)
        {
            return false;
        }
        Store.CommitContent(markdown[..start] + updated + markdown[(start + length)..]);
        SelectEditorRange(start, updated.Length);
        return true;
    }

    public string? BlockTextAtCaret()
    {
        var (start, length) = MarkdownElementOperations.FindBlockAt(Store.Markdown, EditorSelection().StartOffset);
        if (length <= 0)
        {
            return null;
        }
        var raw = Store.Markdown.Substring(start, length);
        return raw.EndsWith('\n') ? raw[..^1] : raw;
    }

    public bool DeleteBlockAtCaret()
    {
        var markdown = Store.Markdown;
        var (start, length) = MarkdownElementOperations.FindBlockAt(markdown, EditorSelection().StartOffset);
        if (length <= 0)
        {
            return false;
        }
        var end = Math.Min(start + length, markdown.Length);
        if (end < markdown.Length && markdown[end] == '\n')
        {
            end++;
        }
        Store.CommitContent(markdown[..start] + markdown[Math.Min(end, markdown.Length)..]);
        SelectEditorRange(start, 0);
        return true;
    }

    public void InsertParagraphAbove()
    {
        var markdown = Store.Markdown;
        var caret = Math.Clamp(EditorSelection().StartOffset, 0, markdown.Length);
        var lineStart = markdown.AsSpan(0, caret).LastIndexOf('\n') + 1;
        Store.CommitContent(lineStart == 0 ? "\n" + markdown : markdown[..lineStart] + "\n" + markdown[lineStart..]);
        SelectEditorRange(lineStart, 0);
    }

    public void InsertParagraphBelow()
    {
        var markdown = Store.Markdown;
        var caret = Math.Clamp(EditorSelection().StartOffset, 0, markdown.Length);
        var lineEnd = markdown.IndexOf('\n', caret);
        if (lineEnd < 0)
        {
            lineEnd = markdown.Length;
        }
        Store.CommitContent(markdown[..lineEnd] + "\n" + markdown[lineEnd..]);
        SelectEditorRange(lineEnd + 1, 0);
    }

    public void InsertStarterTable()
    {
        var columns = Enumerable.Range(1, 3).Select(number => T(Lang.WorkbenchViewModel.TableColumnTitle, number)).ToArray();
        InsertAt(EditorSelection().StartOffset, "\n| " + string.Join(" | ", columns) + " |\n| --- | --- | --- |\n|  |  |  |\n");
    }

    private void ToggleLinePrefix(int start, string prefix)
    {
        var markdown = Store.Markdown;
        if (start < 0 || start > markdown.Length)
        {
            return;
        }
        var lineStart = markdown.AsSpan(0, start).LastIndexOf('\n') + 1;
        if (start < lineStart)
        {
            lineStart = start;
        }
        var lineEnd = markdown.IndexOf('\n', lineStart);
        if (lineEnd < 0)
        {
            lineEnd = markdown.Length;
        }
        var line = markdown[lineStart..lineEnd];
        var updated = line.StartsWith(prefix, StringComparison.Ordinal) ? line[prefix.Length..] : prefix + line;
        Store.CommitContent(markdown[..lineStart] + updated + markdown[lineEnd..]);
        SelectEditorRange(lineStart, updated.Length);
    }

    public void SetStatus(string text)
    {
        StatusText = text;
    }

    public void SetMarkdown(string markdown)
    {
        Store.CommitContent(markdown);
        RaisePropertyChanged(nameof(Markdown));
    }

    public string TypographyKey { get; private set; } = "Simple";
    public double ReadingZoom { get; private set; } = 100;

    public void SetReadingZoom(double percent)
    {
        var value = Math.Clamp(Math.Round(percent), 50, 200);
        if (ReadingZoom == value || !double.IsFinite(value)) return;
        ReadingZoom = value;
        RaisePropertyChanged(nameof(ReadingZoom));
    }

    public double MapZoom { get; private set; } = 100;
    public event Action? MapFitRequested;
    public event Action? MapCenterRequested;

    public void SetMapZoom(double percent)
    {
        var limit = IsPresenting && PresentationMapMode ? 300d : 200d;
        var value = Math.Clamp(percent, 1, limit);
        if (MapZoom == value || !double.IsFinite(value)) return;
        SetMapZoomCore(value);
    }

    public void SetPresentationMapZoom(double percent)
    {
        var value = Math.Clamp(percent, 15, 300);
        if (MapZoom == value || !double.IsFinite(value)) return;
        SetMapZoomCore(value);
    }

    private void SetMapZoomCore(double value)
    {
        MapZoom = value;
        RaisePropertyChanged(nameof(MapZoom));
    }

    public void RequestMapFit() => MapFitRequested?.Invoke();
    public void RequestMapCenter() => MapCenterRequested?.Invoke();

    public IReadOnlyList<TypographyTheme> TypographyThemes => _typographyService.Themes;

    public (double Size, double Leading) TypographyMetrics(string key) => _typographyService.GetWritingMetrics(key);

    public string TypographyAccentColor(bool dark) =>
        _typographyService.Find(TypographyKey) is { } theme
            ? (dark ? theme.DarkColor : theme.LightColor)
            : (dark ? "#818CF8" : "#4338CA");

    public void SetTypography(string key)
    {
        if (_typographyService.Find(key) is not null)
        {
            TypographyKey = key;
            RaisePropertyChanged(nameof(TypographyKey));
        }
    }

    public string? SaveCustomTypography(CustomTypographySpec spec)
    {
        if (string.IsNullOrWhiteSpace(spec.Name))
        {
            return T(Lang.WorkbenchViewModel.WBPaletteNameHint);
        }
        if (TypographyService.IsValidColor(spec.Light) is false || TypographyService.IsValidColor(spec.Dark) is false)
        {
            return T(Lang.GitViewModel.GitTagNameInvalid);
        }
        _typographyService.RegisterCustom(spec);
        PersistCustomTypographies();
        RaisePropertyChanged(nameof(TypographyThemes));
        return null;
    }

    public void DeleteCustomTypography(string key)
    {
        if (_typographyService.RemoveCustom(key))
        {
            PersistCustomTypographies();
            RaisePropertyChanged(nameof(TypographyThemes));
            if (TypographyKey == key)
            {
                SetTypography("Simple");
            }
        }
    }

    private void PersistCustomTypographies()
    {
        Vex.Core.Services.AppSettingsStore.Shared.Update(s => s with { CustomTypographies = _typographyService.CustomBlob });
    }

    public string McpStatusText { get; private set; } = string.Empty;

    public bool McpRunning { get; private set; }

    public string McpEndpoint { get; private set; } = string.Empty;

    public int McpPort { get; private set; } = 17891;

    public void SetMcpState(bool running, int port, string statusText)
    {
        McpRunning = running;
        McpPort = port;
        McpEndpoint = running ? "http://127.0.0.1:" + port + "/mcp/" : string.Empty;
        McpStatusText = statusText;
        RaisePropertyChanged(nameof(McpRunning));
        RaisePropertyChanged(nameof(McpPort));
        RaisePropertyChanged(nameof(McpEndpoint));
        RaisePropertyChanged(nameof(McpStatusText));
    }

    public bool McpRequireConfirmation { get; private set; } = true;
    public string McpAccessScope { get; private set; } = "CurrentDocument";
    public string? McpAllowedWorkspacePath { get; private set; }

    private readonly HashSet<string> _mcpRoots = new(OperatingSystem.IsWindows() ? StringComparer.OrdinalIgnoreCase : StringComparer.Ordinal);

    public string[] McpAllowedRoots => _mcpRoots.ToArray();
    public bool McpRootAllowed(string path) => McpAccessScope == "SelectedRoots" && _mcpRoots.Contains(path);

    public void SetMcpRoots(IEnumerable<string> paths)
    {
        var requested = paths.ToHashSet(_mcpRoots.Comparer);
        _mcpRoots.Clear();
        foreach (var path in MountedRootPaths)
            if (requested.Contains(path) && Directory.Exists(path) && new DirectoryInfo(path).LinkTarget is null)
                _mcpRoots.Add(path);
        McpAccessScope = "SelectedRoots";
        McpAllowedWorkspacePath = null;
        RaisePropertyChanged(nameof(McpAccessScope));
    }

    public void ToggleMcpRoot(string path)
    {
        if (!IsWorkspaceRoot(path)) return;
        SetMcpRoots(McpRootAllowed(path) ? _mcpRoots.Where(item => !_mcpRoots.Comparer.Equals(item, path)) : _mcpRoots.Append(path));
    }

    public bool AllowsMcpRootPath(string path) =>
        _rootsService.PhysicalRoot(path) is { } root && McpRootAllowed(root.Path)
        && Directory.Exists(root.Path) && new DirectoryInfo(root.Path).LinkTarget is null;

    public int McpConfiguredPort => Vex.Core.Services.AppSettingsStore.Shared.Current.McpServerPort ?? 17891;

    public void SetMcpPort(int port)
    {
        var clamped = Math.Clamp(port, 1024, 65535);
        if (clamped == McpConfiguredPort) return;
        Vex.Core.Services.AppSettingsStore.Shared.Update(s => s with { McpServerPort = clamped });
        RaisePropertyChanged(nameof(McpConfiguredPort));
    }

    public void SetMcpAccess(string scope, string? folder = null)
    {
        _mcpRoots.Clear();
        if (scope == "CustomFolder" && !string.IsNullOrWhiteSpace(folder) && Path.IsPathFullyQualified(folder) && Directory.Exists(folder))
        {
            McpAllowedWorkspacePath = Path.GetFullPath(folder);
            McpAccessScope = scope;
        }
        else
        {
            McpAllowedWorkspacePath = null;
            McpAccessScope = scope == "CurrentFolder" ? scope : "CurrentDocument";
        }
        RaisePropertyChanged(nameof(McpAccessScope));
    }

    public string? McpDirectory => McpAccessScope switch
    {
        "CustomFolder" => McpAllowedWorkspacePath,
        "CurrentFolder" => FilePath is { } path ? Path.GetDirectoryName(Path.GetFullPath(path)) : RootPath,
        _ => null
    };

    public bool AllowsMcpDocument(string path)
    {
        if (!Path.IsPathFullyQualified(path) || !DocumentStore.IsMarkdownFile(path)) return false;
        if (McpAccessScope == "CurrentDocument") return Store.IsCurrent(path);
        var folder = McpDirectory;
        if (McpAccessScope == "SelectedRoots")
        {
            if (!AllowsMcpRootPath(path)) return false;
            folder = _rootsService.PhysicalRoot(path)?.Path;
        }
        if (folder is null || !Directory.Exists(folder)) return false;
        var full = Path.GetFullPath(path);
        var relative = Path.GetRelativePath(folder, full);
        if (Path.IsPathRooted(relative) || relative is "." or ".." || relative.StartsWith(".." + Path.DirectorySeparatorChar, StringComparison.Ordinal)) return false;
        var current = folder;
        foreach (var part in relative.Split(Path.DirectorySeparatorChar))
        {
            current = Path.Combine(current, part);
            if (new FileInfo(current).LinkTarget is not null) return false;
        }
        return true;
    }

    public void SetMcpRequireConfirmation(bool required)
    {
        if (McpRequireConfirmation == required)
        {
            return;
        }
        McpRequireConfirmation = required;
        RaisePropertyChanged(nameof(McpRequireConfirmation));
    }

    public string UpdateStatusText { get; private set; } = string.Empty;

    public string? UpdateDownloadUrl { get; private set; }

    public string UpdateVersionText { get; private set; } = string.Empty;

    private UpdateController? _update;

    public UpdateController Update => _update ??= WireUpdate();

    private UpdateController WireUpdate()
    {
        var version = typeof(WorkbenchViewModel).Assembly.GetName().Version;
        var controller = new UpdateController(
            version is null ? "0.0.0" : $"{version.Major}.{version.Minor}.{version.Build}.{version.Revision}",
            Vex.Modules.Help.Services.UpdateCheckService.CurrentAssetTemplate);
        controller.ChangelogLanguage = _i18n.Culture;
        controller.ChangelogMarkers = Vex.Modules.Help.Services.ChangelogMarkers.For(_i18n);
        controller.Changed += OnUpdateStateChanged;
        return controller;
    }

    private void OnUpdateStateChanged()
    {
        var update = Update;
        switch (update.Phase)
        {
            case UpdatePhase.Available when update.LatestVersion.Length > 0 && update.DownloadUrl is not null:
                SetUpdateStatus(
                    T(Lang.WorkbenchViewModel.UpdateAvailableFormat).Replace("{0}", update.LatestVersion),
                    update.DownloadUrl,
                    update.LatestVersion);
                break;
            case UpdatePhase.Current:
                SetUpdateStatus(
                    T(Lang.AboutPane.UpdateLatestFormat).Replace("{0}", update.LatestVersion),
                    null,
                    update.LatestVersion);
                break;
        }
        SetUpdateDownloadProgress(update.Phase == UpdatePhase.Downloading
            ? T(Lang.UpdateWindowView.UpdatePillDownloadingFormat,
                Math.Min(99, update.ProgressPercent).ToString(System.Globalization.CultureInfo.InvariantCulture))
            : string.Empty);
    }

    public async Task CheckForUpdateSilentlyAsync()
    {
        if (!AutoCheckUpdates) return;
        try
        {
            await Task.Delay(TimeSpan.FromSeconds(8));
            await Update.EnsureCheckedAsync();
        }
        catch (Exception error)
        {
            CodeWF.Toolkit.Logging.Logger.Warn($"[UpdateCheck] {error}", error);
        }
    }

    public void SetUpdateStatus(string text, string? downloadUrl, string versionText)
    {
        UpdateStatusText = text;
        UpdateDownloadUrl = downloadUrl;
        UpdateVersionText = versionText;
        RaisePropertyChanged(nameof(UpdateStatusText));
        RaisePropertyChanged(nameof(UpdateDownloadUrl));
        RaisePropertyChanged(nameof(UpdateVersionText));
    }

    public string UpdateDownloadProgressText { get; private set; } = string.Empty;

    public void SetUpdateDownloadProgress(string text)
    {
        if (UpdateDownloadProgressText == text) return;
        UpdateDownloadProgressText = text;
        RaisePropertyChanged(nameof(UpdateDownloadProgressText));
    }

    public bool ToggleTask(int sourceOffset)
    {
        var markdown = Store.Markdown;
        if (sourceOffset < 0 || sourceOffset >= markdown.Length)
        {
            return false;
        }
        var lineStart = markdown.LastIndexOf('\n', Math.Clamp(sourceOffset - 1, 0, markdown.Length - 1)) + 1;
        if (sourceOffset < lineStart)
        {
            lineStart = sourceOffset;
        }
        var lineEnd = markdown.IndexOf('\n', lineStart);
        if (lineEnd < 0)
        {
            lineEnd = markdown.Length;
        }
        var line = markdown[lineStart..lineEnd];
        string updated;
        var uncheckedMarker = line.IndexOf("- [ ]", StringComparison.Ordinal);
        var checkedMarker = line.IndexOf("- [x]", StringComparison.Ordinal);
        if (checkedMarker >= 0)
        {
            updated = line[..checkedMarker] + "- [ ]" + line[(checkedMarker + 5)..];
        }
        else if (uncheckedMarker >= 0)
        {
            updated = line[..uncheckedMarker] + "- [x]" + line[(uncheckedMarker + 5)..];
        }
        else
        {
            return false;
        }
        Store.CommitContent(markdown[..lineStart] + updated + markdown[lineEnd..]);
        return true;
    }

    public event Action<int>? OutlineNavigated;

    private readonly HashSet<string> _collapsedSections = [];
    public string OutlineQuery { get; private set; } = string.Empty;
    public OutlineRow[] OutlineRows { get; private set; } = [];

    public void RestoreOutline(IEnumerable<string> collapsed)
    {
        _collapsedSections.Clear();
        _collapsedSections.UnionWith(collapsed);
        RefreshOutline();
    }

    public void FilterOutline(string query)
    {
        if (OutlineQuery == query) return;
        OutlineQuery = query;
        RaisePropertyChanged(nameof(OutlineQuery));
        RefreshOutline();
    }

    public void ToggleSection(OutlineItem item)
    {
        if (!_collapsedSections.Add(item.Number)) _collapsedSections.Remove(item.Number);
        Vex.Core.Services.AppSettingsStore.Shared.Update(settings => settings with
        {
            CollapsedOutlineSections = string.Join('\n', _collapsedSections.Order(StringComparer.Ordinal)),
        });
        RefreshOutline();
    }

    public int OutlineFollowOffset { get; private set; } = -1;

    public void UpdateOutlineFollow(int sourceOffset)
    {
        if (SelectedChapterStart >= 0) return;
        var target = -1;
        foreach (var item in OutlineItems)
        {
            if (item.SourceOffset > sourceOffset) break;
            target = item.SourceOffset;
        }
        if (target == OutlineFollowOffset) return;
        OutlineFollowOffset = target;
        RefreshOutline();
    }

    private void RefreshOutline()
    {
        var selected = SelectedChapterStart >= 0 ? SelectedChapterStart : OutlineFollowOffset;
        OutlineRows = OutlineService.VisibleRows(OutlineItems, OutlineQuery, _collapsedSections, selected);
        RaisePropertyChanged(nameof(OutlineRows));
    }

    public void NavigateToOutline(OutlineItem item)
    {
        SelectChapter(item.SourceOffset);
        OutlineNavigated?.Invoke(item.SourceOffset);
        NavigateToLine(item.Line);
    }

    public void CycleLanguage()
    {
        _i18n.Select((_i18n.SelectedIndex + 1) % _i18n.Cultures.Count);
    }

    public DocumentStore Store { get; }

    public ReadingPositionStore ReadingPositions => _readingPositions;

    public Vex.Core.Services.QuickNoteService QuickNotes { get; }

    public Action? ShowQuickNote { get; set; }

    public void RecordReadingPosition(int offset)
    {
        if (!Store.HasPath) return;
        var text = Store.Markdown;
        _readingPositions.Record(Store.FilePath!, Math.Clamp(offset, 0, text.Length));
    }

    public int? ConsumePendingReadingOffset()
    {
        var value = _pendingReadingOffset;
        _pendingReadingOffset = null;
        return value;
    }

    public event Action? DocumentOpened;

    public bool IsHistoryVisible { get; private set; }
    public int HistoryVersion { get; private set; }
    public IReadOnlyList<DocumentHistoryEntry> HistoryEntries { get; private set; } = [];
    public DocumentHistoryEntry? SelectedHistoryEntry { get; private set; }
    public IReadOnlyList<HistoryDiffLine> HistoryDiffLines { get; private set; } = [];

    public bool HistoryDiffTruncated =>
        HistoryDiffLines.Count >= Vex.Modules.Workspace.Services.DocumentHistoryDiff.MaxLines;

    public string HistoryTime(DocumentHistoryEntry entry) =>
        entry.SavedAt.ToString("MM-dd HH:mm:ss", System.Globalization.CultureInfo.InvariantCulture);

    public string HistorySize(DocumentHistoryEntry entry) =>
        entry.Length >= 1024
            ? (entry.Length / 1024d).ToString("0.#", System.Globalization.CultureInfo.InvariantCulture) + " KB"
            : entry.Length.ToString("0", System.Globalization.CultureInfo.InvariantCulture) + " B";

    public void OpenDocumentHistory()
    {
        if (!Store.HasPath) return;
        RecordHistorySnapshot();
        HistoryEntries = _documentHistory.List(Store.FilePath!);
        if (HistoryEntries.Count == 0)
        {
            SetStatus(T(Lang.WorkbenchView.HistoryEmpty));
            return;
        }
        IsHistoryVisible = true;
        RaisePropertyChanged(nameof(IsHistoryVisible));
        SelectHistoryEntry(HistoryEntries[0]);
    }

    public void CloseDocumentHistory()
    {
        if (!IsHistoryVisible) return;
        IsHistoryVisible = false;
        RaisePropertyChanged(nameof(IsHistoryVisible));
    }

    public void SelectHistoryEntry(DocumentHistoryEntry entry)
    {
        var content = _documentHistory.Read(Store.FilePath ?? string.Empty, entry);
        if (content is null) return;
        SelectedHistoryEntry = entry;
        HistoryDiffLines = DocumentHistoryDiff.DiffLines(Store.Markdown, content);
        HistoryVersion++;
        RaisePropertyChanged(nameof(SelectedHistoryEntry));
        RaisePropertyChanged(nameof(HistoryDiffLines));
        RaisePropertyChanged(nameof(HistoryVersion));
    }

    public void RestoreHistoryEntry(DocumentHistoryEntry entry)
    {
        var content = _documentHistory.Read(Store.FilePath ?? string.Empty, entry);
        if (content is null) return;
        CloseDocumentHistory();
        Markdown = content;
        SetStatus(T(Lang.WorkbenchView.HistoryRestored));
    }

    private void RecordHistorySnapshot()
    {
        if (!Store.HasPath) return;
        lock (_historyGate)
        {
            var content = Store.Markdown;
            if (content == _lastHistoryContent) return;
            _lastHistoryContent = content;
            _lastHistorySnapshotAt = DateTime.UtcNow;
            _documentHistory.Record(Store.FilePath!, content);
        }
    }

    internal void MaybeSnapshotPeriodicHistory(DateTime now)
    {
        string content;
        lock (_historyGate)
        {
            if (!Store.HasPath) return;
            if (Store.Markdown == _lastHistoryContent) return;
            if (now - _lastHistorySnapshotAt < TimeSpan.FromMinutes(5)) return;
            content = Store.Markdown;
            _lastHistoryContent = content;
            _lastHistorySnapshotAt = now;
        }
        try
        {
            _documentHistory.Record(Store.FilePath!, content);
        }
        catch (Exception error)
        {
            CodeWF.Toolkit.Logging.Logger.Warn($"[DocumentHistory.Periodic] {error.Message}", error);
        }
    }

    public I18nService I18n => _i18n;

    public ThemeService ThemeService => _themeService;

    public TypographyService TypographyService => _typographyService;

    public string T(string key) => _i18n.T(key);

    public string T(string key, params object[] arguments) => _i18n.T(key, arguments);

    public string Markdown
    {
        get => Store.Markdown;
        set => Store.UpdateContent(value);
    }

    public async Task<string?> SaveImageAttachmentAsync(byte[] pngBytes)
    {
        if (!Store.HasPath) return null;
        return await _attachmentService.SaveImageAsync(
            Store.FilePath!, pngBytes, "image-" + DateTime.Now.ToString("yyyyMMdd-HHmmss", System.Globalization.CultureInfo.InvariantCulture) + ".png");
    }

    public bool CanUndo => Store.CanUndo;

    public bool CanRedo => Store.CanRedo;

    public void Undo()
    {
        ApplyChange(Store.TryUndo());
    }

    public void Redo()
    {
        ApplyChange(Store.TryRedo());
    }

    private void ApplyChange(ContentChange? change)
    {
        if (change is null)
        {
            return;
        }
        RaisePropertyChanged(nameof(Markdown));
        RaisePropertyChanged(nameof(CanUndo));
        RaisePropertyChanged(nameof(CanRedo));
        SelectEditorRange(change.Offset, change.Length);
    }

    public string? FilePath => Store.FilePath;

    public string? FileName => Store.FilePath is null ? null : Path.GetFileName(Store.FilePath);

    public bool IsDirty => Store.IsDirty;

    public bool HasPath => Store.HasPath;

    public int WordCount { get; private set; }

    public int CharacterCount { get; private set; }

    private readonly Vex.Core.Services.MarkdownStatisticsService _statistics = new();
    private Vex.Core.Models.MarkdownStatistics? _statisticsFull;
    public Vex.Core.Models.MarkdownStatistics? StatisticsFull => _statisticsFull;

    public IReadOnlyList<OutlineItem> OutlineItems { get; private set; } = Array.Empty<OutlineItem>();

    public IReadOnlyList<FrontMatterEntry> FrontMatterEntries { get; private set; } = Array.Empty<FrontMatterEntry>();

    public string PreviewMarkdown
    {
        get
        {
            var result = FrontMatterService.Parse(Store.Markdown);
            return WikiLinkResolver.Patch(result.Body, target => "wiki:" + Uri.EscapeDataString(target));
        }
    }

    public string FindQuery { get; private set; } = string.Empty;
    public bool FindCaseSensitive { get; private set; }
    public bool FindWholeWord { get; private set; }
    public bool FindUseRegex { get; private set; }
    public IReadOnlyList<FindMatch> FindMatches { get; private set; } = Array.Empty<FindMatch>();
    public int FindCurrent { get; private set; } = -1;
    public bool FindBarVisible { get; private set; }

    public event Action? Saved;

    public bool IsPresenting { get; private set; }

    public bool IsGuiding { get; private set; }

    public int GuideStep { get; private set; } = -1;

    public int GuideStepCount => GuideSteps.Length;

    public string GuideMode { get; private set; } = "intro";

    public bool GuideGateReady { get; private set; }

    public void SetGuideGateReady(bool ready)
    {
        if (GuideGateReady == ready)
        {
            return;
        }
        GuideGateReady = ready;
        RaisePropertyChanged(nameof(GuideGateReady));
    }

    private DocumentStore.Session? _guideSession;
    private string? _guideTypography;
    private string? _guideLayout;
    private string? _guideSavedStatus;

    public static readonly string[][] GuideSteps =
    [
        [Lang.WorkbenchViewModel.GuideTitle1, Lang.WorkbenchViewModel.GuideAct1Step1, Lang.WorkbenchViewModel.GuideAct1Summary],
        [Lang.WorkbenchViewModel.GuideTitle2, Lang.WorkbenchViewModel.GuideAct2Step1, Lang.WorkbenchViewModel.GuideAct2Summary],
        [Lang.WorkbenchViewModel.GuideTitle3, Lang.WorkbenchView.GuideGateTypography, Lang.WorkbenchViewModel.GuideAct3Summary],
        [Lang.WorkbenchViewModel.GuideTitle4, Lang.WorkbenchViewModel.GuideAct4Step1, Lang.WorkbenchViewModel.GuideAct4Summary],
        [Lang.WorkbenchViewModel.GuideTitle5, Lang.WorkbenchViewModel.GuideAct5Step1, Lang.WorkbenchViewModel.GuideAct5Summary],
        [Lang.WorkbenchViewModel.GuideTitle6, Lang.WorkbenchViewModel.GuideAct6Step1, Lang.WorkbenchViewModel.GuideAct6Summary],
    ];

    public sealed record CommandEntry(string Key, string Title, string Group, string Gesture, Action Run, Func<bool>? CanRun = null);

    public Vex.Core.Services.ShortcutService Shortcuts { get; } = new();

    public int ShortcutVersion { get; private set; }

    public string? CommandTitle(string key) => _commands.FirstOrDefault(command => command.Key == key)?.Title;

    public EditActionDispatchService EditActions { get; } = new();

    public SplitRatioService SplitRatios { get; } = new();

    private static string CommandGroupKey(string key) => key.Split('.')[0] switch
    {
        "file" => Lang.WorkbenchViewModel.MenuFile,
        "view" => Lang.WorkbenchViewModel.MenuView,
        "help" => Lang.WorkbenchViewModel.MenuHelp,
        "tools" => Lang.WorkbenchViewModel.SettingsTitle,
        "git" => Lang.WorkbenchViewModel.GitPrefCategory,
        "edit" => Lang.WorkbenchViewModel.MenuEdit,
        "insert" => Lang.WorkbenchViewModel.CommandGroupInsert,
        _ => string.Empty,
    };

    private readonly List<CommandEntry> _commands = [];
    private IReadOnlyList<CommandEntry> _filteredCommands = Array.Empty<CommandEntry>();
    private string _paletteQuery = string.Empty;

    public IReadOnlyList<CommandEntry> FilteredCommands => _filteredCommands;

    public string PaletteQuery { get; private set; } = string.Empty;
    public bool IsQuickOpen { get; private set; }
    private string[] _quickFiles = [];

    public int PaletteVersion { get; private set; }

    public void RegisterCommand(string key, string title, Action run, Func<bool>? canRun = null)
    {
        if (_commands.Any(c => c.Key == key) is false)
        {
            _commands.Add(new CommandEntry(key, title, CommandGroupKey(key), Shortcuts.GestureOf(key), run, canRun));
        }
    }

    public bool RebindShortcut(string commandKey, string gesture)
    {
        if (!Shortcuts.TryRebind(commandKey, gesture))
        {
            SetStatus(T(Lang.WorkbenchView.ShortcutConflict));
            return false;
        }
        return true;
    }

    public void ResetShortcuts()
    {
        Shortcuts.ResetAll();
    }

    private void RefreshCommands()
    {
        for (var index = 0; index < _commands.Count; index++)
        {
            var command = _commands[index];
            _commands[index] = command with { Gesture = Shortcuts.GestureOf(command.Key) };
        }
        ShortcutVersion++;
        RaisePropertyChanged(nameof(ShortcutVersion));
        RefreshFilteredCommands();
        PaletteVersion++;
        RaisePropertyChanged(nameof(PaletteVersion));
    }
    public void OpenPalette(bool files = false)
    {
        IsQuickOpen = files;
        _quickFiles = files ? RecentPaths.Where(File.Exists)
            .Concat(MountedRoots.SelectMany(root => FullTextSearchService.Paths(root.Tree)))
            .Concat(TreeRoot is { } tree ? FullTextSearchService.Paths(tree.Children) : [])
            .Distinct(OperatingSystem.IsWindows() ? StringComparer.OrdinalIgnoreCase : StringComparer.Ordinal)
            .ToArray() : [];
        _paletteQuery = string.Empty;
        PaletteQuery = string.Empty;
        RefreshFilteredCommands();
        PaletteVersion++;
        RaisePropertyChanged(nameof(PaletteVersion));
    }

    public void UpdatePaletteQuery(string query)
    {
        _paletteQuery = query;
        PaletteQuery = query;
        RefreshFilteredCommands();
        PaletteVersion++;
        RaisePropertyChanged(nameof(PaletteVersion));
    }

    public bool StatusBarVisible { get; private set; } = true;
    internal Func<string, bool>? ChangeSidebar { get; set; }
    internal Func<string, Task<bool>>? WriteClipboardHtml { get; set; }
    internal Action? ShowStatistics { get; set; }
    internal Action? ShowDocumentDetails { get; set; }
    internal Action? ShowMcpSettings { get; set; }
    internal bool McpSettingsRequested { get; set; }

    internal bool AiSettingsRequested { get; set; }
    internal Action? SelectMcpSettings { get; set; }
    internal Action? ShowAbout { get; set; }

    internal void SetStatusBarVisible(bool visible)
    {
        StatusBarVisible = visible;
        RaisePropertyChanged(nameof(StatusBarVisible));
    }

    public sealed record PlatformCopyRequest(string Markdown, Vex.Core.Export.SocialCopyProfile Profile,
        double Size, double Leading, string Accent, string? DocumentPath, MarkdownExportStyle? Style = null);

    internal Vex.Core.Export.SocialCopyProfile ProfileFor(Vex.Core.Export.SocialCopyTarget target) =>
        Vex.Core.Export.SocialCopyProfiles.Resolve(target);

    internal PlatformCopyRequest PreparePlatformCopy(Vex.Core.Export.SocialCopyTarget target)
    {
        var metrics = TypographyMetrics(TypographyKey);
        return new PlatformCopyRequest(Markdown, ProfileFor(target),
            metrics.Size, metrics.Leading, TypographyAccentColor(ThemeService.IsDark), Store.FilePath,
            _typographyService.BuildPlatformExportStyle(TypographyKey, ThemeService.MarkdownDensity, dark: false));
    }

    internal static string BuildPlatformHtml(Vex.Core.Export.SocialCopyTarget target, PlatformCopyRequest request)
    {
        return Vex.Core.Export.PlatformCopyService.BuildHtml(request.Markdown, request.Profile,
            request.Size, request.Leading, request.Accent,
            documentPath: request.DocumentPath,
            mermaidRasterizer: Vex.Services.SocialImageRaster.MermaidToDataUri,
            mathRasterizer: Vex.Services.SocialImageRaster.MathToDataUri,
            style: request.Style);
    }

    internal bool TryOpenPanel(string panel)
    {
        Action? show = panel switch
        {
            "find" => () => OpenFind(false),
            "replace" => () => OpenFind(true),
            "properties" => ShowDocumentDetails,
            "wordCount" => ShowStatistics,
            "mcpSettings" => ShowMcpSettings,
            "changelog" => _commands.FirstOrDefault(c => c.Key == "help.changelog")?.Run,
            "thanks" => _commands.FirstOrDefault(c => c.Key == "help.credits")?.Run,
            "about" => ShowAbout,
            _ => null
        };
        if (show is null || IsGuiding || IsPresenting) return false;
        show();
        return true;
    }

    public void RunCommand(string key)
    {
        var command = _commands.FirstOrDefault(c => c.Key == key);
        command?.Run();
    }

    private string CommandGroupLabel(string key)
    {
        if (key.Length == 0) return string.Empty;
        var label = T(key);
        return label.Length >= 3 && label[^3] == '(' && char.IsAsciiLetter(label[^2]) && label[^1] == ')'
            ? label[..^3].TrimEnd()
            : label;
    }

    public int PaletteOverflow { get; private set; }

    private void RefreshFilteredCommands()
    {
        if (IsQuickOpen)
        {
            PaletteOverflow = 0;
            _filteredCommands = _quickFiles.Where(path => path.Contains(_paletteQuery, StringComparison.OrdinalIgnoreCase))
                .Take(80).Select(path => new CommandEntry(path, Path.GetFileName(path), string.Empty, string.Empty, static () => { })).ToArray();
            return;
        }
        var matches = _commands.Select(c => c with { Title = T(c.Title) })
            .Where(c => c.CanRun?.Invoke() is not false)
            .Where(c => string.IsNullOrWhiteSpace(_paletteQuery) ||
                _i18n.FormatCulture.CompareInfo.IndexOf(c.Title, _paletteQuery, System.Globalization.CompareOptions.IgnoreCase) >= 0)
            .ToList();
        _filteredCommands = matches.Take(40)
            .Select(c => c with { Group = CommandGroupLabel(c.Group) })
            .ToArray();
        PaletteOverflow = Math.Max(0, matches.Count - _filteredCommands.Count);
    }

    public IReadOnlyList<OutlineItem> PresentationSections { get; private set; } = Array.Empty<OutlineItem>();

    public int PresentationIndex { get; private set; } = -1;

    public OutlineItem? CurrentSection => IsPresenting && PresentationIndex >= 0 && PresentationIndex < PresentationSections.Count
        ? PresentationSections[PresentationIndex]
        : null;

    public void StartGuide()
    {
        if (IsGuiding || Store.Saving) return;
        CancelScheduledWrites();
        _guideSession = Store.CaptureSession();
        _guideTypography = TypographyKey;
        _guideLayout = Layout;
        _guideSavedStatus = StatusText;
        IsGuiding = true;
        GuideStep = 0;
        GuideMode = "intro";
        SetGuideGateReady(false);
        Store.LoadNew(T(Lang.WorkbenchViewModel.GuideTemporaryDocument));
        RaisePropertyChanged(nameof(IsGuiding));
        RaisePropertyChanged(nameof(GuideStep));
        RaisePropertyChanged(nameof(GuideMode));
        RaisePropertyChanged(nameof(GuideStepCount));
    }

    public void BeginGuide()
    {
        if (IsGuiding is false)
        {
            return;
        }
        GuideStep = Math.Max(0, GuideStep);
        GuideMode = "live";
        SetGuideGateReady(false);
        RaisePropertyChanged(nameof(GuideStep));
        RaisePropertyChanged(nameof(GuideMode));
    }

    public void NextGuideStep()
    {
        if (IsGuiding is false)
        {
            return;
        }
        if (GuideMode is "intro")
        {
            BeginGuide();
            return;
        }
        if (GuideMode is "live")
        {
            if (GuideGateReady is false)
            {
                return;
            }
            GuideMode = GuideStep >= GuideSteps.Length - 1 ? "final" : "result";
            SetGuideGateReady(false);
        }
        else if (GuideStep >= GuideSteps.Length - 1)
        {
            ExitGuide();
            return;
        }
        else
        {
            GuideStep++;
            GuideMode = "live";
            SetGuideGateReady(false);
        }
        RaisePropertyChanged(nameof(GuideMode));
        RaisePropertyChanged(nameof(GuideStep));
    }

    public void PreviousGuideStep()
    {
        if (IsGuiding is false || GuideStep <= 0)
        {
            return;
        }
        GuideStep--;
        GuideMode = "live";
        SetGuideGateReady(false);
        RaisePropertyChanged(nameof(GuideStep));
        RaisePropertyChanged(nameof(GuideMode));
    }

    public void ExitGuide()
    {
        if (IsGuiding is false)
        {
            return;
        }
        if (IsPresenting) ExitPresentation();
        IsGuiding = false;
        GuideStep = -1;
        GuideMode = "intro";
        SetGuideGateReady(false);
        Store.RestoreSession(_guideSession!);
        _guideSession = null;
        if (_guideTypography is { } typography && TypographyKey != typography) SetTypography(typography);
        if (_guideLayout is { } layout && Layout != layout) SetLayout(layout);
        StatusText = _guideSavedStatus ?? T(Lang.WorkbenchViewModel.WorkbenchReady);
        if (Store.IsDirty) ScheduleDraft();
        _guideSavedStatus = null;
        RaisePropertyChanged(nameof(IsGuiding));
        RaisePropertyChanged(nameof(GuideStep));
        RaisePropertyChanged(nameof(GuideMode));
    }

    public PresentationSlide[] Slides { get; private set; } = [];

    public void PresentDocument()
    {
        if (IsPresenting) return;
        Slides = PresentationDeck.Create(Markdown, FileName ?? T(Lang.WorkbenchViewModel.WorkbenchUntitledTitle));
        BeginPresentation(Slides.Select(page => page.Heading).ToArray());
    }

    public void StartPresentation()
    {
        if (IsPresenting) return;
        BeginPresentation(OutlineItems.Where(item => item.Level <= 2).ToArray());
    }

    private void BeginPresentation(OutlineItem[] sections)
    {
        if (sections.Length == 0) return;
        SetPresentationMapMode(false);
        PresentationSections = sections;
        IsPresenting = true;
        PresentationIndex = 0;
        PublishPresentationSection();
        RaisePropertyChanged(nameof(IsPresenting));
        RaisePropertyChanged(nameof(PresentationSections));
        RaisePropertyChanged(nameof(PresentationIndex));
        RaisePropertyChanged(nameof(CurrentSection));
    }

    public bool PresentationMapMode { get; private set; }

    public (double Minimum, double Maximum, double Step) PresentationZoomBounds =>
        PresentationMapMode ? (15d, 300d, 5d) : (100d, 250d, 10d);

    public void SetPresentationMapMode(bool map)
    {
        if (PresentationMapMode == map) return;
        PresentationMapMode = map;
        RaisePropertyChanged(nameof(PresentationMapMode));
        RaisePropertyChanged(nameof(PresentationZoomBounds));
    }

    public void ExitPresentation()
    {
        if (IsPresenting is false)
        {
            return;
        }
        var lastSection = CurrentSection;
        IsPresenting = false;
        Slides = [];
        PresentationIndex = -1;
        PresentationSections = Array.Empty<OutlineItem>();
        EventBus.Default.Publish(new MarkdownPreviewRefreshCommand(Store.Markdown, Store.FilePath, DateTimeOffset.UtcNow.Ticks));
        RaisePropertyChanged(nameof(IsPresenting));
        RaisePropertyChanged(nameof(PresentationSections));
        RaisePropertyChanged(nameof(PresentationIndex));
        RaisePropertyChanged(nameof(CurrentSection));
        if (!IsGuiding && lastSection is not null) NavigateToOutline(lastSection);
    }

    public void NextSection()
    {
        NavigatePresentation(PresentationIndex + 1);
    }

    public void PreviousSection() => NavigatePresentation(PresentationIndex - 1);

    public void NavigatePresentation(int index)
    {
        if (!IsPresenting || index < 0 || index >= PresentationSections.Count || index == PresentationIndex) return;
        PresentationIndex = index;
        PublishPresentationSection();
        RaisePropertyChanged(nameof(PresentationIndex));
        RaisePropertyChanged(nameof(CurrentSection));
    }

    private void PublishPresentationSection()
    {
        if (Slides.Length == 0 && CurrentSection is { } section)
        {
            NavigateToLine(section.Line);
        }
    }

    public int MapVersion { get; private set; }

    public string MapLayout { get; private set; } = "right";

    public int MapLayoutVersion { get; private set; }

    public int MapSettingsVersion { get; private set; }

    public int MapCollapsedVersion { get; private set; }

    public string MapStyle { get; private set; } = "quiet";

    public int MapSummaryLength { get; private set; } = 30;

    public bool MapShowParagraphs { get; private set; } = true;

    public bool MapShowLists { get; private set; } = true;

    public bool MapShowBlocks { get; private set; }

    public int SelectedChapterStart { get; private set; } = -1;

    internal sealed record MapContentSelection(int Start, int Length, int Line, int EndLine, string Kind, string Text);

    internal MapContentSelection? SelectedMapContent { get; private set; }

    internal string MapContentKindLabel(string kind) => T(kind switch
    {
        "paragraph" => Lang.MapPane.MapParagraphKind,
        "list" => Lang.MapPane.MapListKind,
        "alert" => Lang.MapPane.WBAlertNode,
        "quote" => Lang.MapPane.MapQuoteKind,
        "table" => Lang.MapPane.MapTableKind,
        "code" => Lang.MapPane.MapCodeKind,
        "math" => Lang.MapPane.MapMathKind,
        "frontmatter" => Lang.MapPane.MapMetadataKind,
        _ => Lang.MapPane.MapContentKind
    });

    internal void SelectMapContent(ChapterMapTree.Node node)
    {
        if (node.IsHeading || node.Start >= 0) return;
        var source = Store.Markdown;
        var block = ChapterMapBlocks.Parse(source).FirstOrDefault(item => item.Line == -node.Start && item.Kind == node.Kind);
        if (block is null) return;
        var offset = 0;
        var start = 0;
        for (var line = 1; line <= block.EndLine; line++)
        {
            if (line == block.Line) start = offset;
            var distance = source.AsSpan(offset).IndexOfAny('\r', '\n');
            offset = distance < 0 ? source.Length : offset + distance;
            if (line == block.EndLine) break;
            if (offset == source.Length) return;
            if (source[offset++] == '\r' && offset < source.Length && source[offset] == '\n') offset++;
        }
        var text = block.Kind is "code" or "table" or "frontmatter" or "math" || block.Plain.Length == 0
            ? block.Raw : block.Plain;
        SetMapSelection(-1, new MapContentSelection(start, offset - start, block.Line, block.EndLine, block.Kind, text));
    }

    public int MapSelectionVersion { get; private set; }

    private readonly HashSet<int> _mapCollapsed = [];

    private (bool Paragraphs, bool Lists, bool Blocks) _mapContentVisibility = (true, true, false);

    private string? _mapSourceReturnLayout;

    public ChapterMapTree BuildChapterMap()
    {
        var document = new MarkdownChapterDocument(Store.Markdown);
        var fallback = FileName ?? T(Lang.WorkbenchViewModel.WorkbenchUntitledTitle);
        var tree = ChapterMapTree.FromBlocks(document, fallback, MapSummaryLength,
            MapShowParagraphs, MapShowLists, MapShowBlocks);
        return _mapCollapsed.Count > 0 ? tree.Prune(_mapCollapsed) : tree;
    }

    public bool IsMapCollapsed(int start) => _mapCollapsed.Contains(start);

    public int MapCollapsedCount => _mapCollapsed.Count;

    public void ToggleMapCollapsed(int start)
    {
        if (!_mapCollapsed.Remove(start)) _mapCollapsed.Add(start);
        MapCollapsedVersion++;
        RaisePropertyChanged(nameof(MapCollapsedVersion));
    }

    public void ToggleMapToolbar() => ConfigureWriting(Writing with { MapToolbarPinned = !Writing.MapToolbarPinned });

    public void CollapseMapAll()
    {
        var tree = ChapterMapTree.FromBlocks(new MarkdownChapterDocument(Store.Markdown),
            FileName ?? T(Lang.WorkbenchViewModel.WorkbenchUntitledTitle), MapSummaryLength,
            MapShowParagraphs, MapShowLists, MapShowBlocks);
        _mapCollapsed.Clear();
        foreach (var node in tree.Nodes)
        {
            if (node.Parent is not null && node.IsHeading && node.Children.Count > 0)
            {
                _mapCollapsed.Add(node.Start);
            }
        }
        MapCollapsedVersion++;
        RaisePropertyChanged(nameof(MapCollapsedVersion));
    }

    public void ExpandMapAll()
    {
        if (_mapCollapsed.Count == 0)
        {
            return;
        }
        _mapCollapsed.Clear();
        MapCollapsedVersion++;
        RaisePropertyChanged(nameof(MapCollapsedVersion));
    }

    public void SetMapDisplay(int? summaryLength, bool? showParagraphs, bool? showLists, bool? showBlocks)
    {
        var changed = false;
        if (summaryLength is { } length && Math.Clamp(length, 1, 120) != MapSummaryLength)
        {
            MapSummaryLength = Math.Clamp(length, 1, 120);
            changed = true;
        }
        if (showParagraphs is { } paragraphs && paragraphs != MapShowParagraphs)
        {
            MapShowParagraphs = paragraphs;
            changed = true;
        }
        if (showLists is { } lists && lists != MapShowLists)
        {
            MapShowLists = lists;
            changed = true;
        }
        if (showBlocks is { } blocks && blocks != MapShowBlocks)
        {
            MapShowBlocks = blocks;
            changed = true;
        }
        if (changed)
        {
            MapSettingsVersion++;
            RaisePropertyChanged(nameof(MapSettingsVersion));
        }
    }

    public void ToggleMapHeadingsOnly()
    {
        if (MapHeadingsOnly)
        {
            SetMapDisplay(null, _mapContentVisibility.Paragraphs, _mapContentVisibility.Lists, _mapContentVisibility.Blocks);
        }
        else
        {
            _mapContentVisibility = (MapShowParagraphs, MapShowLists, MapShowBlocks);
            SetMapDisplay(null, false, false, false);
        }
    }

    public bool MapHeadingsOnly => !MapShowParagraphs && !MapShowLists && !MapShowBlocks;

    internal void ApplyMapSummaryInput(string value)
    {
        if (int.TryParse(value, out var length) && length is >= 1 and <= 120)
        {
            SetMapDisplay(length, null, null, null);
        }
    }

    private static readonly string[] MapStyleKeys = ["quiet", "colorful", "outline", "capsule", "underline", "mono"];

    public void SetMapStyle(string style)
    {
        if (MapStyle == style || MapStyleKeys.Contains(style) is false)
        {
            return;
        }
        MapStyle = style;
        MapSettingsVersion++;
        RaisePropertyChanged(nameof(MapStyle));
        RaisePropertyChanged(nameof(MapSettingsVersion));
    }

    public IReadOnlyList<InstantBlock> InstantBlocks() => InstantEditing.Slice(Store.Markdown);

    public void MoveInstantBlock(int fromIndex, int toIndex)
    {
        var markdown = Store.Markdown;
        var blocks = InstantEditing.Slice(markdown);
        var count = blocks.Count;
        if (fromIndex < 0 || fromIndex >= count || toIndex < 0 || toIndex >= count || fromIndex == toIndex)
        {
            return;
        }
        var frontMatter = count > 0 && FrontMatterEntries.Count > 0
            && blocks[0].Raw.TrimStart().StartsWith("---", StringComparison.Ordinal);
        if (frontMatter && (fromIndex == 0 || toIndex == 0))
        {
            return;
        }
        var raws = new string[count];
        var gaps = new string[count - 1];
        for (var i = 0; i < count; i++)
        {
            raws[i] = markdown[blocks[i].Start..blocks[i].End];
            if (i < count - 1)
            {
                gaps[i] = markdown[blocks[i].End..blocks[i + 1].Start];
            }
        }
        var tail = markdown[blocks[count - 1].End..];
        var seam = gaps[fromIndex < count - 1 ? fromIndex : fromIndex - 1];
        var order = new List<int>(count);
        for (var i = 0; i < count; i++)
        {
            if (i != fromIndex)
            {
                order.Add(i);
            }
        }
        order.Insert(toIndex, fromIndex);
        var builder = new StringBuilder();
        for (var k = 0; k < order.Count; k++)
        {
            builder.Append(raws[order[k]]);
            if (k + 1 < order.Count)
            {
                builder.Append(order[k + 1] == order[k] + 1 ? gaps[order[k]] : seam);
            }
        }
        builder.Append(order[^1] == count - 1 ? tail : seam);
        SetMarkdown(builder.ToString());
    }

    internal bool ToggleRenderedTask(string rendered, int origin, int marker, bool wasChecked)
    {
        var source = Markdown;
        if (origin < 0 || origin > source.Length - rendered.Length ||
            marker < 0 || marker > rendered.Length - 3 ||
            !source.AsSpan(origin, rendered.Length).SequenceEqual(rendered) ||
            rendered[marker] != '[' || rendered[marker + 2] != ']') return false;
        var state = rendered[marker + 1];
        if (wasChecked ? state is not ('x' or 'X') : state != ' ') return false;
        var position = origin + marker + 1;
        SetMarkdown(string.Concat(source.AsSpan(0, position), wasChecked ? " " : "x", source.AsSpan(position + 1)));
        return true;
    }

    public void ToggleDocumentTask(InstantBlock block)
    {
        if (!block.IsPlainTask || block.End > Markdown.Length ||
            !Markdown.AsSpan(block.Start, block.End - block.Start).SequenceEqual(block.Raw)) return;
        var mark = block.Start + block.Raw.IndexOf('[') + 1;
        SetMarkdown(Markdown[..mark] + (block.Checked == true ? " " : "x") + Markdown[(mark + 1)..]);
    }

    public void CommitInstantBlock(int start, int end, string raw)
    {
        var updated = InstantEditing.Commit(Store.Markdown, start, end, raw);
        if (string.Equals(updated, Store.Markdown, StringComparison.Ordinal))
        {
            return;
        }
        Store.CommitContent(updated);
        StatusText = T(Lang.WorkbenchViewModel.InstantBlockUpdated);
        RaisePropertyChanged(nameof(StatusText));
    }

    internal void LocateChapterSource()
    {
        var offset = SelectedMapContent?.Start ?? SelectedChapterStart;
        var length = SelectedMapContent?.Length ?? 0;
        if (offset < 0 || offset > Markdown.Length || IsPresenting) return;
        if (Layout is "map" or "instant-map")
        {
            _mapSourceReturnLayout = Layout;
            SetLayout("source-map", (offset, length));
            return;
        }
        RestoreCaret(offset, length);
    }

    public void ToggleMapSource()
    {
        if (_mapSourceReturnLayout is null)
        {
            _mapSourceReturnLayout = Layout is "source-map" ? "source" : Layout;
            SetLayout("source-map");
        }
        else
        {
            SetLayout(_mapSourceReturnLayout);
            _mapSourceReturnLayout = null;
        }
    }

    public string ChapterTitle(int start)
    {
        var document = new MarkdownChapterDocument(Store.Markdown);
        var chapter = document.At(start);
        return chapter?.Title ?? string.Empty;
    }

    public int ChapterLevel(int start)
    {
        var document = new MarkdownChapterDocument(Store.Markdown);
        return document.At(start)?.Level ?? 0;
    }

    public string ChapterBody(int start)
    {
        var document = new MarkdownChapterDocument(Store.Markdown);
        return document.At(start) is { } chapter ? document.Body(chapter) : string.Empty;
    }

    public int ChapterLine(int start)
    {
        var document = new MarkdownChapterDocument(Store.Markdown);
        return document.At(start)?.Line ?? 1;
    }

    public void SetChapterBody(int start, string body)
    {
        var document = new MarkdownChapterDocument(Store.Markdown);
        if (document.At(start) is not { } chapter)
        {
            return;
        }
        Store.CommitContent(document.SetBody(chapter, body));
        SelectChapter(start);
        StatusText = T(Lang.WorkbenchViewModel.ChapterSetBodyStatus);
        RaisePropertyChanged(nameof(StatusText));
    }

    public int ChapterDescendantCount(int start)
    {
        var document = new MarkdownChapterDocument(Store.Markdown);
        if (document.At(start) is not { } chapter)
        {
            return 0;
        }
        return document.Chapters.Count(item => item.Start > start && item.Start < chapter.End);
    }

    public bool ChapterIsRoot(int start) => BuildChapterMap().Root.Start == start;

    public bool ChapterCanPromote(int start)
    {
        var document = new MarkdownChapterDocument(Store.Markdown);
        return document.At(start) is { } chapter
            && chapter.Parent is { } parent
            && (document.At(parent)?.Level ?? 0) > 0;
    }

    public bool ChapterCanDemote(int start)
    {
        var document = new MarkdownChapterDocument(Store.Markdown);
        if (document.At(start) is not { } chapter)
        {
            return false;
        }
        var siblings = document.Siblings(chapter).ToArray();
        return Array.FindIndex(siblings, item => item.Start == start) > 0;
    }

    public bool ChapterCanMove(int start, int direction)
    {
        var document = new MarkdownChapterDocument(Store.Markdown);
        if (document.At(start) is not { } chapter)
        {
            return false;
        }
        var siblings = document.Siblings(chapter).ToArray();
        var index = Array.FindIndex(siblings, item => item.Start == start);
        var other = index + direction;
        return other >= 0 && other < siblings.Length;
    }

    public void RenameChapter(int start, string title)
    {
        var normalized = title.Trim().Replace('\r', ' ').Replace('\n', ' ');
        if (normalized.Length == 0)
        {
            StatusText = T(Lang.WorkbenchViewModel.ChapterTitleRequired);
            RaisePropertyChanged(nameof(StatusText));
            return;
        }
        var document = new MarkdownChapterDocument(Store.Markdown);
        if (document.At(start) is not { } chapter)
        {
            return;
        }
        Store.CommitContent(document.Rename(chapter, normalized));
        SelectChapter(start);
        StatusText = T(Lang.WorkbenchViewModel.ChapterRenamed);
        RaisePropertyChanged(nameof(StatusText));
    }

    public void AddChapter(int start, bool child)
    {
        var document = new MarkdownChapterDocument(Store.Markdown);
        var chapter = document.At(start);
        string text;
        int newStart;
        try
        {
            (text, newStart) = document.Add(chapter, child, T(Lang.WorkbenchViewModel.WSNewChapter));
        }
        catch (InvalidOperationException error)
        {
            CodeWF.Toolkit.Logging.Logger.Warn($"[Chapter] {error}", error);
            StatusText = T(Lang.WorkbenchViewModel.ChapterMaxLevel);
            RaisePropertyChanged(nameof(StatusText));
            return;
        }
        Store.CommitContent(text);
        SelectChapter(newStart);
        StatusText = T(child ? Lang.WorkbenchViewModel.ChapterAddedChild : Lang.WorkbenchViewModel.ChapterAddedSibling);
        RaisePropertyChanged(nameof(StatusText));
    }

    public void DeleteChapter(int start, bool keepContent)
    {
        var document = new MarkdownChapterDocument(Store.Markdown);
        if (document.At(start) is not { } chapter)
        {
            return;
        }
        if (BuildChapterMap().Root.Start == start)
        {
            return;
        }
        var nextSelect = chapter.Parent ?? -1;
        Store.CommitContent(document.Delete(chapter, keepContent));
        SelectChapter(nextSelect);
        StatusText = T(Lang.WorkbenchViewModel.ChapterDeleted);
        RaisePropertyChanged(nameof(StatusText));
    }

    public void MoveChapter(int start, int targetStart, string position)
    {
        var document = new MarkdownChapterDocument(Store.Markdown);
        var chapter = document.At(start);
        var target = document.At(targetStart);
        if (chapter is null || target is null)
        {
            return;
        }
        try
        {
            var (text, newStart) = document.Move(chapter, target, position);
            Store.CommitContent(text);
            SelectChapter(newStart);
            StatusText = T(Lang.WorkbenchViewModel.ChapterMoved);
            RaisePropertyChanged(nameof(StatusText));
        }
        catch (InvalidOperationException error)
        {
            CodeWF.Toolkit.Logging.Logger.Warn($"[Chapter] {error}", error);
            StatusText = T(Lang.WorkbenchViewModel.ChapterMaxLevel);
            RaisePropertyChanged(nameof(StatusText));
        }
    }

    public void PromoteChapter(int start)
    {
        var document = new MarkdownChapterDocument(Store.Markdown);
        var chapter = document.At(start);
        if (chapter is null || chapter.Parent is not { } parentStart)
        {
            return;
        }
        var parent = document.At(parentStart);
        if (parent is null || parent.Level == 0)
        {
            return;
        }
        MoveChapter(start, parentStart, "after");
    }

    public void DemoteChapter(int start)
    {
        var document = new MarkdownChapterDocument(Store.Markdown);
        var chapter = document.At(start);
        if (chapter is null)
        {
            return;
        }
        var siblings = document.Siblings(chapter).ToArray();
        var index = Array.FindIndex(siblings, item => item.Start == start);
        if (index <= 0)
        {
            return;
        }
        MoveChapter(start, siblings[index - 1].Start, "child");
    }

    public void MoveChapterSibling(int start, int direction)
    {
        var document = new MarkdownChapterDocument(Store.Markdown);
        var chapter = document.At(start);
        if (chapter is null)
        {
            return;
        }
        var siblings = document.Siblings(chapter).ToArray();
        var index = Array.FindIndex(siblings, item => item.Start == start);
        var other = index + direction;
        if (other < 0 || other >= siblings.Length)
        {
            return;
        }
        MoveChapter(start, siblings[other].Start, direction < 0 ? "before" : "after");
    }

    public void CycleMapLayout()
    {
        var keys = ChapterMapLayoutModeCatalog.Items.Select(item => item.Key).ToArray();
        var index = Array.IndexOf(keys, MapLayout);
        SetMapLayout(keys[(index + 1) % keys.Length]);
    }

    public void SetMapLayout(string key)
    {
        if (ChapterMapLayoutModeCatalog.TryParse(key, out _) is false || MapLayout == key)
        {
            return;
        }
        MapLayout = key;
        MapLayoutVersion++;
        RaisePropertyChanged(nameof(MapLayout));
        RaisePropertyChanged(nameof(MapLayoutVersion));
    }

    public void SelectChapter(int start) => SetMapSelection(start, null);

    private void SetMapSelection(int start, MapContentSelection? content)
    {
        if (SelectedChapterStart == start && SelectedMapContent == content)
        {
            return;
        }
        SelectedMapContent = content;
        SelectedChapterStart = start;
        RefreshOutline();
        MapSelectionVersion++;
        RaisePropertyChanged(nameof(SelectedChapterStart));
        RaisePropertyChanged(nameof(MapSelectionVersion));
    }

    public static readonly string[] LayoutKeys =
    [
        "instant", "source", "read", "map", "source-render", "source-map", "instant-map", "three",
    ];

    public string Layout { get; private set; } = "instant";

    public int LayoutVersion { get; private set; }

    internal (int Offset, int Length)? PendingCaret { get; private set; }

    public bool ShowEditor => Layout is "instant" or "source" or "three" or "source-render" or "source-map" or "instant-map";

    public bool ShowPreview => Layout is "read" or "three" or "source-render";

    public bool ShowMap => Layout is "map" or "three" or "source-map" or "instant-map";

    public void TogglePreview()
    {
        SetLayout(ShowPreview ? "instant" : "source-render");
    }

    public void SetLayout(string layout) => SetLayout(layout, null);

    private void SetLayout(string layout, (int Offset, int Length)? caret)
    {
        if (LayoutKeys.Contains(layout) && Layout != layout)
        {
            PendingCaret = caret ?? (ShowEditor && !IsGuiding
                ? CaptureCaret()
                : null);
            Layout = layout;
            LayoutVersion++;
            if (!ShowEditor) PendingCaret = null;
            RaisePropertyChanged(nameof(Layout));
            RaisePropertyChanged(nameof(LayoutVersion));
            RaisePropertyChanged(nameof(ShowEditor));
            RaisePropertyChanged(nameof(ShowPreview));
            RaisePropertyChanged(nameof(ShowMap));
            Detachment.AutoReturnExcept(layout);
            RaisePropertyChanged(nameof(IsViewDetached));
        }
    }

    public ViewDetachmentService Detachment { get; } = new();

    public bool IsViewDetached
    {
        get
        {
            var slot = ViewDetachmentService.SlotFor(Layout);
            return slot.Length > 0 && Detachment.IsDetached(slot);
        }
    }

    public bool DetachCurrentView()
    {
        var slot = ViewDetachmentService.SlotFor(Layout);
        if (slot.Length == 0 || !Detachment.Detach(slot, DetachmentTitle(slot)))
        {
            SetStatus(T(Lang.WorkbenchView.WSFloat) + " · " + T(Lang.WorkbenchView.ErrorMessageActionFailed));
            return false;
        }
        return true;
    }

    public bool ReturnDetachedView() => Detachment.Return(ViewDetachmentService.SlotFor(Layout));

    public string DetachmentTitle(string slot)
    {
        var label = slot == ViewDetachmentService.MapSlot
            ? T(Lang.WorkbenchToolbar.WSMap)
            : T(Lang.WorkbenchToolbar.WSRead);
        return label + " · " + (FileName ?? T(Lang.WorkbenchViewModel.WorkbenchUntitledTitle)) + " · Vex";
    }

    private void OnDetachmentChanged() => RaisePropertyChanged(nameof(IsViewDetached));

    private (int Offset, int Length) CaptureCaret()
    {
        var selection = EditorSelection();
        return (Math.Clamp(selection.StartOffset, 0, Markdown.Length),
            Math.Max(0, Math.Min(selection.Length, Markdown.Length - selection.StartOffset)));
    }

    internal void ClearPendingCaret() => PendingCaret = null;

    internal void RestoreCaret(int offset, int length) =>
        EventBus.Default.Publish(new RestoreCaretCommand(offset, length) { DocumentSource = Store.SourceId });

    public string WorkspaceSearchQuery { get; private set; } = string.Empty;

    public FileSearchResult[] WorkspaceSearchResults { get; private set; } = [];

    public WorkspaceSearchRow[] WorkspaceSearchRows { get; private set; } = [];

    public bool IsSearching { get; private set; }

    private CancellationTokenSource? _search;

    public void CancelSearch()
    {
        _search?.Cancel();
        _search = null;
        IsSearching = false;
        RaisePropertyChanged(nameof(IsSearching));
    }

    public async Task SearchWorkspaceAsync(string query, bool includeBody = true)
    {
        CancelSearch();
        WorkspaceSearchQuery = query;
        RaisePropertyChanged(nameof(WorkspaceSearchQuery));
        WorkspaceSearchResults = [];
        WorkspaceSearchRows = [];
        RaisePropertyChanged(nameof(WorkspaceSearchRows));
        RaisePropertyChanged(nameof(WorkspaceSearchResults));
        var term = query.Trim();
        if (term.Length == 0) return;

        using var request = new CancellationTokenSource();
        _search = request;
        IsSearching = true;
        RaisePropertyChanged(nameof(IsSearching));
        try
        {
            var token = request.Token;
            var roots = MountedRoots.ToArray();
            if (includeBody) await Task.Delay(200, token);
            var activePath = FilePath;
            var activeText = Markdown;
            var folder = TreeRoot;
            var results = await Task.Run(() =>
            {
                var files = roots.SelectMany(root => FullTextSearchService.Paths(root.Tree))
                    .Concat(folder is null ? [] : FullTextSearchService.Paths(folder.Children))
                    .Distinct(OperatingSystem.IsWindows() ? StringComparer.OrdinalIgnoreCase : StringComparer.Ordinal);
                return FullTextSearchService.SearchFilesAsync(files, term, false, 3, includeBody, true, token, activePath, activeText);
            }, token);
            if (token.IsCancellationRequested) return;
            WorkspaceSearchResults = results;
            WorkspaceSearchRows = results.SelectMany(file => file.Hits.Select(hit => new WorkspaceSearchRow(file, hit))
                .Prepend(new WorkspaceSearchRow(file, null))).ToArray();
            RaisePropertyChanged(nameof(WorkspaceSearchRows));
            RaisePropertyChanged(nameof(WorkspaceSearchResults));
        }
        catch (OperationCanceledException exception) when (request.IsCancellationRequested)
        {
            System.Diagnostics.Trace.WriteLine(exception.Message);
        }
        finally
        {
            if (ReferenceEquals(_search, request))
            {
                _search = null;
                IsSearching = false;
                RaisePropertyChanged(nameof(IsSearching));
            }
        }
    }

    public FindMatch? CurrentMatch => FindCurrent >= 0 && FindCurrent < FindMatches.Count ? FindMatches[FindCurrent] : null;

    public bool ReplaceVisible { get; private set; }
    public string Replacement { get; set; } = string.Empty;
    public string? FindError { get; private set; }
    public bool CanReplace => Layout is not "map" && CurrentMatch is not null;
    private string _previousQuery = string.Empty;
    private string _findSource = string.Empty;

    public void ToggleFindBar()
    {
        if (FindBarVisible) CloseFind();
        else OpenFind(false);
    }

    public void OpenFind(bool replace, string? seed = null)
    {
        ReplaceVisible = replace;
        if (!string.IsNullOrWhiteSpace(seed)) FindQuery = seed;
        else if (!FindBarVisible && FindQuery.Length == 0) FindQuery = _previousQuery;
        FindBarVisible = true;
        RaisePropertyChanged(nameof(FindBarVisible));
        RefreshMatches(CurrentMatch?.Start ?? 0);
    }

    public void CloseFind()
    {
        if (!FindBarVisible) return;
        FindBarVisible = false;
        _previousQuery = FindQuery;
        FindQuery = string.Empty;
        _findSource = string.Empty;
        FindError = null;
        FindMatches = Array.Empty<FindMatch>();
        FindCurrent = -1;
        RaisePropertyChanged(nameof(FindBarVisible));
        RaisePropertyChanged(nameof(FindQuery));
        RaisePropertyChanged(nameof(FindMatches));
        RaisePropertyChanged(nameof(CurrentMatch));
    }

    public void UpdateFindQuery(string query)
    {
        FindQuery = query;
        RaisePropertyChanged(nameof(FindQuery));
        RefreshMatches();
    }

    public void UpdateFindQueryDebounced(string query)
    {
        FindQuery = query;
        RaisePropertyChanged(nameof(FindQuery));
        RefreshMatchesDebounced();
    }

    public void SetFindOption(bool? caseSensitive, bool? wholeWord, bool? useRegex)
    {
        FindCaseSensitive = caseSensitive ?? FindCaseSensitive;
        FindWholeWord = wholeWord ?? FindWholeWord;
        FindUseRegex = useRegex ?? FindUseRegex;
        RaisePropertyChanged(nameof(FindCaseSensitive));
        RaisePropertyChanged(nameof(FindWholeWord));
        RaisePropertyChanged(nameof(FindUseRegex));
        RefreshMatches();
    }

    public int FindNext(int currentPosition) => SeekMatch(currentPosition, false);
    public int FindPrevious(int currentPosition) => SeekMatch(currentPosition, true);

    public void StepFind(bool backwards)
    {
        if (CurrentMatch is { } hit)
        {
            SeekMatchWrapped(backwards ? hit.Start : hit.Start + hit.Length, backwards);
        }
        else
        {
            SeekMatch(0, backwards);
        }
    }

    private int SeekMatch(int position, bool backwards)
    {
        FindCurrent = FindReplaceService.NextIndex(FindMatches, position, backwards);
        RaisePropertyChanged(nameof(FindCurrent));
        RaisePropertyChanged(nameof(CurrentMatch));
        return FindCurrent;
    }

    public void ReplaceCurrent(string replacement)
    {
        if (!CanReplace || CurrentMatch is not { } match) return;
        if (Store.Markdown != _findSource) { RefreshMatches(); return; }
        var text = Store.Markdown;
        var value = match.Expand(replacement);
        Store.CommitContent(text[..match.Start] + value + text[(match.Start + match.Length)..]);
        RefreshMatches(match.Start + value.Length);
    }

    public int ReplaceAllMatches(string replacement)
    {
        if (!CanReplace) return 0;
        if (Store.Markdown != _findSource) { RefreshMatches(); return 0; }
        var count = FindMatches.Count;
        Store.CommitContent(FindReplaceService.ReplaceAll(Store.Markdown, FindMatches, replacement));
        RefreshMatches();
        return count;
    }

    private void RefreshMatches(int position = 0)
    {
        _findSource = Store.Markdown;
        FindMatches = FindReplaceService.FindAll(_findSource, FindQuery, new FindOptions
        {
            CaseSensitive = FindCaseSensitive,
            WholeWord = FindWholeWord,
            UseRegex = FindUseRegex,
        }, out var error);
        FindError = error;
        RaisePropertyChanged(nameof(FindMatches));
        SeekMatch(position, false);
    }

    private System.Timers.Timer? _findDebounce;
    private SynchronizationContext? _findContext;

    private void RefreshMatchesDebounced()
    {
        _findContext ??= SynchronizationContext.Current;
        if (_findDebounce is null)
        {
            _findDebounce = new System.Timers.Timer(200) { AutoReset = false };
            _findDebounce.Elapsed += (_, _) =>
            {
                var context = _findContext;
                if (context is not null) context.Post(_ => RefreshMatches(CurrentMatch?.Start ?? 0), null);
                else RefreshMatches(CurrentMatch?.Start ?? 0);
            };
        }
        _findDebounce.Stop();
        _findDebounce.Start();
    }

    private void SeekMatchWrapped(int position, bool backwards)
    {
        var before = FindCurrent;
        SeekMatch(position, backwards);
        if (FindCurrent >= 0 && FindMatches.Count > 1 && before >= 0)
        {
            var wrapped = backwards
                ? FindMatches[FindCurrent].Start > position
                : FindMatches[FindCurrent].Start < position;
            if (wrapped) SetStatus(T(Lang.WorkbenchViewModel.FindWrapped));
        }
    }
    public FileNode? TreeRoot
    {
        get => _treeRoot;
        private set => SetProperty(ref _treeRoot, value);
    }

    public string? RootPath
    {
        get => _rootPath;
        private set => SetProperty(ref _rootPath, value);
    }

    public string StatusText
    {
        get => _statusText;
        private set => SetProperty(ref _statusText, value);
    }

    public string TitleText
    {
        get => _titleText;
        private set => SetProperty(ref _titleText, value);
    }

    public IReadOnlyList<string> RecentPaths => _recentFiles.GetRecent();

    public static string RecentLabel(string path, IReadOnlyList<string> paths)
    {
        var name = Path.GetFileName(Path.TrimEndingDirectorySeparator(path));
        if (name.Length == 0) return path;
        return paths.Any(other => other != path && string.Equals(Path.GetFileName(Path.TrimEndingDirectorySeparator(other)),
            name, StringComparison.OrdinalIgnoreCase)) ? path : name;
    }

    public IReadOnlyList<string> RecentFolderPaths => _recentFolders.GetRecent();

    public void ClearRecent()
    {
        SetStatus(T(_recentFiles.Clear() ? Lang.WorkbenchViewModel.StatusRecentFilesCleared : Lang.WorkbenchView.ErrorMessageActionFailed));
    }

    public bool TryOpenRecentFolder(string path)
    {
        if (Directory.Exists(path))
        {
            RequestFolder(path);
            return true;
        }
        if (File.Exists(path)) return false;
        if (_recentFolders.Remove(path))
        {
            SetStatus(T(Lang.WorkbenchViewModel.StatusRecentFolderRemovedMissing));
            return true;
        }
        _recentFiles.Remove(path);
        SetStatus(T(Lang.WorkbenchViewModel.StatusRecentFileRemovedMissing));
        return true;
    }

    public event Action<string?>? DocumentRequested;

    internal void NavigateToLine(int line) =>
        EventBus.Default.Publish(new NavigateToLineCommand(line) { DocumentSource = Store.SourceId });

    internal void SelectEditorRange(int offset, int length) =>
        EventBus.Default.Publish(new FindMatchNavigatedCommand(offset, length) { DocumentSource = Store.SourceId });

    private bool _plainTextViewing;
    private string? _layoutBeforePlainText;

    public void RequestOpen(string? path)
    {
        if (DocumentRequested is { } request) request(path);
        else if (!IsDirty && !IsGuiding && path is null) NewDocument();
    }

    public async Task OpenPathAsync(string path, bool discardChanges = false, Encoding? selectedEncoding = null)
    {
        if (IsGuiding) return;
        long fileLength;
        try
        {
            var info = new FileInfo(path);
            if (!info.Exists)
            {
                SetStatus(T(Lang.WorkbenchView.ErrorMessageCannotOpenFile));
                return;
            }
            fileLength = info.Length;
        }
        catch (Exception error)
        {
            CodeWF.Toolkit.Logging.Logger.Warn($"[Open] {Path.GetFileName(path)}: {error.Message}", error);
            SetStatus(T(Lang.WorkbenchView.ErrorMessageCannotOpenFile));
            return;
        }
        var id = Store.DocumentId;
        var content = Store.Markdown;
        if (!discardChanges) await FlushDraftNow();
        if (Store.DocumentId != id || Store.Markdown != content || IsGuiding) return;
        RecordHistorySnapshot();
        lock (_historyGate) _lastHistoryContent = null;
        _pendingReadingOffset = null;
        var advice = Vex.Core.Services.LargeFilePolicy.Advise(fileLength);
        var progress = new Progress<double>(percent =>
            SetStatus(T(Lang.WorkbenchView.WorkbenchOpeningFormat,
                percent.ToString("0", System.Globalization.CultureInfo.InvariantCulture))));
        await Store.OpenAsync(path, selectedEncoding: selectedEncoding, progress: progress);
        CancelScheduledWrites();
        _restoring = null;
        RaisePropertyChanged(nameof(Markdown));
        if (advice is not null)
        {
            SetStatus(advice.Level switch
            {
                Vex.Core.Services.LargeFileLevel.Warning => T(Lang.WorkbenchView.LargeFileWarningFormat,
                    advice.Megabytes.ToString("0.#", System.Globalization.CultureInfo.InvariantCulture)),
                _ => T(Lang.WorkbenchView.LargeFileNoticeFormat,
                    advice.Megabytes.ToString("0.#", System.Globalization.CultureInfo.InvariantCulture)),
            });
        }
        var draft = RecoveryDrafts ? _drafts.TryReadDraft(path, Store.Markdown) : null;
        if (draft is not null)
        {
            DetectedDraft = draft;
            DraftDetectionVersion++;
            RaisePropertyChanged(nameof(DetectedDraft));
            RaisePropertyChanged(nameof(DraftDetectionVersion));
        }
        else
        {
            DetectedDraft = null;
            if (RecoveryDrafts) _drafts.ClearDraft(path);
        }
        _recentFiles.Record(path);
        _pendingReadingOffset = _readingPositions.TryRead(path);
        if (DocumentStore.IsPlainTextFile(path))
        {
            if (!_plainTextViewing)
            {
                _layoutBeforePlainText = Layout;
                _plainTextViewing = true;
            }
            SetLayout("source");
        }
        else if (_plainTextViewing)
        {
            _plainTextViewing = false;
            var restored = _layoutBeforePlainText;
            _layoutBeforePlainText = null;
            if (restored is not null) SetLayout(restored);
        }
        var documentDirectory = Path.GetDirectoryName(Path.GetFullPath(path));
        if (!string.IsNullOrEmpty(documentDirectory) && !_rootsService.Roots.Any(root => WorkspaceRootsService.ContainsFile(root.Path, path)))
        {
            EnsureWatcher(documentDirectory);
            if (MountedRootPaths.Count == 0)
            {
                OpenFolder(documentDirectory);
            }
        }
        DocumentOpened?.Invoke();
    }

    public async Task SaveAsync()
    {
        if (!Store.HasPath)
        {
            return;
        }
        await SaveAsAsync(Store.FilePath!);
    }

    public async Task<Vex.Core.Import.ImportPreview?> AnalyzeImportAsync(string path)
    {
        if (IsGuiding) return null;
        try
        {
            return await Task.Run(() => Vex.Core.Import.ImportService.Analyze(path));
        }
        catch (Exception error)
        {
            CodeWF.Toolkit.Logging.Logger.Warn($"[Import] {Path.GetFileName(path)}: {error.Message}", error);
            SetStatus(T(Lang.WorkbenchView.ImportFailedFormat, Path.GetFileName(path)));
            return null;
        }
    }

    public async Task<string?> ImportToWorkspaceAsync(Vex.Core.Import.ImportPreview preview)
    {
        try
        {
            var targetPath = BuildImportTargetPath(preview.SourcePath);
            var imagePaths = new Dictionary<int, string>();
            foreach (var image in preview.Images)
            {
                imagePaths[image.Index] = await _attachmentService.SaveImageAsync(targetPath, image.Bytes, image.FileName);
            }
            var markdown = Vex.Core.Import.ImportService.MergeImages(preview.Markdown, imagePaths);
            await File.WriteAllTextAsync(targetPath, markdown, new System.Text.UTF8Encoding(false));
            if (!_rootsService.Roots.Any(root => WorkspaceRootsService.ContainsFile(root.Path, targetPath)))
            {
                EnsureWatcher(Path.GetDirectoryName(Path.GetFullPath(targetPath))!);
            }
            _recentFiles.Record(targetPath);
            SetStatus(T(Lang.WorkbenchView.ImportDoneFormat, Path.GetFileName(targetPath)));
            return targetPath;
        }
        catch (Exception error)
        {
            CodeWF.Toolkit.Logging.Logger.Warn($"[Import] {Path.GetFileName(preview.SourcePath)}: {error.Message}", error);
            SetStatus(T(Lang.WorkbenchView.ImportFailedFormat, Path.GetFileName(preview.SourcePath)));
            return null;
        }
    }

    private static string BuildImportTargetPath(string sourcePath)
    {
        var directory = Path.GetDirectoryName(Path.GetFullPath(sourcePath))!;
        var baseName = Path.GetFileNameWithoutExtension(sourcePath);
        var candidate = Path.Combine(directory, baseName + ".md");
        var suffix = 1;
        while (File.Exists(candidate))
        {
            candidate = Path.Combine(directory, baseName + "-" + suffix.ToString(System.Globalization.CultureInfo.InvariantCulture) + ".md");
            suffix++;
        }
        return candidate;
    }

    public void OpenWithSystemApp(string path)
    {
        try
        {
            using var process = System.Diagnostics.Process.Start(new System.Diagnostics.ProcessStartInfo
            {
                FileName = Path.GetFullPath(path),
                UseShellExecute = true,
            });
            if (process is null)
            {
                SetStatus(T(Lang.WorkbenchView.ImportOpenExternalFailedFormat, Path.GetFileName(path)));
                return;
            }
            SetStatus(T(Lang.WorkbenchView.ImportOpenedExternalFormat, Path.GetFileName(path)));
        }
        catch (Exception error)
        {
            CodeWF.Toolkit.Logging.Logger.Warn($"[OpenExternal] {Path.GetFileName(path)}: {error.Message}", error);
            SetStatus(T(Lang.WorkbenchView.ImportOpenExternalFailedFormat, Path.GetFileName(path)));
        }
    }

    public async Task SaveAsAsync(string path)
    {
        var previous = Store.FilePath;
        if (IsGuiding) return;
        await Store.SaveAsync(path, Store.Markdown, Store.HasPath ? Store.Encoding : ResolveSaveEncoding());
        ClearSaveFailure();
        if (!Store.IsCurrent(path)) return;
        if (!_rootsService.Roots.Any(root => WorkspaceRootsService.ContainsFile(root.Path, path)))
            EnsureWatcher(Path.GetDirectoryName(Path.GetFullPath(path))!);
        _recentFiles.Record(path);
        await _draftGate.WaitAsync();
        try
        {
            if (!Store.IsCurrent(path) || Store.IsDirty) return;
            CompleteRecovery();
            if (DetectedDraft is not null) DismissDetectedDraft();
            SetDraftFailure(false);
            _drafts.ClearDraft(previous);
            if (previous != path) _drafts.ClearDraft(path);
        }
        finally
        {
            _draftGate.Release();
        }
    }

    public static string? ValidateNewFileName(string? name)
    {
        if (string.IsNullOrWhiteSpace(name))
        {
            return Lang.WorkbenchViewModel.RenameErrorEmpty;
        }
        if (name.IndexOfAny(['\\', '/', ':', '*', '?', '"', '<', '>', '|']) >= 0)
        {
            return Lang.WorkbenchViewModel.RenameErrorInvalidChars;
        }
        return null;
    }

    public async Task<string?> RenameDocumentAsync(string newFileName)
    {
        if (!HasPath)
        {
            return T(Lang.WorkbenchViewModel.RenameDetailFileNotFound);
        }
        return await RenameFileAsync(Store.FilePath!, newFileName);
    }

    public async Task<string?> RenameFileAsync(string path, string newFileName)
    {
        if (!File.Exists(path))
        {
            return T(Lang.WorkbenchViewModel.RenameDetailFileNotFound);
        }
        var validationError = ValidateNewFileName(newFileName);
        if (validationError is not null)
        {
            return T(validationError);
        }
        if (DocumentStore.IsMarkdownFile(newFileName) is false)
        {
            return T(Lang.WorkbenchViewModel.RenameDetailUnsupportedExtension);
        }
        var directory = Path.GetDirectoryName(Path.GetFullPath(path));
        if (string.IsNullOrEmpty(directory))
        {
            return T(Lang.WorkbenchViewModel.RenameDetailDirectoryUnavailable);
        }
        var target = Path.Combine(directory, newFileName);
        if (File.Exists(target))
        {
            return T(Lang.WorkbenchViewModel.RenameDetailDuplicateFileFormat, newFileName);
        }
        File.Move(path, target);
        if (_rootsService.UpdateAssignment(path, target)) RaisePropertyChanged(nameof(WorkspaceAssignments));
        _recentFiles.Remove(path);
        if (Store.IsCurrent(path))
        {
            Store.Relocate(target);
            _recentFiles.Record(target);
            if (Store.IsDirty && RecoveryDrafts) await FlushDraftNow();
            _drafts.ClearDraft(path);
        }
        _rootsService.ReloadTrees();
        RaisePropertyChanged(nameof(MountedRoots));
        return null;
    }

    public void DeleteDocument()
    {
        if (!HasPath)
        {
            return;
        }
        DeleteFile(Store.FilePath!);
    }

    public void DeleteFile(string path)
    {
        if (!File.Exists(path))
        {
            return;
        }
        File.Delete(path);
        if (_rootsService.UpdateAssignment(path, null)) RaisePropertyChanged(nameof(WorkspaceAssignments));
        _recentFiles.Remove(path);
        if (Store.IsCurrent(path))
        {
            NewDocument();
        }
    }

    public string? AssignFileToRoot(string path, string targetRoot)
    {
        if (!File.Exists(path)) return T(Lang.WorkbenchViewModel.RenameDetailFileNotFound);
        if (!DocumentStore.IsMarkdownFile(path)) return T(Lang.WorkbenchViewModel.RenameDetailUnsupportedExtension);
        if (!_rootsService.Assign(path, targetRoot)) return T(Lang.WorkbenchViewModel.StatusRecentFolderUnavailable);
        RaisePropertyChanged(nameof(WorkspaceAssignments));
        RaisePropertyChanged(nameof(MountedRoots));
        return null;
    }
    private bool _welcome;
    public bool IsWelcome => _welcome && !IsGuiding;

    public void ShowWelcome()
    {
        if (IsGuiding || HasPath || IsDirty || Store.Markdown.Length > 0 || MountedRoots.Count != 0) return;
        _welcome = true;
        RaisePropertyChanged(nameof(IsWelcome));
        RefreshIdentity();
    }

    private void LeaveWelcome()
    {
        if (!_welcome) return;
        _welcome = false;
        RaisePropertyChanged(nameof(IsWelcome));
    }

    public void NewDocument()
    {
        if (IsGuiding) return;
        LeaveWelcome();
        CancelScheduledWrites();
        _drafts.NextUntitled();
        _restoring = null;
        DetectedDraft = null;
        Store.LoadNew();
        StatusText = T(Lang.WorkbenchViewModel.WorkbenchReady);
    }

    public void ImportDocument(string markdown)
    {
        if (IsGuiding) return;
        if (string.IsNullOrWhiteSpace(markdown))
        {
            SetStatus(T(Lang.WorkbenchViewModel.ImportEmptyResult));
            return;
        }
        NewDocument();
        SetMarkdown(markdown);
        SetStatus(T(Lang.WorkbenchViewModel.ImportDone));
    }

    public async Task ReopenAsync(string path, Encoding encoding)
    {
        if (IsGuiding || !Store.IsCurrent(path)) return;
        await Store.OpenAsync(path, reload: true, selectedEncoding: encoding);
        CancelScheduledWrites();
        _drafts.ClearDraft(path);
    }

    public void OpenFolder(string path)
    {
        path = WorkspaceRootsService.Normalize(path);
        MountRoot(path);
        _recentFolders.Record(path);
        _rootsService.SetActive(path);
        RootPath = path;
        TreeRoot = _fileTree.LoadTree(path, _rootsService.SortFor(path));
        RaisePropertyChanged(nameof(FileSortKey));
        RaisePropertyChanged(nameof(FileSortLabel));
        if (IsGitVisible) Git.Open(path);
        RaisePropertyChanged(nameof(ActiveRoot));
    }

    public void StartWatching()
    {
        foreach (var root in _rootsService.Roots) EnsureWatcher(root.Path);
        if (FilePath is not null && !_rootsService.Roots.Any(root => WorkspaceRootsService.ContainsFile(root.Path, FilePath)))
            EnsureWatcher(Path.GetDirectoryName(Path.GetFullPath(FilePath))!);
        RefreshGitStatus(force: true);
    }

    public void StopWatching()
    {
        foreach (var watcher in _watchers.Values) watcher.Dispose();
        _watchers.Clear();
        CancelScheduledWrites();
        _historyTimer.Dispose();
    }

    private bool EnsureWatcher(string directory)
    {
        if (_watchers.ContainsKey(directory)) return true;
        WorkspaceFileWatcher? watcher = null;
        try
        {
            watcher = new WorkspaceFileWatcher(directory);
            watcher.Start();
            _watchers[directory] = watcher;
            return true;
        }
        catch (Exception error)
        {
            CodeWF.Toolkit.Logging.Logger.Warn($"[WorkspaceWatcher] {error}", error);
            watcher?.Dispose();
            SetStatus(T(Lang.WorkbenchViewModel.StatusRecentFolderUnavailable) + " · " + directory);
            return false;
        }
    }

    public void RetryWatcher(string directory)
    {
        directory = WorkspaceRootsService.Normalize(directory);
        if (_watchers.Remove(directory, out var existing)) existing.Dispose();
        if (!EnsureWatcher(directory)) return;
        Handle(new WorkspaceFilesChangedCommand(directory));
        SetStatus(T(Lang.WorkbenchViewModel.RetryWatcher) + " · " + directory);
    }

    public bool HasUnsavedDocumentsUnder(string rootPath) =>
        Store.IsDirty && WorkspaceRootsService.ContainsFile(rootPath, Store.FilePath);

    public void Handle(WorkspaceFilesChangedCommand command)
    {
        if (!_watchers.ContainsKey(command.RootPath) || !IsWorkspaceRoot(command.RootPath)) return;
        var tree = _rootsService.ReloadTree(command.RootPath);
        if (tree is null)
        {
            SetStatus(T(Lang.WorkbenchViewModel.StatusRecentFolderUnavailable) + " · " + command.RootPath);
            return;
        }
        if (string.Equals(command.RootPath, RootPath, StringComparison.OrdinalIgnoreCase)) TreeRoot = tree;
        RaisePropertyChanged(nameof(MountedRoots));
    }
    public bool HasExternalChanges => Store.HasPath && Store.HasExternalChanges();

    public DraftEntry? DetectedDraft { get; private set; }

    public long DraftDetectionVersion { get; private set; }

    public bool HasDetectedDraft => DetectedDraft is not null;

    public void PreviewDraft(DraftEntry entry)
    {
        DetectedDraft = entry;
        DraftDetectionVersion++;
        RaisePropertyChanged(nameof(DetectedDraft));
        RaisePropertyChanged(nameof(DraftDetectionVersion));
    }

    public void DismissDetectedDraft()
    {
        DetectedDraft = null;
        DraftDetectionVersion++;
        RaisePropertyChanged(nameof(DetectedDraft));
        RaisePropertyChanged(nameof(DraftDetectionVersion));
    }

    public void RestoreDetectedDraft()
    {
        if (DetectedDraft is null)
        {
            return;
        }
        var draft = DetectedDraft;
        DetectedDraft = null;
        DraftDetectionVersion++;
        RestoreDraftAsUnsaved(draft);
        RaisePropertyChanged(nameof(DetectedDraft));
        RaisePropertyChanged(nameof(DraftDetectionVersion));
    }

    public void DiscardDetectedDraft()
    {
        if (DetectedDraft is null)
        {
            return;
        }
        _drafts.DeleteEntry(DetectedDraft);
        DetectedDraft = null;
        DraftDetectionVersion++;
        RaisePropertyChanged(nameof(DetectedDraft));
        RaisePropertyChanged(nameof(DraftDetectionVersion));
    }

    public IReadOnlyList<DraftEntry> ListDrafts() => _drafts.ListDrafts();

    public IReadOnlyList<DraftEntry> OtherDrafts => !RecoveryDrafts ? [] : _drafts.ListDrafts()
        .Where(draft => draft.FilePath is null
            || !Store.HasPath
            || !string.Equals(Path.GetFullPath(draft.FilePath), Store.FilePath, StringComparison.OrdinalIgnoreCase))
        .OrderByDescending(draft => draft.SavedAt)
        .ToList();

    public string? SaveFailurePath { get; private set; }

    public long SaveFailureVersion { get; private set; }

    public bool HasSaveFailure => SaveFailurePath is not null;

    public void NotifySaveFailure(string path)
    {
        SaveFailurePath = path;
        SaveFailureVersion++;
        RaisePropertyChanged(nameof(SaveFailurePath));
        RaisePropertyChanged(nameof(SaveFailureVersion));
        RaisePropertyChanged(nameof(HasSaveFailure));
    }

    public void ClearSaveFailure()
    {
        if (SaveFailurePath is null) return;
        SaveFailurePath = null;
        SaveFailureVersion++;
        RaisePropertyChanged(nameof(SaveFailurePath));
        RaisePropertyChanged(nameof(SaveFailureVersion));
        RaisePropertyChanged(nameof(HasSaveFailure));
    }

    public void RestoreDraftAsUnsaved(DraftEntry entry)
    {
        if (IsGuiding) return;
        NewDocument();
        _restoring = entry;
        SetMarkdown(entry.Markdown);
        StatusText = T(Lang.WorkbenchViewModel.StatusRecoveredAutoSaveDraft);
        RaisePropertyChanged(nameof(StatusText));
    }

    private DraftEntry? _restoring;

    private void CompleteRecovery()
    {
        if (_restoring is not { } restored) return;
        _drafts.DeleteEntry(restored);
        _restoring = null;
    }

    public void DeleteDraft(DraftEntry entry) => _drafts.DeleteEntry(entry);

    public async Task ReloadFromDiskAsync(string? reviewed = null)
    {
        if (Store.FilePath is null)
        {
            return;
        }
        var fileName = Path.GetFileName(Store.FilePath);
        await Store.OpenAsync(Store.FilePath, reload: true, reviewed: reviewed);
        RaisePropertyChanged(nameof(Markdown));
        RaisePropertyChanged(nameof(CanUndo));
        RaisePropertyChanged(nameof(CanRedo));
        StatusText = T(Lang.WorkbenchViewModel.StatusExternalFileReloadedFormat).Replace("{0}", fileName);
        RaisePropertyChanged(nameof(StatusText));
    }

    public string FileSortKey => _rootsService.SortFor(ActiveRoot);

    public void RefreshWorkspaceFiles()
    {
        if (IsGuiding) return;
        _rootsService.ReloadTrees();
        RaisePropertyChanged(nameof(MountedRoots));
        if (RootPath is not null) TreeRoot = _fileTree.LoadTree(RootPath, _rootsService.SortFor(RootPath));
    }

    public async Task CreateDocumentInFolderAsync(string folderPath)
    {
        if (IsGuiding || string.IsNullOrWhiteSpace(folderPath) || Directory.Exists(folderPath) is false) return;
        var directory = Path.GetFullPath(folderPath);
        var stem = T(Lang.WorkbenchViewModel.WorkbenchUntitledTitle);
        var candidate = Path.Combine(directory, stem + ".md");
        var index = 2;
        while (File.Exists(candidate))
        {
            candidate = Path.Combine(directory, stem + "-" + index + ".md");
            index++;
        }
        await File.WriteAllTextAsync(candidate, string.Empty);
        RefreshWorkspaceFiles();
        await OpenPathAsync(candidate);
    }

    public string FileSortLabel => FileSortKey switch
    {
        "alpha-asc" => T(Lang.WorkbenchViewModel.SortNameAscending),
        "alpha-desc" => T(Lang.WorkbenchViewModel.SortNameDescending),
        "natural" => T(Lang.WorkbenchViewModel.SortNaturalAscending),
        "natural-desc" => T(Lang.WorkbenchViewModel.SortNaturalDescending),
        "modified" => T(Lang.WorkbenchViewModel.SortModifiedAscending),
        "created" => T(Lang.WorkbenchViewModel.SortCreatedAscending),
        _ => T(Lang.WorkbenchViewModel.SortByFolderGroup),
    };

    public void CycleFileSort() => SetFileSort(FileSortKey switch
    {
        "group" => "alpha-asc",
        "alpha-asc" => "alpha-desc",
        "alpha-desc" => "natural",
        "natural" => "natural-desc",
        "natural-desc" => "modified",
        "modified" => "created",
        "created" => "group",
        _ => "group",
    });

    public void SetFileSort(string sortKey)
    {
        if (ActiveRoot is { } root)
        {
            _rootsService.SetSort(root, sortKey);
            RaisePropertyChanged(nameof(WorkspaceSorts));
        }
        else _fileTree.SortKey = sortKey;
        RaisePropertyChanged(nameof(MountedRoots));
        RaisePropertyChanged(nameof(FileSortKey));
        RaisePropertyChanged(nameof(FileSortLabel));
        if (RootPath is not null) TreeRoot = _fileTree.LoadTree(RootPath, _rootsService.SortFor(RootPath));
    }

    public string SortForRoot(string? path) => _rootsService.SortFor(path);

    public void SetRootSort(string path, string sortKey)
    {
        if (sortKey.Length == 0) _rootsService.ClearSort(path);
        else _rootsService.SetSort(path, sortKey);
        RaisePropertyChanged(nameof(WorkspaceSorts));
        RaisePropertyChanged(nameof(MountedRoots));
        RefreshWorkspaceFiles();
    }

    public bool RestoreWorkspace { get; private set; } = true;

    public void SetRestoreWorkspace(bool enabled)
    {
        RestoreWorkspace = enabled;
        RaisePropertyChanged(nameof(RestoreWorkspace));
    }

    public bool AutoCheckUpdates { get; private set; } = true;

    public void SetAutoCheckUpdates(bool enabled)
    {
        AutoCheckUpdates = enabled;
        RaisePropertyChanged(nameof(AutoCheckUpdates));
    }

    public bool RecoveryDrafts { get; private set; } = true;
    public bool DraftWriteFailed { get; private set; }
    private CancellationTokenSource? _draftDelay;

    public void SetRecoveryDrafts(bool enabled)
    {
        RecoveryDrafts = enabled;
        if (!enabled)
        {
            _draftDelay?.Cancel();
            SetDraftFailure(false);
        }
        else if (IsDirty) ScheduleDraft();
        RaisePropertyChanged(nameof(RecoveryDrafts));
    }

    private void SetDraftFailure(bool failed)
    {
        if (DraftWriteFailed == failed) return;
        DraftWriteFailed = failed;
        RaisePropertyChanged(nameof(DraftWriteFailed));
    }

    private void CancelScheduledWrites()
    {
        _autoSaveDelay?.Cancel();
        _draftDelay?.Cancel();
        SetDraftFailure(false);
    }

    public async Task FlushDraftNow()
    {
        if (IsGuiding || !RecoveryDrafts || !Store.IsDirty) return;
        var id = Store.DocumentId;
        await _draftGate.WaitAsync();
        try
        {
            if (IsGuiding || !RecoveryDrafts || !Store.IsDirty || id != Store.DocumentId) return;
            await _drafts.SaveDraftAsync(Store.FilePath, Store.Markdown);
            if (id != Store.DocumentId) return;
            CompleteRecovery();
            SetDraftFailure(false);
        }
        catch (Exception error) when (error is IOException or UnauthorizedAccessException)
        {
            CodeWF.Toolkit.Logging.Logger.Warn($"[Draft.Write] {error.Message}", error);
            if (id == Store.DocumentId && RecoveryDrafts && !IsGuiding && Store.IsDirty)
            {
                SetDraftFailure(true);
                DelayDraft(10000);
            }
            throw;
        }
        finally
        {
            _draftGate.Release();
        }
    }

    [CodeWF.Toolkit.EventBus.EventHandler]
    private void Handle(MarkdownTextChangedCommand command)
    {
        if (command.DocumentSource is { } source && source != Store.SourceId) return;
        RecountContent();
        RefreshIdentity();
        ScheduleDraft();
        RaisePropertyChanged(nameof(CanUndo));
        RaisePropertyChanged(nameof(CanRedo));
    }

    private void ScheduleDraft()
    {
        if (IsGuiding) return;
        ScheduleAutoSave();
        if (RecoveryDrafts) DelayDraft(DraftDelayMilliseconds);
    }

    public void RetryDraft() => DelayDraft(0);

    private void DelayDraft(int milliseconds)
    {
        _draftDelay?.Cancel();
        _draftDelay = new CancellationTokenSource();
        _ = WriteDraftAfterDelayAsync(milliseconds, _draftDelay);
    }

    private async Task WriteDraftAfterDelayAsync(int milliseconds, CancellationTokenSource delay)
    {
        try
        {
            await Task.Delay(milliseconds, delay.Token)
                .ConfigureAwait(ConfigureAwaitOptions.SuppressThrowing | ConfigureAwaitOptions.ContinueOnCapturedContext);
            if (!delay.IsCancellationRequested) await FlushDraftNow();
        }
        catch (Exception error)
        {
            CodeWF.Toolkit.Logging.Logger.Warn($"[Draft.Retry] {error.Message}", error);
        }
        finally
        {
            if (_draftDelay == delay) _draftDelay = null;
            delay.Dispose();
        }
    }

    private const int DraftDelayMilliseconds = 1500;

    public bool AutoSaveEnabled { get; private set; }

    public int AutoSaveDelayMilliseconds { get; private set; } = 2000;

    private CancellationTokenSource? _autoSaveDelay;

    public double EditorFontSize { get; private set; } = 15;

    public string EditorFontFamily { get; private set; } = "\"Cascadia Code\", Consolas, \"Microsoft YaHei UI\", monospace";

    public int EditorPrefsVersion { get; private set; }
    public WritingPreferences Writing { get; private set; } = new();
    public bool OutlineNumbersVisible => Writing.OutlineNumbers;
    public string WatermarkText => Writing.Watermark ?? $"{T(Lang.WorkbenchViewModel.ChineseName)} {T(Lang.WorkbenchViewModel.AppName)}";

    public void ConfigureWriting(WritingPreferences options)
    {
        var next = options.Normalize();
        if (Writing == next) return;
        if (Writing.Motion != next.Motion || Writing.Radius != next.Radius)
        {
            AwA.Arc.ArcTheme.Apply(theme => theme.Motion(next.Motion switch
            {
                1 => AwA.Arc.ArcMotionLevel.Reduced,
                2 => AwA.Arc.ArcMotionLevel.Off,
                _ => AwA.Arc.ArcMotionLevel.Full
            }).CornerScale(next.Radius * 0.5));
        }
        Writing = next;
        _attachmentService.SetDirectory(Writing.AssetFolder);
        EditorPrefsVersion++;
        RaisePropertyChanged(nameof(Writing));
        RaisePropertyChanged(nameof(OutlineNumbersVisible));
        RaisePropertyChanged(nameof(EditorPrefsVersion));
    }

    public double FileListFontSize { get; private set; } = 13;

    public void SetFileListFontSize(double fontSize)
    {
        var next = Math.Clamp(fontSize, 11, 20);
        if (FileListFontSize == next) return;
        FileListFontSize = next;
        RaisePropertyChanged(nameof(FileListFontSize));
    }

    public void SetEditorPreferences(double fontSize, string fontFamily)
    {
        EditorFontSize = Math.Clamp(fontSize, 11, 24);
        EditorFontFamily = string.IsNullOrWhiteSpace(fontFamily) ? EditorFontFamily : fontFamily;
        EditorPrefsVersion++;
        RaisePropertyChanged(nameof(EditorFontSize));
        RaisePropertyChanged(nameof(EditorFontFamily));
        RaisePropertyChanged(nameof(EditorPrefsVersion));
    }

    public void SetAutoSave(bool enabled, int delayMilliseconds)
    {
        AutoSaveEnabled = enabled;
        AutoSaveDelayMilliseconds = Math.Clamp(delayMilliseconds, 1000, 60000);
        RaisePropertyChanged(nameof(AutoSaveEnabled));
        RaisePropertyChanged(nameof(AutoSaveDelayMilliseconds));
        if (AutoSaveEnabled is false)
        {
            _autoSaveDelay?.Cancel();
        }
    }

    private void ScheduleAutoSave()
    {
        if (AutoSaveEnabled is false || Store.HasPath is false || Store.IsDirty is false)
        {
            return;
        }
        _autoSaveDelay?.Cancel();
        _autoSaveDelay = new CancellationTokenSource();
        _ = AutoSaveAfterDelayAsync(Store.FilePath!, _autoSaveDelay);
    }

    private async Task AutoSaveAfterDelayAsync(string path, CancellationTokenSource delay)
    {
        try
        {
            await Task.Delay(AutoSaveDelayMilliseconds, delay.Token)
                .ConfigureAwait(ConfigureAwaitOptions.SuppressThrowing | ConfigureAwaitOptions.ContinueOnCapturedContext);
            if (!delay.IsCancellationRequested && !IsGuiding && AutoSaveEnabled && Store.IsCurrent(path) && Store.IsDirty)
                await SaveAsync();
        }
        catch (Exception error)
        {
            CodeWF.Toolkit.Logging.Logger.Warn($"[AutoSave] {error}", error);
            if (Store.IsCurrent(path)) SetStatus(error is DocumentConflictException
                ? T(Lang.WorkbenchViewModel.WorkbenchExternalChanged) : T(Lang.WorkbenchViewModel.ErrorMessageCannotSaveFormat, path));
        }
        finally
        {
            if (_autoSaveDelay == delay) _autoSaveDelay = null;
            delay.Dispose();
        }
    }

    [CodeWF.Toolkit.EventBus.EventHandler]
    private void Handle(MarkdownDocumentChangedCommand command)
    {
        if (command.DocumentSource is { } source && source != Store.SourceId) return;
        RaisePropertyChanged(nameof(CanUndo));
        RaisePropertyChanged(nameof(CanRedo));
        RecountContent();
        RefreshIdentity();
        RaisePropertyChanged(nameof(FilePath));
        RaisePropertyChanged(nameof(FileName));
        RaisePropertyChanged(nameof(HasPath));
    }

    [CodeWF.Toolkit.EventBus.EventHandler]
    private void Handle(DocumentSavedCommand command)
    {
        if (command.DocumentSource is { } source && source != Store.SourceId) return;
        RecordHistorySnapshot();
        RefreshIdentity();
        RaisePropertyChanged(nameof(IsDirty));
        StatusText = T(Lang.WorkbenchViewModel.WorkbenchSavedFormat, DateTime.Now.ToString("t", _i18n.FormatCulture));
        Saved?.Invoke();
    }

    private void RecountContent()
    {
        if (!IsGuiding && (Store.HasPath || Store.Markdown.Length > 0)) LeaveWelcome();
        _mapCollapsed.Clear();
        if (FindBarVisible && Store.Markdown != _findSource) RefreshMatches();
        RaisePropertyChanged(nameof(Markdown));
        RaisePropertyChanged(nameof(IsDirty));
        (WordCount, CharacterCount) = CountWordsAndChars(Store.Markdown);
        _statisticsFull = _statistics.Count(Store.Markdown);
        RaisePropertyChanged(nameof(WordCount));
        RaisePropertyChanged(nameof(CharacterCount));
        RaisePropertyChanged(nameof(StatisticsFull));
        OutlineItems = OutlineService.WithNumbers(OutlineService.Extract(Store.Markdown));
        if (SelectedChapterStart == -1) RefreshOutline();
        RaisePropertyChanged(nameof(OutlineItems));
        var frontMatter = FrontMatterService.Parse(Store.Markdown);
        FrontMatterEntries = frontMatter.Entries;
        RaisePropertyChanged(nameof(FrontMatterEntries));
        RaisePropertyChanged(nameof(PreviewMarkdown));
        MapVersion++;
        RaisePropertyChanged(nameof(MapVersion));
        SelectChapter(-1);
    }

    private void RefreshIdentity()
    {
        TitleText = BuildTitle();
    }

    private string BuildTitle()
    {
        return BrandName + " - " + (FileName ?? T(IsWelcome ? Lang.WorkbenchViewModel.WelcomeEmpty : Lang.WorkbenchViewModel.WorkbenchUntitledTitle)) + (IsDirty ? " *" : string.Empty);
    }

    private bool _selectionHasText;
    private int _selectionWordCount;

    public bool SelectionHasText => _selectionHasText;

    public int SelectionWordCount => _selectionWordCount;

    public void UpdateSelectionStats(string text)
    {
        var (words, _) = CountWordsAndChars(text);
        var has = text.Length > 0;
        if (_selectionHasText == has && _selectionWordCount == (has ? words : 0)) return;
        _selectionHasText = has;
        _selectionWordCount = has ? words : 0;
        RaisePropertyChanged(nameof(SelectionHasText));
        RaisePropertyChanged(nameof(SelectionWordCount));
    }

    private static (int Words, int Chars) CountWordsAndChars(string text)
    {
        var words = 0;
        var chars = 0;
        var inWord = false;
        var offset = 0;
        foreach (var rune in text.EnumerateRunes())
        {
            chars++;
            var index = offset;
            offset += rune.Utf16SequenceLength;
            if (rune.Value is 'x' or 'X' && index >= 3 && index + 1 < text.Length &&
                text[index - 1] == '[' && text[index + 1] == ']' && text[index - 2] == ' ' &&
                text[index - 3] is '-' or '*' or '+')
            {
                inWord = false;
                continue;
            }
            if (IsCjk(rune))
            {
                words++;
                inWord = false;
            }
            else if (System.Text.Rune.IsLetterOrDigit(rune))
            {
                if (!inWord)
                {
                    words++;
                    inWord = true;
                }
            }
            else
            {
                inWord = false;
            }
        }
        return (words, chars);
    }

    private static bool IsCjk(System.Text.Rune rune)
    {
        var value = rune.Value;
        return value is >= 0x4E00 and <= 0x9FFF
            or >= 0x3400 and <= 0x4DBF
            or >= 0x3040 and <= 0x30FF
            or >= 0xAC00 and <= 0xD7AF
            or >= 0xF900 and <= 0xFAFF;
    }
}
