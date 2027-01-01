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
using Vex.Core.Mermaid;
using Vex.Core.Paste;
using Vex.Modules.Appearance.Services;
using Vex.Modules.Help.Services;
using Vex.Modules.Workspace.Services;
using Vex.Modules.Workspace.ViewModels;
using Vex.Services;

namespace Vex.Modules.Workspace.Views.Workbench;

public sealed partial class WorkbenchView
{
    public WorkbenchViewModel Vm { get; set; } = null!;


    private readonly State<bool> _paletteVisible = new(false);
    private readonly State<bool> _settingsVisible = new(false);
    private readonly State<bool> _fileListVisible = new(true);
    private readonly State<bool> _outlineVisible = new(false);
    private readonly State<bool> _outlineOverlay = new(false);
    private readonly State<bool> _singleViewFiles = new(false);

    private bool FilesVisible => !Vm.IsFocusMode && !_gitVisible.Value
        && (_fileListVisible.Value);

    private bool OutlineVisible => !Vm.IsFocusMode && !_gitVisible.Value && _outlineVisible.Value;

    private void ToggleOutline() => _outlineVisible.Value = !_outlineVisible.Peek();
    private readonly State<bool> _aboutVisible = new(false);
    private readonly State<bool> _updateOverlayVisible = new(false);
    private readonly State<bool> _updateCloseGuardVisible = new(false);
    private readonly State<bool> _pptxModeVisible = new(false);
    private readonly State<bool> _languageManagerVisible = new(false);
    private readonly State<bool> _renameVisible = new(false);
    private readonly State<bool> _gotoVisible = new(false);
    private readonly State<string> _gotoValue = new(string.Empty);
    private readonly State<string> _renameValue = new(string.Empty);
    private readonly State<string> _renameError = new(string.Empty);
    private readonly State<bool> _deleteVisible = new(false);
    private readonly State<string?> _exportError = new((string?)null);
    private readonly State<string> _exportErrorTarget = new(string.Empty);
    private readonly State<string> _exportErrorFormatWord = new(string.Empty);
    private Func<Task>? _exportRetry;
    private readonly State<bool> _exportDetailExpanded = new(false);
    private readonly State<float> _sidebarWidth = new(226f);
    private readonly State<bool> _conflictVisible = new(false);
    private readonly State<bool> _openGuardVisible = new(false);
    private readonly State<Vex.Core.Import.ImportPreview?> _importPreview = new(null);
    private readonly State<bool> _draftPreviewVisible = new(false);
    private ObservableStateAdapter<long>? _draftDetectionAdapter;
    private State<long>? _draftDetection;
    private ObservableStateAdapter<bool>? _saveFailureAdapter;
    private State<bool>? _saveFailureVisible;
    private sealed record SpotRect(float X, float Y, float Width, float Height);

    private readonly State<string> _guideKind = new("area");
    private readonly State<string?> _guideHint = new((string?)null);
    private string? _guideControl;
    private bool _guideActivated;
    private bool _blockedGuideClick;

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

    private readonly State<string> _toast = new(string.Empty);
    private readonly State<bool> _dropHover = new(false);
    private IDisposable? _dropLeaveGate;
    private static readonly HashSet<string> MarkdownDropExtensions = new(StringComparer.OrdinalIgnoreCase) { ".md", ".markdown" };
    private readonly State<bool> _fullScreen = new(false);
    private Func<bool, Task>? _pendingTransition;
    private System.Threading.Timer? _toastTimer;
    private int _toastEpoch;
    private bool _sidebarResizing;
    private float _sidebarDragStartX;
    private float _sidebarDragStartWidth;
    private long _sidebarPointerId;
    private Element? _sidebarColumn;
    private string _renameTargetPath = string.Empty;
    private string _deleteTargetPath = string.Empty;
    private string _guardMessage = string.Empty;
    private bool _closeApproved;
    private bool _switching;

    private readonly State<bool> _templatesVisible = new(false);
    private TemplateCenterViewModel? _templates;
    public DocumentTemplates? Templates { get; set; }

    private void OpenTemplates(bool save)
    {
        var templates = EnsureTemplates();
        templates.Open(save);
        _paletteVisible.Value = false;
        _templatesVisible.Value = true;
    }

    private TemplateCenterViewModel EnsureTemplates() => _templates ??= new TemplateCenterViewModel(Vm, Templates ?? new DocumentTemplates(
        Path.Combine(AppContext.BaseDirectory, "Templates"),
        Path.Combine(Vex.Core.Services.VexData.Root, "Templates")));

    private void SaveTemplateForFile(string path)
    {
        var templates = EnsureTemplates();
        templates.OpenSaveForFile(path);
        _paletteVisible.Value = false;
        _templatesVisible.Value = true;
    }

    private void RefreshPreview()
    {
        if (Vm.IsDirty)
        {
            Vm.SetStatus(T(Lang.WorkbenchView.StatusUnsavedChangesNeedDecision));
            return;
        }
        _ = Vm.ReloadFromDiskAsync();
    }

    private void RefreshRemoteDocumentImages()
    {
        Vm.RequestRemoteImagesRefresh();
        Vm.SetStatus(T(Lang.StatusBarView.StatusPreviewRefreshed));
    }

    private void CloseTemplates() => _templatesVisible.Value = false;

    private void CreateFromTemplate(DocumentTemplate item)
    {
        CloseTemplates();
        _ = GuardAsync(() => _templates!.Create(item), item.Name);
    }

    private readonly Ref<Element> _previewTools = new();

    private void ResizePreviewTools(double ratio) => _previewTools.Current?.SetStyleOverride("flex-basis",
        (100 * (1 - ratio)).ToString("0.####", System.Globalization.CultureInfo.InvariantCulture) + "%");
    private Vex.Modules.Mcp.Services.McpHostService? _mcpHost;
    private readonly Vex.Modules.Mcp.Services.McpAuditService _mcpAudit =
        new(Path.Combine(Vex.Core.Services.VexData.Root, "mcp-audit.jsonl"));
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
    private readonly State<bool> _aiVisible = new(false);
    private Window? _aiWindow;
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
        AssignGestures();
        Vm.Shortcuts.Changed += AssignGestures;
        if (Root is not null)
        {
            Root.Input.PreviewKeyDown += OnPresentationKey;
            Root.Input.PreviewPointerDown += GuidePointerDown;
            Root.Input.PreviewPointerUp += GuidePointerUp;
            Vm.EditActions.FocusResolver = () => Root.FocusManager.FocusedElement;
            Root.LayoutCompleted += OnLayoutCompleted;
        }
        Vm.EditActions.Register(new InputEditTarget(() => Root?.FocusManager.FocusedElement as InputElement, () => Root?.Input.Clipboard));
        Vm.EditActions.Register(new SourceEditorEditTarget(Vm, () => Root?.Input.Clipboard));
        Vm.EditActions.Register(new ReaderSelectionEditTarget(Vm, () => PreviewPane.ReaderSelectionCopyQuery?.Invoke(), () => Root?.Input.Clipboard));
        RegisterShellCommands();
        var savedSettings = Vex.Core.Services.AppSettingsStore.Shared.Current;
        if (savedSettings.SidebarWidth is { } width)
        {
            _sidebarWidth.Value = (float)Math.Clamp(width, 200, 560);
        }
        if (savedSettings.IsSidebarVisible is false)
        {
            _fileListVisible.Value = false;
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
        Vm.ChangeSidebar = ChangeSidebar;
        Vm.ShowAbout = () => _aboutVisible.Value = true;
        Vm.ShowQuickNote = ToggleQuickNote;
        Vm.ShowMcpSettings = () =>
        {
            if (Vm.SelectMcpSettings is { } select) select();
            else Vm.McpSettingsRequested = true;
            OpenSettingsWindow();
        };
        Vm.WriteClipboardHtml = async html => Root?.Host?.Window.Clipboard is { } clipboard && await clipboard.SetHtmlAsync(html);
        Vm.FolderRequested += OnFolderRequested;
        Vm.DocumentRequested += OnDocumentRequested;
        Vm.LinkConfirmationRequested += ConfirmLink;
        Vm.Update.Changed += OnUpdateControllerChanged;
        if (WindowManager is { SupportsMultipleWindows: true } manager)
        {
            Vm.Detachment.HostFactory = request => OpenDetachedViewWindow(manager, request);
        }
        Vm.PropertyChanged += OnVmPropertyChanged;
        CodeWF.Toolkit.EventBus.EventBus.Default.Subscribe(this);
        Vm.StartWatching();
        if (HostWindow is { } window)
        {
            window.Title = Vm.TitleText;
            window.Closing += ConfirmWindowClose;
            if (OperatingSystem.IsMacOS() && !TitleBar.WindowsChromeOverride && Root?.Host?.Platform.MenuBar is { IsSupported: true } menuBar)
            {
                menuBar.Menu = ViewModels.MenuCatalog.Build(Vm, OpenRecent);
            }
        }
    }

    protected override void OnUnmount()
    {
        if (HostWindow is { } window) window.Closing -= ConfirmWindowClose;
        if (Root is not null)
        {
            Root.Input.PreviewKeyDown -= OnPresentationKey;
            Root.Input.PreviewPointerDown -= GuidePointerDown;
            Root.Input.PreviewPointerUp -= GuidePointerUp;
            Root.LayoutCompleted -= OnLayoutCompleted;
        }
        Vm.EditActions.FocusResolver = null;
        if (_themeService is { } theme)
        {
            theme.ThemeChanged -= OnThemeChanged;
            if (_appearance is not null) _appearance.PrefersDarkChanged -= theme.SetSystemDark;
        }
        Vm.ChangeSidebar = null;
        Vm.ShowAbout = null;
        Vm.ShowMcpSettings = null;
        Vm.WriteClipboardHtml = null;
        _mcpHost?.Dispose();
        _mcpHost = null;
        SettlePendingMcpConfirmation();
        Vm.FolderRequested -= OnFolderRequested;
        Vm.DocumentRequested -= OnDocumentRequested;
        Vm.LinkConfirmationRequested -= ConfirmLink;
        Vm.Update.Changed -= OnUpdateControllerChanged;
        Vm.Shortcuts.Changed -= AssignGestures;
        Vm.Detachment.HostFactory = null;
        Vm.Detachment.ReturnAll();
        Vm.PropertyChanged -= OnVmPropertyChanged;
        _guideActRun++;
        _guideActTimer?.Dispose();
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
        _conflictVisible.Value = false;
        _noticeExternal.Value = false;
    }

    private void ToggleDraftPreview()
    {
        _draftPreviewVisible.Value = !_draftPreviewVisible.Value;
    }

    private void LoadDetectedDraft()
    {
        Vm.RestoreDetectedDraft();
    }

    [CodeWF.Toolkit.EventBus.EventHandler]
    private void Handle(WorkspaceFilesChangedCommand command)
    {
        Root?.Host?.Dispatcher?.Post(() =>
        {
            if (Root is null) return;
            Vm.Handle(command);
            if (!_switching && !Vm.Store.Saving && WorkspaceRootsService.ContainsFile(command.RootPath, Vm.FilePath) && Vm.HasExternalChanges)
            {
                if (Vm.Store.IsDirty) ShowExternalConflict();
                else _ = Vm.ReloadFromDiskAsync();
            }
            Vm.RefreshGitStatus();
        });
    }

    private void CancelConflict()
    {
        _conflictVisible.Value = false;
        _noticeExternal.Value = true;
        Vm.SetStatus(T(Lang.WorkbenchViewModel.WorkbenchExternalChanged));
    }

    private T OnWorkbench<T>(Func<T> action) where T : Task =>
        Root?.Host?.Dispatcher is { } dispatcher
            ? new WorkbenchDispatcher(callback => dispatcher.Post(callback)).Run(action)
            : action();

    private void LoadExternalAsync() => _ = OnWorkbench(LoadReviewedDocumentAsync);

    private async Task LoadReviewedDocumentAsync()
    {
        if (_reviewDocument != Vm.Store.DocumentId || _reviewPath != Vm.FilePath || _reviewCurrent != Vm.Markdown)
        {
            ShowExternalConflict();
            return;
        }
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
            Vm.SetStatus(T(Lang.WorkbenchView.ErrorMessageCannotOpenFile));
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
                SyncAiWindowPalette();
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
        if (_searchBody.Peek()) _ = Vm.SearchWorkspaceAsync(value, true);
    }

    private void ToggleSearchScope()
    {
        _searchBody.Value = !_searchBody.Peek();
        if (_searchBody.Peek() && _searchQuery.Peek().Length > 0) _ = Vm.SearchWorkspaceAsync(_searchQuery.Peek(), true);
    }

    private readonly State<string> _fileListMode = new("tree");

    private void ToggleFileListMode()
    {
        var mode = _fileListMode.Peek() == "list" ? "tree" : "list";
        _fileListMode.Value = mode;
        Vm.SetFileListMode(mode);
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
            Vm.NavigateToLine(hit.Line);
            if (Vm.Markdown.AsSpan(offset).StartsWith(hit.Match, StringComparison.OrdinalIgnoreCase))
                Vm.SelectEditorRange(offset, hit.Length);
        });
    }

    private void OnFolderRequested(string path)
    {
        if (!Vm.WouldCloseDocument(path))
        {
            Vm.ReplaceWorkspace(path);
            EnsureSidebarVisible();
            return;
        }
        _ = GuardAsync(discard =>
        {
            Vm.ReplaceWorkspace(path, discard);
            EnsureSidebarVisible();
            return Task.CompletedTask;
        }, path);
    }

    private void EnsureSidebarVisible()
    {
        var visibility = _fileListVisible;
        if (!visibility.Peek()) visibility.Value = true;
    }

    private void OpenFindSeeded(bool replace)
    {
        var selection = Vm.EditorSelection().Text is { Length: > 0 } editorSeed
            ? editorSeed
            : Views.Workbench.PreviewPane.ReaderSelectionCopyQuery?.Invoke();
        Vm.OpenFind(replace, FindSeedFrom(selection));
    }

    private static string? FindSeedFrom(string? text)
    {
        if (string.IsNullOrWhiteSpace(text)) return null;
        var line = text.Split('\n')[0].Trim();
        if (line.Length == 0) return null;
        return line.Length > 120 ? line[..120] : line;
    }

    private readonly State<string> _pendingLink = new(string.Empty);
    private string _linkLabel = string.Empty;

    private void ConfirmLink(string label, string target)
    {
        if (_pendingLink.Peek().Length > 0) return;
        _linkLabel = label;
        _pendingLink.Value = target;
    }

    private void CancelLink() => _pendingLink.Value = string.Empty;

    private void FollowLink()
    {
        var url = _pendingLink.Peek();
        CancelLink();
        if (url.Length > 0) Vm.OpenMarkdownLink(url);
    }

    private void OnDocumentRequested(string? path)
    {
        if (path is null) NewDocument();
        else _ = OpenDocumentGuardedAsync(path);
    }

    private Task OpenDocumentGuardedAsync(string path, SearchHit? hit = null)
    {
        if (Vm.Store.IsCurrent(path))
        {
            NavigateToHit(hit);
            return Task.CompletedTask;
        }
        return GuardAsync(async discard =>
        {
            await Vm.OpenPathAsync(path, discard);
            NavigateToHit(hit);
        }, path);
    }

    private bool ConfirmWindowClose()
    {
        if (_closeApproved) return true;
        if (_switching || _openGuardVisible.Peek()) return false;
        if (Vm.Update.IsDownloading)
        {
            _updateCloseGuardVisible.Value = true;
            return false;
        }
        if (Vm.IsGuiding) Vm.ExitGuide();
        if (!Vm.IsDirty) return true;
        _ = GuardAsync(CloseApproved, message: T(Lang.WorkbenchView.DialogExitHint));
        return false;
    }

    private void CancelUpdateCloseGuard() => _updateCloseGuardVisible.Value = false;

    private void ExitDuringDownload()
    {
        _updateCloseGuardVisible.Value = false;
        Vm.Update.CancelDownload();
        CloseApproved();
    }

    private void CloseApproved()
    {
        _closeApproved = true;
        try { HostWindow?.Close(); }
        finally { _closeApproved = false; }
    }

    private void NewDocument() => _ = GuardAsync(Vm.NewDocument);

    private void OpenRecent(string path)
    {
        if (!Vm.TryOpenRecentFolder(path)) _ = OpenDocumentGuardedAsync(path);
    }

    private void CancelGuardOpen()
    {
        _pendingTransition = null;
        _guardMessage = string.Empty;
        _openGuardVisible.Value = false;
    }

    private async Task RequestImportAsync(string path)
    {
        var preview = await Vm.AnalyzeImportAsync(path);
        if (preview is not null)
        {
            _importPreview.Value = preview;
        }
    }

    private void ImportFromTree(string path) => _ = RequestImportAsync(path);

    private void CancelImport()
    {
        _importPreview.Value = null;
    }

    private void CloseHistory()
    {
        Vm.CloseDocumentHistory();
    }

    private void ConfirmImport()
    {
        var preview = _importPreview.Value;
        _importPreview.Value = null;
        if (preview is null) return;
        _ = OnWorkbench(async () =>
        {
            var markdownPath = await Vm.ImportToWorkspaceAsync(preview);
            if (markdownPath is not null)
            {
                await Vm.OpenPathAsync(markdownPath);
            }
        });
    }

    private void RequestRemoveRoot(string path)
    {
        if (!Vm.HasUnsavedDocumentsUnder(path))
        {
            Vm.RemoveRoot(path);
            return;
        }
        _ = GuardAsync(discard =>
        {
            Vm.RemoveRoot(path, discard);
            return Task.CompletedTask;
        }, message: Vm.T(Lang.WorkbenchView.RemoveRootUnsavedConfirmFormat, Path.GetFileName(path)));
    }

    private Task GuardAsync(Action action, string? target = null, string? message = null) =>
        GuardAsync(_ =>
        {
            action();
            return Task.CompletedTask;
        }, target, message);

    private Task GuardAsync(Func<bool, Task> transition, string? target = null, string? message = null)
    {
        if (_switching || _pendingTransition is not null || Vm.IsGuiding) return Task.CompletedTask;
        if (!Vm.IsDirty) return FinishOpenAsync(transition, false);
        _pendingTransition = transition;
        _guardMessage = message ?? (target is null ? T(Lang.WorkbenchView.DialogSwitchHint)
            : Vm.T(Lang.WorkbenchView.OpenGuardMessageFormat, Path.GetFileName(target)));
        _openGuardVisible.Value = true;
        return Task.CompletedTask;
    }

    private void DiscardAndOpenAsync() => _ = FinishOpenAsync(_pendingTransition, false);
    private void SaveAndOpenAsync() => _ = FinishOpenAsync(_pendingTransition, true);

    private Task FinishOpenAsync(Func<bool, Task>? transition, bool save) =>
        OnWorkbench(() => RunTransitionAsync(transition, save));

    private async Task RunTransitionAsync(Func<bool, Task>? transition, bool save)
    {
        if (_switching || transition is null) return;
        _switching = true;
        try
        {
            if (save && (!await SaveCurrentAsync(false) || transition != _pendingTransition)) return;
            var discard = !save && Vm.IsDirty;
            await transition(discard);
            CancelGuardOpen();
        }
        catch (Exception error)
        {
            CodeWF.Toolkit.Logging.Logger.Warn($"[Document.Switch] {error}", error);
            Vm.SetStatus(T(Lang.WorkbenchView.ErrorMessageActionFailed));
        }
        finally
        {
            _switching = false;
        }
    }

    private Task InstallUpdateAsync(Func<Task<bool>> install) => GuardAsync(async _ =>
    {
        var id = Vm.Store.DocumentId;
        var markdown = Vm.Markdown;
        if (!await install()) return;
        if (id == Vm.Store.DocumentId && markdown == Vm.Markdown) CloseApproved();
    }, message: T(Lang.WorkbenchView.DialogExitHint));

    private void RegisterShellCommands()
    {
        Vm.RegisterCommand("ai.assistant", Lang.AiWindow.Title, OpenAiAssistant);
        Vm.RegisterCommand("file.new", Lang.FileTreeView.WorkbenchNew, NewDocument);
        Vm.RegisterCommand("file.close", Lang.TitleBar.MenuCloseDocument, NewDocument);
        Vm.RegisterCommand("file.open", Lang.FileTreeView.OpenFile, OpenFile);
        Vm.RegisterCommand("file.quick-open", Lang.CommandPalette.QuickOpen, QuickOpen);
        Vm.RegisterCommand("view.lines", Lang.TitleBar.ShowLineNumbers, () => Vm.ConfigureWriting(Vm.Writing with { LineNumbers = !Vm.Writing.LineNumbers }));
        Vm.RegisterCommand("view.watermark", Lang.TitleBar.MenuWatermark, () => Vm.ConfigureWriting(Vm.Writing with { ShowWatermark = !Vm.Writing.ShowWatermark }));
        Vm.RegisterCommand("view.commands", Lang.CommandPalette.CommandPaletteSearch, TogglePalette);
        Vm.RegisterCommand("insert.heading-1", Lang.EditorPane.Heading1, () => ApplyHeadingAtSelection(1));
        Vm.RegisterCommand("insert.heading-2", Lang.EditorPane.Heading2, () => ApplyHeadingAtSelection(2));
        Vm.RegisterCommand("insert.heading-3", Lang.FormatToolbar.Heading3, () => ApplyHeadingAtSelection(3));
        Vm.RegisterCommand("insert.heading-4", Lang.FormatToolbar.Heading4, () => ApplyHeadingAtSelection(4));
        Vm.RegisterCommand("insert.heading-5", Lang.FormatToolbar.Heading5, () => ApplyHeadingAtSelection(5));
        Vm.RegisterCommand("insert.heading-6", Lang.FormatToolbar.Heading6, () => ApplyHeadingAtSelection(6));
        Vm.RegisterCommand("insert.paragraph", Lang.InstantPane.Paragraph, () => ApplyHeadingAtSelection(0));
        Vm.RegisterCommand("edit.clear-format", Lang.Shared.ClearFormatting, ClearFormattingAtSelection);
        Vm.RegisterCommand("view.layout-instant", Lang.CommandPalette.LayoutInstant, () => Vm.SetLayout("instant"));
        Vm.RegisterCommand("view.layout-read", Lang.CommandPalette.LayoutRead, () => Vm.SetLayout("read"));
        Vm.RegisterCommand("view.layout-map", Lang.CommandPalette.LayoutMap, () => Vm.SetLayout("map"));
        Vm.RegisterCommand("view.mode-source", Lang.CommandPalette.ModeSource, () => Vm.SetLayout("source"));
        Vm.RegisterCommand("view.mode-instant", Lang.CommandPalette.ModeInstant, () => Vm.SetLayout("instant"));
        Vm.RegisterCommand("mcp.settings", Lang.CommandPalette.McpSettings, OpenMcpSettings);
        Vm.RegisterCommand("mcp.audit", Lang.CommandPalette.McpAudit, OpenMcpSettings);
        Vm.RegisterCommand("file.clear-recent", Lang.TitleBar.ClearRecent, Vm.ClearRecent);
        Vm.RegisterCommand("file.templates", Lang.TitleBar.TemplateFromNewMenu, () => OpenTemplates(false));
        Vm.RegisterCommand("file.save-template", Lang.FileTreeView.TemplateSaveAsMenu, () => OpenTemplates(true));
        Vm.RegisterCommand("file.history", Lang.WorkbenchView.MenuDocumentHistory, () => Vm.OpenDocumentHistory());
        Vm.RegisterCommand("file.open-folder", Lang.FileTreeView.OpenFolder, () => _ = OpenFolderAsync());
        Vm.RegisterCommand("file.add-folder", Lang.TitleBar.AddFolderToWorkspace, () => _ = OpenFolderAsync());
        Vm.RegisterCommand("file.save", Lang.TitleBar.WorkbenchSave, SaveDocument);
        Vm.RegisterCommand("file.save-as", Lang.WorkbenchView.WorkbenchSaveAs, SaveAs);
        Vm.RegisterCommand("file.print", Lang.WorkbenchViewModel.Print, () => _ = Vm.PrintDocumentAsync());
        Vm.RegisterCommand("file.rename", Lang.FileTreeView.Rename, OpenRenameDialog);
        Vm.RegisterCommand("file.delete", Lang.FileTreeView.MenuDeleteDocument, OpenDeleteDialog);
        RegisterExport("html", Lang.SettingsPane.WorkbenchExportHtml);
        RegisterExport("md", Lang.SettingsPane.WorkbenchExportMd);
        RegisterExport("pdf", Lang.TitleBar.ExportPdf);
        RegisterExport("png", Lang.TitleBar.MenuExportPng);
        RegisterExport("docx", Lang.TitleBar.MenuExportWord);
        RegisterExport("epub", Lang.TitleBar.MenuExportEpub);
        Vm.RegisterCommand("view.quick-note", Lang.WorkbenchView.QuickNoteTitle, ToggleQuickNote);
        Vm.RegisterCommand("file.export-pptx", Lang.TitleBar.MenuExportPptx, () => _pptxModeVisible.Value = true);
        RegisterExportDefault();
        Vm.RegisterCommand("file.copy-md", Lang.DocumentGrid.TableCopyMarkdown, () => _ = CopyDocumentAsync(null));
        Vm.RegisterCommand("file.copy-plain", Lang.WorkbenchView.CopyPlainText, () => _ = CopyPlainTextAsync());
        Vm.RegisterCommand("file.copy-wechat", Lang.TitleBar.CopyToWechat, () => _ = CopyDocumentAsync(SocialCopyTarget.Wechat));
        Vm.RegisterCommand("file.copy-zhihu", Lang.TitleBar.CopyToZhihu, () => _ = CopyDocumentAsync(SocialCopyTarget.Zhihu));
        Vm.RegisterCommand("file.copy-juejin", Lang.TitleBar.CopyToJuejin, () => _ = CopyDocumentAsync(SocialCopyTarget.Juejin));
        Vm.RegisterCommand("view.find", Lang.TitleBar.WorkbenchFind, () => OpenFindSeeded(false));
        Vm.RegisterCommand("view.replace", Lang.FindBar.FindBarReplace, () => OpenFindSeeded(true));
        Vm.RegisterCommand("view.present", Lang.WorkbenchView.PresentationStart, StartPresentation);
        Vm.RegisterCommand("view.goto-line", Lang.WorkbenchView.GotoLine, OpenGotoLine);
        Vm.RegisterCommand("view.focus", Lang.TitleBar.WBFocusMode, ToggleFocus);
        Vm.RegisterCommand("view.typewriter", Lang.TitleBar.WBTypewriterMode, ToggleTypewriter);
        Vm.RegisterCommand("view.git", Lang.GitPane.GitNavRepository, ToggleGit);
        Vm.RegisterCommand("tools.settings", Lang.WorkbenchViewModel.SettingsTitle, ToggleSettings);
        Vm.RegisterCommand("help.about", Lang.TitleBar.AboutTitle, ToggleAbout);
        Vm.RegisterCommand("help.check-update", Lang.UpdateWindowView.UpdateCheck, ShowUpdateOverlay);
        Vm.RegisterCommand("help.website", Lang.AboutPane.Website, () => OpenHelpUrl("https://codewf.com"));
        Vm.RegisterCommand("help.feedback", Lang.TitleBar.Feedback, () => OpenHelpUrl("https://github.com/dotnet9/Vex/issues"));
        Vm.RegisterCommand("help.guide", Lang.TitleBar.OnboardingGuide, StartGuide);
        Vm.RegisterCommand("file.new-window", Lang.TitleBar.MenuNewWindow, OpenNewWindow);
        Vm.RegisterCommand("file.open-samples", Lang.TitleBar.MenuDemoDocument, OpenSampleDocument);
        Vm.RegisterCommand("file.open-location", Lang.TitleBar.MenuOpenFileLocation, OpenFileLocation);
        Vm.RegisterCommand("file.import-html", Lang.WorkbenchView.MenuImportHtml, () => _ = ImportHtml());
        Vm.RegisterCommand("file.import-pdf", Lang.WorkbenchView.MenuImportPdf, () => _ = ImportConvertedAsync(Lang.WorkbenchView.MenuImportPdf, "PDF", "*.pdf", DocumentImportConverter.FromPdf));
        Vm.RegisterCommand("file.import-word", Lang.WorkbenchView.MenuImportWord, () => _ = ImportConvertedAsync(Lang.WorkbenchView.MenuImportWord, "Word", "*.docx", DocumentImportConverter.FromWord));
        Vm.RegisterCommand("file.remove-root", Lang.TitleBar.MenuRemoveFromWorkspace, RemoveCurrentRoot);
        Vm.RegisterCommand("file.reopen-utf8", "UTF-8", () => _ = ReopenWithEncodingAsync(new System.Text.UTF8Encoding(false)));
        Vm.RegisterCommand("file.reopen-utf8-bom", "UTF-8 BOM", () => _ = ReopenWithEncodingAsync(new System.Text.UTF8Encoding(true)));
        Vm.RegisterCommand("file.reopen-gb18030", "GB18030", () => _ = ReopenWithEncodingAsync(System.Text.Encoding.GetEncoding("GB18030")));
        Vm.RegisterCommand("file.reopen-big5", "Big5", () => _ = ReopenWithEncodingAsync(System.Text.Encoding.GetEncoding("big5")));
        Vm.RegisterCommand("view.word-count", Lang.TitleBar.MenuShowWordCount, () => Vm.ConfigureWriting(Vm.Writing with { ShowCount = !Vm.Writing.ShowCount }));
        Vm.RegisterCommand("view.motion", Lang.TitleBar.MenuInterfaceMotion, () => Vm.ConfigureWriting(Vm.Writing with { Motion = Vm.Writing.Motion == 0 ? 2 : 0 }));
        Vm.RegisterCommand("view.autopair", Lang.TitleBar.MenuAutoPair, () => Vm.ConfigureWriting(Vm.Writing with { AutoPair = !Vm.Writing.AutoPair }));
        Vm.RegisterCommand("view.refresh-preview", Lang.TitleBar.RefreshPreview, () => RefreshPreview());
        Vm.RegisterCommand("view.refresh-remote-images", Lang.InstantPane.ElementMenuRefreshContent, () => RefreshRemoteDocumentImages());
        Vm.RegisterCommand("view.fullscreen", Lang.TitleBar.MenuFullScreen, ToggleFullScreen);
        RegisterEditorCommands();
    }

    private void RegisterEditorCommands()
    {
        var mermaidLabel = T(Lang.FormatToolbar.MenuMermaid);
        Vm.RegisterCommand("edit.cut", Lang.MenuBar.Cut, () => _ = Vm.EditActions.ExecuteAsync(EditActionKind.Cut), () => Vm.EditActions.CanExecute(EditActionKind.Cut));
        Vm.RegisterCommand("edit.copy", Lang.MenuBar.Copy, () => _ = Vm.EditActions.ExecuteAsync(EditActionKind.Copy), () => Vm.EditActions.CanExecute(EditActionKind.Copy));
        Vm.RegisterCommand("edit.paste", Lang.MenuBar.Paste, () => _ = Vm.EditActions.ExecuteAsync(EditActionKind.Paste), () => Vm.EditActions.CanExecute(EditActionKind.Paste));
        Vm.RegisterCommand("edit.selectall", Lang.MenuBar.SelectAll, () => _ = Vm.EditActions.ExecuteAsync(EditActionKind.SelectAll), () => Vm.EditActions.CanExecute(EditActionKind.SelectAll));
        Vm.RegisterCommand("edit.undo", Lang.FormatToolbar.Undo, () => Vm.Undo());
        Vm.RegisterCommand("edit.redo", Lang.FormatToolbar.Redo, () => Vm.Redo());
        Vm.RegisterCommand("edit.bold", Lang.EditorPane.Bold, () => Vm.WrapAtSelection("**"));
        Vm.RegisterCommand("edit.italic", Lang.EditorPane.Italic, () => Vm.WrapAtSelection("*"));
        Vm.RegisterCommand("edit.strikethrough", Lang.EditorPane.Strikethrough, () => Vm.WrapAtSelection("~~"));
        Vm.RegisterCommand("edit.highlight", Lang.FormatToolbar.Highlight, () => Vm.WrapAtSelection("=="));
        Vm.RegisterCommand("edit.inline-code", Lang.EditorPane.InlineCode, () => Vm.WrapAtSelection("`"));
        Vm.RegisterCommand("edit.superscript", Lang.FormatToolbar.Superscript, () => Vm.WrapAtSelection("^"));
        Vm.RegisterCommand("edit.subscript", Lang.FormatToolbar.Subscript, () => Vm.WrapAtSelection("~"));
        Vm.RegisterCommand("edit.quote", Lang.EditorPane.Quote, () => Vm.ToggleQuote(Vm.EditorSelection().StartOffset));
        Vm.RegisterCommand("edit.unordered-list", Lang.EditorPane.UnorderedList, () => Vm.ToggleUnorderedList(Vm.EditorSelection().StartOffset));
        Vm.RegisterCommand("edit.ordered-list", Lang.EditorPane.OrderedList, () => Vm.ToggleOrderedList(Vm.EditorSelection().StartOffset));
        Vm.RegisterCommand("edit.task-list", Lang.EditorPane.TaskList, () => Vm.ToggleTaskList(Vm.EditorSelection().StartOffset));
        Vm.RegisterCommand("insert.link", Lang.EditorPane.Link, () => Vm.InsertAt(Vm.EditorSelection().StartOffset, $"[{T(Lang.McpContractTools.SnippetLink)}](https://example.com)"));
        Vm.RegisterCommand("insert.image", Lang.FormatToolbar.Image, () =>
        {
            if (Root?.Host?.Platform.Files is not { } storage) return;
            _ = ImageInsertService.InsertFromPickerAsync(Vm, storage, T(Lang.FormatToolbar.Image), T(Lang.FormatToolbar.ImageFileTypes));
        });
        Vm.RegisterCommand("insert.table", Lang.FormatToolbar.Table, () => Vm.InsertAt(Vm.EditorSelection().StartOffset, "\n| | | |\n| --- | --- | --- |\n| | | |\n| | | |\n"));
        Vm.RegisterCommand("insert.code-block", Lang.FormatToolbar.CodeBlock, () => Vm.InsertAt(Vm.EditorSelection().StartOffset, $"\n```\n{T(Lang.McpContractTools.SnippetCode)}\n```\n"));
        Vm.RegisterCommand("insert.math", Lang.FormatToolbar.MathBlock, () => Vm.InsertAt(Vm.EditorSelection().StartOffset, "\n$$\nx^2 + y^2 = z^2\n$$\n"));
        Vm.RegisterCommand("insert.rule", Lang.FormatToolbar.HorizontalRule, () => Vm.InsertAt(Vm.EditorSelection().StartOffset, "\n\n---\n\n"));
        Vm.RegisterCommand("insert.footnote", Lang.FormatToolbar.Footnote, () => Vm.InsertAt(Vm.EditorSelection().StartOffset, $"[^1]\n\n[^1]: {T(Lang.McpContractTools.SnippetFootnote)}\n"));
        foreach (var item in MermaidCatalog.Items)
        {
            var key = item.Key;
            Vm.RegisterCommand("insert.mermaid." + key, $"{mermaidLabel} · {T(MermaidLabels.ItemKey(key))}",
                () => Vm.InsertAt(Vm.EditorSelection().StartOffset, MermaidCatalog.Snippet(key)));
        }
    }

    private KeyGesture SaveGesture;
    private KeyGesture NewGesture;
    private KeyGesture CloseDocumentGesture;
    private KeyGesture OpenGesture;
    private KeyGesture SaveAsGesture;
    private KeyGesture PaletteGesture;
    private KeyGesture LinkGesture;
    private KeyGesture UndoGesture;
    private KeyGesture RedoGesture;
    private KeyGesture SettingsGesture;
    private KeyGesture BoldGesture;
    private KeyGesture ItalicGesture;
    private KeyGesture Heading1Gesture;
    private KeyGesture Heading2Gesture;
    private KeyGesture Heading3Gesture;
    private KeyGesture Heading4Gesture;
    private KeyGesture Heading5Gesture;
    private KeyGesture Heading6Gesture;
    private KeyGesture StrikeGesture;
    private KeyGesture HighlightGesture;
    private KeyGesture SuperscriptGesture;
    private KeyGesture SubscriptGesture;
    private KeyGesture PrintGesture;
    private KeyGesture CopyPlainGesture;
    private KeyGesture QuickOpenGesture;
    private KeyGesture FocusGesture;
    private KeyGesture FullScreenGesture;
    private KeyGesture QuickNoteGesture;
    private KeyGesture NewWindowGesture;
    private KeyGesture GotoGesture;
    private KeyGesture FindGesture;
    private KeyGesture ReplaceGesture;
    private KeyGesture EscapeGesture;
    private KeyGesture PasteGesture;

    private KeyGesture GestureFor(string commandKey, string fallback)
    {
        var gesture = Vm.Shortcuts.GestureOf(commandKey);
        if (gesture.Length == 0) gesture = fallback;
        try
        {
            return KeyGesture.Parse(gesture);
        }
        catch (Exception error)
        {
            CodeWF.Toolkit.Logging.Logger.Warn($"[Shortcuts] {commandKey} '{gesture}': {error.Message}", error);
            return KeyGesture.Parse(fallback);
        }
    }

    private void AssignGestures()
    {
        SaveGesture = GestureFor("file.save", "Ctrl+S");
        NewGesture = GestureFor("file.new", "Ctrl+N");
        CloseDocumentGesture = GestureFor("file.close", "Ctrl+W");
        OpenGesture = GestureFor("file.open", "Ctrl+O");
        SaveAsGesture = GestureFor("file.save-as", "Ctrl+Shift+S");
        PaletteGesture = GestureFor("view.commands", "F1");
        LinkGesture = GestureFor("edit.link", "Ctrl+K");
        UndoGesture = GestureFor("edit.undo", "Ctrl+Z");
        RedoGesture = GestureFor("edit.redo", "Ctrl+Y");
        SettingsGesture = GestureFor("view.settings", "Ctrl+,");
        BoldGesture = GestureFor("edit.bold", "Ctrl+B");
        ItalicGesture = GestureFor("edit.italic", "Ctrl+I");
        Heading1Gesture = GestureFor("edit.heading1", "Ctrl+1");
        Heading2Gesture = GestureFor("edit.heading2", "Ctrl+2");
        Heading3Gesture = GestureFor("edit.heading3", "Ctrl+3");
        Heading4Gesture = GestureFor("edit.heading4", "Ctrl+4");
        Heading5Gesture = GestureFor("edit.heading5", "Ctrl+5");
        Heading6Gesture = GestureFor("edit.heading6", "Ctrl+6");
        StrikeGesture = GestureFor("edit.strikethrough", "Ctrl+Shift+5");
        HighlightGesture = GestureFor("edit.highlight", "Ctrl+Shift+H");
        SuperscriptGesture = GestureFor("edit.superscript", "Ctrl+Shift+=");
        SubscriptGesture = GestureFor("edit.subscript", "Ctrl+Shift+-");
        PrintGesture = GestureFor("file.print", "Ctrl+Shift+P");
        CopyPlainGesture = GestureFor("file.copy-plain", "Ctrl+Shift+C");
        QuickOpenGesture = GestureFor("file.quick-open", "Ctrl+P");
        FocusGesture = GestureFor("view.focus", "F8");
        FullScreenGesture = GestureFor("view.fullscreen", "F11");
        QuickNoteGesture = GestureFor("view.quick-note", "F9");
        NewWindowGesture = GestureFor("file.new-window", "Ctrl+Shift+N");
        GotoGesture = GestureFor("view.goto-line", "Ctrl+G");
        FindGesture = GestureFor("view.find", "Ctrl+F");
        ReplaceGesture = GestureFor("view.replace", "Ctrl+H");
        EscapeGesture = GestureFor("view.escape", "Escape");
        PasteGesture = GestureFor("edit.paste", "Ctrl+V");
        Invalidate();
    }

    private void OnPresentationKey(KeyEvent e)
    {
        if (DialogScope.Active(Root)) return;
        if (Vm.IsGuiding && GuideKey(e)) return;
        if (Root is not null && Root.FocusManager.FocusedElement is InputElement && HasClass(Root.RootElement, "grid-editing")
            && e.Key is "Escape" or "Tab" or "Enter") return;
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
        if (!Vm.IsPresenting && !e.DefaultPrevented && !e.IsComposing && e.Matches(PaletteGesture)
            && !_settingsVisible.Peek() && !_templatesVisible.Peek() && !_renameVisible.Peek() && !_deleteVisible.Peek()
            && !_aboutVisible.Peek())
        {
            if (!e.IsRepeat) TogglePalette();
            e.StopPropagation();
            e.PreventDefault();
            return;
        }
        if (!Vm.IsPresenting && !e.DefaultPrevented && !e.IsComposing
            && (e.Matches(UndoGesture) || e.Matches(RedoGesture) || e.Matches(SaveGesture))
            && !_settingsVisible.Peek() && !_templatesVisible.Peek() && !_paletteVisible.Peek() && !_gitVisible.Peek()
            && !_renameVisible.Peek() && !_deleteVisible.Peek() && !_aboutVisible.Peek())
        {
            var focus = Root?.FocusManager.FocusedElement;
            var documentFocus = focus is null;
            for (var target = focus; target is not null; target = target.Parent)
            {
                if (!target.Classes.Contains("instant-editor") && !target.Classes.Contains("empty-editor")) continue;
                documentFocus = true;
                break;
            }
            if (documentFocus)
            {
                if (e.Matches(SaveGesture)) SaveDocument();
                else if (e.Matches(UndoGesture)) Vm.Undo();
                else Vm.Redo();
                e.StopPropagation();
                e.PreventDefault();
                return;
            }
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
            else OpenFindSeeded(e.Matches(ReplaceGesture));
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

    private int HeadingLevel(KeyEvent e)
    {
        if (e.Matches(Heading1Gesture)) return 1;
        if (e.Matches(Heading2Gesture)) return 2;
        if (e.Matches(Heading3Gesture)) return 3;
        if (e.Matches(Heading4Gesture)) return 4;
        if (e.Matches(Heading5Gesture)) return 5;
        if (e.Matches(Heading6Gesture)) return 6;
        return 0;
    }

    private void ApplyHeadingAtSelection(int level)
    {
        var selection = Vm.EditorSelection();
        Vm.ToggleHeading(selection.StartOffset, selection.Length, level);
    }

    private void ClearFormattingAtSelection()
    {
        var selection = Vm.EditorSelection();
        Vm.ClearFormatting(selection.StartOffset, selection.Length);
    }

    private void OpenMcpSettings()
    {
        Vm.McpSettingsRequested = true;
        OpenSettingsWindow();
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
        else if (e.Matches(QuickNoteGesture))
        {
            ToggleQuickNote();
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
        else if (e.Matches(CopyPlainGesture))
        {
            _ = CopyPlainTextAsync();
            e.PreventDefault();
        }
        else if (e.Matches(SettingsGesture))
        {
            Vm.RunCommand("tools.settings");
            e.PreventDefault();
        }
        else if (e.Matches(BoldGesture))
        {
            Vm.RunCommand("edit.bold");
            e.PreventDefault();
        }
        else if (e.Matches(ItalicGesture))
        {
            Vm.RunCommand("edit.italic");
            e.PreventDefault();
        }
        else if (HeadingLevel(e) > 0)
        {
            var selection = Vm.EditorSelection();
            Vm.ToggleHeading(selection.StartOffset, selection.Length, HeadingLevel(e));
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

    private void ToggleLanguageManager()
    {
        var closing = _languageManagerVisible.Value;
        _languageManagerVisible.Value = !closing;
        if (closing && Vm.LanguageManagerUnsaved)
        {
            ShowToast(Vm.T(Lang.LanguageManagerPane.ManagerCloseUnsaved));
        }
    }

    private void ToggleMcp()
    {
        if (_mcpHost is { } running)
        {
            running.Stop();
            _mcpHost = null;
            SettlePendingMcpConfirmation();
            _mcpRunning.Value = false;
            Vm.SetMcpState(false, Vm.McpPort, Vm.T(Lang.WorkbenchView.SettingsMcpOff));
            return;
        }
        var settings = Vex.Core.Services.AppSettingsStore.Shared.Current;
        if (string.IsNullOrWhiteSpace(settings.McpAuthorizationToken))
        {
            Vm.SetStatus(Vm.T(Lang.WorkbenchView.SettingsMcpTokenMissing));
            return;
        }
        var registry = new Vex.Core.Mcp.McpToolRegistry();
        if (Root?.Host?.Dispatcher is not { } dispatcher) return;
        new Vex.Modules.Mcp.Services.WorkbenchTools(Vm).RegisterAll(registry,
            action => dispatcher.Post(() => OnWorkbench(() => { action(); return Task.CompletedTask; })));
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
            Vm.SetStatus(Vm.T(Lang.WorkbenchView.McpStatusPortBusy) + " · " + port);
            return;
        }
        host.Audited += detail => _mcpAudit.Append(
            new Vex.Modules.Mcp.Services.McpAuditEntry(DateTime.Now, "dispatch", 0, detail));
        _mcpHost = host;
        _mcpRunning.Value = true;
        Vm.SetMcpState(true, port, Vm.T(Lang.WorkbenchView.SettingsMcpOn) + " " + host.Endpoint);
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
            Vm.SetStatus(Vm.T(Lang.WorkbenchView.McpOperationRejected));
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
        if (await Vm.PasteSmartAsync(clipboard))
        {
            e.PreventDefault();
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
        _dropLeaveGate = Root!.Clock!.Schedule(TimeSpan.FromMilliseconds(32), () =>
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
        var folder = paths.FirstOrDefault(Directory.Exists);
        if (folder is not null)
        {
            OnFolderRequested(folder);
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
            if (Vm.ImagePasteMode == "base64")
            {
                var bytes = await File.ReadAllBytesAsync(path);
                var embed = "![](data:" + ImageMimeOf(path) + ";base64," + Convert.ToBase64String(bytes) + ")";
                Vm.InsertAt(Vm.Markdown.Length, "\n\n" + embed + "\n");
                return;
            }
            var reference = await Vm.SaveImageReferenceAsync(path);
            var snippet = "![](" + reference + ")";
            var selection = Vm.EditorSelection();
            if (_layout.Value != "read" && (selection.StartOffset > 0 || selection.Length > 0))
            {
                Vm.InsertAt(selection.StartOffset, snippet);
                return;
            }
            Vm.InsertImage(reference);
        }
        catch (Exception error)
        {
            CodeWF.Toolkit.Logging.Logger.Warn($"[DropImage] {error}", error);
            Vm.SetStatus(T(Lang.WorkbenchView.ErrorMessageCannotOpenFile));
        }
    }

    private static string[] ExtractDroppedPaths(DataTransfer data)
    {
        var paths = new List<string>(data.Files.Count);
        foreach (var file in data.Files)
        {
            var path = file.Path;
            if (!string.IsNullOrWhiteSpace(path) && (File.Exists(path) || Directory.Exists(path))) paths.Add(path);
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

    private static bool IsImagePath(string path) => Vex.Core.Paste.ImageFiles.IsImage(path);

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
        RequestRename(Vm.FilePath!);
    }

    private void RequestRename(string path)
    {
        _renameTargetPath = path;
        _renameValue.Value = Path.GetFileName(path);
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
            Vm.NavigateToLine(line);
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
        RequestDelete(Vm.FilePath!);
    }

    private void RequestDelete(string path)
    {
        _deleteTargetPath = path;
        _deleteVisible.Value = true;
    }

    private void CancelDelete()
    {
        _deleteVisible.Value = false;
    }

    private void ConfirmDelete()
    {
        _deleteVisible.Value = false;
        try
        {
            Vm.DeleteFile(_deleteTargetPath);
        }
        catch (Exception error) when (error is IOException or UnauthorizedAccessException)
        {
            CodeWF.Toolkit.Logging.Logger.Warn($"[Document.Delete] {error.Message}", error);
            Vm.SetStatus(T(Lang.WorkbenchView.ErrorMessageActionFailed));
        }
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
        if (_outlineOverlay.Value && OutlineVisible && Root is { } root
            && DialogScope.Active(root) is false && _templatesVisible.Peek() is false
            && _openGuardVisible.Peek() is false && Vm.IsGuiding is false
            && ClosesOutlineOverlay(e.Position)) ToggleOutline();
    }

    private void OnLayoutCompleted(UIRoot root)
    {
        var width = root.ViewportSize.Width;
        var sidebar = FilesVisible ? _sidebarWidth.Value : 0f;
        var overlay = !Vm.IsFocusMode && (width - sidebar - 312f < 640f || (_layout.Value == "three" && width < 1400f));
        if (_outlineOverlay.Peek() != overlay) _outlineOverlay.Value = overlay;
    }

    private bool ClosesOutlineOverlay(AwAUI.Point position)
    {
        if (Root is null) return false;
        var overlay = FindByClass(Root.RootElement, "outline-overlay");
        if (overlay is null) return false;
        var pane = overlay.GetBoundingClientRect();
        if (position.X >= pane.X && position.X <= pane.X + pane.Width && position.Y >= pane.Y && position.Y <= pane.Y + pane.Height) return false;
        foreach (var className in new[] { "main-column", "left-column" })
        {
            var region = FindByClass(Root.RootElement, className)?.GetBoundingClientRect();
            if (region is { } rect && position.X >= rect.X && position.X <= rect.X + rect.Width && position.Y >= rect.Y && position.Y <= rect.Y + rect.Height) return true;
        }
        return false;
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
        Vm.SetSidebarWidth(final);
    }

    private void RecomputeSpotlight()
    {
        var holes = new List<SpotRect>();
        var card = default(GuideBar.GuideCardSpot?);
        if (Vm.IsGuiding && Vm.GuideMode == "live" && Root is not null)
        {
            var frame = Root.RootElement.GetBoundingClientRect();
            var anchorName = _guideControl ?? (Vm.GuideStep == 3 ? "preview-pane" : "instant-pane-root");
            foreach (var anchorClass in new[] { anchorName })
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

    private bool ChangeSidebar(string tab)
    {
        if (Vm.IsPresenting || Vm.IsGuiding) return false;
        if (tab != "hidden" && Vm.IsFocusMode) Vm.ToggleFocusMode();
        if (tab != "hidden" && Vm.IsGitVisible) Vm.ToggleGit();
        var files = _fileListVisible;
        files.Value = tab == "files";
        _outlineVisible.Value = tab == "outline";
        return tab switch
        {
            "files" => FilesVisible,
            "outline" => OutlineVisible,
            _ => !FilesVisible && !OutlineVisible
        };
    }

    private void ToggleFileList()
    {
        if (Vm.IsGitVisible)
        {
            Vm.ToggleGit();
            _fileListVisible.Value = true;
            Vm.SetSidebarVisible(true);
            return;
        }
        var visibility = _fileListVisible;
        visibility.Value = !visibility.Peek();
        if (visibility == _fileListVisible) Vm.SetSidebarVisible(_fileListVisible.Peek());
    }

    private void SaveDocument() => _ = SaveCurrentAsync(false);
    private void SaveAs() => _ = SaveCurrentAsync(true);

    private void ToggleSettings()
    {
        if (_settingsWindow is { } window) { window.Close(); return; }
        if (_settingsVisible.Value) { _settingsVisible.Value = false; Invalidate(); return; }
        OpenSettingsWindow();
    }

    private Window? _settingsWindow;

    private void OpenSettingsWindow()
    {
        if (_settingsWindow is not null) return;
        if (WindowManager is not { SupportsMultipleWindows: true } manager)
        {
            _settingsVisible.Value = true;
            Invalidate();
            return;
        }
        manager.OpenOrActivate("app-settings", () =>
        {
            var view = new SettingsWindowView
            {
                Vm = Vm,
                McpToggleRequested = ToggleMcp,
                OpenAiAssistantRequested = OpenAiAssistant,
                AuditProvider = () => _mcpAudit.MemoryEntries,
                ThemeAttr = _theme.Value,
                PaletteAttr = _palette.Value,
                CustomStyle = CustomColors.Value,
            };
            var window = new Window(new WindowOptions
            {
                Title = T(Lang.WorkbenchViewModel.SettingsTitle),
                Size = new Size(675, 700),
                StartupLocation = WindowStartupLocation.CenterOwner,
                Decorations = WindowDecorations.ExtendClientArea,
            })
            {
                Content = view,
            };
            window.NonClientHitTest = point =>
                CornerHitResolver.Resolve(point.X, point.Y, window.ClientSize.Width, window.ClientSize.Height);
            window.Opened += _ =>
            {
                window.EnsureOnScreen();
                SyncSettingsWindowPalette();
            };
            view.CloseRequested += () => window.Close();
            window.Closed += _ =>
            {
                _settingsWindow = null;
                RunOnUi(() =>
                {
                    Vm.ThemeService.ThemeChanged -= OnSettingsWindowThemeChanged;
                    _settingsVisible.Value = false;
                    Invalidate();
                });
            };
            Vm.ThemeService.ThemeChanged += OnSettingsWindowThemeChanged;
            _settingsWindow = window;
            _settingsVisible.Value = true;
            window.Key = "app-settings";
            return window;
        }, HostWindow);
    }

    private void SyncSettingsWindowPalette()
    {
        if (_settingsWindow?.Content is SettingsWindowView view)
        {
            view.ApplyTheme(_theme.Value, _palette.Value, CustomColors.Value);
        }
    }

    private void OnSettingsWindowThemeChanged() => SyncSettingsWindowPalette();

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
        if (Vm.IsGuiding || _switching || _pendingTransition is not null || Vm.Store.Saving) return;
        _guideSavedFiles = _fileListVisible.Peek();
        _guideSavedSingleView = _singleViewFiles.Peek();
        _guideSavedOutline = _outlineVisible.Peek();
        _guideSavedLayout = Vm.Layout;
        Vm.StartGuide();
    }

    private IDisposable? _guideActTimer;
    private int _guideActRun;
    private int _activeGuideStep = -1;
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
        _guideGateTimer = Root!.Clock!.Schedule(TimeSpan.FromSeconds(1.2), () =>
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
            _guideActTimer = Root!.Clock!.Schedule(TimeSpan.FromMilliseconds(intervalMilliseconds), Tick);
        }
        _guideActTimer = Root!.Clock!.Schedule(TimeSpan.FromMilliseconds(intervalMilliseconds), Tick);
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

    private void SetGuideTarget(string? control, string? hint, string kind)
    {
        _guideControl = control;
        _guideActivated = false;
        _guideHint.Value = hint;
        _guideKind.Value = kind;
        Root?.RequestAfterLayout(RecomputeSpotlight);
    }

    private void GuideGate(string control, string hint, Func<bool> open, Action onOpened)
    {
        var run = ++_guideActRun;
        SetGuideTarget(control, hint, "control");
        void Tick()
        {
            if (_guideActRun != run || Root?.Clock is null || !Vm.IsGuiding || Vm.GuideMode != "live") return;
            if (_guideActivated && open())
            {
                SetGuideTarget(null, null, "area");
                onOpened();
                return;
            }
            _guideActTimer = Root!.Clock!.Schedule(TimeSpan.FromMilliseconds(60), Tick);
        }
        _guideActTimer = Root!.Clock!.Schedule(TimeSpan.FromMilliseconds(60), Tick);
    }

    private void GuideComplete() => Vm.SetGuideGateReady(true);

    private void GuideLayout(string layout, string hint, Action next) =>
        GuideGate("layout-trigger", Lang.GuideBar.GuideGateLayout, () => HasClass(Root!.RootElement, "layout-picker"),
            () => GuideGate("preset-" + layout, hint, () => Vm.Layout == layout && !HasClass(Root!.RootElement, "layout-picker"), next));

    private void RunActInstantSource()
    {
        Vm.SetLayout("instant");
        SetGuideTarget(null, Lang.WorkbenchViewModel.GuideAct1Step1, "text");
        GuideType(GuideScript.Stage0, 28, () =>
            GuideLayout("source", Lang.WorkbenchView.GuideGateLayoutSource, () =>
            {
                GuideSet(GuideScript.Stage1);
                GuideLayout("instant", Lang.WorkbenchView.GuideGateLayoutInstant,
                    () => GuideType(GuideScript.Stage1WithEnding, 24, GuideComplete));
            }));
    }

    private void RunActOutlineMap()
    {
        Vm.SetLayout("instant");
        _outlineVisible.Value = false;
        GuideGate("outline-toggle", Lang.GuideBar.GuideGateOutline, () => _outlineVisible.Peek(),
            () => GuideGate("guide-map", Lang.WorkbenchView.GuideGateLayoutMap, () => Vm.Layout == "map", GuideComplete));
    }

    private void RunActTypography()
    {
        _outlineVisible.Value = false;
        Vm.SetLayout("read");
        var initialKey = Vm.TypographyKey;
        GuideGate("type-trigger", Lang.WorkbenchView.GuideGateTypography, () => HasClass(Root!.RootElement, "type-cards"),
            () => GuideGate("type-card", Lang.WorkbenchView.GuideGateTypography, () => Vm.TypographyKey != initialKey, GuideComplete));
    }

    private void RunActMermaid()
    {
        GuideSet(GuideScript.Stage1WithEnding);
        GuideLayout("source-render", Lang.WorkbenchToolbar.WSSourceRender, () =>
        {
            GuideSet(GuideScript.Stage2);
            var run = _guideActRun;
            _guideActTimer = Root!.Clock!.Schedule(TimeSpan.FromSeconds(1.8), () =>
            {
                if (run != _guideActRun || !Vm.IsGuiding || Vm.GuideMode != "live") return;
                GuideSet(GuideScript.RouteEdited);
                GuideComplete();
            });
        });
    }

    private void WaitForPresentationExit() =>
        GuideGate("deck-exit", Lang.PresentationBar.WBPresentationExit, () => !Vm.IsPresenting, GuideComplete);

    private void RunActPresentation() =>
        GuideGate("guide-view", Lang.WorkbenchViewModel.MenuView, () => HasClass(Root!.RootElement, "present"),
            () => GuideGate("present", Lang.WorkbenchView.PresentationStart, () => Vm.IsPresenting, WaitForPresentationExit));

    private void RunActSaveShare() =>
        GuideGate("guide-file", Lang.WorkbenchViewModel.MenuFile, () => HasClass(Root!.RootElement, "file-flyout"),
            () => GuideGate("file-export", Lang.WorkbenchView.Export, () => HasClass(Root!.RootElement, "export-list"), GuideComplete));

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
        if (Root?.Host?.Platform.Files is not { } storage) return;
        try
        {
            var folder = await storage.OpenFolderAsync(new FilePickerOptions { Title = T(Lang.FileTreeView.OpenFolder) });
            if (folder is null) return;
            Vm.RequestFolder(folder.Path);
        }
        catch (Exception error)
        {
            CodeWF.Toolkit.Logging.Logger.Warn($"[OpenFolder] {error}", error);
            Vm.SetStatus(T(Lang.GitViewModel.ErrorMessageCannotOpenFolder));
        }
    }

    private async void OpenFile()
    {
        if (Root?.Host?.Platform.Files is not { } storage) return;
        try
        {
            var file = await storage.OpenFileAsync(new FilePickerOptions
            {
                Title = T(Lang.WorkbenchView.DialogOpenMarkdownTitle),
                FileTypes = { new FilePickerFileType(T(Lang.MapPane.ExportFormatDocument))
                    { Patterns = { "*.md", "*.markdown", "*.mdown", "*.txt" } } }
            });
            if (file is not null) await OpenDocumentGuardedAsync(file.Path);
        }
        catch (Exception error)
        {
            CodeWF.Toolkit.Logging.Logger.Warn($"[OpenPicker] {error}", error);
            Vm.SetStatus(T(Lang.WorkbenchView.ErrorMessageCannotOpenFile));
        }
    }

    private Task<bool> SaveCurrentAsync(bool saveAs) => OnWorkbench(() => SaveDocumentAsync(saveAs));

    private async Task<bool> SaveDocumentAsync(bool saveAs)
    {
        if (Vm.IsGuiding) return false;
        var path = Vm.FilePath;
        try
        {
            if (saveAs || !Vm.HasPath)
            {
                if (Root?.Host?.Platform.Files is not { } storage) return false;
                var file = await storage.SaveFileAsync(new FilePickerOptions
                {
                    Title = T(Lang.WorkbenchView.WorkbenchSaveAs),
                    SuggestedFileName = Vm.FileName ?? T(Lang.WorkbenchViewModel.WorkbenchUntitledTitle) + ".md",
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
            Vm.SetStatus(Vm.T(Lang.WorkbenchViewModel.ErrorMessageCannotSaveFormat, path ?? T(Lang.WorkbenchViewModel.WorkbenchUntitledTitle)));
        }
        return false;
    }

    private void RetrySave()
    {
        _ = SaveCurrentAsync(saveAs: false);
    }

    private readonly State<string?> _reviewed = new((string?)null);
    private readonly State<bool> _fullComparison = new(false);
    private DocumentComparison? _comparison;
    private int _reviewDocument;
    private string? _reviewPath;
    private string _reviewCurrent = string.Empty;

    private async void SaveConflictCopy()
    {
        if (!await SaveCurrentAsync(true)) return;
        _conflictVisible.Value = false;
        _noticeExternal.Value = false;
    }

    private void ShowExternalConflict()
    {
        _reviewed.Value = Vm.Store.ExternalVersion();
        _reviewDocument = Vm.Store.DocumentId;
        _reviewPath = Vm.FilePath;
        _reviewCurrent = Vm.Markdown;
        _comparison = _reviewed.Peek() is { } external ? DocumentComparison.Create(_reviewCurrent, external) : null;
        _fullComparison.Value = false;
        _noticeExternal.Value = true;
        _conflictVisible.Value = true;
    }

    private string ContextLabel(DocumentComparison comparison) =>
        comparison.ContextStart > 0 ? Vm.T(Lang.WorkbenchView.CompareContext, comparison.ContextStart) : string.Empty;

    private void ShowToast(string message)
    {
        if (string.IsNullOrWhiteSpace(message) || message == Vm.T(Lang.WorkbenchViewModel.WorkbenchReady)) return;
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

    private void ShowUpdateOverlay()
    {
        _updateOverlayVisible.Value = true;
        _ = Vm.Update.EnsureCheckedAsync();
    }

    private void CloseUpdateOverlay() => _updateOverlayVisible.Value = false;

    private void OnUpdateControllerChanged()
    {
        var update = Vm.Update;
        if (_lastSeenUpdatePhase == UpdatePhase.Downloading && update.Phase == UpdatePhase.Ready
            && !_updateOverlayVisible.Peek())
        {
            ShowToast(T(Lang.UpdateWindowView.UpdateReadyToast));
        }
        _lastSeenUpdatePhase = update.Phase;
        Invalidate();
    }

    private UpdatePhase _lastSeenUpdatePhase;

    private Window? _quickNoteWindow;

    private void ToggleQuickNote()
    {
        if (_quickNoteWindow is { } existing)
        {
            existing.Activate();
            return;
        }
        var window = new Window(new WindowOptions
        {
            Title = T(Lang.WorkbenchView.QuickNoteTitle),
            Size = new Size(420, 480),
            Icon = AppIcon.TryLoad(),
        })
        {
            Content = new QuickNoteWindowView
            {
                Vm = Vm,
                Closed = () =>
                {
                    _quickNoteWindow?.Close();
                    _quickNoteWindow = null;
                },
            },
        };
        window.Topmost = true;
        window.Closed += _ => _quickNoteWindow = null;
        _quickNoteWindow = window;
        window.Show();
    }

    private IViewDetachmentWindow OpenDetachedViewWindow(WindowManager manager, ViewDetachmentRequest request)
    {
        var key = ViewDetachmentService.WindowKey(request.Slot);
        var window = manager.OpenOrActivate(key, () =>
        {
            var detached = new Window(new WindowOptions
            {
                Title = request.Title,
                Size = new Size(880, 640),
                Icon = AppIcon.TryLoad(),
            })
            {
                Content = new DetachedViewWindow { Vm = Vm, Slot = request.Slot },
            };
            detached.Key = key;
            return detached;
        }, HostWindow);
        return new DetachedWindowHandle(request.Slot, window);
    }

    private void ReturnDetachedView() => Vm.ReturnDetachedView();

    private sealed class DetachedWindowHandle : IViewDetachmentWindow
    {
        private readonly Window _window;

        public DetachedWindowHandle(string slot, Window window)
        {
            Slot = slot;
            _window = window;
            window.Closed += _ => Closed?.Invoke();
        }

        public string Slot { get; }

        public event Action? Closed;

        public void Activate() => _window.Activate();

        public void Close() => _window.Close();
    }

    private void SyncAiWindowPalette()
    {
        if (_aiWindow?.Content is AiWindowView view)
        {
            view.ApplyTheme(_theme.Value, _palette.Value, CustomColors.Value);
        }
    }

    private void ToggleAi()
    {
        if (_aiWindow is { } window) window.Close();
        else OpenAiAssistant();
    }

    private void OpenAiAssistant()
    {
        if (_aiWindow is not null) return;
        if (WindowManager is not { SupportsMultipleWindows: true } manager)
        {
            Vm.SetStatus(T(Lang.AiWindow.MultiWindowUnsupported));
            return;
        }
        manager.OpenOrActivate("ai-assistant", () =>
        {
            var view = new AiWindowView { Vm = Vm, OpenSettingsRequested = OpenAiSettings, ThemeAttr = _theme.Value, PaletteAttr = _palette.Value, CustomStyle = CustomColors.Value };
            var window = new Window(new WindowOptions
            {
                Title = T(Lang.AiWindow.Title),
                Size = new Size(360, 560),
                Decorations = WindowDecorations.ExtendClientArea,
                Icon = AppIcon.TryLoad(),
            })
            {
                Content = view,
            };
            window.NonClientHitTest = point =>
                CornerHitResolver.Resolve(point.X, point.Y, window.ClientSize.Width, window.ClientSize.Height);
            window.Opened += _ =>
            {
                WindowIcon.ApplyTo(window);
                SyncAiWindowPalette();
            };
            view.CloseRequested += () => window.Close();
            window.Closed += _ =>
            {
                _aiWindow = null;
                RunOnUi(() =>
                {
                    _aiVisible.Value = false;
                    Invalidate();
                });
            };
            _aiWindow = window;
            _aiVisible.Value = true;
            window.Key = "ai-assistant";
            return window;
        }, HostWindow);
    }

    private void RunOnUi(Action action)
    {
        var dispatcher = Root?.Host?.Dispatcher;
        if (dispatcher is null) { action(); return; }
        dispatcher.Post(action);
    }

    private void OpenAiSettings()
    {
        Vm.AiSettingsRequested = true;
        OpenSettingsWindow();
    }

    private void OpenNewWindow()
    {
        if (WindowManager is not { SupportsMultipleWindows: true } manager)
        {
            Vm.SetStatus(T(Lang.FileTreeView.OpenInNewWindow) + " · " + T(Lang.WorkbenchView.ErrorMessageCannotOpenLocationFormat));
            return;
        }
        var key = "app-window:" + Guid.NewGuid().ToString("N");
        manager.OpenOrActivate(key, () =>
        {
            var session = Vm.CreateWindowSession();
            var window = new Window(AppWindowFactory.CreateWorkbenchOptions(Vm.T(Lang.WorkbenchView.AppTitle)));
            AppWindowFactory.AttachWindowChrome(window);
            window.Content = new WorkbenchView { Vm = session };
            window.Closed += _ => session.EndWindowSession();
            return window;
        }, HostWindow);
    }

    private async void OpenSampleDocument()
    {
        var folder = Vex.Core.Services.BundledDocuments.SamplesFolder;
        if (!Directory.Exists(folder))
        {
            Vm.SetStatus(T(Lang.WorkbenchView.HelpDetailDocumentNotFound));
            return;
        }
        var sample = Directory.EnumerateFiles(folder, "*.md", SearchOption.TopDirectoryOnly)
            .OrderBy(name => name, StringComparer.CurrentCulture).FirstOrDefault();
        if (sample is null)
        {
            Vm.SetStatus(T(Lang.WorkbenchView.HelpDetailDocumentNotFound));
            return;
        }
        await Vm.OpenPathAsync(sample);
    }

    private void OpenFileLocation()
    {
        if (Vm.FilePath is not { Length: > 0 } path)
        {
            Vm.SetStatus(T(Lang.WorkbenchView.ErrorMessageCannotOpenLocationFormat));
            return;
        }
        try
        {
            LinkLauncher.Reveal(path);
        }
        catch (Exception error)
        {
            CodeWF.Toolkit.Logging.Logger.Warn($"[WorkbenchView] {error}", error);
            Vm.SetStatus(T(Lang.WorkbenchView.ErrorMessageActionFailed));
        }
    }

    private async Task ImportHtml()
    {
        if (Root?.Host?.Platform.Files is not { } storage) return;
        try
        {
            var file = await storage.OpenFileAsync(new FilePickerOptions
            {
                Title = T(Lang.WorkbenchView.MenuImportHtml),
                FileTypes = { new FilePickerFileType("HTML") { Patterns = { "*.html", "*.htm" } } }
            });
            if (file is null) return;
            await using var stream = await file.OpenReadAsync();
            using var reader = new StreamReader(stream);
            var html = await reader.ReadToEndAsync();
            var markdown = new Vex.Core.Paste.HtmlPasteConverter().Convert(html);
            await GuardAsync(() => Vm.ImportDocument(markdown));
        }
        catch (Exception error)
        {
            CodeWF.Toolkit.Logging.Logger.Warn($"[ImportHtml] {error}", error);
            Vm.SetStatus(T(Lang.WorkbenchView.ErrorMessageActionFailed));
        }
    }

    private async Task ImportConvertedAsync(string title, string filterName, string pattern, Func<Stream, string> convert)
    {
        if (Root?.Host?.Platform.Files is not { } storage) return;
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
            await GuardAsync(() => Vm.ImportDocument(markdown));
        }
        catch (Exception error)
        {
            CodeWF.Toolkit.Logging.Logger.Warn($"[ImportConverted] {error}", error);
            Vm.SetStatus(T(Lang.WorkbenchView.ErrorMessageActionFailed));
        }
    }

    private async Task ReopenWithEncodingAsync(Encoding encoding)
    {
        if (Vm.FilePath is not { Length: > 0 } path)
        {
            Vm.SetStatus(T(Lang.WorkbenchView.ErrorMessageCannotOpenLocationFormat));
            return;
        }
        await GuardAsync(_ => Vm.ReopenAsync(path, encoding), path);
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
            Vm.SetStatus(T(Lang.WorkbenchView.ErrorMessageCannotOpenLocationFormat));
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
        _draftPreviewVisible.Value = false;
        Vm.PreviewDraft(entry);
    }

    private void AbandonDraft()
    {
        var discarded = Vm.DetectedDraft;
        var fromNotice = discarded is not null && (_noticeDrafts.Value ?? []).Any(entry => entry.StorageName == discarded.StorageName);
        Vm.DiscardDetectedDraft();
        _noticeDrafts.Value = Vm.OtherDrafts;
        if (fromNotice && (_noticeDrafts.Value ?? []).FirstOrDefault() is { } next) Vm.PreviewDraft(next);
    }

    private void RegisterExport(string extension, string label) =>
        Vm.RegisterCommand("file.export-" + extension, label, () => _ = ExportAsync(extension, label));

    private void RegisterExportDefault() =>
        Vm.RegisterCommand("file.export-default", Lang.WorkbenchView.Export, () => _ = ExportDefaultAsync());

    private async Task ExportDefaultAsync()
    {
        var extension = Vm.DefaultExportFormat;
        var directory = Vm.DefaultExportDirectory;
        var name = Path.ChangeExtension(Vm.FileName ?? T(Lang.WorkbenchViewModel.WorkbenchUntitledTitle), extension);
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
                ShowExportError(name, extension, error, ExportDefaultAsync);
                Vm.SetStatus(Vm.T(Lang.WorkbenchView.ErrorMessageCannotExportFormat, name));
                return;
            }
        }
        await ExportAsync(extension, Lang.WorkbenchView.Export);
    }

    private void FinishExport(string target)
    {
        if (Vm.ExportOpenAfter)
        {
            if (!Vex.Core.Shell.ShellOpenService.Open(target))
            {
                CodeWF.Toolkit.Logging.Logger.Warn($"[Export.Open] 无法打开导出文件：{target}");
            }
            return;
        }
        if (!Vex.Core.Shell.ShellOpenService.Locate(target))
        {
            CodeWF.Toolkit.Logging.Logger.Warn($"[Export.Locate] 无法在资源管理器中定位导出文件：{target}");
        }
    }

    private async Task ExportAsync(string extension, string label)
    {
        if (extension == "pptx")
        {
            await ExportPptxAsync(Vex.Export.PptxExportMode.Image);
            return;
        }
        if (Root?.Host?.Platform.Files is not { } storage) return;
        var name = Path.ChangeExtension(Vm.FileName ?? T(Lang.WorkbenchViewModel.WorkbenchUntitledTitle), extension);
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
            ShowExportError(name, extension, error, () => ExportAsync(extension, label));
            Vm.SetStatus(Vm.T(Lang.WorkbenchView.ErrorMessageCannotExportFormat, name));
        }
    }

    private void CancelPptxMode() => _pptxModeVisible.Value = false;

    private void PickPptxMode(Vex.Export.PptxExportMode mode)
    {
        _pptxModeVisible.Value = false;
        _ = ExportPptxAsync(mode);
    }

    private async Task ExportPptxAsync(Vex.Export.PptxExportMode mode)
    {
        if (Root?.Host?.Platform.Files is not { } storage) return;
        var label = Lang.TitleBar.MenuExportPptx;
        var name = Path.ChangeExtension(Vm.FileName ?? T(Lang.WorkbenchViewModel.WorkbenchUntitledTitle), "pptx");
        try
        {
            var file = await storage.SaveFileAsync(new FilePickerOptions
            {
                Title = T(label),
                SuggestedFileName = name,
                DefaultExtension = "pptx",
                FileTypes = { new FilePickerFileType(T(label)) { Patterns = { "*.pptx" } } }
            });
            if (file is null) return;
            await Vm.ExportAsync("pptx", file.Path, null, mode);
            FinishExport(file.Path);
        }
        catch (Exception error)
        {
            ShowExportError(name, "pptx", error, () => ExportPptxAsync(mode));
            Vm.SetStatus(Vm.T(Lang.WorkbenchView.ErrorMessageCannotExportFormat, name));
        }
    }

    private void ShowExportError(string target, string extension, Exception error, Func<Task> retry)
    {
        CodeWF.Toolkit.Logging.Logger.Warn($"[Export] {error}", error);
        var apply = new Action(() => Reactive.Batch(() =>
        {
            _exportRetry = retry;
            _exportError.Value = error.ToString();
            _exportErrorTarget.Value = target;
            _exportErrorFormatWord.Value = extension.ToUpperInvariant();
            _exportDetailExpanded.Value = false;
        }));
        if (Root?.Host?.Dispatcher is { } dispatcher && !dispatcher.CheckAccess()) dispatcher.Post(apply);
        else apply();
    }

    private void CloseExportError()
    {
        _exportRetry = null;
        _exportError.Value = null;
    }

    private async Task RetryExport()
    {
        if (_exportRetry is not { } retry) return;
        CloseExportError();
        await retry();
    }

    private void ToggleExportDetail() => _exportDetailExpanded.Value = !_exportDetailExpanded.Peek();

    private async Task CopyExportErrorAsync()
    {
        if (_exportError.Value is not { } detail) return;
        var clipboard = Root?.Host?.Window.Clipboard;
        if (clipboard is null) return;
        try
        {
            if (await clipboard.SetTextAsync(detail)) Vm.SetStatus(T(Lang.WorkbenchView.WorkbenchCopied));
        }
        catch (Exception error)
        {
            CodeWF.Toolkit.Logging.Logger.Warn($"[Clipboard] {error}", error);
        }
    }

    private async Task CopyPlainTextAsync()
    {
        var selection = Vm.EditorSelection().Text is { Length: > 0 } seed
            ? Modules.Workspace.Services.MarkdownViewExtensions.PlainText(StreamMark.Core.Parsing.MarkdownParser.Parse(seed), null)
            : Views.Workbench.PreviewPane.ReaderSelectionCopyQuery?.Invoke();
        var text = string.IsNullOrWhiteSpace(selection)
            ? Modules.Workspace.Services.MarkdownViewExtensions.PlainText(
                StreamMark.Core.Parsing.MarkdownParser.Parse(Vm.Markdown ?? string.Empty), null)
            : selection!;
        var clipboard = Root?.Host?.Window.Clipboard;
        try
        {
            if (clipboard is not null && await clipboard.SetTextAsync(text))
            {
                Vm.SetStatus(T(Lang.WorkbenchView.WorkbenchCopied));
                return;
            }
        }
        catch (Exception error)
        {
            CodeWF.Toolkit.Logging.Logger.Warn($"[Clipboard] {error}", error);
        }
        Vm.SetStatus(T(Lang.WorkbenchView.StatusShareUnavailable));
    }

    private async Task CopyDocumentAsync(SocialCopyTarget? platform)
    {
        var clipboard = Root?.Host?.Window.Clipboard;
        WorkbenchViewModel.PlatformCopyRequest? request = null;
        try
        {
                if (platform is not null)
            {
                request = Vm.PreparePlatformCopy(platform.Value);
            }

            if (clipboard is not null && (platform is null
                ? await clipboard.SetTextAsync(Vm.Markdown)
                : await clipboard.SetHtmlAsync(WorkbenchViewModel.BuildPlatformHtml(platform.Value, request!))))
            {
                if (platform == SocialCopyTarget.Wechat)
                {
                    SetWechatAuditStatus();
                }
                else
                {
                    Vm.SetStatus(platform is null ? T(Lang.WorkbenchView.WorkbenchCopied) : Vm.T(Lang.WorkbenchView.StatusCopiedHtmlToPlatformFormat, T(platform == SocialCopyTarget.Juejin ? Lang.WorkbenchView.CopyPlatformJuejin : Lang.WorkbenchView.CopyPlatformZhihu)));
                }
                return;
            }
        }
        catch (Exception error)
        {
            CodeWF.Toolkit.Logging.Logger.Warn($"[Clipboard] {error}", error);
        }
        Vm.SetStatus(T(Lang.WorkbenchView.StatusShareUnavailable));
    }

    private void SetWechatAuditStatus()
    {
        var report = Vex.Core.Export.WechatPublishAudit.Analyze(Vm.Markdown);
        Vm.SetStatus(report.HasWarnings
            ? Vm.T(Lang.WorkbenchView.WechatAuditSummaryFormat, report.ExternalLinks, report.RemoteImages, report.MermaidBlocks, report.MathBlocks, report.HtmlBlocks, report.WordCount)
            : T(Lang.WorkbenchView.WechatAuditClean));
    }

    private void OpenHelpUrl(string url)
    {
        if (!Vex.Core.Shell.ShellOpenService.Open(url))
        {
            Vm.SetStatus(T(Lang.WorkbenchView.ErrorMessageActionFailed));
        }
    }

    private void OnVmPropertyChanged(object? sender, PropertyChangedEventArgs e)    {
        if (e.PropertyName is nameof(WorkbenchViewModel.DraftWriteFailed) or nameof(WorkbenchViewModel.StatusBarVisible)) Invalidate();
        if (e.PropertyName is nameof(WorkbenchViewModel.IsHistoryVisible) or nameof(WorkbenchViewModel.HistoryVersion)) Invalidate();
        if (e.PropertyName == nameof(WorkbenchViewModel.RecoveryDrafts)) _noticeDrafts.Value = Vm.OtherDrafts;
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
            if (Vm.ShowEditor && Vm.PendingCaret is { } pending)
            {
                Vm.ClearPendingCaret();
                Root?.RequestAfterLayout(() => Vm.RestoreCaret(pending.Offset, pending.Length));
            }
            if (_layout.Value == "three" && FilesVisible && !_gitVisible.Peek()
                && (HostWindow?.ClientSize.Width ?? float.MaxValue) < 1250)
            {
                ToggleFileList();
                ShowToast(T(Lang.WorkbenchView.ToastFileNavCollapsed));
            }
        }
        if (e.PropertyName == nameof(WorkbenchViewModel.IsGitVisible))
        {
            _gitVisible.Value = Vm.IsGitVisible;
        }
        if (e.PropertyName == nameof(WorkbenchViewModel.FilePath))
        {
            _noticeDrafts.Value = Vm.IsGuiding ? [] : Vm.OtherDrafts;
            _noticeExternal.Value = false;
            _conflictVisible.Value = false;
        }
        if (e.PropertyName == nameof(WorkbenchViewModel.DraftDetectionVersion)) Invalidate();
        if (e.PropertyName is nameof(WorkbenchViewModel.FocusVersion) or nameof(WorkbenchViewModel.LanguageVersion) or nameof(WorkbenchViewModel.FilePath)
            or nameof(WorkbenchViewModel.IsGuiding) or nameof(WorkbenchViewModel.IsPresenting) or nameof(WorkbenchViewModel.IsWelcome)
            or nameof(WorkbenchViewModel.IsViewDetached))
        {
            Invalidate();
        }
        if (e.PropertyName is nameof(WorkbenchViewModel.GuideStep) or nameof(WorkbenchViewModel.GuideMode) or nameof(WorkbenchViewModel.IsGuiding))
        {
            Invalidate();
            if (Vm.IsGuiding && Vm.GuideMode == "live")
            {
                if (_activeGuideStep != Vm.GuideStep)
                {
                    _activeGuideStep = Vm.GuideStep;
                    RunGuideStepDemo();
                }
            }
            else
            {
                _activeGuideStep = -1;
                SetGuideTarget(null, null, "area");
                _guideActRun++;
                _guideActTimer?.Dispose();
                _guideGateTimer?.Dispose();
                _guideActTimer = _guideGateTimer = null;
                if (!Vm.IsGuiding && e.PropertyName == nameof(WorkbenchViewModel.IsGuiding)) RestoreGuideSession();
            }
            Root?.RequestAfterLayout(RecomputeSpotlight);
        }
    }
}
