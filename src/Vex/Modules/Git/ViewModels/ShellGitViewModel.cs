using System.Collections.ObjectModel;
using Avalonia.Controls.Notifications;
using Avalonia.Media;
using Avalonia.Media.Imaging;
using Avalonia.Threading;
using CodeWF.Toolkit.EventBus;
using ReactiveUI;
using SkiaSharp;
using Vex.Core.Messaging;
using Vex.Core.Models;
using Vex.Core.Services;
using Vex.Git;
using Vex.Modules.Shell.Services;

namespace Vex.Modules.Git.ViewModels;

public enum GitPanelTab
{
    Changes,
    History,
}

public enum GitDiffViewMode
{
    Unified,
    Split,
}

public enum GitImageDiffViewMode
{
    TwoUp,
    Swipe,
    OnionSkin,
    Difference,
}

public sealed record GitDiffRow(int? LeftNumber, int? RightNumber, char Sign, string Text, char Kind)
{
    public bool IsAdded => Kind == '+';
    public bool IsDeleted => Kind == '-';
    public bool IsContext => Kind == ' ';
    public string DisplaySign => Sign == '\0' ? string.Empty : Sign.ToString();
    public string LeftNumberText => LeftNumber?.ToString() ?? string.Empty;
    public string RightNumberText => RightNumber?.ToString() ?? string.Empty;
}

public sealed record GitDiffCell(int? Number, string Text, char Kind)
{
    public bool IsEmpty => Kind == 'e';
    public bool IsAdded => Kind == '+';
    public bool IsDeleted => Kind == '-';
    public bool IsContext => Kind == ' ';
    public string NumberText => Number?.ToString() ?? string.Empty;
}

public sealed record GitDiffPairRow(GitDiffCell Left, GitDiffCell Right);

public sealed record GitBranchRow(
    string Name,
    bool IsCurrent,
    string GroupName,
    string DateText,
    bool IsGroupHeader = false)
{
    public string Display => IsGroupHeader ? GroupName : Name;
}

public sealed record GitRepoRow(string Path, string Name, bool IsCurrent);

public sealed record GitBranchDialogResult(string Name, string BaseBranch);

public sealed record GitBranchDialogRequest(
    GitBranchDialogMode Mode,
    string InitialName,
    IReadOnlyList<string> Branches,
    string DefaultBranch,
    string CurrentBranch)
{
    public string? SelectedBase { get; set; }
}

public enum GitBranchDialogMode { Create, Rename }

public enum GitSyncKind { Push, Pull, Fetch, Publish }

public sealed class GitChangeItem : ReactiveObject
{
    private bool _checked;
    private bool _isSelected;

    public GitChangeItem(string path, GitChangeKind kind, string statusText, int linesAdded = -1, int linesDeleted = -1)
    {
        Path = path;
        Kind = kind;
        StatusText = statusText;
        LinesAdded = linesAdded;
        LinesDeleted = linesDeleted;
        var slash = path.LastIndexOf('/');
        Dir = slash >= 0 ? path[..(slash + 1)] : string.Empty;
        Name = slash >= 0 ? path[(slash + 1)..] : path;
        StatusLabel = kind switch
        {
            GitChangeKind.Added => "A",
            GitChangeKind.Deleted => "D",
            GitChangeKind.Modified => "M",
            GitChangeKind.Renamed => "R",
            GitChangeKind.Conflicted => "C",
            _ => "?",
        };
        Checked = kind != GitChangeKind.Untracked;
    }

    public string Path { get; }
    public string Dir { get; }
    public string Name { get; }
    public GitChangeKind Kind { get; }
    public string StatusLabel { get; }

        public bool Checked { get => _checked; set { this.RaiseAndSetIfChanged(ref _checked, value); } }

    public bool IsSelected { get => _isSelected; set { this.RaiseAndSetIfChanged(ref _isSelected, value); } }

        public bool IsModified => Kind == GitChangeKind.Modified || Kind == GitChangeKind.Renamed;
    public bool IsAdded => Kind == GitChangeKind.Added;
    public bool IsDeleted => Kind == GitChangeKind.Deleted;
    public bool IsUntracked => Kind == GitChangeKind.Untracked;

        public string StatusText { get; }

        public int LinesAdded { get; }
    public int LinesDeleted { get; }
    public bool HasLineStats => LinesAdded >= 0 && LinesDeleted >= 0;
    public string LinesAddedText => LinesAdded >= 0 ? $"+{LinesAdded}" : string.Empty;
    public string LinesDeletedText => LinesDeleted >= 0 ? $"−{LinesDeleted}" : string.Empty;

        public WorkspaceGitStatus Status => Kind switch
    {
        GitChangeKind.Added => WorkspaceGitStatus.New,
        GitChangeKind.Untracked => WorkspaceGitStatus.Untracked,
        GitChangeKind.Modified => WorkspaceGitStatus.Modified,
        GitChangeKind.Deleted => WorkspaceGitStatus.Deleted,
        GitChangeKind.Renamed => WorkspaceGitStatus.Renamed,
        GitChangeKind.Conflicted => WorkspaceGitStatus.Conflicted,
        _ => WorkspaceGitStatus.None,
    };
}

public sealed record GitCommitFileItem(string Path, string StatusLabel)
{
    public bool IsModified => StatusLabel is "M" or "R";
    public bool IsAdded => StatusLabel == "A";
    public bool IsDeleted => StatusLabel == "D";
    public bool IsUntracked => StatusLabel == "?";
}

public sealed class GitCommitItem
{
    public GitCommitItem(CommitInfo info, string timeText)
    {
        Sha = info.Sha;
        Subject = info.Message;
        Author = info.Author;
        TimeText = timeText;
        Tag = info.Tag;
    }

    public string Sha { get; }
    public string Subject { get; }
    public string Author { get; }
    public string TimeText { get; }
    public string? Tag { get; }

    public bool HasTag => !string.IsNullOrEmpty(Tag);

        public string MetaText => Author + " · " + TimeText;
}

public sealed class ShellGitViewModel : ReactiveObject
{
    private readonly IAppLocalizer _localizer;
    private readonly IShellToastPublisher _toasts;
    private readonly EditorPreferences _preferences;
    private readonly ICredentialStore _credentials;

    private string? _workspaceFolder;
    private GitService? _service;
    private GitPanelTab _tab = GitPanelTab.Changes;
    private bool _hasRepo;
    private string _branchName = string.Empty;
    private string? _remoteRawUrl;
    private int _ahead;
    private int _behind;
    private string? _lastSyncText;
    private string _filterText = string.Empty;
    private GitChangeItem? _selectedChange;
    private string _summary = string.Empty;
    private string _description = string.Empty;
    private GitDiffViewMode _diffMode = GitDiffViewMode.Unified;
    private bool _hideWhitespace;
    private IReadOnlyList<DiffHunk> _diffHunks = [];
    private IReadOnlyList<GitDiffRow> _unifiedRows = [];
    private IReadOnlyList<GitDiffPairRow> _splitRows = [];
    private int _diffAdded;
    private int _diffDeleted;
    private bool _hasDiffSelection;
    private GitCommitItem? _selectedCommit;
    private IReadOnlyList<GitCommitFileItem> _commitFiles = [];
    private GitCommitFileItem? _selectedCommitFile;
    private bool _hasCommitFileSelection;
    private string _commitSubject = string.Empty;
    private string _commitMeta = string.Empty;
    private int _commitAdded;
    private int _commitDeleted;
    private bool _isBusy;

        private bool IsBusy
    {
        get => _isBusy;
        set
        {
            if (_isBusy == value) return;
            _isBusy = value;
            this.RaisePropertyChanged(nameof(CanPush));
            this.RaisePropertyChanged(nameof(CanPull));
            this.RaisePropertyChanged(nameof(CanCommit));
            this.RaisePropertyChanged(nameof(CanSync));
            this.RaisePropertyChanged(nameof(CanManageBranch));
        }
    }

    public ShellGitViewModel(IAppLocalizer localizer, IShellToastPublisher toasts, EditorPreferences preferences, ICredentialStore credentials)
    {
        _localizer = localizer;
        _toasts = toasts;
        _preferences = preferences;
        _credentials = credentials;
        SetDiffModeCommand = new RelayCommand<string?>(SetDiffMode);
        SetImageDiffModeCommand = new RelayCommand<string?>(SetImageDiffMode);
        CreateTagCommand = new AsyncRelayCommand<string?>(CreateTagAsync);
        DiscardChangeCommand = new AsyncRelayCommand<GitChangeItem?>(async item => await DiscardChangeAsync(item));
        RenameBranchCommand = new AsyncRelayCommand<string?>(RenameBranchFromDialogAsync);
        DeleteBranchCommand = new AsyncRelayCommand<string?>(DeleteBranchFromDialogAsync);
        this.RaisePropertyChanged(nameof(DiscardChangeCommand));
        OpenChangeInExplorerCommand = new RelayCommand<GitChangeItem?>(RevealChange);
        OpenCommitFileInExplorerCommand = new RelayCommand<GitCommitFileItem?>(RevealCommitFile);
        _preferences.PropertyChanged += (_, args) =>
        {
            if (args.PropertyName is nameof(EditorPreferences.GitAutoCommit) or nameof(EditorPreferences.GitAutoCommitInterval))
            {
                SyncAutoCommitTimer();
            }
        };
        
        CodeWF.Toolkit.EventBus.EventBus.Default.Subscribe(this);
    }

        public Func<string?>? WorkspaceFolderProvider { get; set; }

        public Func<IReadOnlyList<string>>? WorkspaceRootsProvider { get; set; }

        public string? SelectedRepoRoot { get; private set; }

        public bool IsGitMode { get; private set; }

        private void ApplyWorkspaceRootChanged(string? newRoot)
    {
        if (string.IsNullOrWhiteSpace(newRoot)) return;
        var sameRoot = _workspaceFolder is not null && string.Equals(
            _workspaceFolder, newRoot,
            OperatingSystem.IsWindows() ? StringComparison.OrdinalIgnoreCase : StringComparison.Ordinal);
        if (sameRoot && _service is not null) return;

        SelectedRepoRoot = null;
        _workspaceFolder = newRoot;
        LastSyncText = null;
        SelectedCommit = null;
        BranchRows.Clear();
        if (!GitService.IsRepository(newRoot))
        {
            ResetState();
            return;
        }
        _ = RefreshAsync();
    }

    [EventHandler]
    public void ApplyDocumentFilesChanged(DocumentFilesChangedCommand command) =>
        ApplyWorkspaceRootChanged(command.WorkspaceRootPath);

        public Func<Task<string?>>? PatPrompt { get; set; }

        public Func<string, Task<bool>>? DiscardConfirm { get; set; }

        public Func<Task<string?>>? RemoteDialog { get; set; }

    public ObservableCollection<GitChangeItem> Changes { get; } = [];
    public ObservableCollection<GitCommitItem> History { get; } = [];

        public ObservableCollection<GitBranchRow> BranchRows { get; } = [];

        public ObservableCollection<GitRepoRow> OpenRepos { get; } = [];

        public const int HistoryPageSize = 30;

    private bool _isLoadingHistory;

        public bool HasMoreHistory { get; private set; }

        public async Task LoadMoreHistoryAsync()
    {
        if (_service is null || !HasRepo || _isLoadingHistory || !HasMoreHistory) return;
        _isLoadingHistory = true;
        try
        {
            var skip = History.Count;
            var batch = _service.History(skip, HistoryPageSize);
            foreach (var info in batch) History.Add(new GitCommitItem(info, FormatCommitTime(info.When)));
            HasMoreHistory = batch.Count >= HistoryPageSize;
            this.RaisePropertyChanged(nameof(HasMoreHistory));
        }
        catch (Exception ex)
        {
            CodeWF.Toolkit.Logging.Logger.Warn($"[ShellGitViewModel] {ex}", ex);
            HasMoreHistory = false;
            this.RaisePropertyChanged(nameof(HasMoreHistory));
        }
        finally
        {
            _isLoadingHistory = false;
        }
        await Task.CompletedTask;
    }
    public ObservableCollection<GitChangeItem> VisibleChanges { get; } = [];

    public GitPanelTab Tab
    {
        get => _tab;
        set
        {
            this.RaiseAndSetIfChanged(ref _tab, value);
            this.RaisePropertyChanged(nameof(IsChangesTab));
            this.RaisePropertyChanged(nameof(IsHistoryTab));
        }
    }

    public bool IsChangesTab => Tab == GitPanelTab.Changes;
    public bool IsHistoryTab => Tab == GitPanelTab.History;

    public void ShowChangesTab() => Tab = GitPanelTab.Changes;
    public void ShowHistoryTab() => Tab = GitPanelTab.History;

        public Action<string> RevealInExplorer { get; set; } = CodeWF.Toolkit.Core.FileExtensions.FileHelper.OpenFolderAndSelectFile;

        public RelayCommand<GitChangeItem?> OpenChangeInExplorerCommand { get; }

        public RelayCommand<GitCommitFileItem?> OpenCommitFileInExplorerCommand { get; }

    private void RevealChange(GitChangeItem? item)
    {
        if (item is null || _workspaceFolder is null) return;
        RevealPath(Path.Combine(_workspaceFolder, item.Path.Replace('/', System.IO.Path.DirectorySeparatorChar)));
    }

    private void RevealCommitFile(GitCommitFileItem? item)
    {
        if (item is null || _workspaceFolder is null) return;
        RevealPath(Path.Combine(_workspaceFolder, item.Path.Replace('/', System.IO.Path.DirectorySeparatorChar)));
    }

    private void RevealPath(string fullPath)
    {
        try
        {
            RevealInExplorer(fullPath);
        }
        catch (Exception ex) when (ex is FileNotFoundException or DirectoryNotFoundException)
        {
            
            _toasts.Publish(_localizer.Get(VexL.GitRevealMissingToast), Avalonia.Controls.Notifications.NotificationType.Warning);
        }
        catch (Exception ex)
        {
            CodeWF.Toolkit.Logging.Logger.Warn($"[ShellGitViewModel] {ex}", ex);
            _toasts.Publish(_localizer.Format(VexL.GitPushFailedFormat, LocalizeGitError(ex)), Avalonia.Controls.Notifications.NotificationType.Warning);
        }
    }

        public AsyncRelayCommand<string?> CreateTagCommand { get; }
    public AsyncRelayCommand<GitChangeItem?> DiscardChangeCommand { get; }
    public AsyncRelayCommand<string?> RenameBranchCommand { get; }
    public AsyncRelayCommand<string?> DeleteBranchCommand { get; }


        private string LocalizeGitError(Exception exception) => exception is GitServiceException service
        ? service.Code switch
        {
            GitServiceError.CommitIdentityMissing => _localizer.Get(VexL.GitErrorCommitIdentityMissing),
            GitServiceError.NoOriginRemote => _localizer.Get(VexL.GitErrorNoOriginRemote),
            GitServiceError.NonFastForward => _localizer.Get(VexL.GitErrorNonFastForward),
            GitServiceError.NoCommitsForTag => _localizer.Get(VexL.GitErrorNoCommitsForTag),
            GitServiceError.CommitNotFound => _localizer.Format(VexL.GitErrorCommitNotFoundFormat, service.Sha ?? string.Empty),
            _ => exception.Message
        }
        : exception.Message;

    private string _newTagName = string.Empty;
    private bool _tagAlsoPush = true;

        public string NewTagName { get => _newTagName; set => this.RaiseAndSetIfChanged(ref _newTagName, value); }

        public bool TagAlsoPush { get => _tagAlsoPush; set => this.RaiseAndSetIfChanged(ref _tagAlsoPush, value); }

        public void BranchManage() => _toasts.Publish(_localizer.Get(VexL.GitBranchManagementToast));

        public void PrepareTagFlyout(bool alsoPush)
    {
        NewTagName = string.Empty;
        TagAlsoPush = alsoPush;
    }

        public Task CreateTagHeadlessAsync(string? name)
    {
        TagAlsoPush = false;
        return CreateTagAsync(name);
    }

    private async Task CreateTagAsync(string? name)
    {
        if (_service is null || string.IsNullOrWhiteSpace(name))
        {
            _toasts.Publish(_localizer.Get(VexL.GitTagNameInvalid), Avalonia.Controls.Notifications.NotificationType.Warning);
            return;
        }
        var clean = name.Trim();
        if (!System.Text.RegularExpressions.Regex.IsMatch(clean, "^[A-Za-z0-9._-]+$"))
        {
            _toasts.Publish(_localizer.Get(VexL.GitTagNameInvalid), Avalonia.Controls.Notifications.NotificationType.Warning);
            return;
        }
        if (!_service.HasCommits())
        {
            _toasts.Publish(_localizer.Get(VexL.GitTagNoCommitToast), Avalonia.Controls.Notifications.NotificationType.Warning);
            return;
        }
        try
        {
            if (TagTargetSha is { } sha) _service.CreateTag(clean, sha); else _service.CreateTag(clean);
            TagTargetSha = null;
            _toasts.Publish(_localizer.Format(VexL.GitTagCreatedFormat, clean));
            NewTagName = string.Empty;
            if (TagAlsoPush)
            {
                await PushTagAsync(clean);
            }
        }
        catch (Exception ex)
        {
            CodeWF.Toolkit.Logging.Logger.Warn($"[ShellGitViewModel] {ex}", ex);
            _toasts.Publish(_localizer.Format(VexL.GitPushFailedFormat, LocalizeGitError(ex)), Avalonia.Controls.Notifications.NotificationType.Warning);
        }
    }

        public async Task PushTagAsync(string? name)
    {
        if (_service is null || !HasRemote || string.IsNullOrWhiteSpace(name)) return;
        IsBusy = true;
        try
        {
            var tag = name.Trim();
            await PushWithTagAsync(tag);
            _toasts.Publish(_localizer.Format(VexL.GitTagPushedFormat, tag));
            await RefreshAsync();
        }
        catch (Exception ex)
        {
            CodeWF.Toolkit.Logging.Logger.Warn($"[ShellGitViewModel] {ex}", ex);
            _toasts.Publish(_localizer.Format(VexL.GitPushFailedFormat, LocalizeGitError(ex)), Avalonia.Controls.Notifications.NotificationType.Warning);
        }
        finally
        {
            IsBusy = false;
        }
    }

    private async Task PushWithTagAsync(string tag)
    {
        var pat = IsHttpsRemote ? await ResolvePatAsync() : null;
        if (pat == null && IsHttpsRemote) return;
        var branch = BranchName;
        _service!.Push(pat ?? string.Empty, tag: tag);
        LastSyncText = DateTime.Now.ToString("HH:mm");
    }

        public string? ResolveStoredPat()
    {
        if (!IsHttpsRemote) return null;
        var host = _service?.RemoteCredentialHost();
        return string.IsNullOrEmpty(host) ? null : _credentials.GetPat(host);
    }

        public RelayCommand<string?> SetDiffModeCommand { get; }

        public void SetDiffMode(string? mode) => DiffMode = mode == "Split" ? GitDiffViewMode.Split : GitDiffViewMode.Unified;

    public bool HasRepo { get => _hasRepo; private set => this.RaiseAndSetIfChanged(ref _hasRepo, value); }

    public string BranchName { get => _branchName; private set => this.RaiseAndSetIfChanged(ref _branchName, value); }

    public string RepoName
    {
        get
        {
            if (RemoteUrl is { } url)
            {
                var match = new System.Text.RegularExpressions.Regex(@"/([^/]+?)(?:\.git)?$").Match(url.TrimEnd('/'));
                if (match.Success) return match.Groups[1].Value;
            }
            return _workspaceFolder is null ? string.Empty : System.IO.Path.GetFileName(_workspaceFolder.TrimEnd(System.IO.Path.DirectorySeparatorChar));
        }
    }

    public string? RemoteRawUrl { get => _remoteRawUrl; private set { this.RaiseAndSetIfChanged(ref _remoteRawUrl, value); this.RaisePropertyChanged(nameof(RepoName)); } }

    public string? RemoteUrl => GitService.NormalizeRemoteUrl(RemoteRawUrl);

    public bool HasRemote => RemoteRawUrl is not null;

    public bool IsSshRemote { get => _isSshRemote; private set => this.RaiseAndSetIfChanged(ref _isSshRemote, value); }
    private bool _isSshRemote;

        public string RemoteChipText => HasRemote ? "origin · " + (IsSshRemote ? "SSH" : "HTTPS") : string.Empty;

    public int Ahead { get => _ahead; private set { this.RaiseAndSetIfChanged(ref _ahead, value); this.RaisePropertyChanged(nameof(SyncChipText)); this.RaisePropertyChanged(nameof(HasSyncDelta)); RaiseSyncProps(); } }

    public int Behind { get => _behind; private set { this.RaiseAndSetIfChanged(ref _behind, value); this.RaisePropertyChanged(nameof(SyncChipText)); this.RaisePropertyChanged(nameof(HasSyncDelta)); RaiseSyncProps(); } }

    public bool HasSyncDelta => Ahead > 0 || Behind > 0;

    public string SyncChipText => (Ahead > 0 ? "↑" + Ahead + " " : string.Empty) + (Behind > 0 ? "↓" + Behind : string.Empty);

        public string? LastSyncText { get => _lastSyncText; private set => this.RaiseAndSetIfChanged(ref _lastSyncText, value); }

    public string LastSyncDisplay => LastSyncText ?? "—";

    private void RaiseLastSyncProps() => RaiseSyncProps();

    private double _leftColumnWidth = 300;

        public Avalonia.Controls.GridLength LeftColumnWidth
    {
        get => new(_leftColumnWidth);
        set
        {
            if (!value.IsAbsolute || !double.IsFinite(value.Value)) return;
            var clamped = Math.Clamp(value.Value, 260, 640);
            if (clamped == _leftColumnWidth) return;
            _leftColumnWidth = clamped;
            this.RaisePropertyChanged();
        }
    }

    private double _commitFileListWidth = 220;

        public Avalonia.Controls.GridLength CommitFileListWidth
    {
        get => new(_commitFileListWidth);
        set
        {
            if (!value.IsAbsolute || !double.IsFinite(value.Value)) return;
            var clamped = Math.Clamp(value.Value, 200, 440);
            if (clamped == _commitFileListWidth) return;
            _commitFileListWidth = clamped;
            this.RaisePropertyChanged();
        }
    }

    public string FilterText
    {
        get => _filterText;
        set
        {
            this.RaiseAndSetIfChanged(ref _filterText, value);
            RefreshVisibleChanges();
        }
    }

    private void RefreshVisibleChanges()
    {
        var keyword = _filterText.Trim();
        VisibleChanges.Clear();
        foreach (var change in Changes)
        {
            if (keyword.Length == 0 || change.Path.Contains(keyword, StringComparison.OrdinalIgnoreCase)) VisibleChanges.Add(change);
        }
        RaiseViewFlags();
    }

    public GitChangeItem? SelectedChange
    {
        get => _selectedChange;
        set
        {
            this.RaiseAndSetIfChanged(ref _selectedChange, value);
            foreach (var item in Changes) item.IsSelected = ReferenceEquals(item, value);
            LoadWorkdirDiff();
        }
    }

    public string Summary
    {
        get => _summary;
        set
        {
            this.RaiseAndSetIfChanged(ref _summary, value);
            this.RaisePropertyChanged(nameof(CanCommit));
        }
    }

    public string Description { get => _description; set => this.RaiseAndSetIfChanged(ref _description, value); }

    public int CheckedCount => Changes.Count(item => item.Checked);

    public bool CanCommit => CheckedCount > 0 && !string.IsNullOrWhiteSpace(Summary) && !_isBusy;

    public string CommitButtonText => _localizer.Format(VexL.GitCommitButton, CheckedCount, BranchName.Length == 0 ? "main" : BranchName);

        public bool AllChecked
    {
        get => Changes.Count > 0 && Changes.All(item => item.Checked);
        set
        {
            foreach (var item in Changes) item.Checked = value;
            this.RaisePropertyChanged(nameof(CheckedCount));
            this.RaisePropertyChanged(nameof(CanCommit));
            this.RaisePropertyChanged(nameof(CommitButtonText));
        }
    }

        public string DiffHeaderText
    {
        get
        {
            var rows = DiffMode == GitDiffViewMode.Unified ? UnifiedRows.Count : SplitRows.Count * 2;
            return "@@ -1," + (rows - DiffAdded) + " +1," + (rows - DiffDeleted) + " @@";
        }
    }

    public GitDiffViewMode DiffMode
    {
        get => _diffMode;
        set
        {
            this.RaiseAndSetIfChanged(ref _diffMode, value);
            this.RaisePropertyChanged(nameof(IsUnified));
            this.RaisePropertyChanged(nameof(IsSplit));
            RecomputeDiffView();
        }
    }

    public bool IsUnified => DiffMode == GitDiffViewMode.Unified;
    public bool IsSplit => DiffMode == GitDiffViewMode.Split;

    public bool HideWhitespace
    {
        get => _hideWhitespace;
        set
        {
            this.RaiseAndSetIfChanged(ref _hideWhitespace, value);
            RecomputeDiffView();
        }
    }

        public IReadOnlyList<GitDiffRow> UnifiedRows { get => _unifiedRows; private set => this.RaiseAndSetIfChanged(ref _unifiedRows, value); }

        public IReadOnlyList<GitDiffPairRow> SplitRows { get => _splitRows; private set => this.RaiseAndSetIfChanged(ref _splitRows, value); }

    public int DiffAdded { get => _diffAdded; private set => this.RaiseAndSetIfChanged(ref _diffAdded, value); }

    public int DiffDeleted { get => _diffDeleted; private set => this.RaiseAndSetIfChanged(ref _diffDeleted, value); }

        public bool HasDiffSelection
    {
        get => _hasDiffSelection;
        private set
        {
            this.RaiseAndSetIfChanged(ref _hasDiffSelection, value);
            this.RaisePropertyChanged(nameof(ShowChangeBlank));
            this.RaisePropertyChanged(nameof(ChangeBlankText));
        }
    }

    public GitCommitItem? SelectedCommit
    {
        get => _selectedCommit;
        set
        {
            this.RaiseAndSetIfChanged(ref _selectedCommit, value);
            HasDiffSelection = false;
            SelectedCommitFile = null;
            LoadCommitDetail();
        }
    }

        public string CommitSubject { get => _commitSubject; private set => this.RaiseAndSetIfChanged(ref _commitSubject, value); }

        public string CommitMeta { get => _commitMeta; private set => this.RaiseAndSetIfChanged(ref _commitMeta, value); }

    public int CommitAdded { get => _commitAdded; private set => this.RaiseAndSetIfChanged(ref _commitAdded, value); }

    public int CommitDeleted { get => _commitDeleted; private set => this.RaiseAndSetIfChanged(ref _commitDeleted, value); }

    public IReadOnlyList<GitCommitFileItem> CommitFiles { get => _commitFiles; private set => this.RaiseAndSetIfChanged(ref _commitFiles, value); }

    public GitCommitFileItem? SelectedCommitFile
    {
        get => _selectedCommitFile;
        set
        {
            this.RaiseAndSetIfChanged(ref _selectedCommitFile, value);
            LoadCommitFileDiff();
        }
    }

    public bool HasCommitFileSelection
    {
        get => _hasCommitFileSelection;
        private set
        {
            this.RaiseAndSetIfChanged(ref _hasCommitFileSelection, value);
            this.RaisePropertyChanged(nameof(ShowCommitFileBlank));
        }
    }

    public bool HasCommitDetail => SelectedCommit is not null;

    public bool CanPush => HasRemote && !_isBusy;
    public bool CanPull => HasRemote && !_isBusy;
    public bool CanSync => HasRepo && !_isBusy;
    public bool CanManageBranch => HasRepo && !_isBusy;

        public GitSyncKind SyncKind
    {
        get
        {
            if (!HasRemote) return GitSyncKind.Publish;
            if (Ahead > 0) return GitSyncKind.Push;
            if (Behind > 0) return GitSyncKind.Pull;
            return GitSyncKind.Fetch;
        }
    }

    public string SyncTitle => SyncKind switch
    {
        GitSyncKind.Push => _localizer.Get(VexL.GitSyncPushLabel) + " origin",
        GitSyncKind.Pull => _localizer.Get(VexL.GitSyncPullLabel) + " origin",
        GitSyncKind.Fetch => _localizer.Get(VexL.GitSyncFetchLabel) + " origin",
        _ => _localizer.Get(VexL.GitSyncPublishLabel),
    };

        public string SyncSubText => !HasRemote
        ? _localizer.Get(VexL.GitNoRemoteHint)
        : LastSyncText is null ? _localizer.Get(VexL.GitNeverFetched) : _localizer.Get(VexL.GitLastFetch) + " " + LastSyncText;

    public string SyncBadgeUp => Ahead > 0 ? "↑" + Ahead : string.Empty;
    public string SyncBadgeDown => Behind > 0 ? "↓" + Behind : string.Empty;
    public bool SyncIsPush => SyncKind == GitSyncKind.Push;
    public bool SyncIsPull => SyncKind == GitSyncKind.Pull;
    public bool SyncIsFetch => SyncKind == GitSyncKind.Fetch;
    public bool HasBadgeUp => SyncBadgeUp.Length > 0;
    public bool HasBadgeDown => SyncBadgeDown.Length > 0;

        public async Task SyncAsync()
    {
        switch (SyncKind)
        {
            case GitSyncKind.Push: await PushAsync(); break;
            case GitSyncKind.Pull: await PullAsync(); break;
            case GitSyncKind.Fetch: await FetchAsync(); break;
            case GitSyncKind.Publish: await OpenRemoteDialogAsync(); break;
        }
    }

        public async Task FetchAsync()
    {
        if (_service is null || !HasRemote || IsBusy) return;
        IsBusy = true;
        try
        {
            var pat = IsHttpsRemote ? await ResolvePatAsync() : null;
            
            await Task.Run(() => _service.Fetch(pat ?? string.Empty));
            LastSyncText = NowText();
            _toasts.Publish(_localizer.Get(VexL.GitFetchDoneToast));
            await RefreshAsync();
        }
        catch (Exception ex)
        {
            CodeWF.Toolkit.Logging.Logger.Warn($"[ShellGitViewModel] {ex}", ex);
            _toasts.Publish(_localizer.Format(VexL.GitPushFailedFormat, LocalizeGitError(ex)), Avalonia.Controls.Notifications.NotificationType.Warning);
        }
    }

        private string _branchFilter = string.Empty;
    public string BranchFilter
    {
        get => _branchFilter;
        set
        {
            if (_branchFilter == value) return;
            _branchFilter = value;
            RefreshBranchRows();
        }
    }

    private void RaiseSyncProps()
    {
        this.RaisePropertyChanged(nameof(SyncKind));
        this.RaisePropertyChanged(nameof(SyncTitle));
        this.RaisePropertyChanged(nameof(SyncSubText));
        this.RaisePropertyChanged(nameof(SyncBadgeUp));
        this.RaisePropertyChanged(nameof(SyncBadgeDown));
        this.RaisePropertyChanged(nameof(SyncIsPush));
        this.RaisePropertyChanged(nameof(SyncIsPull));
        this.RaisePropertyChanged(nameof(SyncIsFetch));
        this.RaisePropertyChanged(nameof(HasBadgeUp));
        this.RaisePropertyChanged(nameof(HasBadgeDown));
    }

    public bool HasChanges => Changes.Count > 0;

        public string ChangeCountText => _localizer.Format(VexL.GitChangeCount, Changes.Count);

    public bool IsCleanWorkdir => HasRepo && IsChangesTab && Changes.Count == 0;

    public bool IsHistoryEmpty => History.Count == 0;

    public bool IsCommitBlank => IsHistoryTab && !HasCommitDetail;

    public bool ShowCommitFileBlank => IsHistoryTab && HasCommitDetail && SelectedCommitFile is null;

        public bool ShowChangeBlank => IsChangesTab && SelectedChange is null;

    public string ChangeBlankText => _localizer.Get(VexL.GitSelectFileHint);

    public string DiffAddedText => "+" + DiffAdded;
    public string DiffDeletedText => "−" + DiffDeleted;
    public string CommitAddedText => "+" + CommitAdded;
    public string CommitDeletedText => "−" + CommitDeleted;

        public string CommitFileCountText => _localizer.Format(VexL.GitFileChangesCount, CommitFiles.Count);

    public string PushHint => !HasRemote
        ? _localizer.Get(VexL.GitNoRemoteHint)
        : Ahead > 0 ? _localizer.Format(VexL.GitAheadHint, Ahead) : _localizer.Get(VexL.GitSyncedHint);

        public bool HasDiffText => HasDiffSelection && (IsUnified ? UnifiedRows.Count > 0 : SplitRows.Count > 0);

    public bool HasCommitFileDiffText => HasCommitFileSelection && (IsUnified ? UnifiedRows.Count > 0 : SplitRows.Count > 0);

        public void Enter()
    {
        IsGitMode = true;
        this.RaisePropertyChanged(nameof(IsGitMode));
        var folder = SelectedRepoRoot ?? WorkspaceFolderProvider?.Invoke();
        _workspaceFolder = folder;
        _service = folder is null || !GitService.IsRepository(folder) ? null : new GitService(folder);
        RefreshBranchRows();
        RefreshOpenRepos();
        RefreshInBackground();
    }

        public void Exit()
    {
        StopAutoCommitTimer();
        IsGitMode = false;
        this.RaisePropertyChanged(nameof(IsGitMode));
        _service?.Dispose();
        _service = null;
    }

        private int _refreshEpoch;

    public async Task RefreshAsync()
    {
        
        _workspaceFolder ??= WorkspaceFolderProvider?.Invoke();
        if (_workspaceFolder is null)
        {
            HasRepo = false;
            ResetState();
            return;
        }
        
        var epoch = ++_refreshEpoch;
        var repoRoot = _workspaceFolder;
        GitSnapshot result;
        
        
        result = await Task.Run(() =>
        {
            try
            {
                var service = new GitService(repoRoot);
                var (branch, ahead, behind) = service.BranchState();
                return new GitSnapshot(
                    true, branch, ahead ?? 0, behind ?? 0, service.RemoteRawUrl(),
                    service.Changes(), service.History());
            }
            catch (Exception ex)
            {
                CodeWF.Toolkit.Logging.Logger.Warn($"[ShellGitViewModel] {ex}", ex);
                return new GitSnapshot(false, string.Empty, 0, 0, null, [], []);
            }
        });
        if (epoch != _refreshEpoch) return;
        
        if (result.HasRepo && repoRoot is not null)
        {
            if (ReferenceEquals(_service, null) || !_service.Owns(repoRoot))
            {
                _service?.Dispose();
                _service = new GitService(repoRoot);
            }
        }
        else
        {
            _service?.Dispose();
            _service = null;
        }
        
        
        await UiDispatch(() => ApplySnapshot(result));
        
        
        CodeWF.Toolkit.EventBus.EventBus.Default.Publish(new WorkspaceGitMutatedCommand(_workspaceFolder));
    }

    private void ApplySnapshot(GitSnapshot snapshot)
    {
        HasRepo = snapshot.HasRepo;
        if (!snapshot.HasRepo)
        {
            ResetState();
            return;
        }
        BranchName = snapshot.Branch;
        Ahead = snapshot.Ahead;
        Behind = snapshot.Behind;
        RemoteRawUrl = snapshot.RemoteRawUrl;
        IsSshRemote = snapshot.RemoteRawUrl is not null &&
            (snapshot.RemoteRawUrl.StartsWith("git@", StringComparison.OrdinalIgnoreCase) || snapshot.RemoteRawUrl.StartsWith("ssh://", StringComparison.OrdinalIgnoreCase));
        ReplaceAll(Changes, snapshot.Changes.Select(c => new GitChangeItem(c.Path, c.Kind, StatusTextOf(c.Kind), c.LinesAdded, c.LinesDeleted)));
        RefreshBranchRows();
        foreach (var item in Changes) item.PropertyChanged += ChangeItemPropertyChanged;
        this.RaisePropertyChanged(nameof(CheckedCount));
        this.RaisePropertyChanged(nameof(CanCommit));
        this.RaisePropertyChanged(nameof(CommitButtonText));
        RefreshVisibleChanges();
        
        SelectedChange = SelectedChange is { } current ? Changes.FirstOrDefault(item => item.Path == current.Path) : null;
        ReplaceAll(History, snapshot.History.Select(info => new GitCommitItem(info, FormatCommitTime(info.When))));
        
        HasMoreHistory = snapshot.History.Count >= HistoryPageSize;
        this.RaisePropertyChanged(nameof(HasMoreHistory));
        this.RaisePropertyChanged(nameof(RepoName));
        if (SelectedCommit is { } commit && !History.Any(item => item.Sha == commit.Sha)) SelectedCommit = null;
        RaiseViewFlags();
        SyncAutoCommitTimer();
    }

    private void ResetState()
    {
        _service?.Dispose();
        _service = null;
        BranchName = string.Empty;
        Ahead = 0;
        Behind = 0;
        RemoteRawUrl = null;
        IsSshRemote = false;
        ReplaceAll(Changes, []);
        ReplaceAll(History, []);
        VisibleChanges.Clear();
        SelectedChange = null;
        SelectedCommit = null;
        SelectedCommitFile = null;
        HasDiffSelection = false;
        HasCommitFileSelection = false;
        StopAutoCommitTimer();
        this.RaisePropertyChanged(nameof(CheckedCount));
        this.RaisePropertyChanged(nameof(CanCommit));
        this.RaisePropertyChanged(nameof(CommitButtonText));
        this.RaisePropertyChanged(nameof(RepoName));
        this.RaisePropertyChanged(nameof(PushHint));
    }

    private static void ReplaceAll<T>(ObservableCollection<T> collection, IEnumerable<T> items)
    {
        collection.Clear();
        foreach (var item in items) collection.Add(item);
    }

    private void ChangeItemPropertyChanged(object? sender, System.ComponentModel.PropertyChangedEventArgs args)
    {
        if (args.PropertyName is not nameof(GitChangeItem.Checked)) return;
        this.RaisePropertyChanged(nameof(CheckedCount));
        this.RaisePropertyChanged(nameof(CanCommit));
        this.RaisePropertyChanged(nameof(CommitButtonText));
        this.RaisePropertyChanged(nameof(AllChecked));
        this.RaisePropertyChanged(nameof(ShowWorkdirImageDiff));
        this.RaisePropertyChanged(nameof(ShowCommitImageDiff));
    }

        private readonly List<string> _recentBranches = [];
    private string _defaultBranchName = string.Empty;

        private void RefreshBranchRows()
    {
        var rows = ReplaceBranchRows(_service?.LocalBranches() ?? []);
        this.RaisePropertyChanged(nameof(BranchName));
    }

    private List<GitBranchRow> ReplaceBranchRows(IReadOnlyList<Vex.Git.GitService.LocalBranchInfo> branches)
    {
        var current = _service is null ? string.Empty : CurrentBranchName();
        if (_defaultBranchName.Length == 0 || branches.All(b => b.Name != _defaultBranchName))
        {
            _defaultBranchName = branches.FirstOrDefault(b => b.Name is "main" or "master")?.Name
                ?? branches.FirstOrDefault()?.Name ?? string.Empty;
        }

        var rows = new List<GitBranchRow>();
        var filter = BranchFilter.Trim();
        void AddHeader(string title) => rows.Add(new GitBranchRow(string.Empty, false, title, string.Empty, IsGroupHeader: true));
        void AddBranch(Vex.Git.GitService.LocalBranchInfo b, string group)
        {
            
            if (filter.Length > 0 && !b.Name.Contains(filter, StringComparison.OrdinalIgnoreCase)) return;
            rows.Add(new GitBranchRow(b.Name, b.IsCurrent, group,
                b.LastCommitTime is { } time ? FormatCommitTime(time) : string.Empty, IsGroupHeader: false));
        }

        var handled = new HashSet<string>(StringComparer.Ordinal);
        var def = branches.FirstOrDefault(b => b.Name == _defaultBranchName);
        if (def is not null) { AddHeader(_localizer.Get(VexL.GitBranchGroupDefault)); AddBranch(def, _defaultBranchName); handled.Add(def.Name); }
        var recent = _recentBranches.Where(n => n != _defaultBranchName && branches.Any(b => b.Name == n)).ToList();
        if (recent.Count > 0) AddHeader(_localizer.Get(VexL.GitBranchGroupRecent));
        foreach (var name in recent) { var b = branches.First(x => x.Name == name); AddBranch(b, "recent"); handled.Add(name); }
        var others = branches.Where(b => !handled.Contains(b.Name)).ToList();
        if (others.Count > 0) AddHeader(_localizer.Get(VexL.GitBranchGroupOther));
        foreach (var b in others) AddBranch(b, "other");

        ReplaceAll(BranchRows, rows);
        return rows;
    }

        public string CurrentBranchName() => _service is null
        ? string.Empty
        : _service.LocalBranches().FirstOrDefault(b => b.IsCurrent)?.Name ?? string.Empty;

        private void RefreshOpenRepos()
    {
        var roots = WorkspaceRootsProvider?.Invoke() ?? [];
        var rows = roots.Where(GitService.IsRepository)
            .Select(r => new GitRepoRow(r, Path.GetFileName(r.TrimEnd(Path.DirectorySeparatorChar))!, string.Equals(r, _workspaceFolder, StringComparison.OrdinalIgnoreCase)))
            .ToList();
        if (rows.Count == 0 && _workspaceFolder is not null && GitService.IsRepository(_workspaceFolder))
        {
            rows.Add(new GitRepoRow(_workspaceFolder, Path.GetFileName(_workspaceFolder.TrimEnd(Path.DirectorySeparatorChar))!, true));
        }
        ReplaceAll(OpenRepos, rows);
        this.RaisePropertyChanged(nameof(RepoChipName));
    }

        public string RepoChipName => _workspaceFolder is null ? string.Empty : Path.GetFileName(_workspaceFolder.TrimEnd(Path.DirectorySeparatorChar));

    internal string StatusTextOf(GitChangeKind kind) => kind switch
    {
        GitChangeKind.Added => _localizer.Get(VexL.GitStatusAdded),
        GitChangeKind.Deleted => _localizer.Get(VexL.GitStatusDeleted),
        GitChangeKind.Modified => _localizer.Get(VexL.GitStatusModified),
        GitChangeKind.Renamed => _localizer.Get(VexL.GitBadgeRenamed),
        GitChangeKind.Conflicted => _localizer.Get(VexL.GitBadgeConflicted),
        _ => _localizer.Get(VexL.GitStatusUntracked),
    };

        public async Task InitRepositoryAsync()
    {
        var folder = WorkspaceFolderProvider?.Invoke();
        if (string.IsNullOrWhiteSpace(folder) || !Directory.Exists(folder))
        {
            _toasts.Publish(_localizer.Get(VexL.GitNeedFolderToast), Avalonia.Controls.Notifications.NotificationType.Warning);
            return;
        }
        try
        {
            GitService.InitRepository(folder);
        }
        catch (Exception ex)
        {
            CodeWF.Toolkit.Logging.Logger.Warn($"[ShellGitViewModel] {ex}", ex);
            _toasts.Publish(_localizer.Format(VexL.GitCommitFailedFormat, LocalizeGitError(ex)), Avalonia.Controls.Notifications.NotificationType.Warning);
            return;
        }
        _workspaceFolder = folder;
        _service = new GitService(folder);
        _toasts.Publish(_localizer.Get(VexL.GitInitToast));
        await RefreshAsync();
    }

        public async Task SaveRemoteAsync(string? url)
    {
        if (_service is null) return;
        var value = url?.Trim() ?? string.Empty;
        if (!IsValidRemoteUrl(value))
        {
            _toasts.Publish(_localizer.Get(VexL.GitRemoteUrlError), Avalonia.Controls.Notifications.NotificationType.Warning);
            return;
        }
        try
        {
            _service.SetRemote(value);
            try { _service.TrackOrigin(); }
            catch {  }
        }
        catch (Exception ex)
        {
            CodeWF.Toolkit.Logging.Logger.Warn($"[ShellGitViewModel] {ex}", ex);
            _toasts.Publish(_localizer.Format(VexL.GitPushFailedFormat, LocalizeGitError(ex)), Avalonia.Controls.Notifications.NotificationType.Warning);
            return;
        }
        _toasts.Publish(_localizer.Format(VexL.GitRemoteSavedFormat, value.StartsWith("git@") || value.StartsWith("ssh://") ? "SSH" : "HTTPS"));
        await RefreshAsync();
    }

        public static bool IsValidRemoteUrl(string url) =>
        System.Text.RegularExpressions.Regex.IsMatch(url, @"^https?://\S+$", System.Text.RegularExpressions.RegexOptions.IgnoreCase)
        || System.Text.RegularExpressions.Regex.IsMatch(url, @"^git@\S+:\S+")
        || System.Text.RegularExpressions.Regex.IsMatch(url, @"^ssh://\S+$", System.Text.RegularExpressions.RegexOptions.IgnoreCase);

    

        public Func<GitBranchDialogRequest, Task<GitBranchDialogResult?>>? BranchNameDialog { get; set; }

        public Func<IReadOnlyList<string>, Task<string?>>? MergeDialog { get; set; }

        public Func<string, Task<bool>>? BranchDeleteConfirm { get; set; }

        public string? TagTargetSha { get; private set; }

        public GitBranchRow? SelectedBranchRow { get; set; }
        public void CopyBranchNameToast(string name) => _toasts.Publish(_localizer.Get(VexL.GitBranchCopiedToast).Replace("{0}", name));


        public event EventHandler? TagFlyoutRequested;

    public void RequestTagFlyout(bool alsoPush, string? sha)
    {
        PrepareTagFlyout(alsoPush, sha);
        TagFlyoutRequested?.Invoke(this, EventArgs.Empty);
    }

        public void RequestCreateTagFlyout() => RequestTagFlyout(false, null);

        public void RequestPushTagFlyout() => RequestTagFlyout(true, null);

        public void PrepareTagFlyout(bool alsoPush, string? targetSha)
    {
        PrepareTagFlyout(alsoPush);
        TagTargetSha = targetSha;
    }

        public async Task SwitchBranchAsync(string? name)
    {
        if (_service is null || string.IsNullOrWhiteSpace(name) || name == BranchName) return;
        try
        {
            _service.CheckoutBranch(name);
            TrackRecentBranch(name);
            _toasts.Publish(_localizer.Get(VexL.GitBranchSwitchedFormat).Replace("{0}", name));
            await RefreshAsync();
        }
        catch (Exception ex)
        {
            CodeWF.Toolkit.Logging.Logger.Warn($"[ShellGitViewModel] {ex}", ex);
            _toasts.Publish(_localizer.Format(VexL.GitPushFailedFormat, LocalizeGitError(ex)), Avalonia.Controls.Notifications.NotificationType.Warning);
        }
    }

        public async Task ShowNewBranchDialogAsync() => await CreateBranchFromDialogAsync();

    public async Task CreateBranchFromDialogAsync()
    {
        if (_service is null || BranchNameDialog is null) return;
        var sources = _service.LocalBranches().Select(b => b.Name).ToList();
        var request = new GitBranchDialogRequest(GitBranchDialogMode.Create, string.Empty, sources, _defaultBranchName, BranchName);
        var dialogResult = await BranchNameDialog.Invoke(request);
        if (dialogResult is null || string.IsNullOrWhiteSpace(dialogResult.Name)) return;
        var baseBranch = dialogResult.BaseBranch;
        try
        {
            _service.CreateBranch(dialogResult.Name, baseBranch);
            TrackRecentBranch(dialogResult.Name);
            _toasts.Publish(_localizer.Get(VexL.GitBranchCreatedFormat).Replace("{0}", dialogResult.Name));
            await RefreshAsync();
        }
        catch (Exception ex)
        {
            CodeWF.Toolkit.Logging.Logger.Warn($"[ShellGitViewModel] {ex}", ex);
            _toasts.Publish(_localizer.Format(VexL.GitPushFailedFormat, LocalizeGitError(ex)), Avalonia.Controls.Notifications.NotificationType.Warning);
        }
    }

        public async Task RenameBranchFromDialogAsync(string? oldName)
    {
        if (_service is null || string.IsNullOrWhiteSpace(oldName) || BranchNameDialog is null) return;
        var request = new GitBranchDialogRequest(GitBranchDialogMode.Rename, oldName, [], string.Empty, oldName);
        var dialogResult = await BranchNameDialog.Invoke(request);
        if (dialogResult is null || string.IsNullOrWhiteSpace(dialogResult.Name) || dialogResult.Name == oldName) return;
        try
        {
            _service.RenameBranch(oldName, dialogResult.Name);
            _toasts.Publish(_localizer.Get(VexL.GitBranchRenamedFormat).Replace("{0}", dialogResult.Name));
            await RefreshAsync();
        }
        catch (Exception ex)
        {
            CodeWF.Toolkit.Logging.Logger.Warn($"[ShellGitViewModel] {ex}", ex);
            _toasts.Publish(_localizer.Format(VexL.GitPushFailedFormat, LocalizeGitError(ex)), Avalonia.Controls.Notifications.NotificationType.Warning);
        }
    }

        public async Task DeleteBranchFromDialogAsync(string? name)
    {
        if (_service is null || string.IsNullOrWhiteSpace(name)) return;
        if (BranchDeleteConfirm is not null && !await BranchDeleteConfirm.Invoke(name)) return;
        try
        {
            _service.DeleteBranch(name, force: false);
            _toasts.Publish(_localizer.Get(VexL.GitBranchDeletedFormat).Replace("{0}", name));
            await RefreshAsync();
        }
        catch (Exception ex)
        {
            CodeWF.Toolkit.Logging.Logger.Warn($"[ShellGitViewModel] {ex}", ex);
            _toasts.Publish(_localizer.Format(VexL.GitPushFailedFormat, LocalizeGitError(ex)), Avalonia.Controls.Notifications.NotificationType.Warning);
        }
    }

        public async Task MergeFromDialogAsync()
    {
        if (_service is null || MergeDialog is null) return;
        var others = _service.LocalBranches().Where(b => !b.IsCurrent).Select(b => b.Name).ToList();
        if (others.Count == 0)
        {
            _toasts.Publish(_localizer.Get(VexL.GitMergeNoSourceToast), Avalonia.Controls.Notifications.NotificationType.Warning);
            return;
        }
        var source = await MergeDialog.Invoke(others);
        if (string.IsNullOrWhiteSpace(source)) return;
        try
        {
            var result = _service.MergeBranchInto(source);
            if (result == "up-to-date") _toasts.Publish(_localizer.Get(VexL.GitMergeUpToDateToast));
            else _toasts.Publish(_localizer.Format(VexL.GitMergeDoneFormat, source, CurrentBranchName()));
            await RefreshAsync();
        }
        catch (GitServiceException ex) when (ex.Code == GitServiceError.MergeConflicts)
        {
            _toasts.Publish(_localizer.Get(ex.Code), Avalonia.Controls.Notifications.NotificationType.Warning);
        }
        catch (Exception ex)
        {
            CodeWF.Toolkit.Logging.Logger.Warn($"[ShellGitViewModel] {ex}", ex);
            _toasts.Publish(_localizer.Format(VexL.GitPushFailedFormat, LocalizeGitError(ex)), Avalonia.Controls.Notifications.NotificationType.Warning);
        }
    }

        public async Task SwitchRepoAsync(string? rootPath)
    {
        if (string.IsNullOrWhiteSpace(rootPath) || !GitService.IsRepository(rootPath)) return;
        if (_workspaceFolder is not null && string.Equals(_workspaceFolder, rootPath, OperatingSystem.IsWindows() ? StringComparison.OrdinalIgnoreCase : StringComparison.Ordinal)) return;
        _workspaceFolder = rootPath;
        _service?.Dispose();
        _service = new GitService(rootPath);
        _toasts.Publish(_localizer.Get(VexL.GitRepoSwitchedFormat).Replace("{0}", Path.GetFileName(rootPath.TrimEnd(Path.DirectorySeparatorChar))));
        await RefreshAsync();
    }

    private void TrackRecentBranch(string name)
    {
        _recentBranches.Remove(name);
        _recentBranches.Insert(0, name);
        if (_recentBranches.Count > 5) _recentBranches.RemoveRange(5, _recentBranches.Count - 5);
    }

        public void ShowBranchPlaceholder() => _toasts.Publish(_localizer.Get(VexL.GitBranchManagementToast));

        public async Task OpenRemoteDialogAsync()
    {
        if (RemoteDialog is null) return;
        var url = await RemoteDialog.Invoke();
        if (string.IsNullOrWhiteSpace(url)) return;
        await SaveRemoteAsync(url);
    }

        public async Task DiscardChangeAsync(GitChangeItem? item)
    {
        if (_service is null || item is null) return;
        var path = item.Path;
        if (DiscardConfirm is not null && !await DiscardConfirm(path)) return;
        try
        {
            _service.Discard(path);
            _toasts.Publish(_localizer.Get(VexL.GitDiscardedToast));
            await RefreshAsync();
        }
        catch (Exception ex)
        {
            CodeWF.Toolkit.Logging.Logger.Warn($"[ShellGitViewModel] {ex}", ex);
            _toasts.Publish(_localizer.Format(VexL.GitCommitFailedFormat, LocalizeGitError(ex)), Avalonia.Controls.Notifications.NotificationType.Warning);
        }
    }

    public async Task CommitAsync()
    {
        if (_service is null || !CanCommit) return;
        var paths = Changes.Where(item => item.Checked).Select(item => item.Path).ToArray();
        if (_service.HasIdentityGap && !string.IsNullOrWhiteSpace(_preferences.GitUserName) && !string.IsNullOrWhiteSpace(_preferences.GitUserEmail))
        {
            _service.EnsureIdentity(_preferences.GitUserName, _preferences.GitUserEmail);
        }
        var message = Summary.Trim();
        var description = Description.Trim();
        if (description.Length > 0) message += "\n\n" + description;
        IsBusy = true;
        try
        {
            var sha = _service.CommitPaths(paths, message).Sha[..7];
            _toasts.Publish(_localizer.Get(VexL.GitCommittedToast) + " · " + Summary.Trim());
            Summary = string.Empty;
            Description = string.Empty;
            Tab = GitPanelTab.Changes;
            await RefreshAsync();
        }
        catch (Exception ex)
        {
            CodeWF.Toolkit.Logging.Logger.Warn($"[ShellGitViewModel] {ex}", ex);
            _toasts.Publish(_localizer.Format(VexL.GitCommitFailedFormat, LocalizeGitError(ex)), Avalonia.Controls.Notifications.NotificationType.Warning);
        }
        finally
        {
            IsBusy = false;
        }
    }

        public async Task PushAsync()
    {
        if (_service is null) return;
        if (!HasRemote || Ahead == 0)
        {
            _toasts.Publish(_localizer.Get(VexL.GitPushNothingToast));
            return;
        }
        IsBusy = true;
        try
        {
            var pat = await ResolvePatAsync();
            if (pat == null && IsHttpsRemote)
            {
                return; 
            }
            var branch = BranchName;
            
            await Task.Run(() => _service.Push(pat ?? string.Empty, branch: branch));
            LastSyncText = NowText();
            _toasts.Publish(_localizer.Format(VexL.GitPushToastFormat, branch));
            await RefreshAsync();
        }
        catch (Exception ex)
        {
            CodeWF.Toolkit.Logging.Logger.Warn($"[ShellGitViewModel] {ex}", ex);
            _toasts.Publish(_localizer.Format(VexL.GitPushFailedFormat, LocalizeGitError(ex)), Avalonia.Controls.Notifications.NotificationType.Warning);
        }
        finally
        {
            IsBusy = false;
        }
    }

        public async Task PullAsync()
    {
        if (_service is null || !HasRemote) return;
        IsBusy = true;
        try
        {
            var pat = IsHttpsRemote ? await ResolvePatAsync() : null;
            if (pat == null && IsHttpsRemote)
            {
                return; 
            }
            var pulled = await Task.Run(() => _service.PullFastForward(pat));
            if (pulled > 0)
            {
                LastSyncText = NowText();
                _toasts.Publish(_localizer.Format(VexL.GitPullMergedFormat, pulled));
                await RefreshAsync();
            }
            else
            {
                LastSyncText = NowText();
                _toasts.Publish(_localizer.Get(VexL.GitPullUpToDate));
            }
        }
        catch (Exception ex)
        {
            CodeWF.Toolkit.Logging.Logger.Warn($"[ShellGitViewModel] {ex}", ex);
            _toasts.Publish(_localizer.Format(VexL.GitPullFailedFormat, LocalizeGitError(ex)), Avalonia.Controls.Notifications.NotificationType.Warning);
        }
        finally
        {
            IsBusy = false;
        }
    }

    private bool IsHttpsRemote => HasRemote && !IsSshRemote;

        private async Task<string?> ResolvePatAsync()
    {
        if (IsSshRemote) return string.Empty;
        var host = _service?.RemoteCredentialHost();
        if (host is null) return string.Empty;
        if (_credentials.GetPat(host) is { } stored) return stored;
        if (PatPrompt is null) return null;
        var answer = await PatPrompt.Invoke();
        if (string.IsNullOrWhiteSpace(answer)) return null;
        var (token, remember) = DecodePatAnswer(answer);
        if (string.IsNullOrWhiteSpace(token)) return null;
        if (remember)
        {
            try { _credentials.SavePat(host, token); }
            catch {  }
        }
        return token;
    }

        public static string EncodePatAnswer(string token, bool remember) => token + "\n" + (remember ? "1" : "0");

    private static (string Token, bool Remember) DecodePatAnswer(string combined)
    {
        var newline = combined.LastIndexOf('\n');
        if (newline < 0) return (combined, false);
        return (combined[..newline], combined[(newline + 1)..] == "1");
    }

    private void LoadWorkdirDiff()
    {
        ClearImageDiff();
        if (_service is null || SelectedChange is not { } change)
        {
            _diffHunks = [];
            HasDiffSelection = false;
            RecomputeDiffView();
            return;
        }
        HasDiffSelection = true;
        var workdirDiff = _service.TextDiff(change.Path);
        if (workdirDiff is null && GitService.IsImageDiffPath(change.Path))
        {
            
            LoadImageDiff(change.Path, _service.OpenImageStreams(change.Path));
            _diffHunks = [];
        }
        else
        {
            _diffHunks = workdirDiff?.Hunks ?? NoticeHunks(change.Path);
        }
        RecomputeDiffView();
    }

    private void LoadCommitDetail()
    {
        if (_service is null || SelectedCommit is not { } commit)
        {
            CommitFiles = [];
            CommitSubject = string.Empty;
            CommitMeta = string.Empty;
            CommitAdded = 0;
            CommitDeleted = 0;
            return;
        }
        var sha = commit.Sha;
        var changes = _service.CommitChanges(sha);
        CommitFiles = changes.Select(c => new GitCommitFileItem(c.Path, c.Kind switch
        {
            GitChangeKind.Added => "A",
            GitChangeKind.Deleted => "D",
            GitChangeKind.Renamed => "R",
            _ => "M",
        })).ToList();
        this.RaisePropertyChanged(nameof(CommitFileCountText));
        CommitSubject = commit.Subject + (commit.Tag is { } tag ? "  " + tag : string.Empty);
        CommitMeta = commit.Author + " · " + commit.TimeText + " · " + commit.Sha;
        var (added, deleted) = CommitStats(sha, changes);
        CommitAdded = added;
        CommitDeleted = deleted;
        this.RaisePropertyChanged(nameof(CommitAddedText));
        this.RaisePropertyChanged(nameof(CommitDeletedText));
        if (CommitFiles.Count > 0) SelectedCommitFile = CommitFiles[0];
        this.RaisePropertyChanged(nameof(HasCommitDetail));
    }

        private (int Added, int Deleted) CommitStats(string sha, IReadOnlyList<CommitFileChange> changes)
    {
        int added = 0, deleted = 0;
        foreach (var change in changes)
        {
            var diff = _service?.CommitTextDiff(sha, change.Path);
            if (diff is null) continue;
            foreach (var hunk in diff.Hunks)
            {
                foreach (var line in hunk.Lines)
                {
                    if (line.Kind == '+') added++;
                    else if (line.Kind == '-') deleted++;
                }
            }
        }
        return (added, deleted);
    }

    private void LoadCommitFileDiff()
    {
        ClearImageDiff();
        if (_service is null || SelectedCommit is not { } commit || SelectedCommitFile is not { } file)
        {
            _diffHunks = [];
            HasCommitFileSelection = false;
            HasDiffSelection = false;
            RecomputeDiffView();
            return;
        }
        HasCommitFileSelection = true;
        HasDiffSelection = true;
        var commitDiff = _service.CommitTextDiff(commit.Sha, file.Path);
        if (commitDiff is null && GitService.IsImageDiffPath(file.Path))
        {
            
            LoadImageDiff(file.Path, _service.OpenCommitImageStreams(commit.Sha, file.Path));
            _diffHunks = [];
        }
        else
        {
            _diffHunks = commitDiff?.Hunks ?? NoticeHunks(file.Path);
        }
        RecomputeDiffView();
    }

        private IReadOnlyList<DiffHunk> NoticeHunks(string path) =>
        [new DiffHunk(string.Empty, [new DiffLine('+', _localizer.Get(
            DocumentTextExtractor.IsConvertiblePath(path) ? VexL.GitDocumentDiffFailedNote : VexL.GitBinaryFileNote))])];

    

    private bool _isImageDiff;
        public bool IsImageDiff
    {
        get => _isImageDiff;
        set
        {
            if (_isImageDiff == value) return;
            this.RaiseAndSetIfChanged(ref _isImageDiff, value);
            this.RaisePropertyChanged(nameof(ShowWorkdirImageDiff));
            this.RaisePropertyChanged(nameof(ShowCommitImageDiff));
        }
    }

    public bool ShowWorkdirImageDiff => IsImageDiff && IsChangesTab;
    public bool ShowCommitImageDiff => IsImageDiff && IsHistoryTab;

    private GitImageDiffViewMode _imageDiffMode = GitImageDiffViewMode.TwoUp;

        public GitImageDiffViewMode ImageDiffMode
    {
        get => _imageDiffMode;
        set
        {
            if (_imageDiffMode == value) return;
            this.RaiseAndSetIfChanged(ref _imageDiffMode, value);
            this.RaisePropertyChanged(nameof(IsTwoUp));
            this.RaisePropertyChanged(nameof(IsSwipe));
            this.RaisePropertyChanged(nameof(IsOnionSkin));
            this.RaisePropertyChanged(nameof(IsDifference));
            this.RaisePropertyChanged(nameof(IsSwipeOrOnion));
        }
    }

        public RelayCommand<string?> SetImageDiffModeCommand { get; }

        public void SetImageDiffMode(string? mode)
    {
        ImageDiffMode = mode switch
        {
            "Swipe" => GitImageDiffViewMode.Swipe,
            "OnionSkin" => GitImageDiffViewMode.OnionSkin,
            "Difference" => GitImageDiffViewMode.Difference,
            _ => GitImageDiffViewMode.TwoUp,
        };
    }

    public bool IsTwoUp => ImageDiffMode == GitImageDiffViewMode.TwoUp;
    public bool IsSwipe => ImageDiffMode == GitImageDiffViewMode.Swipe;
    public bool IsOnionSkin => ImageDiffMode == GitImageDiffViewMode.OnionSkin;
    public bool IsDifference => ImageDiffMode == GitImageDiffViewMode.Difference;
    public bool IsSwipeOrOnion => ImageDiffMode is GitImageDiffViewMode.Swipe or GitImageDiffViewMode.OnionSkin;

    private double _imageDiffSlider = 50;

        public double ImageDiffSlider
    {
        get => _imageDiffSlider;
        set
        {
            if (_imageDiffSlider == value) return;
            this.RaiseAndSetIfChanged(ref _imageDiffSlider, value);
            this.RaisePropertyChanged(nameof(OnionOpacity));
        }
    }

        public double OnionOpacity => Math.Clamp(ImageDiffSlider / 100.0, 0, 1);

    private IImage? _diffImage;

        public IImage? DiffImage { get => _diffImage; set => this.RaiseAndSetIfChanged(ref _diffImage, value); }

    private IImage? _normalizedOldImage;

        public IImage? NormalizedOldImage { get => _normalizedOldImage; set => this.RaiseAndSetIfChanged(ref _normalizedOldImage, value); }

    private IImage? _normalizedNewImage;

        public IImage? NormalizedNewImage { get => _normalizedNewImage; set => this.RaiseAndSetIfChanged(ref _normalizedNewImage, value); }

    private string _oldImageMeta = string.Empty;

        public string OldImageMeta { get => _oldImageMeta; set => this.RaiseAndSetIfChanged(ref _oldImageMeta, value); }

    private string _newImageMeta = string.Empty;

        public string NewImageMeta { get => _newImageMeta; set => this.RaiseAndSetIfChanged(ref _newImageMeta, value); }

    private IImage? _oldImage;
    public IImage? OldImage { get => _oldImage; set => this.RaiseAndSetIfChanged(ref _oldImage, value); }

    private IImage? _newImage;
    public IImage? NewImage { get => _newImage; set => this.RaiseAndSetIfChanged(ref _newImage, value); }

    private string _imageDiffInfo = string.Empty;
    public string ImageDiffInfo { get => _imageDiffInfo; set => this.RaiseAndSetIfChanged(ref _imageDiffInfo, value); }

        private int _imageDiffEpoch;

    private void ClearImageDiff()
    {
        _imageDiffEpoch++;
        IsImageDiff = false;
        (OldImage as IDisposable)?.Dispose();
        (NewImage as IDisposable)?.Dispose();
        (DiffImage as IDisposable)?.Dispose();
        OldImage = null;
        NewImage = null;
        DiffImage = null;
        OldImageMeta = string.Empty;
        NewImageMeta = string.Empty;
        ImageDiffInfo = string.Empty;
    }

        private void LoadImageDiff(string path, (Stream? Old, Stream? New) streams)
    {
        _imageDiffEpoch++;
        var epoch = _imageDiffEpoch;
        
        var uiScheduler = UiSchedulerOrNull();
        IsImageDiff = true;
        var oldBytes = ReadAllBytes(streams.Old);
        var newBytes = ReadAllBytes(streams.New);
        if (oldBytes is null && newBytes is null)
        {
            ClearImageDiff();
            return;
        }
        _ = Task.Run(() =>
        {
            
            var oldSide = DecodeImageSide(oldBytes);
            var newSide = DecodeImageSide(newBytes);
            var normalizedOldBitmap = NormalizeToCanvas(oldSide.Pixels, newSide.Pixels);
            var normalizedNewBitmap = NormalizeToCanvas(newSide.Pixels, oldSide.Pixels);
            var diffBitmap = BlendDifference(normalizedOldBitmap, normalizedNewBitmap);
            return (oldSide, newSide,
                ToImage(normalizedOldBitmap), ToImage(normalizedNewBitmap), ToImage(diffBitmap),
                oldSide.Pixels is { } oldPixels ? SideInfo(oldPixels, oldBytes?.Length ?? 0) : string.Empty,
                newSide.Pixels is { } newPixels ? SideInfo(newPixels, newBytes?.Length ?? 0) : string.Empty,
                BuildImageDiffInfo(oldSide, newSide, oldBytes, newBytes));
        }).ContinueWith(t =>
        {
            if (epoch != _imageDiffEpoch) return; 
            var (oldSide, newSide, normalizedOld, normalizedNew, diff, oldMeta, newMeta, info) = t.Result;
            (OldImage as IDisposable)?.Dispose();
            (NewImage as IDisposable)?.Dispose();
            (DiffImage as IDisposable)?.Dispose();
            (NormalizedOldImage as IDisposable)?.Dispose();
            (NormalizedNewImage as IDisposable)?.Dispose();
            OldImage = oldSide.Image;
            NewImage = newSide.Image;
            NormalizedOldImage = normalizedOld;
            NormalizedNewImage = normalizedNew;
            DiffImage = diff;
            OldImageMeta = oldMeta;
            NewImageMeta = newMeta;
            ImageDiffInfo = info;
        }, CancellationToken.None, TaskContinuationOptions.OnlyOnRanToCompletion, uiScheduler ?? TaskScheduler.Default);
    }

        private static TaskScheduler? UiSchedulerOrNull()
    {
        try
        {
            return SynchronizationContext.Current is null ? null : TaskScheduler.FromCurrentSynchronizationContext();
        }
        catch (Exception ex)
        {
            CodeWF.Toolkit.Logging.Logger.Warn($"[ShellGitViewModel] {ex}", ex);
            return null;
        }
    }

    private sealed record ImageSideInfo(IImage? Image, SKBitmap? Pixels, byte[] Bytes);

    private static ImageSideInfo DecodeImageSide(byte[]? bytes)
    {
        if (bytes is null || bytes.Length == 0) return new(null, null, []);
        IImage? image = null;
        try
        {
            using var stream = new MemoryStream(bytes);
            image = new Bitmap(stream);
        }
        catch (Exception ex)
        {
            CodeWF.Toolkit.Logging.Logger.Warn($"[ShellGitViewModel] {ex}", ex);
            
        }
        return new(image, SKBitmap.Decode(bytes), bytes);
    }

    private string BuildImageDiffInfo(ImageSideInfo oldSide, ImageSideInfo newSide, byte[]? oldBytes, byte[]? newBytes)
    {
        var parts = new List<string>();
        if (oldSide.Image is null && newSide.Image is not null) parts.Add(_localizer.Get(VexL.GitImageDiffAdded));
        else if (oldSide.Image is not null && newSide.Image is null) parts.Add(_localizer.Get(VexL.GitImageDiffDeleted));
        if (oldSide.Pixels is { } o && newSide.Pixels is { } n)
        {
            var same = o.Width == n.Width && o.Height == n.Height && BytesEqual(o.Bytes, n.Bytes);
            parts.Add(_localizer.Get(same ? VexL.GitImageDiffSamePixels : VexL.GitImageDiffChangedPixels));
            if (oldBytes is { Length: > 0 } && newBytes is { Length: > 0 })
            {
                
                var deltaKiB = (newBytes.Length - oldBytes.Length) / 1024.0;
                var percent = newBytes.Length * 100.0 / oldBytes.Length;
                parts.Add($"Diff: {(deltaKiB >= 0 ? "+" : string.Empty)}{deltaKiB:0.#} KiB ({percent:0}%)");
            }
        }
        else
        {
            
            if (oldSide.Pixels is { } oldOnly) parts.Add(SideInfo(oldOnly, oldBytes?.Length ?? 0));
            if (newSide.Pixels is { } newOnly) parts.Add(SideInfo(newOnly, newBytes?.Length ?? 0));
        }
        return string.Join("  ·  ", parts);
    }

        private static SKBitmap? NormalizeToCanvas(SKBitmap? source, SKBitmap? other)
    {
        if (source is null) return null;
        var width = Math.Max(source.Width, other?.Width ?? 0);
        var height = Math.Max(source.Height, other?.Height ?? 0);
        if (width == source.Width && height == source.Height) return source;
        using var surface = SKSurface.Create(new SKImageInfo(width, height));
        var canvas = surface.Canvas;
        canvas.Clear(SKColors.Transparent);
        canvas.DrawBitmap(source, 0, 0);
        using var snapshot = surface.Snapshot();
        return SKBitmap.FromImage(snapshot);
    }

        private static SKBitmap? BlendDifference(SKBitmap? oldBitmap, SKBitmap? newBitmap)
    {
        if (oldBitmap is null || newBitmap is null) return null;
        using var surface = SKSurface.Create(new SKImageInfo(oldBitmap.Width, oldBitmap.Height));
        var canvas = surface.Canvas;
        canvas.Clear(SKColors.Transparent);
        canvas.DrawBitmap(oldBitmap, 0, 0);
        using var paint = new SKPaint { BlendMode = SKBlendMode.Difference };
        canvas.DrawBitmap(newBitmap, 0, 0, paint);
        using var snapshot = surface.Snapshot();
        return SKBitmap.FromImage(snapshot);
    }

        private static IImage? ToImage(SKBitmap? bitmap)
    {
        if (bitmap is null) return null;
        try
        {
            using var data = bitmap.Encode(SKEncodedImageFormat.Png, 100);
            using var stream = new MemoryStream();
            data.SaveTo(stream);
            stream.Position = 0;
            return new Bitmap(stream);
        }
        catch (Exception ex)
        {
            CodeWF.Toolkit.Logging.Logger.Warn($"[ShellGitViewModel] {ex}", ex);
            return null;
        }
    }

    private static string SideInfo(SKBitmap pixels, int bytes) =>
        $"{pixels.Width}×{pixels.Height} · {bytes / 1024.0:0.#} KB";

    private static bool BytesEqual(ReadOnlySpan<byte> a, ReadOnlySpan<byte> b) => a.SequenceEqual(b);

    private static byte[]? ReadAllBytes(Stream? stream)
    {
        if (stream is null) return null;
        using var memory = new MemoryStream();
        using (stream) stream.CopyTo(memory);
        return memory.ToArray();
    }

        private void RaiseViewFlags()
    {
        this.RaisePropertyChanged(nameof(HasChanges));
        this.RaisePropertyChanged(nameof(ChangeCountText));
        this.RaisePropertyChanged(nameof(IsCleanWorkdir));
        this.RaisePropertyChanged(nameof(IsHistoryEmpty));
        this.RaisePropertyChanged(nameof(IsCommitBlank));
        this.RaisePropertyChanged(nameof(ShowCommitFileBlank));
        this.RaisePropertyChanged(nameof(ShowChangeBlank));
        this.RaisePropertyChanged(nameof(ChangeBlankText));
        this.RaisePropertyChanged(nameof(PushHint));
        this.RaisePropertyChanged(nameof(CanPush));
        this.RaisePropertyChanged(nameof(CanPull));
        this.RaisePropertyChanged(nameof(AllChecked));
        this.RaisePropertyChanged(nameof(ShowWorkdirImageDiff));
        this.RaisePropertyChanged(nameof(ShowCommitImageDiff));
    }

        private void RecomputeDiffView()
    {
        var rows = new List<(char Kind, string Text)>();
        foreach (var hunk in _diffHunks)
        {
            foreach (var line in hunk.Lines)
            {
                if (_hideWhitespace && line.Kind != ' ' && string.IsNullOrWhiteSpace(line.Text)) continue;
                rows.Add((line.Kind, line.Text));
            }
        }
        int added = 0, deleted = 0;
        foreach (var (kind, _) in rows)
        {
            if (kind == '+') added++;
            else if (kind == '-') deleted++;
        }
        DiffAdded = added;
        DiffDeleted = deleted;

        if (DiffMode == GitDiffViewMode.Unified)
        {
            var unified = new List<GitDiffRow>();
            int left = 1, right = 1;
            foreach (var (kind, text) in rows)
            {
                int? lno = null, rno = null;
                if (kind == '+') rno = right++;
                else if (kind == '-') lno = left++;
                else { lno = left++; rno = right++; }
                unified.Add(new GitDiffRow(lno, rno, kind == ' ' ? '\0' : kind, text, kind));
            }
            UnifiedRows = unified;
            SplitRows = [];
        }
        else
        {
            var split = new List<GitDiffPairRow>();
            var pairs = SplitPairs(rows);
            int left = 1, right = 1;
            foreach (var (del, add, ctx) in pairs)
            {
                if (ctx is { } context)
                {
                    var cell = new GitDiffCell(left++, context, ' ');
                    split.Add(new GitDiffPairRow(cell, new GitDiffCell(right++, context, ' ')));
                }
                else
                {
                    var leftCell = del is { } d ? new GitDiffCell(left++, d, '-') : new GitDiffCell(null, string.Empty, 'e');
                    var rightCell = add is { } a ? new GitDiffCell(right++, a, '+') : new GitDiffCell(null, string.Empty, 'e');
                    split.Add(new GitDiffPairRow(leftCell, rightCell));
                }
            }
            SplitRows = split;
            UnifiedRows = [];
        }
        this.RaisePropertyChanged(nameof(DiffHeaderText));
        this.RaisePropertyChanged(nameof(HasDiffText));
        this.RaisePropertyChanged(nameof(HasCommitFileDiffText));
        
        this.RaisePropertyChanged(nameof(ShowChangeBlank));
        this.RaisePropertyChanged(nameof(ChangeBlankText));
        this.RaisePropertyChanged(nameof(ShowCommitFileBlank));
        this.RaisePropertyChanged(nameof(DiffAddedText));
        this.RaisePropertyChanged(nameof(DiffDeletedText));
    }

        private static IReadOnlyList<(string? Del, string? Add, string? Ctx)> SplitPairs(IReadOnlyList<(char Kind, string Text)> rows)
    {
        var pairs = new List<(string?, string?, string?)>();
        var i = 0;
        while (i < rows.Count)
        {
            if (rows[i].Kind == '-')
            {
                var dels = new List<string>();
                var adds = new List<string>();
                while (i < rows.Count && rows[i].Kind == '-') dels.Add(rows[i++].Text);
                while (i < rows.Count && rows[i].Kind == '+') adds.Add(rows[i++].Text);
                var n = Math.Max(dels.Count, adds.Count);
                for (var k = 0; k < n; k++)
                {
                    pairs.Add((k < dels.Count ? dels[k] : null, k < adds.Count ? adds[k] : null, null));
                }
            }
            else if (rows[i].Kind == '+')
            {
                pairs.Add((null, rows[i++].Text, null));
            }
            else
            {
                pairs.Add((null, null, rows[i++].Text));
            }
        }
        return pairs;
    }

        public string FormatCommitTime(DateTimeOffset when)
    {
        var local = when.ToLocalTime();
        var today = DateTimeOffset.Now;
        if (local.Date == today.Date) return local.ToString("HH:mm");
        if (local.Date == today.AddDays(-1).Date) return _localizer.Get(VexL.GitYesterday) + " " + local.ToString("HH:mm");
        return local.ToString("MM-dd HH:mm");
    }

    private static string NowText() => DateTime.Now.ToString("HH:mm");

    

    private DispatcherTimer? _autoCommitTimer;

    private void SyncAutoCommitTimer()
    {
        if (!_hasRepo || !_preferences.GitAutoCommit)
        {
            StopAutoCommitTimer();
            return;
        }
        StartAutoCommitTimer();
    }

        private void StartAutoCommitTimer()
    {
        StopAutoCommitTimer();
        _autoCommitTimer = new DispatcherTimer { Interval = TimeSpan.FromMinutes(Math.Max(1, _preferences.GitAutoCommitInterval)) };
        _autoCommitTimer.Tick += async (_, _) => await AutoCommitTickAsync();
        _autoCommitTimer.Start();
    }

    private void StopAutoCommitTimer()
    {
        _autoCommitTimer?.Stop();
        _autoCommitTimer = null;
    }

        public async Task AutoCommitTickAsync()
    {
        if (_service is null || !HasRepo || Changes.Count == 0) return;
        var template = _preferences.GitAutoCommitMessage;
        var message = template.Replace("{date}", DateTime.Now.ToString("HH:mm"), StringComparison.Ordinal);
        try
        {
            var commit = _service.CommitAll(message);
            if (commit is null) return;
            _toasts.Publish(_localizer.Get(VexL.GitAutoCommitToast) + " · " + commit.MessageShort);
            await RefreshAsync();
        }
        catch (Exception ex)
        {
            CodeWF.Toolkit.Logging.Logger.Warn($"[ShellGitViewModel] {ex}", ex);
            _toasts.Publish(_localizer.Format(VexL.GitCommitFailedFormat, LocalizeGitError(ex)), Avalonia.Controls.Notifications.NotificationType.Warning);
        }
    }

        private void RefreshInBackground() => RefreshAsync().ContinueWith(t => _ = t.Exception, TaskScheduler.Default);

        public Func<Action, Task> UiDispatch { get; set; } =
        action => Avalonia.Threading.Dispatcher.UIThread.InvokeAsync(action).GetTask();
}

internal sealed record GitSnapshot(
    bool HasRepo,
    string Branch,
    int Ahead,
    int Behind,
    string? RemoteRawUrl,
    IReadOnlyList<ChangeEntry> Changes,
    IReadOnlyList<CommitInfo> History);
