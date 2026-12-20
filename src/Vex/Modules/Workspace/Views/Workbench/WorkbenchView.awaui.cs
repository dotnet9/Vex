using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using System.Threading.Tasks;
using System.ComponentModel;
using AwAUI;
using AwAUI.Mvvm;
using AwAUI.UI;
using AwAUI.Platform;
using CodeWF.Toolkit.EventBus;
using Vex.Core.Export;
using Vex.Core.Import;
using Vex.Core.Messaging;
using Vex.Core.Paste;
using Vex.Modules.Appearance.Services;
using Vex.Modules.Workspace.Services;
using Vex.Modules.Workspace.ViewModels;
using Vex.Services;

namespace Vex.Modules.Workspace.Views.Workbench;

public sealed partial class WorkbenchView
{
    public WorkbenchViewModel Vm { get; set; } = null!;

    private readonly HtmlPasteConverter _pasteConverter = new();

    private readonly State<bool> _paletteVisible = new(false);
    private readonly State<bool> _settingsVisible = new(false);
    private readonly State<bool> _fileListVisible = new(true);
    private readonly State<bool> _outlineVisible = new(false);
    private readonly State<bool> _singleViewFiles = new(false);

    private bool FilesVisible => !Vm.IsFocusMode && !_gitVisible.Value
        && (_layout.Value == "read" ? _singleViewFiles.Value : _fileListVisible.Value);

    private bool OutlineVisible => !Vm.IsFocusMode && !_gitVisible.Value && _outlineVisible.Value;

    private void ToggleOutline() => _outlineVisible.Value = !_outlineVisible.Peek();
    private readonly State<bool> _aboutVisible = new(false);
    private readonly State<bool> _renameVisible = new(false);
    private readonly State<bool> _gotoVisible = new(false);
    private readonly State<string> _gotoValue = new(string.Empty);
    private readonly State<string> _renameValue = new(string.Empty);
    private readonly State<string> _renameError = new(string.Empty);
    private readonly State<bool> _deleteVisible = new(false);
    private readonly State<string?> _exportError = new((string?)null);
    private readonly State<string> _exportErrorTarget = new(string.Empty);
    private readonly State<bool> _exportDetailExpanded = new(false);
    private readonly State<float> _sidebarWidth = new(226f);
    private readonly State<bool> _conflictVisible = new(false);
    private readonly State<bool> _openGuardVisible = new(false);
    private readonly State<bool> _draftPreviewVisible = new(false);
    private ObservableStateAdapter<long>? _draftDetectionAdapter;
    private State<long>? _draftDetection;
    private ObservableStateAdapter<bool>? _saveFailureAdapter;
    private State<bool>? _saveFailureVisible;
    private sealed record SpotRect(float X, float Y, float Width, float Height);

    private static readonly string[][] GuideAnchorClasses =
    [
        ["instant-pane-root"],
        ["outline-pane", "outline-toggle"],
        ["format-toolbar"],
        ["instant-pane-root"],
        ["instant-pane-root"],
        ["tb-menuitem"],
    ];

    private readonly State<bool> _noticeExternal = new(false);
    private readonly State<IReadOnlyList<SpotRect>> _spotlight = new(Array.Empty<SpotRect>());
    private readonly State<IReadOnlyList<SpotRect>> _guideScrim = new(Array.Empty<SpotRect>());
    private readonly State<GuideBar.GuideCardSpot?> _guideCard = new((GuideBar.GuideCardSpot?)null);
    private IDisposable? _guideGateTimer;
    private bool? _guideSavedFiles;
    private bool? _guideSavedSingleView;
    private bool? _guideSavedOutline;
    private string? _guideSavedLayout;
    private bool? _readSavedFiles;
    private readonly State<bool> _kbdMode = new(false);
    private readonly State<IReadOnlyList<DraftEntry>> _noticeDrafts = new(Array.Empty<DraftEntry>());
    private long _seenDraftVersion;
    private readonly State<string> _toast = new(string.Empty);
    private readonly State<bool> _dropHover = new(false);
    private IDisposable? _dropLeaveGate;
    private static readonly HashSet<string> MarkdownDropExtensions = new(StringComparer.OrdinalIgnoreCase) { ".md", ".markdown" };
    private static readonly HashSet<string> ImageDropExtensions = new(StringComparer.OrdinalIgnoreCase) { ".png", ".jpg", ".jpeg", ".gif", ".webp", ".bmp", ".svg", ".avif" };
    private readonly State<bool> _fullScreen = new(false);
    private string? _pendingSample;
    private System.Threading.Timer? _toastTimer;
    private int _toastEpoch;
    private bool _sidebarResizing;
    private float _sidebarDragStartX;
    private float _sidebarDragStartWidth;
    private long _sidebarPointerId;
    private Element? _sidebarColumn;
    private string _renameTargetPath = string.Empty;
    private string _deleteTargetPath = string.Empty;
    private string _openTargetPath = string.Empty;
    private SearchHit? _pendingHit;
    private bool _exitRequested;
    private bool _closeApproved;
    private bool _switching;
    private DraftEntry? _pendingDraft;
    private string? _pendingRemoval;
    private DocumentTemplate? _pendingTemplate;
    private readonly State<bool> _templatesVisible = new(false);
    private TemplateCenterViewModel? _templates;
    public DocumentTemplates? Templates { get; set; }

    private void OpenTemplates(bool save)
    {
        _templates ??= new TemplateCenterViewModel(Vm, Templates ?? new DocumentTemplates(
            Path.Combine(AppContext.BaseDirectory, "Templates"),
            Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "Vex", "Templates")));
        _templates.Open(save);
        _paletteVisible.Value = false;
        _templatesVisible.Value = true;
    }

    private void CloseTemplates() => _templatesVisible.Value = false;

    private void CreateFromTemplate(DocumentTemplate item)
    {
        CloseTemplates();
        if (!Vm.IsDirty)
        {
            _templates!.Create(item);
            return;
        }
        _pendingTemplate = item;
        _openTargetPath = item.Name;
        _openGuardVisible.Value = true;
    }
    private readonly Ref<Element> _previewTools = new();

    private void ResizePreviewTools(double ratio) => _previewTools.Current?.SetStyleOverride("flex-basis",
        (100 * (1 - ratio)).ToString("0.####", System.Globalization.CultureInfo.InvariantCulture) + "%");
    private Vex.Modules.Mcp.Services.McpHostService? _mcpHost;
    private readonly Vex.Modules.Mcp.Services.McpAuditService _mcpAudit =
        new(Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "Vex", "mcp-audit.jsonl"));
    private readonly State<bool> _mcpConfirmVisible = new(false);
    private readonly State<string> _mcpConfirmTool = new(string.Empty);
    private readonly State<string> _mcpConfirmArgs = new(string.Empty);
    private readonly State<bool> _mcpConfirmRemember = new(false);
    private TaskCompletionSource<Vex.Modules.Mcp.Services.McpConfirmationDecision>? _mcpConfirmTcs;
    private readonly State<string> _searchQuery = new(string.Empty);
    private readonly State<bool> _searchBody = new(false);
    private ObservableStateAdapter<WorkspaceSearchRow[]>? _searchResults;
    private ObservableStateAdapter<bool>? _searchBusy;
    private Func<object?, Node> _searchTemplate = null!;
    private static readonly Func<object?, object> SearchKey = value =>
    {
        var row = (WorkspaceSearchRow)value!;
        return (row.File.FilePath, row.Hit?.Line ?? 0);
    };
    private readonly State<string> _theme = new("light");
    private readonly State<string> _palette = new("graphite");
    private readonly State<string> _layout = new("instant");
    private readonly State<bool> _gitVisible = new(false);
    private readonly State<bool> _mcpRunning = new(false);
    private ThemeService? _themeService;
    private IAppearancePreference? _appearance;
    private State<string>? _colorStyles;
    private State<string> CustomColors => _colorStyles ??= new(string.Empty);

    protected override void OnMount()
    {
        if (Root is not null) Root.Input.PreviewKeyDown += OnPresentationKey;
        RegisterShellCommands();
        var savedSettings = Vex.Core.Services.AppSettingsStore.Shared.Current;
        if (savedSettings.SidebarWidth is { } width)
        {
            _sidebarWidth.Value = (float)Math.Clamp(width, 200, 560);
        }
        if (savedSettings.FileListKey is "list")
        {
            _fileListMode.Value = "list";
        }
        _searchResults = ObservableStateAdapter.For(Vm, nameof(WorkbenchViewModel.WorkspaceSearchRows), x => x.WorkspaceSearchRows);
        _searchBusy = ObservableStateAdapter.For(Vm, nameof(WorkbenchViewModel.IsSearching), x => x.IsSearching);
        _searchTemplate = RenderSearchResult;
        _draftDetectionAdapter = ObservableStateAdapter.For(Vm, nameof(WorkbenchViewModel.DraftDetectionVersion), x => x.DraftDetectionVersion);
        _draftDetection = _draftDetectionAdapter.State;
        _saveFailureAdapter = ObservableStateAdapter.For(Vm, nameof(WorkbenchViewModel.SaveFailureVersion), x => x.HasSaveFailure);
        _saveFailureVisible = _saveFailureAdapter.State;
        _noticeDrafts.Value = Vm.OtherDrafts;
        _themeService = Vm.ThemeService;
        _appearance = Root?.Host?.Window.GetFeature<IAppearancePreference>();
        if (_appearance is not null)
        {
            _themeService.SetSystemDark(_appearance.PrefersDark);
            _appearance.PrefersDarkChanged += _themeService.SetSystemDark;
        }
        OnThemeChanged();
        _layout.Value = Vm.Layout;
        _gitVisible.Value = Vm.IsGitVisible;
        _themeService.ThemeChanged += OnThemeChanged;
        Vm.PropertyChanged += OnVmPropertyChanged;
        CodeWF.Toolkit.EventBus.EventBus.Default.Subscribe(this);
        Vm.StartWatching();
        if (HostWindow is { } window)
        {
            window.Title = Vm.TitleText;
            window.Closing += ConfirmWindowClose;
        }
    }

    protected override void OnUnmount()
    {
        if (HostWindow is { } window) window.Closing -= ConfirmWindowClose;
        if (Root is not null) Root.Input.PreviewKeyDown -= OnPresentationKey;
        if (_themeService is { } theme)
        {
            theme.ThemeChanged -= OnThemeChanged;
            if (_appearance is not null) _appearance.PrefersDarkChanged -= theme.SetSystemDark;
        }
        Vm.PropertyChanged -= OnVmPropertyChanged;
        _guideGateTimer?.Dispose();
        _toastTimer?.Dispose();
        CodeWF.Toolkit.EventBus.EventBus.Default.Unsubscribe(this);
        Vm.StopWatching();
        _searchResults?.Dispose();
        _searchBusy?.Dispose();
        Vm.CancelSearch();
        _draftDetectionAdapter?.Dispose();
        _draftDetectionAdapter = null;
        _draftDetection = null;
        _saveFailureAdapter?.Dispose();
        _saveFailureAdapter = null;
        _saveFailureVisible = null;
    }

    private void KeepCurrentVersion()
    {
        Vm.DiscardDetectedDraft();
        _seenDraftVersion = _draftDetection?.Value ?? _seenDraftVersion;
    }

    private void ToggleDraftPreview()
    {
        _draftPreviewVisible.Value = !_draftPreviewVisible.Value;
    }

    private void LoadDetectedDraft()
    {
        Vm.RestoreDetectedDraft();
        _seenDraftVersion = _draftDetection?.Value ?? _seenDraftVersion;
    }

    [CodeWF.Toolkit.EventBus.EventHandler]
    private void Handle(WorkspaceFilesChangedCommand command)
    {
        Root?.Host?.Dispatcher?.Post(() =>
        {
            if (Root is null) return;
            Vm.Handle(command);
            if (WorkspaceRootsService.ContainsFile(command.RootPath, Vm.FilePath) && Vm.HasExternalChanges)
                ShowExternalConflict();
            Vm.RefreshGitStatus();
        });
    }

    private void CancelConflict()
    {
        _conflictVisible.Value = false;
        _noticeExternal.Value = true;
        Vm.SetStatus(T(VexL.WorkbenchExternalChanged));
    }

    private async void LoadExternalAsync()
    {
        _conflictVisible.Value = false;
        CancelGuardOpen();
        try
        {
            await Vm.ReloadFromDiskAsync(_reviewed.Value);
            _noticeExternal.Value = false;
        }
        catch (DocumentConflictException error)
        {
            CodeWF.Toolkit.Logging.Logger.Warn($"[Review] {error}", error);
            ShowExternalConflict();
        }
        catch (Exception error)
        {
            CodeWF.Toolkit.Logging.Logger.Warn($"[Reload] {error}", error);
            Vm.SetStatus(T(VexL.ErrorMessageCannotOpenFile));
        }
    }

    private void OnThemeChanged()
    {
        if (_themeService is { } theme)
        {
            Root?.RootElement.SetAttributeOverride("data-theme", theme.Theme);
            Root?.RootElement.SetAttributeOverride("data-density", theme.Density);
            Root?.RootElement.SetAttributeOverride("data-palette", theme.Palette);
            Reactive.Batch(() =>
            {
                _theme.Value = theme.Theme;
                _palette.Value = theme.Palette;
                CustomColors.Value = theme.CurrentCustom?.Colors(theme.IsDark).Styles() ?? string.Empty;
            });
            if (HostWindow is { } window)
            {
                window.Title = Vm.TitleText;
            }
        }
    }

    private string T(string key) => Vm.T(key);

    private void OnSearchQueryChanged(string value)
    {
        _searchQuery.Value = value;
        _ = Vm.SearchWorkspaceAsync(value, _searchBody.Peek());
    }

    private void ToggleSearchScope()
    {
        _searchBody.Value = !_searchBody.Peek();
        _ = Vm.SearchWorkspaceAsync(_searchQuery.Peek(), _searchBody.Peek());
    }

    private readonly State<string> _fileListMode = new("tree");

    private void ToggleFileListMode()
    {
        var mode = _fileListMode.Peek() == "list" ? "tree" : "list";
        _fileListMode.Value = mode;
        Vex.Core.Services.AppSettingsStore.Shared.Update(settings => settings with { FileListKey = mode });
    }

    private Node RenderSearchResult(object? value)
    {
        var row = (WorkspaceSearchRow)value!;
        return new SearchResultRow { Row = row, RootName = Vm.RootNameFor(row.File.FilePath), Open = OpenSearchRow };
    }

    private void OpenSearchRow(WorkspaceSearchRow row) => _ = OpenDocumentGuardedAsync(row.File.FilePath, row.Hit);

    private void OpenSearchHit(string path)
    {
        _ = OpenDocumentGuardedAsync(path);
    }

    private void NavigateToHit(SearchHit? hit)
    {
        if (hit is null) return;
        Root?.RequestAfterLayout(() =>
        {
            if (!string.Equals(Vm.FilePath, hit.FilePath, OperatingSystem.IsWindows() ? StringComparison.OrdinalIgnoreCase : StringComparison.Ordinal)) return;
            var offset = SourceCoordinates.Offset(Vm.Markdown, hit.Line, hit.Column);
            EventBus.Default.Publish(new NavigateToLineCommand(hit.Line));
            if (Vm.Markdown.AsSpan(offset).StartsWith(hit.Match, StringComparison.OrdinalIgnoreCase))
                EventBus.Default.Publish(new FindMatchNavigatedCommand(offset, hit.Length));
        });
    }

    private async Task OpenDocumentGuardedAsync(string path, SearchHit? hit = null)
    {
        if (string.Equals(Vm.FilePath, path, OperatingSystem.IsWindows() ? StringComparison.OrdinalIgnoreCase : StringComparison.Ordinal))
        {
            NavigateToHit(hit);
            return;
        }
        if (Vm.IsDirty)
        {
            _openTargetPath = path;
            _pendingHit = hit;
            _openGuardVisible.Value = true;
            return;
        }
        try
        {
            await Vm.OpenPathAsync(path);
            NavigateToHit(hit);
        }
        catch (Exception error)
        {
            CodeWF.Toolkit.Logging.Logger.Warn($"[Open] {error}", error);
            Vm.SetStatus(Vm.T(VexL.ErrorMessageCannotOpenFileFormat, path));
        }
    }

    private bool ConfirmWindowClose()
    {
        if (_closeApproved || !Vm.IsDirty) return true;
        if (!_openGuardVisible.Peek() && !_switching)
        {
            _exitRequested = true;
            _openTargetPath = "";
            _openGuardVisible.Value = true;
        }
        return false;
    }

    private void NewDocument()
    {
        if (_switching || _openGuardVisible.Peek()) return;
        if (!Vm.IsDirty) Vm.NewDocument();
        else
        {
            _openTargetPath = "";
            _openGuardVisible.Value = true;
        }
    }

    private void OpenRecent(string path)
    {
        if (!Vm.TryOpenRecentFolder(path)) _ = OpenDocumentGuardedAsync(path);
    }

    private void CancelGuardOpen()
    {
        _exitRequested = false;
        _openTargetPath = "";
        _pendingTemplate = null;
        _pendingDraft = null;
        _pendingRemoval = null;
        _pendingHit = null;
        _openGuardVisible.Value = false;
    }

    private void RequestRemoveRoot(string path)
    {
        if (!Vm.HasUnsavedDocumentsUnder(path))
        {
            Vm.RemoveRoot(path);
            return;
        }
        _pendingRemoval = path;
        _openGuardVisible.Value = true;
    }

    private void OpenDraft(DraftEntry draft)
    {
        if (!Vm.IsDirty)
        {
            Vm.RestoreDraftAsUnsaved(draft);
            return;
        }
        _pendingDraft = draft;
        _openTargetPath = string.IsNullOrEmpty(draft.FilePath) ? T(VexL.WorkbenchUntitledTitle) : draft.FilePath;
        _openGuardVisible.Value = true;
    }

    private void DiscardAndOpenAsync() => FinishOpen(false);
    private void SaveAndOpenAsync() => FinishOpen(true);

    private async void FinishOpen(bool save)
    {
        if (_switching) return;
        _switching = true;
        var exit = _exitRequested;
        var template = _pendingTemplate;
        var draft = _pendingDraft;
        var removal = _pendingRemoval;
        var hit = _pendingHit;
        var path = _openTargetPath;
        try
        {
            if (save && !await SaveCurrentAsync(false)) return;
            CancelGuardOpen();
            if (exit)
            {
                _closeApproved = true;
                HostWindow?.Close();
                _closeApproved = false;
            }
            else if (removal is not null) Vm.RemoveRoot(removal, discardChanges: !save);
            else if (template is not null) _templates!.Create(template);
            else if (draft is not null) Vm.RestoreDraftAsUnsaved(draft);
            else if (path.Length == 0 && _pendingSample is { } sample)
            {
                _pendingSample = null;
                Vm.Store.LoadNew(sample);
            }
            else if (path.Length == 0) Vm.NewDocument();
            else
            {
                await Vm.OpenPathAsync(path);
                NavigateToHit(hit);
            }
        }
        catch (Exception error)
        {
            CodeWF.Toolkit.Logging.Logger.Warn($"[WorkbenchView] {error}", error);
            Vm.SetStatus(T(VexL.ErrorMessageActionFailed));
        }
        finally
        {
            _switching = false;
        }
    }

    private void RegisterShellCommands()
    {
        Vm.RegisterCommand("file.new", VexL.WorkbenchNew, NewDocument);
        Vm.RegisterCommand("file.close", VexL.MenuCloseDocument, NewDocument);
        Vm.RegisterCommand("file.open", VexL.OpenFile, OpenFile);
        Vm.RegisterCommand("file.quick-open", VexL.QuickOpen, QuickOpen);
        Vm.RegisterCommand("view.lines", VexL.ShowLineNumbers, () => Vm.ConfigureWriting(Vm.Writing with { LineNumbers = !Vm.Writing.LineNumbers }));
        Vm.RegisterCommand("view.watermark", VexL.MenuWatermark, () => Vm.ConfigureWriting(Vm.Writing with { ShowWatermark = !Vm.Writing.ShowWatermark }));
        Vm.RegisterCommand("view.commands", VexL.CommandPaletteSearch, TogglePalette);
        Vm.RegisterCommand("file.clear-recent", VexL.ClearRecent, Vm.ClearRecent);
        Vm.RegisterCommand("file.templates", VexL.TemplateFromNewMenu, () => OpenTemplates(false));
        Vm.RegisterCommand("file.save-template", VexL.TemplateSaveAsMenu, () => OpenTemplates(true));
        Vm.RegisterCommand("file.open-folder", VexL.OpenFolder, () => _ = OpenFolderAsync());
        Vm.RegisterCommand("file.save", VexL.WorkbenchSave, SaveDocument);
        Vm.RegisterCommand("file.save-as", VexL.WorkbenchSaveAs, SaveAs);
        Vm.RegisterCommand("file.print", VexL.Print, () => _ = Vm.PrintDocumentAsync());
        Vm.RegisterCommand("file.rename", VexL.Rename, OpenRenameDialog);
        Vm.RegisterCommand("file.delete", VexL.MenuDeleteDocument, OpenDeleteDialog);
        RegisterExport("html", VexL.WorkbenchExportHtml);
        RegisterExport("md", VexL.WorkbenchExportMd);
        RegisterExport("pdf", VexL.ExportPdf);
        RegisterExport("png", VexL.MenuExportPng);
        RegisterExport("docx", VexL.MenuExportWord);
        RegisterExportDefault();
        Vm.RegisterCommand("file.copy-md", VexL.TableCopyMarkdown, () => _ = CopyDocumentAsync(null));
        Vm.RegisterCommand("file.copy-wechat", VexL.CopyToWechat, () => _ = CopyDocumentAsync(VexL.CopyPlatformWechat));
        Vm.RegisterCommand("file.copy-zhihu", VexL.CopyToZhihu, () => _ = CopyDocumentAsync(VexL.CopyPlatformZhihu));
        Vm.RegisterCommand("file.copy-juejin", VexL.CopyToJuejin, () => _ = CopyDocumentAsync(VexL.CopyPlatformJuejin));
        Vm.RegisterCommand("view.find", VexL.WorkbenchFind, () => Vm.OpenFind(false));
        Vm.RegisterCommand("view.replace", VexL.FindBarReplace, () => Vm.OpenFind(true));
        Vm.RegisterCommand("view.present", VexL.PresentationStart, StartPresentation);
        Vm.RegisterCommand("view.goto-line", VexL.GotoLine, OpenGotoLine);
        Vm.RegisterCommand("view.focus", VexL.WBFocusMode, ToggleFocus);
        Vm.RegisterCommand("view.typewriter", VexL.WBTypewriterMode, ToggleTypewriter);
        Vm.RegisterCommand("view.git", VexL.GitNavRepository, ToggleGit);
        Vm.RegisterCommand("tools.settings", VexL.SettingsTitle, ToggleSettings);
        Vm.RegisterCommand("help.about", VexL.AboutTitle, ToggleAbout);
        Vm.RegisterCommand("help.check-update", VexL.UpdateCheck, ToggleAbout);
        Vm.RegisterCommand("help.website", VexL.Website, () => OpenHelpUrl("https://codewf.com"));
        Vm.RegisterCommand("help.feedback", VexL.Feedback, () => OpenHelpUrl("https://github.com/dotnet9/Vex/issues"));
        Vm.RegisterCommand("help.guide", VexL.OnboardingGuide, StartGuide);
        Vm.RegisterCommand("file.new-window", VexL.MenuNewWindow, OpenNewWindow);
        Vm.RegisterCommand("file.open-samples", VexL.MenuDemoDocument, OpenSampleDocument);
        Vm.RegisterCommand("file.open-location", VexL.MenuOpenFileLocation, OpenFileLocation);
        Vm.RegisterCommand("file.import-html", VexL.MenuImportHtml, () => _ = ImportHtml());
        Vm.RegisterCommand("file.import-pdf", VexL.MenuImportPdf, () => _ = ImportConvertedAsync(VexL.MenuImportPdf, "PDF", "*.pdf", DocumentImportConverter.FromPdf));
        Vm.RegisterCommand("file.import-word", VexL.MenuImportWord, () => _ = ImportConvertedAsync(VexL.MenuImportWord, "Word", "*.docx", DocumentImportConverter.FromWord));
        Vm.RegisterCommand("file.remove-root", VexL.MenuRemoveFromWorkspace, RemoveCurrentRoot);
        Vm.RegisterCommand("file.reopen-utf8", "UTF-8", () => _ = ReopenWithEncodingAsync(new System.Text.UTF8Encoding(false)));
        Vm.RegisterCommand("file.reopen-utf8-bom", "UTF-8 BOM", () => _ = ReopenWithEncodingAsync(new System.Text.UTF8Encoding(true)));
        Vm.RegisterCommand("file.reopen-gb18030", "GB18030", () => _ = ReopenWithEncodingAsync(System.Text.Encoding.GetEncoding("GB18030")));
        Vm.RegisterCommand("file.reopen-big5", "Big5", () => _ = ReopenWithEncodingAsync(System.Text.Encoding.GetEncoding("big5")));
        Vm.RegisterCommand("view.word-count", VexL.MenuShowWordCount, () => Vm.ConfigureWriting(Vm.Writing with { ShowCount = !Vm.Writing.ShowCount }));
        Vm.RegisterCommand("view.motion", VexL.MenuInterfaceMotion, () => Vm.ConfigureWriting(Vm.Writing with { Motion = Vm.Writing.Motion == 0 ? 2 : 0 }));
        Vm.RegisterCommand("view.fullscreen", VexL.MenuFullScreen, ToggleFullScreen);
    }

    private static readonly KeyGesture SaveGesture = KeyGesture.Parse("Ctrl+S");
    private static readonly KeyGesture NewGesture = KeyGesture.Parse("Ctrl+N");
    private static readonly KeyGesture CloseDocumentGesture = KeyGesture.Parse("Ctrl+W");
    private static readonly KeyGesture OpenGesture = KeyGesture.Parse("Ctrl+O");
    private static readonly KeyGesture SaveAsGesture = KeyGesture.Parse("Ctrl+Shift+S");
    private static readonly KeyGesture PaletteGesture = KeyGesture.Parse("F1");
    private static readonly KeyGesture LinkGesture = KeyGesture.Parse("Ctrl+K");
    private static readonly KeyGesture UndoGesture = KeyGesture.Parse("Ctrl+Z");
    private static readonly KeyGesture RedoGesture = KeyGesture.Parse("Ctrl+Y");
    private static readonly KeyGesture StrikeGesture = KeyGesture.Parse("Ctrl+Shift+5");
    private static readonly KeyGesture HighlightGesture = KeyGesture.Parse("Ctrl+Shift+H");
    private static readonly KeyGesture SuperscriptGesture = KeyGesture.Parse("Ctrl+Shift+=");
    private static readonly KeyGesture SubscriptGesture = KeyGesture.Parse("Ctrl+Shift+-");
    private static readonly KeyGesture PrintGesture = KeyGesture.Parse("Ctrl+Shift+P");
    private static readonly KeyGesture QuickOpenGesture = KeyGesture.Parse("Ctrl+P");
    private static readonly KeyGesture FocusGesture = KeyGesture.Parse("F8");
    private static readonly KeyGesture FullScreenGesture = KeyGesture.Parse("F11");
    private static readonly KeyGesture NewWindowGesture = KeyGesture.Parse("Ctrl+Shift+N");
    private static readonly KeyGesture GotoGesture = KeyGesture.Parse("Ctrl+G");
    private static readonly KeyGesture FindGesture = KeyGesture.Parse("Ctrl+F");
    private static readonly KeyGesture ReplaceGesture = KeyGesture.Parse("Ctrl+H");
    private static readonly KeyGesture EscapeGesture = KeyGesture.Parse("Escape");
    private static readonly KeyGesture PasteGesture = KeyGesture.Parse("Ctrl+V");

    private void OnPresentationKey(KeyEvent e)
    {
        if (DialogScope.Active(Root)) return;
        if (!Vm.IsPresenting && (e.Matches(QuickOpenGesture) || e.Matches(FocusGesture)))
        {
            if (!e.IsRepeat)
            {
                if (e.Matches(QuickOpenGesture)) QuickOpen();
                else ToggleFocus();
            }
            e.StopPropagation();
            e.PreventDefault();
            return;
        }
        if (_openGuardVisible.Peek() || _conflictVisible.Peek())
        {
            if (e.Matches(EscapeGesture) && !_switching)
            {
                if (_conflictVisible.Peek()) CancelConflict();
                else CancelGuardOpen();
            }
            else if (e.Key is "Tab" or "Enter" or " ") return;
            e.StopPropagation();
            e.PreventDefault();
            return;
        }
        if (!_settingsVisible.Peek() && !_templatesVisible.Peek() && !_paletteVisible.Peek() && !_aboutVisible.Peek()
            && !_renameVisible.Peek() && !_deleteVisible.Peek() && !Vm.IsPresenting
            && (e.Matches(NewGesture) || e.Matches(CloseDocumentGesture) || e.Matches(OpenGesture) || e.Matches(SaveAsGesture)))
        {
            if (!e.IsRepeat)
            {
                if (e.Matches(OpenGesture)) OpenFile();
                else if (e.Matches(SaveAsGesture)) SaveAs();
                else NewDocument();
            }
            e.StopPropagation();
            e.PreventDefault();
            return;
        }
        if (!Vm.IsPresenting && !_gitVisible.Peek() && !_settingsVisible.Peek() && !_templatesVisible.Peek()
            && !_openGuardVisible.Peek() && !_paletteVisible.Peek() && !_aboutVisible.Peek()
            && (e.Matches(FindGesture) || e.Matches(ReplaceGesture) || e.PhysicalKey == PhysicalKey.F3))
        {
            if (e.PhysicalKey == PhysicalKey.F3 && Vm.FindBarVisible)
                Vm.StepFind(e.Modifiers.HasFlag(KeyModifiers.Shift));
            else Vm.OpenFind(e.Matches(ReplaceGesture));
            e.StopPropagation();
            e.PreventDefault();
            return;
        }
        if (e.PhysicalKey == PhysicalKey.F6 || Vm.IsPresenting)
        {
            if (!Vm.IsPresenting && (e.IsRepeat || _settingsVisible.Peek() || _openGuardVisible.Peek() || _templatesVisible.Peek())) return;
            if (!Vm.IsPresenting) StartPresentation();
            else if (e.PhysicalKey is PhysicalKey.Escape or PhysicalKey.F6) Vm.ExitPresentation();
            else if (e.Key is "ArrowRight" or "PageDown") Vm.NextSection();
            else if (e.Key is "ArrowLeft" or "PageUp") Vm.PreviousSection();
            else if (e.Key == "Home") Vm.NavigatePresentation(0);
            else if (e.Key == "End") Vm.NavigatePresentation(Vm.PresentationSections.Count - 1);
            else return;
            e.StopPropagation();
            e.PreventDefault();
        }
    }

    private void OnGlobalKeyDown(KeyEvent e)
    {
        if (DialogScope.Active(Root) || e.DefaultPrevented) return;
        if (_templatesVisible.Peek() || _openGuardVisible.Peek()) return;
        if (e.PhysicalKey == AwAUI.Platform.PhysicalKey.Tab && _kbdMode.Value is false)
        {
            _kbdMode.Value = true;
        }
        if (e.Matches(SaveGesture))
        {
            SaveDocument();
            e.PreventDefault();
        }
        else if (e.Matches(PaletteGesture))
        {
            TogglePalette();
            e.PreventDefault();
        }
        else if (e.Matches(LinkGesture))
        {
            Vm.InsertLinkAtSelection();
            e.PreventDefault();
        }
        else if (e.Matches(UndoGesture))
        {
            Vm.Undo();
            e.PreventDefault();
        }
        else if (e.Matches(RedoGesture))
        {
            Vm.Redo();
            e.PreventDefault();
        }
        else if (e.Key == "`" && e.Modifiers.HasFlag(AwAUI.Platform.KeyModifiers.Control) && e.Modifiers.HasFlag(AwAUI.Platform.KeyModifiers.Shift))
        {
            Vm.WrapAtSelection("`");
            e.PreventDefault();
        }
        else if (e.Matches(StrikeGesture))
        {
            Vm.WrapAtSelection("~~");
            e.PreventDefault();
        }
        else if (e.Matches(HighlightGesture))
        {
            Vm.WrapAtSelection("==");
            e.PreventDefault();
        }
        else if (e.Matches(SuperscriptGesture))
        {
            Vm.WrapAtSelection("^");
            e.PreventDefault();
        }
        else if (e.Matches(SubscriptGesture))
        {
            Vm.WrapAtSelection("~");
            e.PreventDefault();
        }
        else if (e.Matches(NewWindowGesture))
        {
            OpenNewWindow();
            e.PreventDefault();
        }
        else if (e.Matches(FullScreenGesture))
        {
            ToggleFullScreen();
            e.PreventDefault();
        }
        else if (e.Matches(GotoGesture))
        {
            OpenGotoLine();
            e.PreventDefault();
        }
        else if (e.Matches(PrintGesture))
        {
            _ = Vm.PrintDocumentAsync();
            e.PreventDefault();
        }
        else if (Vm.FindBarVisible && e.Matches(EscapeGesture))
        {
            Vm.CloseFind();
            e.PreventDefault();
        }
        else if (Vm.IsGuiding && e.Matches(EscapeGesture))
        {
            Vm.ExitGuide();
            e.PreventDefault();
        }
        else if (e.Matches(EscapeGesture) && OutlineVisible)
        {
            ToggleOutline();
            e.PreventDefault();
        }
        else if (Vm.FindBarVisible) return;
        else if (e.Matches(PasteGesture))
        {
            _ = TryPasteAsync(e);
        }
        else if (e.Key == "/" && e.Modifiers == AwAUI.Platform.KeyModifiers.None
            && !Vm.FindBarVisible && !Vm.IsPresenting && !_paletteVisible.Peek() && !_settingsVisible.Peek()
            && Root?.FocusManager.FocusedElement is not InputElement)
        {
            if (!FilesVisible) ToggleFileList();
            FocusFileFilter();
            e.PreventDefault();
        }
        else if (e.Matches(EscapeGesture))
        {
            if (_paletteVisible.Value)
            {
                TogglePalette();
                e.PreventDefault();
            }
            else if (_settingsVisible.Value)
            {
                ToggleSettings();
                e.PreventDefault();
            }
        }
    }

    private void ToggleAbout()
    {
        _aboutVisible.Value = !_aboutVisible.Value;
    }

    private string McpToken()
    {
        return Vex.Core.Services.AppSettingsStore.Shared.Current.McpAuthorizationToken ?? string.Empty;
    }

    private void GenerateMcpToken()
    {
        var token = Guid.NewGuid().ToString("N") + Guid.NewGuid().ToString("N").Substring(0, 16);
        Vex.Core.Services.AppSettingsStore.Shared.Update(s => s with { McpAuthorizationToken = token });
        Vm.SetStatus("MCP token generated");
    }

    private void ToggleMcp()
    {
        if (_mcpHost is { } running)
        {
            running.Stop();
            _mcpHost = null;
            SettlePendingMcpConfirmation();
            _mcpRunning.Value = false;
            Vm.SetMcpState(false, Vm.McpPort, Vm.T(VexL.SettingsMcpOff));
            return;
        }
        var settings = Vex.Core.Services.AppSettingsStore.Shared.Current;
        if (string.IsNullOrWhiteSpace(settings.McpAuthorizationToken))
        {
            Vm.SetStatus(Vm.T(VexL.SettingsMcpTokenMissing));
            return;
        }
        var registry = new Vex.Core.Mcp.McpToolRegistry();
        new Vex.Modules.Mcp.Services.WorkbenchTools(Vm).RegisterAll(registry);
        var gate = new Vex.Modules.Mcp.Services.McpConfirmationGate(
            () => Vm.McpRequireConfirmation,
            ShowMcpConfirmationAsync);
        var protocol = new Vex.Core.Mcp.McpProtocol(registry, gate);
        var port = settings.McpServerPort ?? 17891;
        var host = new Vex.Modules.Mcp.Services.McpHostService(protocol, new Vex.Modules.Mcp.Services.McpHostOptions
        {
            Port = port,
            Token = settings.McpAuthorizationToken,
        });
        try
        {
            host.Start();
        }
        catch (Exception error)
        {
            CodeWF.Toolkit.Logging.Logger.Warn($"[Mcp] port {port} unavailable: {error}", error);
            Vm.SetStatus(Vm.T(VexL.McpStatusPortBusy) + " · " + port);
            return;
        }
        host.Audited += detail => _mcpAudit.Append(
            new Vex.Modules.Mcp.Services.McpAuditEntry(DateTime.Now, "dispatch", 0, detail));
        _mcpHost = host;
        _mcpRunning.Value = true;
        Vm.SetMcpState(true, port, Vm.T(VexL.SettingsMcpOn) + " " + host.Endpoint);
    }

    private Task<Vex.Modules.Mcp.Services.McpConfirmationDecision> ShowMcpConfirmationAsync(string toolName, string argumentsJson)
    {
        if (_mcpHost is null)
        {
            return Task.FromResult(new Vex.Modules.Mcp.Services.McpConfirmationDecision(false, false));
        }
        var completion = new TaskCompletionSource<Vex.Modules.Mcp.Services.McpConfirmationDecision>(
            TaskCreationOptions.RunContinuationsAsynchronously);
        _mcpConfirmTcs = completion;
        var dispatcher = Root?.Host?.Dispatcher;
        if (dispatcher is null)
        {
            ApplyMcpConfirmationPrompt(completion, toolName, argumentsJson);
            return completion.Task;
        }
        dispatcher.Post(() => ApplyMcpConfirmationPrompt(completion, toolName, argumentsJson));
        return completion.Task;
    }

    private void ApplyMcpConfirmationPrompt(
        TaskCompletionSource<Vex.Modules.Mcp.Services.McpConfirmationDecision> completion,
        string toolName,
        string argumentsJson)
    {
        if (_mcpConfirmTcs != completion)
        {
            return;
        }
        _mcpConfirmTool.Value = toolName;
        _mcpConfirmArgs.Value = argumentsJson;
        _mcpConfirmRemember.Value = false;
        _mcpConfirmVisible.Value = true;
    }

    private void CompleteMcpConfirmation(bool approved)
    {
        _mcpConfirmVisible.Value = false;
        var completion = _mcpConfirmTcs;
        _mcpConfirmTcs = null;
        completion?.TrySetResult(new Vex.Modules.Mcp.Services.McpConfirmationDecision(
            approved, _mcpConfirmRemember.Peek()));
        if (approved is false)
        {
            Vm.SetStatus(Vm.T(VexL.McpOperationRejected));
        }
    }

    private void ToggleMcpRemember() => _mcpConfirmRemember.Value = !_mcpConfirmRemember.Peek();

    private void SettlePendingMcpConfirmation()
    {
        var completion = _mcpConfirmTcs;
        _mcpConfirmTcs = null;
        _mcpConfirmVisible.Value = false;
        completion?.TrySetResult(new Vex.Modules.Mcp.Services.McpConfirmationDecision(false, false));
    }

    private async Task TryPasteAsync(KeyEvent e)
    {
        var clipboard = Root?.Input.Clipboard;
        if (clipboard is null)
        {
            return;
        }
        if (await TryPasteImageAsync(clipboard, e))
        {
            return;
        }
        if (await TryPasteHtmlAsync(clipboard, e))
        {
            return;
        }
    }

    private async Task<bool> TryPasteImageAsync(AwAUI.Platform.Clipboard clipboard, KeyEvent e)
    {
        var image = await clipboard.GetImageAsync();
        if (image is null)
        {
            return false;
        }
        var bytes = EncodeImage(image);
        if (bytes is null)
        {
            return false;
        }
        var suggested = T(VexL.PasteImagePrefix) + "-" + DateTime.Now.ToString("yyyyMMdd-HHmmss", System.Globalization.CultureInfo.InvariantCulture) + ".png";
        var relative = await Vm.SaveImageAsync(bytes, suggested);
        if (relative is null)
        {
            return false;
        }
        Vm.InsertImage(relative);
        e.PreventDefault();
        return true;
    }

    private async Task<bool> TryPasteHtmlAsync(AwAUI.Platform.Clipboard clipboard, KeyEvent e)
    {
        var html = await clipboard.GetHtmlAsync();
        if (string.IsNullOrWhiteSpace(html))
        {
            return false;
        }
        var result = _pasteConverter.Analyze(html);
        if (string.IsNullOrWhiteSpace(result.Markdown))
        {
            return false;
        }
        Vm.InsertAt(Vm.EditorSelection().StartOffset, result.Markdown);
        Vm.SetStatus(result.HasLoss
            ? Vm.T(VexL.WorkbenchPasteLossFormat, result.LostImages, result.LostColors)
            : Vm.T(VexL.WorkbenchPasteConverted));
        e.PreventDefault();
        return true;
    }

    private static byte[]? EncodeImage(AwAUI.Graphics.Bitmap image)
    {
        try
        {
            return AwAUI.Imaging.PngCodec.Encode(image);
        }
        catch (Exception)
        {
            return null;
        }
    }

    private void OnRootDragEnter(DragEvent e) => TrackFileDrag(e);

    private void OnRootDragOver(DragEvent e) => TrackFileDrag(e);

    private void TrackFileDrag(DragEvent e)
    {
        if (!HasDroppableFiles(e.Data))
        {
            _dropHover.Value = false;
            return;
        }
        _dropLeaveGate?.Dispose();
        _dropLeaveGate = null;
        e.Effect = DragDropEffects.Copy;
        _dropHover.Value = true;
    }

    private void OnRootDragLeave(DragEvent e)
    {
        if (Root?.Clock is null)
        {
            _dropHover.Value = false;
            return;
        }
        _dropLeaveGate?.Dispose();
        _dropLeaveGate = Root.Clock.Schedule(TimeSpan.FromMilliseconds(32), () =>
        {
            _dropLeaveGate = null;
            _dropHover.Value = false;
        });
    }

    private void OnRootDrop(DragEvent e)
    {
        _dropLeaveGate?.Dispose();
        _dropLeaveGate = null;
        _dropHover.Value = false;
        var paths = ExtractDroppedPaths(e.Data);
        if (paths.Length == 0) return;
        e.Effect = DragDropEffects.Copy;
        _ = HandleDroppedPathsAsync(paths);
    }

    private async Task HandleDroppedPathsAsync(string[] paths)
    {
        var document = paths.FirstOrDefault(IsMarkdownPath);
        if (document is not null)
        {
            await OpenDocumentGuardedAsync(document);
            return;
        }
        foreach (var path in paths)
        {
            if (IsImagePath(path)) await AttachDroppedImageAsync(path);
        }
    }

    private async Task AttachDroppedImageAsync(string path)
    {
        if (Vm.ImagePasteMode == "skip") return;
        try
        {
            var bytes = await File.ReadAllBytesAsync(path);
            if (Vm.ImagePasteMode == "file" && Vm.HasPath)
            {
                var relative = await Vm.SaveImageAsync(bytes, Path.GetFileName(path));
                if (relative is not null)
                {
                    Vm.InsertImage(relative);
                    return;
                }
            }
            var embed = "![](data:" + ImageMimeOf(path) + ";base64," + Convert.ToBase64String(bytes) + ")";
            Vm.InsertAt(Vm.Markdown.Length, "\n\n" + embed + "\n");
        }
        catch (Exception error)
        {
            CodeWF.Toolkit.Logging.Logger.Warn($"[DropImage] {error}", error);
            Vm.SetStatus(T(VexL.ErrorMessageCannotOpenFile));
        }
    }

    private static string[] ExtractDroppedPaths(DataTransfer data)
    {
        var paths = new List<string>(data.Files.Count);
        foreach (var file in data.Files)
        {
            var path = file.Path;
            if (!string.IsNullOrWhiteSpace(path) && File.Exists(path)) paths.Add(path);
        }
        return paths.ToArray();
    }

    private DataTransfer? _dropCheckedData;
    private bool _dropCheckResult;

    private bool HasDroppableFiles(DataTransfer data)
    {
        if (!ReferenceEquals(_dropCheckedData, data))
        {
            _dropCheckedData = data;
            _dropCheckResult = ContainsDroppableFiles(data);
        }
        return _dropCheckResult;
    }

    private static bool ContainsDroppableFiles(DataTransfer data)
    {
        foreach (var path in ExtractDroppedPaths(data))
        {
            if (IsMarkdownPath(path) || IsImagePath(path)) return true;
        }
        return false;
    }

    private static bool IsMarkdownPath(string path) => MarkdownDropExtensions.Contains(Path.GetExtension(path));

    private static bool IsImagePath(string path) => ImageDropExtensions.Contains(Path.GetExtension(path));

    private static string ImageMimeOf(string path) => Path.GetExtension(path).ToLowerInvariant() switch
    {
        ".jpg" or ".jpeg" => "image/jpeg",
        ".gif" => "image/gif",
        ".webp" => "image/webp",
        ".bmp" => "image/bmp",
        ".svg" => "image/svg+xml",
        ".avif" => "image/avif",
        _ => "image/png",
    };

    private void OpenRenameDialog()
    {
        if (!Vm.HasPath)
        {
            return;
        }
        _renameTargetPath = Vm.FilePath ?? string.Empty;
        _renameValue.Value = Vm.FileName ?? string.Empty;
        _renameError.Value = string.Empty;
        _renameVisible.Value = true;
    }

    private void OnRenameInput(string value)
    {
        _renameValue.Value = value;
    }

    private void CancelRename()
    {
        _renameVisible.Value = false;
    }

    private void OpenGotoLine()
    {
        if (!Vm.HasPath) return;
        _gotoValue.Value = string.Empty;
        _gotoVisible.Value = true;
    }

    private void CancelGotoLine() => _gotoVisible.Value = false;

    private void OnGotoInput(string value) => _gotoValue.Value = value;

    private void ConfirmGotoLine()
    {
        if (int.TryParse(_gotoValue.Value.Trim(), out var line) && line >= 1)
        {
            EventBus.Default.Publish(new NavigateToLineCommand(line));
        }
        _gotoVisible.Value = false;
    }

    private async void ConfirmRenameAsync()
    {
        var error = await Vm.RenameFileAsync(_renameTargetPath, _renameValue.Value);
        if (error is not null)
        {
            _renameError.Value = error;
            return;
        }
        _renameVisible.Value = false;
    }

    private void OpenDeleteDialog()
    {
        if (!Vm.HasPath)
        {
            return;
        }
        _deleteTargetPath = Vm.FilePath ?? string.Empty;
        _deleteVisible.Value = true;
    }

    private void CancelDelete()
    {
        _deleteVisible.Value = false;
    }

    private void ConfirmDelete()
    {
        _deleteVisible.Value = false;
        Vm.DeleteFile(_deleteTargetPath);
    }

    [CodeWF.Toolkit.EventBus.EventHandler]
    private void Handle(Vex.Core.Messaging.DocumentFileOpenRequestedCommand command)
    {
        _ = OpenDocumentGuardedAsync(command.File.Path);
    }

    [CodeWF.Toolkit.EventBus.EventHandler]
    private void Handle(Vex.Core.Messaging.DocumentFileRenameRequestedCommand command)
    {
        _renameTargetPath = command.File.Path;
        _renameValue.Value = Path.GetFileName(command.File.Path);
        _renameError.Value = string.Empty;
        _renameVisible.Value = true;
    }

    [CodeWF.Toolkit.EventBus.EventHandler]
    private void Handle(Vex.Core.Messaging.DocumentFileDeleteRequestedCommand command)
    {
        _deleteTargetPath = command.File.Path;
        _deleteVisible.Value = true;
    }

    [CodeWF.Toolkit.EventBus.EventHandler]
    private void Handle(Vex.Core.Messaging.WorkspaceGitMutatedCommand command)
    {
        Vm.RefreshGitStatus(force: true);
    }

    private void OnSidebarResizeStart(PointerEvent e)
    {
        if (e.Button != PointerButtons.Left || Root is null)
        {
            return;
        }
        var column = FindByClass(Root.RootElement, "left-column");
        if (column is null)
        {
            return;
        }
        _sidebarResizing = true;
        _sidebarPointerId = e.PointerId;
        _sidebarDragStartX = e.Position.X;
        _sidebarDragStartWidth = _sidebarWidth.Value;
        _sidebarColumn = column;
        column.SetPointerCapture(e.PointerId);
    }

    private void OnRootPointerDown(PointerEvent e)
    {
        if (_kbdMode.Value) _kbdMode.Value = false;
    }

    private void OnRootPointerMove(PointerEvent e)
    {
        if (!_sidebarResizing || e.PointerId != _sidebarPointerId)
        {
            return;
        }
        var width = Math.Clamp(_sidebarDragStartWidth + (e.Position.X - _sidebarDragStartX), 200f, 560f);
        _sidebarColumn?.SetStyleOverride("width", width.ToString(System.Globalization.CultureInfo.InvariantCulture) + "px");
    }

    private void OnRootPointerUp(PointerEvent e)
    {
        if (!_sidebarResizing || e.PointerId != _sidebarPointerId)
        {
            return;
        }
        _sidebarResizing = false;
        var final = _sidebarColumn?.BoundingRect.Width ?? _sidebarWidth.Value;
        _sidebarColumn?.ReleasePointerCapture(e.PointerId);
        _sidebarColumn?.SetStyleOverride("width", null);
        _sidebarColumn = null;
        _sidebarWidth.Value = final;
        Vex.Core.Services.AppSettingsStore.Shared.Update(settings => settings with { SidebarWidth = final });
    }

    private void RecomputeSpotlight()
    {
        var holes = new List<SpotRect>();
        var card = default(GuideBar.GuideCardSpot?);
        if (Vm.IsGuiding && Vm.GuideStep >= 0 && Vm.GuideStep < GuideAnchorClasses.Length && Root is not null)
        {
            var frame = Root.RootElement.GetBoundingClientRect();
            foreach (var anchorClass in GuideAnchorClasses[Vm.GuideStep])
            {
                if (FindByClass(Root.RootElement, anchorClass) is not { } anchor) continue;
                var rect = anchor.GetBoundingClientRect();
                if (rect.Width <= 0 || rect.Height <= 0) continue;
                var x = Math.Max(frame.X + 4, rect.X - 8);
                var y = Math.Max(frame.Y + 4, rect.Y - 8);
                var right = Math.Min(frame.X + frame.Width - 4, rect.X + rect.Width + 8);
                var bottom = Math.Min(frame.Y + frame.Height - 4, rect.Y + rect.Height + 8);
                if (right > x && bottom > y) holes.Add(new SpotRect(x, y, right - x, bottom - y));
            }
            if (holes.Count > 0)
            {
                card = GuideCardSpotFor(holes[0], frame.X, frame.Y, frame.Width, frame.Height);
                if (Vm.GuideMode is "live") Vm.SetGuideGateReady(true);
            }
        }
        var scrim = new List<SpotRect>();
        if (Vm.IsGuiding && Root is not null)
        {
            var frame = Root.RootElement.GetBoundingClientRect();
            if (holes.Count == 0)
            {
                scrim.Add(new SpotRect(frame.X, frame.Y, frame.Width, frame.Height));
            }
            else
            {
                BuildScrimPieces(scrim, holes, frame.X, frame.Y, frame.Width, frame.Height);
            }
        }
        _spotlight.Value = holes;
        _guideScrim.Value = scrim;
        _guideCard.Value = card;
    }

    private static void BuildScrimPieces(List<SpotRect> pieces, List<SpotRect> holes, float x, float y, float width, float height)
    {
        for (var i = 1; i < holes.Count; i++)
        {
            var current = holes[i];
            var j = i - 1;
            while (j >= 0 && holes[j].X > current.X)
            {
                holes[j + 1] = holes[j];
                j--;
            }
            holes[j + 1] = current;
        }
        var cursor = x;
        foreach (var hole in holes)
        {
            if (hole.X > cursor) pieces.Add(new SpotRect(cursor, y, hole.X - cursor, height));
            pieces.Add(new SpotRect(hole.X, y, hole.Width, hole.Y - y));
            pieces.Add(new SpotRect(hole.X, hole.Y + hole.Height, hole.Width, y + height - hole.Y - hole.Height));
            cursor = hole.X + hole.Width;
        }
        if (cursor < x + width) pieces.Add(new SpotRect(cursor, y, x + width - cursor, height));
    }

    private static GuideBar.GuideCardSpot GuideCardSpotFor(SpotRect hole, float fx, float fy, float fw, float fh)
    {
        const float cardWidth = 376f;
        const float cardHeight = 240f;
        const float margin = 16f;
        float ClampY(float value) => Math.Clamp(value, fy + margin, Math.Max(fy + margin, fy + fh - margin - cardHeight));
        var right = hole.X + hole.Width + 14;
        if (right + cardWidth <= fx + fw - margin)
        {
            return new GuideBar.GuideCardSpot(right, ClampY(hole.Y + hole.Height / 2 - cardHeight / 2));
        }
        var left = hole.X - 14 - cardWidth;
        if (left >= fx + margin)
        {
            return new GuideBar.GuideCardSpot(left, ClampY(hole.Y + hole.Height / 2 - cardHeight / 2));
        }
        var centeredX = Math.Clamp(hole.X + hole.Width / 2 - cardWidth / 2, fx + margin, Math.Max(fx + margin, fx + fw - margin - cardWidth));
        var below = hole.Y + hole.Height + 14;
        if (below + cardHeight <= fy + fh - margin)
        {
            return new GuideBar.GuideCardSpot(centeredX, below);
        }
        var above = hole.Y - 14 - cardHeight;
        if (above >= fy + margin)
        {
            return new GuideBar.GuideCardSpot(centeredX, above);
        }
        return new GuideBar.GuideCardSpot(centeredX, ClampY(below));
    }

    private static Element? FindByClass(Element element, string cls)
    {
        foreach (var tag in element.Classes)
        {
            if (string.Equals(tag, cls, StringComparison.Ordinal))
            {
                return element;
            }
        }
        foreach (var child in element.Children)
        {
            var found = FindByClass(child, cls);
            if (found is not null)
            {
                return found;
            }
        }
        return null;
    }

    private void FocusFileFilter()
    {
        if (Root is null) return;
        var root = Root;
        root.RequestAfterLayout(() =>
        {
            if (FindByClass(root.RootElement, "filter-text") is not InputElement input) return;
            input.Focus();
        });
    }

    private void ToggleFileList()
    {
        if (Vm.IsGitVisible)
        {
            Vm.ToggleGit();
            _fileListVisible.Value = true;
            return;
        }
        var visibility = _layout.Peek() == "read" ? _singleViewFiles : _fileListVisible;
        visibility.Value = !visibility.Peek();
    }

    private void SaveDocument() => _ = SaveCurrentAsync(false);
    private void SaveAs() => _ = SaveCurrentAsync(true);

    private void ToggleSettings()
    {
        _settingsVisible.Value = !_settingsVisible.Value;
    }

    private void ToggleGit()
    {
        Vm.ToggleGit();
    }

    private void ToggleFocus()
    {
        Vm.ToggleFocusMode();
    }

    private void ToggleTypewriter()
    {
        Vm.ToggleTypewriterMode();
    }

    private void QuickOpen()
    {
        Vm.OpenPalette(true);
        _paletteVisible.Value = true;
    }

    private void ClosePalette() => _paletteVisible.Value = false;

    private void TogglePalette()
    {
        if (_paletteVisible.Value is false)
        {
            Vm.OpenPalette();
        }
        _paletteVisible.Value = !_paletteVisible.Value;
    }

    private void CycleLanguage()
    {
        Vm.CycleLanguage();
    }

    private void StartPresentation()
    {
        Vm.PresentDocument();
    }

    private void StartGuide()
    {
        if (Vm.IsGuiding) return;
        _guideSavedFiles = _fileListVisible.Peek();
        _guideSavedSingleView = _singleViewFiles.Peek();
        _guideSavedOutline = _outlineVisible.Peek();
        _guideSavedLayout = Vm.Layout;
        Vm.StartGuide();
    }

    private IDisposable? _guideActTimer;
    private int _guideActRun;
    private string _guideActText = string.Empty;
    private int _guideActLength;

    private void RunGuideStepDemo()
    {
        _guideGateTimer?.Dispose();
        _guideGateTimer = null;
        Vm.SetGuideGateReady(false);
        if (Root?.Clock is null) return;
        var act = Math.Clamp(Vm.GuideStep, 0, WorkbenchViewModel.GuideSteps.Length - 1);
        switch (act)
        {
            case 0: RunActInstantSource(); return;
            case 1: RunActOutlineMap(); return;
            case 2: RunActTypography(); return;
            case 3: RunActMermaid(); return;
            case 4: RunActPresentation(); return;
            case 5: RunActSaveShare(); return;
        }
        _guideGateTimer = Root.Clock.Schedule(TimeSpan.FromSeconds(1.2), () =>
        {
            _guideGateTimer = null;
            if (Vm.IsGuiding && Vm.GuideMode is "live") Vm.SetGuideGateReady(true);
        });
    }

    private void GuideType(string text, int intervalMilliseconds, Action done)
    {
        var run = ++_guideActRun;
        _guideActText = text;
        _guideActLength = 0;
        Vm.Markdown = string.Empty;
        void Tick()
        {
            if (_guideActRun != run || Root?.Clock is null) return;
            if (_guideActLength >= text.Length)
            {
                done();
                return;
            }
            _guideActLength++;
            Vm.Markdown = text[.._guideActLength];
            _guideActTimer = Root.Clock.Schedule(TimeSpan.FromMilliseconds(intervalMilliseconds), Tick);
        }
        _guideActTimer = Root.Clock.Schedule(TimeSpan.FromMilliseconds(intervalMilliseconds), Tick);
    }

    private void GuideSet(string text)
    {
        _guideActRun++;
        _guideActTimer?.Dispose();
        _guideActTimer = null;
        Vm.Markdown = text;
    }

    private static bool HasClass(Element element, string cls)
    {
        foreach (var tag in element.Classes)
        {
            if (string.Equals(tag, cls, StringComparison.Ordinal)) return true;
        }
        foreach (var child in element.Children)
        {
            if (HasClass(child, cls)) return true;
        }
        return false;
    }

    private void GuideGate(Func<bool> open, Action? onOpened)
    {
        var run = ++_guideActRun;
        void Tick()
        {
            if (_guideActRun != run || Root?.Clock is null) return;
            if (open())
            {
                onOpened?.Invoke();
                Vm.SetGuideGateReady(true);
                return;
            }
            _guideActTimer = Root.Clock.Schedule(TimeSpan.FromMilliseconds(250), Tick);
        }
        _guideActTimer = Root.Clock.Schedule(TimeSpan.FromMilliseconds(250), Tick);
    }

    private void RunActInstantSource()
    {
        GuideType(GuideScript.Stage0, 28, () =>
            GuideGate(
                () => Vm.Layout == "source",
                () =>
                {
                    GuideSet(GuideScript.Stage1);
                    GuideGate(
                        () => Vm.Layout == "instant",
                        () => GuideType(GuideScript.Stage1WithEnding, 24, () => Vm.SetGuideGateReady(true)));
                }));
    }

    private void RunActOutlineMap()
    {
        GuideGate(
            () => _outlineVisible.Peek(),
            () => GuideGate(() => Vm.Layout == "map", () => Vm.SetGuideGateReady(true)));
    }

    private void RunActTypography()
    {
        GuideGate(
            () => HasClass(Root!.RootElement, "type-cards"),
            () =>
            {
                GuideCycleTypography(["InkBlack", "GeekBlack", "WeChatFormat"], 0, () =>
                    GuideGate(
                        () => HasClass(Root!.RootElement, "appearance-popup"),
                        () => Vm.SetGuideGateReady(true)));
            });
    }

    private void GuideCycleTypography(string[] keys, int index, Action done)
    {
        if (index >= keys.Length)
        {
            done();
            return;
        }
        Vm.SetTypography(keys[index]);
        _guideActTimer = Root!.Clock!.Schedule(TimeSpan.FromSeconds(1.2), () => GuideCycleTypography(keys, index + 1, done));
    }

    private void RunActMermaid()
    {
        GuideSet(GuideScript.Stage1WithEnding);
        GuideGate(
            () => Vm.Layout == "source-render",
            () =>
            {
                GuideSet(GuideScript.Stage2);
                _guideActTimer = Root!.Clock!.Schedule(TimeSpan.FromSeconds(1.8), () =>
                {
                    GuideSet(GuideScript.RouteEdited);
                    Vm.SetGuideGateReady(true);
                });
            });
    }

    private void RunActPresentation()
    {
        GuideGate(() => Vm.IsPresenting, () => Vm.SetGuideGateReady(true));
    }

    private void RunActSaveShare()
    {
        GuideGate(
            () => HasClass(Root!.RootElement, "file-flyout"),
            () => GuideGate(
                () => HasClass(Root!.RootElement, "export-list"),
                () => Vm.SetGuideGateReady(true)));
    }

    private void RestoreGuideSession()
    {
        _guideActRun++;
        _guideActTimer?.Dispose();
        _guideActTimer = null;
        _guideGateTimer?.Dispose();
        _guideGateTimer = null;
        if (Vm.FindBarVisible) Vm.CloseFind();
        if (_guideSavedFiles is { } files) _fileListVisible.Value = files;
        if (_guideSavedSingleView is { } single) _singleViewFiles.Value = single;
        if (_guideSavedOutline is { } outline) _outlineVisible.Value = outline;
        if (_guideSavedLayout is { } layout && layout != Vm.Layout) Vm.SetLayout(layout);
        _guideSavedFiles = null;
        _guideSavedSingleView = null;
        _guideSavedOutline = null;
        _guideSavedLayout = null;
    }

    private void CycleLayout()
    {
        var index = Array.IndexOf(WorkbenchViewModel.LayoutKeys, Vm.Layout);
        Vm.SetLayout(WorkbenchViewModel.LayoutKeys[(index + 1) % WorkbenchViewModel.LayoutKeys.Length]);
    }

    private async Task OpenFolderAsync()
    {
        if (Root?.StorageProvider is not { } storage) return;
        try
        {
            var folder = await storage.OpenFolderAsync(new FilePickerOptions { Title = T(VexL.OpenFolder) });
            if (folder is null) return;
            Vm.MountWorkspaceFolder(folder.Path);
            if (!string.Equals(Vm.RootPath, folder.Path, StringComparison.OrdinalIgnoreCase))
                Vm.ActivateWorkspaceRoot(folder.Path);
        }
        catch (Exception error)
        {
            CodeWF.Toolkit.Logging.Logger.Warn($"[OpenFolder] {error}", error);
            Vm.SetStatus(T(VexL.ErrorMessageCannotOpenFolder));
        }
    }

    private async void OpenFile()
    {
        if (Root?.StorageProvider is not { } storage) return;
        try
        {
            var file = await storage.OpenFileAsync(new FilePickerOptions
            {
                Title = T(VexL.DialogOpenMarkdownTitle),
                FileTypes = { new FilePickerFileType(T(VexL.ExportFormatDocument))
                    { Patterns = { "*.md", "*.markdown", "*.mdown", "*.txt" } } }
            });
            if (file is not null) await OpenDocumentGuardedAsync(file.Path);
        }
        catch (Exception error)
        {
            CodeWF.Toolkit.Logging.Logger.Warn($"[OpenPicker] {error}", error);
            Vm.SetStatus(T(VexL.ErrorMessageCannotOpenFile));
        }
    }

    private async Task<bool> SaveCurrentAsync(bool saveAs)
    {
        var path = Vm.FilePath;
        try
        {
            if (saveAs || !Vm.HasPath)
            {
                if (Root?.StorageProvider is not { } storage) return false;
                var file = await storage.SaveFileAsync(new FilePickerOptions
                {
                    Title = T(VexL.WorkbenchSaveAs),
                    SuggestedFileName = Vm.FileName ?? T(VexL.WorkbenchUntitledTitle) + ".md",
                    DefaultExtension = "md"
                });
                if (file is null) return false;
                path = file.Path;
                await Vm.SaveAsAsync(path);
            }
            else await Vm.SaveAsync();
            _conflictVisible.Value = false;
            Vm.ClearSaveFailure();
            _noticeExternal.Value = false;
            return !Vm.IsDirty;
        }
        catch (DocumentConflictException error)
        {
            CodeWF.Toolkit.Logging.Logger.Warn($"[Save] {error}", error);
            ShowExternalConflict();
        }
        catch (Exception error)
        {
            CodeWF.Toolkit.Logging.Logger.Warn($"[Save] {error}", error);
            Vm.NotifySaveFailure(path ?? string.Empty);
            Vm.SetStatus(Vm.T(VexL.ErrorMessageCannotSaveFormat, path ?? T(VexL.WorkbenchUntitledTitle)));
        }
        return false;
    }

    private void RetrySave()
    {
        _ = SaveCurrentAsync(saveAs: false);
    }

    private readonly State<string?> _reviewed = new((string?)null);

    private void ShowExternalConflict()
    {
        _reviewed.Value = Vm.Store.ExternalVersion();
        _conflictVisible.Value = true;
    }

    private void ShowToast(string message)
    {
        if (string.IsNullOrWhiteSpace(message) || message == Vm.T(VexL.WorkbenchReady)) return;
        _toast.Value = message;
        _toastEpoch++;
        var epoch = _toastEpoch;
        var dispatcher = Root?.Host?.Dispatcher;
        _toastTimer?.Dispose();
        _toastTimer = new System.Threading.Timer(_ => dispatcher?.Post(() =>
        {
            if (epoch == _toastEpoch && _toast.Peek().Length > 0)
            {
                _toast.Value = string.Empty;
                Invalidate();
            }
        }), null, 1900, System.Threading.Timeout.Infinite);
        Invalidate();
    }

    private void OpenNewWindow()
    {
        if (WindowManager is not { SupportsMultipleWindows: true } manager)
        {
            Vm.SetStatus(T(VexL.OpenInNewWindow) + " · " + T(VexL.ErrorMessageCannotOpenLocationFormat));
            return;
        }
        var key = "app-window:" + Guid.NewGuid().ToString("N");
        manager.OpenOrActivate(key, () =>
        {
            var store = new DocumentStore();
            var window = new Window(AppWindowFactory.CreateWorkbenchOptions());
            AppWindowFactory.AttachWindowChrome(window);
            window.Content = new WorkbenchView
            {
                Vm = new WorkbenchViewModel(
                    store,
                    new FileTreeService(store),
                    new I18nService(),
                    new RecentFilesService(Path.Combine(AppContext.BaseDirectory, "recent.json")),
                    new AutoSaveDraftService(Path.Combine(AppContext.BaseDirectory, "drafts")),
                    new ThemeService(),
                    new WorkspaceRootsService(new FileTreeService(store)),
                    new TypographyService(Path.Combine(AppContext.BaseDirectory, "Styles", "typography-themes.json")),
                    new AttachmentService()),
            };
            return window;
        }, HostWindow);
    }

    private void OpenSampleDocument()
    {
        var folder = Vex.Core.Services.BundledDocuments.SamplesFolder;
        try
        {
            if (!Directory.Exists(folder))
            {
                Vm.SetStatus(T(VexL.HelpDetailDocumentNotFound));
                return;
            }
            System.Diagnostics.Process.Start(new System.Diagnostics.ProcessStartInfo(folder) { UseShellExecute = true });
        }
        catch (Exception error)
        {
            CodeWF.Toolkit.Logging.Logger.Warn($"[WorkbenchView] {error}", error);
            Vm.SetStatus(T(VexL.ErrorMessageActionFailed));
        }
    }

    private void OpenFileLocation()
    {
        if (Vm.FilePath is not { Length: > 0 } path)
        {
            Vm.SetStatus(T(VexL.ErrorMessageCannotOpenLocationFormat));
            return;
        }
        try
        {
            System.Diagnostics.Process.Start("explorer.exe", "/select,\"" + path + "\"");
        }
        catch (Exception error)
        {
            CodeWF.Toolkit.Logging.Logger.Warn($"[WorkbenchView] {error}", error);
            Vm.SetStatus(T(VexL.ErrorMessageActionFailed));
        }
    }

    private async Task ImportHtml()
    {
        if (Root?.StorageProvider is not { } storage) return;
        try
        {
            var file = await storage.OpenFileAsync(new FilePickerOptions
            {
                Title = T(VexL.MenuImportHtml),
                FileTypes = { new FilePickerFileType("HTML") { Patterns = { "*.html", "*.htm" } } }
            });
            if (file is null) return;
            await using var stream = await file.OpenReadAsync();
            using var reader = new StreamReader(stream);
            var html = await reader.ReadToEndAsync();
            var markdown = _pasteConverter.Convert(html);
            if (!Vm.IsDirty)
            {
                Vm.Store.LoadNew(markdown);
            }
            else
            {
                _pendingSample = markdown;
                _openTargetPath = "";
                _openGuardVisible.Value = true;
            }
        }
        catch (Exception error)
        {
            CodeWF.Toolkit.Logging.Logger.Warn($"[ImportHtml] {error}", error);
            Vm.SetStatus(T(VexL.ErrorMessageActionFailed));
        }
    }

    private async Task ImportConvertedAsync(string title, string filterName, string pattern, Func<Stream, string> convert)
    {
        if (Root?.StorageProvider is not { } storage) return;
        try
        {
            var file = await storage.OpenFileAsync(new FilePickerOptions
            {
                Title = title,
                FileTypes = { new FilePickerFileType(filterName) { Patterns = { pattern } } }
            });
            if (file is null) return;
            await using var stream = await file.OpenReadAsync();
            var markdown = convert(stream);
            if (string.IsNullOrWhiteSpace(markdown))
            {
                Vm.SetStatus(T(VexL.ImportEmptyResult));
                return;
            }
            if (!Vm.IsDirty)
            {
                Vm.Store.LoadNew(markdown);
                Vm.SetStatus(T(VexL.ImportDone));
            }
            else
            {
                _pendingSample = markdown;
                _openTargetPath = "";
                _openGuardVisible.Value = true;
            }
        }
        catch (Exception error)
        {
            CodeWF.Toolkit.Logging.Logger.Warn($"[ImportConverted] {error}", error);
            Vm.SetStatus(T(VexL.ErrorMessageActionFailed));
        }
    }

    private async Task ReopenWithEncodingAsync(Encoding encoding)
    {
        if (Vm.FilePath is not { Length: > 0 } path)
        {
            Vm.SetStatus(T(VexL.ErrorMessageCannotOpenLocationFormat));
            return;
        }
        try
        {
            Vm.Store.UseEncoding(encoding);
            await Vm.Store.OpenAsync(path, reload: true);
        }
        catch (Exception error)
        {
            CodeWF.Toolkit.Logging.Logger.Warn($"[ReopenEncoding] {error}", error);
            Vm.SetStatus(T(VexL.ErrorMessageActionFailed));
        }
    }

    private void RemoveCurrentRoot()
    {
        var path = Vm.FilePath ?? string.Empty;
        string? root = null;
        foreach (var candidate in Vm.MountedRoots)
        {
            var candidatePath = candidate.Path;
            if (path.StartsWith(candidatePath, OperatingSystem.IsWindows() ? StringComparison.OrdinalIgnoreCase : StringComparison.Ordinal)
                && (root is null || candidatePath.Length > root.Length))
            {
                root = candidatePath;
            }
        }
        if (root is not { Length: > 0 })
        {
            Vm.SetStatus(T(VexL.ErrorMessageCannotOpenLocationFormat));
            return;
        }
        RequestRemoveRoot(root);
    }

    private void ToggleFullScreen()
    {
        if (HostWindow is not { } window) return;
        var fullScreen = window.WindowState != WindowState.FullScreen;
        window.WindowState = fullScreen ? WindowState.FullScreen : WindowState.Normal;
        _fullScreen.Value = fullScreen;
        Invalidate();
    }

    private void DismissToast()
    {
        _toastEpoch++;
        _toastTimer?.Dispose();
        _toastTimer = null;
        if (_toast.Peek().Length > 0)
        {
            _toast.Value = string.Empty;
            Invalidate();
        }
    }

    private void DismissExternalNotice()
    {
        _noticeExternal.Value = false;
    }

    private void DismissDraftNotice()
    {
        _noticeDrafts.Value = Array.Empty<DraftEntry>();
    }

    private void OpenDraftFile(DraftEntry entry)
    {
        if (entry.FilePath is not { } draftPath || !File.Exists(draftPath)) return;
        _noticeDrafts.Value = Array.Empty<DraftEntry>();
        _ = Vm.OpenPathAsync(draftPath);
    }

    private void RegisterExport(string extension, string label) =>
        Vm.RegisterCommand("file.export-" + extension, label, () => _ = ExportAsync(extension, label));

    private void RegisterExportDefault() =>
        Vm.RegisterCommand("file.export-default", VexL.Export, () => _ = ExportDefaultAsync());

    private async Task ExportDefaultAsync()
    {
        var extension = Vm.DefaultExportFormat;
        var directory = Vm.DefaultExportDirectory;
        var name = Path.ChangeExtension(Vm.FileName ?? T(VexL.WorkbenchUntitledTitle), extension);
        if (directory.Length > 0 && Directory.Exists(directory))
        {
            var target = Path.Combine(directory, name);
            try
            {
                await Vm.ExportAsync(extension, target);
                FinishExport(target);
                return;
            }
            catch (Exception error)
            {
                ShowExportError(name, error);
                Vm.SetStatus(Vm.T(VexL.ErrorMessageCannotExportFormat, name));
                return;
            }
        }
        await ExportAsync(extension, VexL.Export);
    }

    private void FinishExport(string target)
    {
        if (Vm.ExportOpenAfter)
        {
            try
            {
                System.Diagnostics.Process.Start(new System.Diagnostics.ProcessStartInfo(target) { UseShellExecute = true });
            }
            catch (Exception error)
            {
                CodeWF.Toolkit.Logging.Logger.Warn($"[Export.Open] {error}", error);
            }
        }
    }

    private async Task ExportAsync(string extension, string label)
    {
        if (Root?.StorageProvider is not { } storage) return;
        var name = Path.ChangeExtension(Vm.FileName ?? T(VexL.WorkbenchUntitledTitle), extension);
        try
        {
            var file = await storage.SaveFileAsync(new FilePickerOptions
            {
                Title = T(label),
                SuggestedFileName = name,
                DefaultExtension = extension,
                FileTypes = { new FilePickerFileType(T(label)) { Patterns = { "*." + extension } } }
            });
            if (file is null) return;
            name = Path.GetFileName(file.Path);
            await Vm.ExportAsync(extension, file.Path);
            FinishExport(file.Path);
        }
        catch (Exception error)
        {
            ShowExportError(name, error);
            Vm.SetStatus(Vm.T(VexL.ErrorMessageCannotExportFormat, name));
        }
    }

    private void ShowExportError(string target, Exception error)
    {
        CodeWF.Toolkit.Logging.Logger.Warn($"[Export] {error}", error);
        var apply = new Action(() =>
        {
            _exportError.Value = error.ToString();
            _exportErrorTarget.Value = target;
            _exportDetailExpanded.Value = false;
        });
        if (Root?.Host?.Dispatcher is { } dispatcher) dispatcher.Post(apply);
        else apply();
    }

    private void CloseExportError() => _exportError.Value = null;

    private void ToggleExportDetail() => _exportDetailExpanded.Value = !_exportDetailExpanded.Peek();

    private async Task CopyExportErrorAsync()
    {
        if (_exportError.Value is not { } detail) return;
        var clipboard = Root?.Host?.Window.Clipboard;
        if (clipboard is null) return;
        try
        {
            if (await clipboard.SetTextAsync(detail)) Vm.SetStatus(T(VexL.WorkbenchCopied));
        }
        catch (Exception error)
        {
            CodeWF.Toolkit.Logging.Logger.Warn($"[Clipboard] {error}", error);
        }
    }

    private async Task CopyDocumentAsync(string? platform)
    {
        var clipboard = Root?.Host?.Window.Clipboard;
        try
        {
            if (clipboard is not null && (platform is null
                ? await clipboard.SetTextAsync(Vm.Markdown)
                : await clipboard.SetHtmlAsync(BuildPlatformHtml(platform))))
            {
                if (platform == VexL.CopyPlatformWechat)
                {
                    SetWechatAuditStatus();
                }
                else
                {
                    Vm.SetStatus(platform is null ? T(VexL.WorkbenchCopied) : Vm.T(VexL.StatusCopiedHtmlToPlatformFormat, T(platform)));
                }
                return;
            }
        }
        catch (Exception error)
        {
            CodeWF.Toolkit.Logging.Logger.Warn($"[Clipboard] {error}", error);
        }
        Vm.SetStatus(T(VexL.StatusShareUnavailable));
    }

    private void SetWechatAuditStatus()
    {
        var report = Vex.Core.Export.WechatPublishAudit.Analyze(Vm.Markdown);
        Vm.SetStatus(report.HasWarnings
            ? Vm.T(VexL.WechatAuditSummaryFormat, report.ExternalLinks, report.RemoteImages, report.MermaidBlocks, report.MathBlocks, report.HtmlBlocks, report.WordCount)
            : T(VexL.WechatAuditClean));
    }

    private string BuildPlatformHtml(string platform)
    {
        var profile = Vex.Core.Export.SocialCopyProfiles.Resolve(platform);
        var metrics = Vm.TypographyMetrics(Vm.TypographyKey);
        var accent = Vm.TypographyAccentColor(Vm.ThemeService.IsDark);
        return Vex.Core.Export.PlatformCopyService.BuildHtml(Vm.Markdown, profile, metrics.Size, metrics.Leading, accent);
    }

    private void OpenHelpUrl(string url)
    {
        try
        {
            System.Diagnostics.Process.Start(new System.Diagnostics.ProcessStartInfo(url) { UseShellExecute = true });
        }
        catch (Exception error)
        {
            CodeWF.Toolkit.Logging.Logger.Warn($"[HelpLink] {error}", error);
            Vm.SetStatus(T(VexL.ErrorMessageActionFailed));
        }
    }

    private void OnVmPropertyChanged(object? sender, PropertyChangedEventArgs e)
    {
        if (e.PropertyName is nameof(WorkbenchViewModel.Writing) or nameof(WorkbenchViewModel.FindBarVisible)) Invalidate();
        if (e.PropertyName == nameof(WorkbenchViewModel.StatusText))
        {
            ShowToast(Vm.StatusText);
        }
        if (Vm.FindBarVisible && e.PropertyName is nameof(WorkbenchViewModel.IsGitVisible) or nameof(WorkbenchViewModel.IsPresenting)
            or nameof(WorkbenchViewModel.Layout) or nameof(WorkbenchViewModel.FilePath)) Vm.CloseFind();
        if (e.PropertyName == nameof(WorkbenchViewModel.TitleText)
            && HostWindow is { } window)
        {
            window.Title = Vm.TitleText;
        }
        if (e.PropertyName == nameof(WorkbenchViewModel.RootsVersion) && !string.IsNullOrWhiteSpace(_searchQuery.Peek()))
        {
            _ = Vm.SearchWorkspaceAsync(_searchQuery.Peek(), _searchBody.Peek());
        }
        if (e.PropertyName == nameof(WorkbenchViewModel.Layout))
        {
            var previousLayout = _layout.Peek();
            _layout.Value = Vm.Layout;
            if (previousLayout == "read" && _layout.Value != "read" && _readSavedFiles is { } savedFiles)
            {
                _readSavedFiles = null;
                _fileListVisible.Value = savedFiles;
            }
            if (_layout.Value == "three" && FilesVisible && !_gitVisible.Peek()
                && (HostWindow?.ClientSize.Width ?? float.MaxValue) < 1250)
            {
                ToggleFileList();
                ShowToast(T(VexL.ToastFileNavCollapsed));
            }
            if (_layout.Value == "read" && previousLayout != "read" && _singleViewFiles.Peek())
            {
                _readSavedFiles = _fileListVisible.Peek();
                _singleViewFiles.Value = false;
                if (!_gitVisible.Peek() && !Vm.IsFocusMode) ShowToast(T(VexL.ToastFileNavCollapsed));
            }
        }
        if (e.PropertyName == nameof(WorkbenchViewModel.IsGitVisible))
        {
            _gitVisible.Value = Vm.IsGitVisible;
        }
        if (e.PropertyName == nameof(WorkbenchViewModel.FilePath))
        {
            _noticeDrafts.Value = Vm.OtherDrafts;
        }
        if (e.PropertyName is nameof(WorkbenchViewModel.FocusVersion) or nameof(WorkbenchViewModel.LanguageVersion) or nameof(WorkbenchViewModel.FilePath)
            or nameof(WorkbenchViewModel.IsGuiding) or nameof(WorkbenchViewModel.IsPresenting))
        {
            Invalidate();
        }
        if (e.PropertyName is nameof(WorkbenchViewModel.GuideStep) or nameof(WorkbenchViewModel.GuideMode) or nameof(WorkbenchViewModel.IsGuiding))
        {
            Invalidate();
            if (Vm.IsGuiding is false) RestoreGuideSession();
            else if (Vm.GuideMode is "live") RunGuideStepDemo();
            else
            {
                _guideGateTimer?.Dispose();
                _guideGateTimer = null;
            }
            Root?.RequestAfterLayout(RecomputeSpotlight);
        }
    }
}
