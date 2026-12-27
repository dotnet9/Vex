using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Threading.Tasks;
using AwAUI.Mvvm;
using Vex.Core.Services;
using Vex.Git;
using Vex.Services;

namespace Vex.Modules.Workspace.ViewModels;

public sealed class GitViewModel : ObservableObject
{
    private readonly I18nService _i18n;
    private GitService? _git;
    private string? _repoPath;
    private readonly Vex.Git.ICredentialStore _credentials = Vex.Git.CredentialStoreFactory.Create();
    private readonly Dictionary<string, bool> _checkedByPath = new(StringComparer.Ordinal);
    private int _historySkip;
    private readonly IAppSettingsStore _settings;
    private List<string> _recentRepos = [];
    private List<string> _recentBranches = [];
    private const int MaxRecentRepos = 5;
    private const int MaxRecentBranches = 5;

    public IReadOnlyList<string> RecentBranches => _recentBranches;

    public GitViewModel(I18nService i18n, IAppSettingsStore? settings = null)
    {
        _i18n = i18n;
        _settings = settings ?? AppSettingsStore.Shared;
        _recentRepos = _settings.Current.GitRecentRepos is { } stored ? [.. stored] : [];
        _recentBranches = _settings.Current.GitRecentBranches is { } storedBranches ? [.. storedBranches] : [];
    }

    public bool HasRepo { get; private set; }

    public string? Folder { get; private set; }

    public string? RepoRoot => _repoPath;

    public string? SetupError { get; private set; }

    public string RepoName { get; private set; } = string.Empty;

    public string Branch { get; private set; } = string.Empty;

    public string? RemoteLabel { get; private set; }

    public int? AheadBy { get; private set; }

    public int? BehindBy { get; private set; }

    public string Tab { get; private set; } = "changes";

    public string Filter { get; private set; } = string.Empty;

    public IReadOnlyList<GitChangeRow> Changes { get; private set; } = Array.Empty<GitChangeRow>();

    public IReadOnlyList<GitChangeRow> FilteredChanges { get; private set; } = Array.Empty<GitChangeRow>();

    public IReadOnlyList<GitCommitRow> History { get; private set; } = Array.Empty<GitCommitRow>();

    public string? SelectedChangePath { get; private set; }

    public string? SelectedCommitSha { get; private set; }

    public string? SelectedCommitFilePath { get; private set; }

    public IReadOnlyList<GitCommitFileRow> CommitFiles { get; private set; } = Array.Empty<GitCommitFileRow>();

    public TextDiff? CurrentDiff { get; private set; }

    public int Version { get; private set; }

    public int SyncVersion { get; private set; }

    public string? SyncMessage { get; private set; }

    private DateTime? _lastSync;
    public string? LastSync => _lastSync?.ToString("t", _i18n.FormatCulture);

    public int CheckedCount => Changes.Count(item => item.Checked);

    public bool NeedsCredentials { get; private set; }

    public string? CredentialHost { get; private set; }

    public bool HasMoreHistory { get; private set; }

    public IReadOnlyList<string> RecentRepos => _recentRepos;

    public bool HasRecentRepos => _recentRepos.Count > 0;

    public Func<string, bool> RecentRepoPersistFilter { get; set; } = static path => !IsEphemeralPath(path);

    private string ResolvePat()
    {
        var host = RemoteHost();
        if (host is { } stored)
        {
            var saved = _credentials.GetPat(stored);
            if (string.IsNullOrWhiteSpace(saved) is false)
            {
                return saved;
            }
        }
        return Environment.GetEnvironmentVariable("VEX_GIT_PAT") ?? string.Empty;
    }

    public string? RemoteHost()
    {
        var url = _git?.RemoteRawUrl();
        if (string.IsNullOrWhiteSpace(url))
        {
            return null;
        }
        if (url.StartsWith("http", StringComparison.OrdinalIgnoreCase))
        {
            try
            {
                return new Uri(url).Host;
            }
            catch (UriFormatException)
            {
                return null;
            }
        }
        var at = url.LastIndexOf('@');
        if (at >= 0)
        {
            var tail = url[(at + 1)..];
            var colon = tail.IndexOf(':');
            return colon > 0 ? tail[..colon] : tail;
        }
        return null;
    }

    private static bool IsAuthError(string message)
    {
        return message.Contains("401", StringComparison.Ordinal)
            || message.Contains("403", StringComparison.Ordinal)
            || message.Contains("authentication", StringComparison.OrdinalIgnoreCase)
            || message.Contains("unauthorized", StringComparison.OrdinalIgnoreCase)
            || message.Contains("could not read Username", StringComparison.OrdinalIgnoreCase)
            || message.Contains("credentials", StringComparison.OrdinalIgnoreCase);
    }

    private bool ReportSyncFailure(Exception exception, string failedFormatKey)
    {
        CodeWF.Toolkit.Logging.Logger.Warn($"[GitViewModel] {exception}", exception);
        if (IsAuthError(exception.Message))
        {
            NeedsCredentials = true;
            CredentialHost = RemoteHost();
            RaisePropertyChanged(nameof(NeedsCredentials));
            SyncMessage = T("Lang.GitViewModel.GitPatTitle") + " · " + (CredentialHost ?? string.Empty);
        }
        else
        {
            SyncMessage = _i18n.T(failedFormatKey, LocalizeError(exception));
        }
        RaisePropertyChanged(nameof(SyncMessage));
        return false;
    }

    private string LocalizeError(Exception exception)
    {
        if (exception is not GitServiceException service) return exception.Message;
        return service.Code switch
        {
            GitServiceError.CommitIdentityMissing => Vex.Git.Lang.T(Vex.Git.Lang.Errors.CommitIdentityMissing),
            GitServiceError.NoOriginRemote => Vex.Git.Lang.T(Vex.Git.Lang.Errors.NoOriginRemote),
            GitServiceError.NonFastForward => Vex.Git.Lang.T(Vex.Git.Lang.Errors.NonFastForward),
            GitServiceError.NoCommitsForTag => Vex.Git.Lang.T(Vex.Git.Lang.Errors.NoCommitsForTag),
            GitServiceError.CommitNotFound => Vex.Git.Lang.T(Vex.Git.Lang.Errors.CommitNotFoundFormat, service.Sha ?? string.Empty),
            GitServiceError.BranchNotFound => Vex.Git.Lang.T(Vex.Git.Lang.Errors.BranchNotFoundFormat, service.Sha ?? string.Empty),
            GitServiceError.BranchIsCurrent => Vex.Git.Lang.T(Vex.Git.Lang.Errors.BranchIsCurrent),
            GitServiceError.MergeConflicts => Vex.Git.Lang.T(Vex.Git.Lang.Errors.MergeConflictsFormat, service.Sha ?? string.Empty),
            _ => service.Message,
        };
    }

    public string? SaveCredential(string pat)
    {
        if (string.IsNullOrWhiteSpace(pat))
        {
            return T("Lang.GitViewModel.GitPatTitle");
        }
        if (CredentialHost is { } host)
        {
            try
            {
                _credentials.SavePat(host, pat);
            }
            catch (Exception exception)
            {
                CodeWF.Toolkit.Logging.Logger.Warn($"[GitViewModel] {exception}", exception);
                return LocalizeError(exception);
            }
        }
        NeedsCredentials = false;
        RaisePropertyChanged(nameof(NeedsCredentials));
        return null;
    }

    public void DismissCredentialPrompt()
    {
        NeedsCredentials = false;
        RaisePropertyChanged(nameof(NeedsCredentials));
    }

    public async Task<bool> PushAsync()
    {
        if (_git is null)
        {
            return false;
        }
        try
        {
            var pat = ResolvePat();
            await Task.Run(() => _git.Push(pat));
            _lastSync = DateTime.Now;
            Refresh();
            SyncVersion++;
            RaisePropertyChanged(nameof(SyncVersion));
            return true;
        }
        catch (Exception exception)
        {
            return ReportSyncFailure(exception, "Lang.GitViewModel.GitPushFailedFormat");
        }
    }

    public async Task<bool> PullAsync()
    {
        if (_git is null)
        {
            return false;
        }
        try
        {
            var pat = ResolvePat();
            await Task.Run(() => _git.PullFastForward(pat));
            _lastSync = DateTime.Now;
            Refresh();
            SyncVersion++;
            RaisePropertyChanged(nameof(SyncVersion));
            return true;
        }
        catch (Exception exception)
        {
            return ReportSyncFailure(exception, "Lang.GitViewModel.GitPullFailedFormat");
        }
    }

    public bool CreateTagForCurrentRepo(string name) => CreateTag(name, null) is null;

    public string? CreateTag(string name, string? sha)
    {
        if (_git is null) return T(Lang.GitViewModel.GitErrorNoRepository);
        if (string.IsNullOrWhiteSpace(name) || name.StartsWith('.') || name.EndsWith('.') ||
            name.Contains("..", StringComparison.Ordinal) || name.EndsWith(".lock", StringComparison.OrdinalIgnoreCase)
            || name.Any(character => !char.IsLetterOrDigit(character) && character is not ('.' or '_' or '-')))
            return T(Lang.GitViewModel.GitTagNameInvalid);
        try
        {
            if (!_git.HasCommits()) return T(Lang.GitViewModel.GitTagNoCommits);
            if (sha is null) _git.CreateTag(name);
            else _git.CreateTag(name, sha);
            Refresh();
            return null;
        }
        catch (Exception exception)
        {
            CodeWF.Toolkit.Logging.Logger.Warn($"[GitViewModel] {exception}", exception);
            return LocalizeError(exception);
        }
    }

    public string? PushTag(string name)
    {
        if (_git is null)
        {
            return T("Lang.GitViewModel.GitErrorNoRepository");
        }
        try
        {
            _git.Push(ResolvePat(), tag: name);
            Refresh();
            return null;
        }
        catch (Exception exception)
        {
            CodeWF.Toolkit.Logging.Logger.Warn($"[GitViewModel] {exception}", exception);
            return LocalizeError(exception);
        }
    }

    public string? DiscardChange(string path)
    {
        if (_git is null)
        {
            return T("Lang.GitViewModel.GitErrorNoRepository");
        }
        try
        {
            _git.Discard(path);
            Refresh();
            return null;
        }
        catch (Exception exception)
        {
            CodeWF.Toolkit.Logging.Logger.Warn($"[GitViewModel] {exception}", exception);
            return LocalizeError(exception);
        }
    }

    public bool AutoCommitEnabled => _autoCommitEnabled;

    public int AutoCommitIntervalMinutes => _autoCommitIntervalMinutes;

    public string AutoCommitMessage => _autoCommitMessage;

    public string IdentityName { get; private set; } = string.Empty;

    public string IdentityEmail { get; private set; } = string.Empty;

    public int IdentityVersion { get; private set; }

    public event Action<string>? AutoCommitCompleted;

    private System.Threading.Timer? _autoCommitTimer;
    private bool _autoCommitEnabled;
    private int _autoCommitIntervalMinutes = 10;
    private string _autoCommitMessage = "chore: auto commit {date}";

    public void LoadIdentity()
    {
        if (_git is null)
        {
            IdentityName = string.Empty;
            IdentityEmail = string.Empty;
        }
        else
        {
            try
            {
                var (name, email) = _git.Identity();
                IdentityName = name;
                IdentityEmail = email;
            }
            catch (Exception error)
            {
                CodeWF.Toolkit.Logging.Logger.Warn($"[Git.Identity] {error}", error);
                IdentityName = string.Empty;
                IdentityEmail = string.Empty;
            }
        }
        IdentityVersion++;
        RaisePropertyChanged(nameof(IdentityName));
        RaisePropertyChanged(nameof(IdentityEmail));
        RaisePropertyChanged(nameof(IdentityVersion));
    }

    public string? SaveIdentity(string name, string email)
    {
        if (_git is null) return T(Lang.GitViewModel.GitErrorNoRepository);
        name = name.Trim();
        email = email.Trim();
        if (name.Length == 0 || email.Length == 0) return T(Lang.GitViewModel.GitPrefIdentityInvalid);
        try
        {
            _git.SetIdentity(name, email);
        }
        catch (Exception error)
        {
            CodeWF.Toolkit.Logging.Logger.Warn($"[Git.Identity] {error}", error);
            return error.Message;
        }
        LoadIdentity();
        return null;
    }

    public void SetAutoCommitSettings(bool enabled, int intervalMinutes, string messageTemplate)
    {
        _autoCommitEnabled = enabled;
        _autoCommitIntervalMinutes = Math.Max(1, intervalMinutes);
        _autoCommitMessage = string.IsNullOrWhiteSpace(messageTemplate)
            ? "chore: auto commit {date}" : messageTemplate.Trim();
        RaisePropertyChanged(nameof(AutoCommitEnabled));
        RaisePropertyChanged(nameof(AutoCommitIntervalMinutes));
        RaisePropertyChanged(nameof(AutoCommitMessage));
        SyncAutoCommitTimer();
    }

    private void SyncAutoCommitTimer()
    {
        _autoCommitTimer?.Dispose();
        _autoCommitTimer = null;
        if (!_autoCommitEnabled || !HasRepo) return;
        var interval = TimeSpan.FromMinutes(_autoCommitIntervalMinutes);
        _autoCommitTimer = new System.Threading.Timer(async _ => await AutoCommitTickAsync(), null, interval, interval);
    }

    public async Task AutoCommitTickAsync()
    {
        var git = _git;
        if (git is null || !_autoCommitEnabled) return;
        try
        {
            var hasChanges = await Task.Run(() => git.Changes().Count > 0);
            if (!hasChanges) return;
            var message = _autoCommitMessage.Replace("{date}", DateTime.Now.ToString("HH:mm"), StringComparison.Ordinal);
            var commit = await Task.Run(() => git.CommitAll(message));
            if (commit is null) return;
            AutoCommitCompleted?.Invoke(T(Lang.GitViewModel.GitAutoCommitToast) + " · " + commit.Message.Split('\n')[0]);
        }
        catch (Exception error)
        {
            CodeWF.Toolkit.Logging.Logger.Warn($"[Git.AutoCommit] {error}", error);
        }
    }

    public IReadOnlyList<GitService.LocalBranchInfo> LocalBranches()
    {
        if (_git is null)
        {
            return Array.Empty<GitService.LocalBranchInfo>();
        }
        try
        {
            return _git.LocalBranches();
        }
        catch (GitServiceException exception)
        {
            CodeWF.Toolkit.Logging.Logger.Warn($"[GitViewModel] {exception}", exception);
            SyncMessage = exception.Message;
            RaisePropertyChanged(nameof(SyncMessage));
            return Array.Empty<GitService.LocalBranchInfo>();
        }
    }

    public string BranchDate(GitService.LocalBranchInfo branch) => FormatBranchTime(branch.LastCommitTime);

    private string FormatBranchTime(DateTimeOffset? when)
    {
        if (when is null) return string.Empty;
        var local = when.Value.ToLocalTime();
        var days = (DateTimeOffset.Now.Date - local.Date).Days;
        if (days <= 0) return local.ToString("t", _i18n.FormatCulture);
        if (days == 1) return T(Lang.GitViewModel.GitYesterday) + " " + local.ToString("t", _i18n.FormatCulture);
        if (days < 7) return _i18n.T(Lang.GitPane.GitBranchDaysAgoFormat, days);
        if (days < 14) return T(Lang.GitPane.GitBranchLastWeek);
        return local.ToString("d", _i18n.FormatCulture);
    }

    public string? ApplyBranch(string action, string source, string name)
    {
        if (action is "create" or "rename" && string.IsNullOrWhiteSpace(name)) return T(Lang.GitViewModel.GitBranchNameInvalid);
        try
        {
            return action switch
            {
                "checkout" => CheckoutBranch(source),
                "create" => CreateBranch(name, source),
                "rename" => RenameBranch(source, name),
                "delete" => DeleteBranch(source),
                "merge" => MergeBranchInto(source),
                _ => T(Lang.WorkbenchView.ErrorMessageActionFailed)
            };
        }
        catch (Exception error)
        {
            CodeWF.Toolkit.Logging.Logger.Warn($"[Git.Branch] {error}", error);
            return error is ArgumentException ? T(Lang.GitViewModel.GitBranchNameInvalid) : error.Message;
        }
    }

    public string? AddToGitignore(string path)
    {
        if (_git is null)
        {
            return T("Lang.GitViewModel.GitErrorNoRepository");
        }
        try
        {
            _git.AddToGitignore(path);
            Refresh();
            return null;
        }
        catch (Exception error)
        {
            CodeWF.Toolkit.Logging.Logger.Warn($"[GitViewModel] {error}", error);
            return error.Message;
        }
    }

    public string? CreateBranch(string name, string? baseBranch = null)
    {
        if (_git is null)
        {
            return T("Lang.GitViewModel.GitErrorNoRepository");
        }
        if (string.IsNullOrWhiteSpace(name))
        {
            return T("Lang.GitViewModel.GitBranchNameInvalid");
        }
        try
        {
            _git.CreateBranch(name.Trim(), string.IsNullOrWhiteSpace(baseBranch) ? null : baseBranch.Trim());
            Refresh();
            return null;
        }
        catch (GitServiceException exception)
        {
            CodeWF.Toolkit.Logging.Logger.Warn($"[GitViewModel] {exception}", exception);
            return LocalizeError(exception);
        }
    }

    public string? CheckoutBranch(string name)
    {
        if (_git is null)
        {
            return T("Lang.GitViewModel.GitErrorNoRepository");
        }
        try
        {
            _git.CheckoutBranch(name);
            RememberBranch(name);
            Refresh();
            return null;
        }
        catch (GitServiceException exception)
        {
            CodeWF.Toolkit.Logging.Logger.Warn($"[GitViewModel] {exception}", exception);
            return LocalizeError(exception);
        }
    }

    private void RememberBranch(string name)
    {
        _recentBranches.Remove(name);
        _recentBranches.Insert(0, name);
        if (_recentBranches.Count > MaxRecentBranches)
        {
            _recentBranches.RemoveAt(_recentBranches.Count - 1);
        }
        _settings.Update(settings => settings with { GitRecentBranches = [.. _recentBranches] });
    }

    public string? RenameBranch(string oldName, string newName)
    {
        if (_git is null)
        {
            return T("Lang.GitViewModel.GitErrorNoRepository");
        }
        try
        {
            _git.RenameBranch(oldName, newName.Trim());
            Refresh();
            return null;
        }
        catch (GitServiceException exception)
        {
            CodeWF.Toolkit.Logging.Logger.Warn($"[GitViewModel] {exception}", exception);
            return LocalizeError(exception);
        }
    }

    public string? DeleteBranch(string name)
    {
        if (_git is null)
        {
            return T("Lang.GitViewModel.GitErrorNoRepository");
        }
        try
        {
            _git.DeleteBranch(name);
            Refresh();
            return null;
        }
        catch (GitServiceException exception)
        {
            CodeWF.Toolkit.Logging.Logger.Warn($"[GitViewModel] {exception}", exception);
            return LocalizeError(exception);
        }
    }

    public string? MergeBranchInto(string name)
    {
        if (_git is null)
        {
            return T("Lang.GitViewModel.GitErrorNoRepository");
        }
        try
        {
            _ = _git.MergeBranchInto(name);
            Refresh();
            return null;
        }
        catch (GitServiceException exception)
        {
            CodeWF.Toolkit.Logging.Logger.Warn($"[GitViewModel] {exception}", exception);
            return LocalizeError(exception);
        }
    }

    public string? SetRemoteUrl(string url)
    {
        if (_git is null)
        {
            return T("Lang.GitViewModel.GitErrorNoRepository");
        }
        if (string.IsNullOrWhiteSpace(url))
        {
            return T("Lang.GitViewModel.GitErrorNoOriginRemote");
        }
        try
        {
            _git.SetRemote(url.Trim());
            Refresh();
            return null;
        }
        catch (GitServiceException exception)
        {
            CodeWF.Toolkit.Logging.Logger.Warn($"[GitViewModel] {exception}", exception);
            return LocalizeError(exception);
        }
    }

    public async Task SyncAsync(string? requested = null)
    {
        if (_git is not { } repository)
        {
            return;
        }
        try
        {
            var action = requested ?? ((AheadBy ?? 0) > 0 ? "push" : (BehindBy ?? 0) > 0 ? "pull" : "fetch");
            var pat = ResolvePat();
            if (action == "push") await Task.Run(() => repository.Push(pat));
            else if (action == "pull") await Task.Run(() => repository.PullFastForward(pat));
            else await Task.Run(() => repository.Fetch(pat));
            if (!ReferenceEquals(_git, repository)) return;
            _lastSync = DateTime.Now;
            SyncMessage = T(action == "fetch" ? Lang.GitViewModel.GitFetchDoneToast : Lang.GitViewModel.GitSyncDone);
            Refresh();
        }
        catch (Exception exception)
        {
            CodeWF.Toolkit.Logging.Logger.Warn($"[GitViewModel] {exception}", exception);
            SyncMessage = T("Lang.GitViewModel.GitSyncFailed") + "：" + exception.Message;
        }
        SyncVersion++;
        RaisePropertyChanged(nameof(SyncVersion));
        RaisePropertyChanged(nameof(SyncMessage));
        RaisePropertyChanged(nameof(LastSync));
    }

    public void Open(string? path)
    {
        Close();
        Folder = string.IsNullOrWhiteSpace(path) ? null : Path.GetFullPath(path);
        try
        {
            if (Folder is not null && !Directory.Exists(Folder))
            {
                SetupError = T(Lang.GitViewModel.ErrorMessageCannotOpenFolder);
                Bump();
                return;
            }
            var root = GitService.FindRepositoryRoot(Folder);
            if (root is null)
            {
                Bump();
                return;
            }
            _git = new GitService(root);
            _repoPath = root;
            RepoName = Path.GetFileName(root);
            _historySkip = 0;
            RecordRecentRepo(root);
            LoadIdentity();
            SyncAutoCommitTimer();
            Refresh();
        }
        catch (Exception error)
        {
            CodeWF.Toolkit.Logging.Logger.Warn($"[Git.Open] {error}", error);
            Close();
            Folder = path;
            SetupError = T(Lang.GitViewModel.ErrorMessageCannotOpenFolder);
            Bump();
        }
    }

    public bool Initialize()
    {
        if (HasRepo) return true;
        if (Folder is not { } folder || !Directory.Exists(folder) || SetupError is not null) return false;
        try
        {
            if (GitService.FindRepositoryRoot(folder) is null)
                GitService.InitRepository(folder);
            Open(folder);
            return HasRepo;
        }
        catch (Exception error)
        {
            CodeWF.Toolkit.Logging.Logger.Warn($"[Git.Init] {error}", error);
            SetupError = T(Lang.WorkbenchView.ErrorMessageActionFailed);
            Bump();
            return false;
        }
    }

    public string? ConfigureRemote(string address)
    {
        var url = address.Trim();
        var ssh = url.StartsWith("git@", StringComparison.OrdinalIgnoreCase) && url.IndexOf(':') is > 4 && !url.EndsWith(':');
        var absolute = Uri.TryCreate(url, UriKind.Absolute, out var uri)
            && uri.Scheme is "https" or "ssh" && uri.Host.Length > 0 && uri.AbsolutePath.Length > 1
            && (uri.UserInfo.Length == 0 || uri.Scheme == "ssh" && uri.UserInfo == "git");
        if (url.Any(char.IsWhiteSpace) || (!absolute && !ssh)) return T(Lang.GitViewModel.GitRemoteUrlError);
        if (!HasRepo && !Initialize()) return SetupError ?? T(Lang.GitViewModel.GitErrorNoRepository);
        try
        {
            return SetRemoteUrl(url);
        }
        catch (Exception error)
        {
            CodeWF.Toolkit.Logging.Logger.Warn($"[Git.Remote] {error}", error);
            return T(Lang.WorkbenchView.ErrorMessageActionFailed);
        }
    }

    public void Close()
    {
        _autoCommitTimer?.Dispose();
        _autoCommitTimer = null;
        _git?.Dispose();
        _git = null;
        _repoPath = null;
        Folder = null;
        SetupError = null;
        _checkedByPath.Clear();
        Filter = string.Empty;
        Tab = "changes";
        SyncMessage = null;
        _lastSync = null;
        HasRepo = false;
        RepoName = string.Empty;
        Branch = string.Empty;
        RemoteLabel = null;
        AheadBy = null;
        BehindBy = null;
        Changes = Array.Empty<GitChangeRow>();
        FilteredChanges = Array.Empty<GitChangeRow>();
        History = Array.Empty<GitCommitRow>();
        SelectedChangePath = null;
        SelectedCommitSha = null;
        SelectedCommitFilePath = null;
        CommitFiles = Array.Empty<GitCommitFileRow>();
        CurrentDiff = null;
        Bump();
    }

    public void Refresh()
    {
        if (_git is null)
        {
            return;
        }
        HasRepo = true;
        var (branch, aheadBy, behindBy) = _git.BranchState();
        Branch = branch;
        AheadBy = aheadBy;
        BehindBy = behindBy;
        var remote = _git.RemoteUrl();
        RemoteLabel = remote is null ? null : "origin · " + (IsSsh(remote) ? "SSH" : "HTTPS");
        Changes = _git.Changes().Select(item =>
        {
            var slash = item.Path.LastIndexOf('/');
            var directory = slash >= 0 ? item.Path[..(slash + 1)] : string.Empty;
            var name = slash >= 0 ? item.Path[(slash + 1)..] : item.Path;
            return new GitChangeRow(item.Path, directory, name, item.KindLabel, StatusClass(item.Kind),
                _checkedByPath.TryGetValue(item.Path, out var @checked) ? @checked : item.Kind != GitChangeKind.Untracked);
        }).ToList();
        foreach (var row in Changes)
        {
            _checkedByPath[row.Path] = row.Checked;
        }
        History = _git.History(_historySkip, 30).Select(item => new GitCommitRow(
            item.Sha, item.Message.Split('\n')[0], item.Author, FormatTime(item.When), item.Tag)).ToList();
        HasMoreHistory = History.Count == 30;
        RaisePropertyChanged(nameof(HasMoreHistory));
        RefreshFiltered();
        Bump();
        CodeWF.Toolkit.EventBus.EventBus.Default.Publish(new Vex.Core.Messaging.WorkspaceGitMutatedCommand(_repoPath));
    }

    public void LoadMoreHistory()
    {
        if (_git is null)
        {
            return;
        }
        _historySkip += 30;
        var more = _git.History(_historySkip, 30).Select(item => new GitCommitRow(
            item.Sha, item.Message.Split('\n')[0], item.Author, FormatTime(item.When), item.Tag)).ToList();
        HasMoreHistory = more.Count == 30;
        RaisePropertyChanged(nameof(HasMoreHistory));
        History = History.Concat(more).ToList();
        RefreshFiltered();
        Bump();
    }

    public void SetTab(string tab)
    {
        if (Tab == tab)
        {
            return;
        }
        Tab = tab;
        CurrentDiff = tab == "changes"
            ? SelectedChangePath is { } path ? _git?.TextDiff(path) : null
            : SelectedCommitSha is { } sha && SelectedCommitFilePath is { } file ? _git?.CommitTextDiff(sha, file) : null;
        Bump();
    }

    public void SetFilter(string filter)
    {
        Filter = filter;
        RefreshFiltered();
        Bump();
    }

    public void ToggleChecked(string path)
    {
        if (_checkedByPath.TryGetValue(path, out var @checked))
        {
            _checkedByPath[path] = !@checked;
        }
        else
        {
            _checkedByPath[path] = false;
        }
        Changes = Changes.Select(item => item.Path == path ? item with { Checked = _checkedByPath[path] } : item).ToList();
        RefreshFiltered();
        Bump();
    }

    public void SetAllChecked(bool @checked)
    {
        foreach (var row in Changes)
        {
            _checkedByPath[row.Path] = @checked;
        }
        Changes = Changes.Select(item => item with { Checked = @checked }).ToList();
        RefreshFiltered();
        Bump();
    }

    public void SelectChange(string path)
    {
        SelectedChangePath = path;
        CurrentDiff = _git?.TextDiff(path);
        Bump();
    }

    public void SelectCommit(string sha)
    {
        SelectedCommitSha = sha;
        SelectedCommitFilePath = null;
        CurrentDiff = null;
        CommitFiles = (_git?.CommitChanges(sha) ?? Array.Empty<CommitFileChange>())
            .Select(item => new GitCommitFileRow(item.Path, StatusClass(item.Kind), 0, 0))
            .ToList();
        var totals = new (int Added, int Deleted)[CommitFiles.Count];
        for (var i = 0; i < CommitFiles.Count; i++)
        {
            var diff = _git?.CommitTextDiff(sha, CommitFiles[i].Path);
            if (i == 0)
            {
                SelectedCommitFilePath = CommitFiles[i].Path;
                CurrentDiff = diff;
            }
            totals[i] = CountDiff(diff);
        }
        CommitFiles = CommitFiles.Select((item, i) => item with { Added = totals[i].Added, Deleted = totals[i].Deleted }).ToList();
        Bump();
    }

    public void SelectCommitFile(string path)
    {
        if (SelectedCommitSha is not { } sha)
        {
            return;
        }
        SelectedCommitFilePath = path;
        CurrentDiff = _git?.CommitTextDiff(sha, path);
        Bump();
    }

    public (int Added, int Deleted) CurrentDiffStats
    {
        get
        {
            if (CurrentDiff is not null) return CountDiff(CurrentDiff);
            if (SelectedChangePath is not { } path) return (0, 0);
            var row = Changes.FirstOrDefault(item => item.Path == path);
            if (row is null || DocumentTextExtractor.IsConvertiblePath(path)) return (0, 0);
            return row.KindLabel == "D" ? (0, 1) : (1, 0);
        }
    }

    internal string DiffUnavailableMessage(string path) => DocumentTextExtractor.IsConvertiblePath(path)
        ? Lang.GitImageDiff.GitDocumentDiffFailedNote
        : Lang.GitImageDiff.GitBinaryFileNote;

    public (int Added, int Deleted) CommitTotals => CommitFiles.Aggregate((0, 0), (acc, item) => (acc.Item1 + item.Added, acc.Item2 + item.Deleted));

    public bool TryCommit(string summary, string? description, out string error)
    {
        error = string.Empty;
        if (_git is null)
        {
            error = T("Lang.GitViewModel.GitErrorNoRepository");
            return false;
        }
        if (string.IsNullOrWhiteSpace(summary))
        {
            error = T("Lang.GitViewModel.GitErrorCommitSummaryRequired");
            return false;
        }
        var paths = Changes.Where(item => item.Checked).Select(item => item.Path).ToArray();
        if (paths.Length == 0)
        {
            error = T("Lang.GitViewModel.GitErrorNothingChecked");
            return false;
        }
        var message = string.IsNullOrWhiteSpace(description) ? summary.Trim() : summary.Trim() + "\n\n" + description.Trim();
        try
        {
            _git.CommitPaths(paths, message);
        }
        catch (GitServiceException exception)
        {
            error = exception.Message;
            return false;
        }
        _checkedByPath.Clear();
        Refresh();
        return true;
    }

    private void RefreshFiltered()
    {
        FilteredChanges = Filter.Length == 0
            ? Changes
            : Changes.Where(item => item.Path.Contains(Filter, StringComparison.OrdinalIgnoreCase)).ToList();
    }

    private void Bump()
    {
        Version++;
        RaisePropertyChanged(nameof(Version));
        RaisePropertyChanged(nameof(HasRepo));
        RaisePropertyChanged(nameof(RepoName));
        RaisePropertyChanged(nameof(RecentRepos));
        RaisePropertyChanged(nameof(HasRecentRepos));
        RaisePropertyChanged(nameof(Branch));
        RaisePropertyChanged(nameof(RemoteLabel));
        RaisePropertyChanged(nameof(Changes));
        RaisePropertyChanged(nameof(FilteredChanges));
        RaisePropertyChanged(nameof(History));
        RaisePropertyChanged(nameof(Tab));
        RaisePropertyChanged(nameof(Filter));
        RaisePropertyChanged(nameof(SelectedChangePath));
        RaisePropertyChanged(nameof(SelectedCommitSha));
        RaisePropertyChanged(nameof(SelectedCommitFilePath));
        RaisePropertyChanged(nameof(CommitFiles));
        RaisePropertyChanged(nameof(CurrentDiff));
        RaisePropertyChanged(nameof(CheckedCount));
        RaisePropertyChanged(nameof(CommitTotals));
        RaisePropertyChanged(nameof(CurrentDiffStats));
    }

    private void RecordRecentRepo(string root)
    {
        _recentRepos.RemoveAll(item => !Directory.Exists(item));
        _recentRepos.RemoveAll(item => string.Equals(item, root, StringComparison.OrdinalIgnoreCase));
        _recentRepos.Insert(0, root);
        if (_recentRepos.Count > MaxRecentRepos)
        {
            _recentRepos.RemoveRange(MaxRecentRepos, _recentRepos.Count - MaxRecentRepos);
        }
        if (!RecentRepoPersistFilter(root))
        {
            return;
        }
        try
        {
            _settings.Update(settings => settings with { GitRecentRepos = [.. _recentRepos] });
        }
        catch (Exception error)
        {
            CodeWF.Toolkit.Logging.Logger.Warn($"[Git.RecentRepos] {error}", error);
        }
    }

    private static bool IsEphemeralPath(string path)
    {
        var temp = RepoPaths.Resolve(Path.TrimEndingDirectorySeparator(Path.GetTempPath()));
        return Path.TrimEndingDirectorySeparator(RepoPaths.Resolve(path)).StartsWith(temp, StringComparison.OrdinalIgnoreCase);
    }

    private string T(string key) => _i18n.T(key);

    private static bool IsSsh(string url) =>
        url.StartsWith("git@", StringComparison.OrdinalIgnoreCase) || url.StartsWith("ssh://", StringComparison.OrdinalIgnoreCase);

    private static string StatusClass(GitChangeKind kind) => kind switch
    {
        GitChangeKind.Added => "a",
        GitChangeKind.Deleted => "d",
        GitChangeKind.Modified => "m",
        GitChangeKind.Renamed => "m",
        GitChangeKind.Conflicted => "c",
        _ => "u",
    };

    private string FormatTime(DateTimeOffset when)
    {
        var local = when.ToLocalTime();
        var today = DateTimeOffset.Now;
        if (local.Date == today.Date)
        {
            return local.ToString("t", _i18n.FormatCulture);
        }
        if (local.Date == today.Date.AddDays(-1))
        {
            return T(Lang.GitViewModel.GitYesterday) + " " + local.ToString("t", _i18n.FormatCulture);
        }
        return local.ToString("d", _i18n.FormatCulture);
    }

    private static (int Added, int Deleted) CountDiff(TextDiff? diff)
    {
        if (diff is null)
        {
            return (0, 0);
        }
        var added = 0;
        var deleted = 0;
        foreach (var hunk in diff.Hunks)
        {
            foreach (var line in hunk.Lines)
            {
                if (line.Kind == '+')
                {
                    added++;
                }
                else if (line.Kind == '-')
                {
                    deleted++;
                }
            }
        }
        return (added, deleted);
    }

    public sealed record GitChangeRow(string Path, string Directory, string Name, string KindLabel, string StatusClass, bool Checked);

    public sealed record GitCommitRow(string Sha, string Subject, string Author, string Time, string? Tag);

    public sealed record GitCommitFileRow(string Path, string StatusClass, int Added, int Deleted);
}
