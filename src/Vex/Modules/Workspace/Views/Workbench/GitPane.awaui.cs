using System;
using System.Collections.Generic;
using System.ComponentModel;
using System.Linq;
using System.IO;
using AwAUI.Mvvm;
using AwAUI.Platform;
using AwAUI.UI;
using Vex.Git;
using Vex.Modules.Workspace.Services;
using Vex.Modules.Workspace.ViewModels;
using Vex.Services;

namespace Vex.Modules.Workspace.Views.Workbench;

public sealed partial class GitPane
{
    public WorkbenchViewModel Vm { get; set; } = null!;
    public int LanguageVersion { get; set; }

    private readonly State<string> _filter = new(string.Empty);
    private readonly State<string> _chooser = new(string.Empty);
    private readonly State<string> _branchSearch = new(string.Empty);
    private readonly State<string> _branchName = new(string.Empty);
    private readonly State<string> _branchError = new(string.Empty);
    private readonly State<bool> _branchBaseOpen = new(false);
    private string _sourceBranch = string.Empty;
    private IReadOnlyList<GitService.LocalBranchInfo> _branches = [];

    private void CloseChooser() => _chooser.Value = string.Empty;

    private void OpenChooser(string mode, string source = "")
    {
        _sourceBranch = source;
        if (mode is "branches" or "create") _branches = Git.LocalBranches();
        Reactive.Batch(() =>
        {
            _branchSearch.Value = string.Empty;
            _branchName.Value = mode == "rename" ? source : string.Empty;
            _branchError.Value = string.Empty;
            _branchBaseOpen.Value = false;
            _chooser.Value = mode;
        });
    }

    private string BaseBranch() => _sourceBranch.Length > 0 ? _sourceBranch : Git.Branch;

    private static bool IsDefaultBranch(string name) =>
        name is "main" or "master" || name.EndsWith("/main", StringComparison.Ordinal) || name.EndsWith("/master", StringComparison.Ordinal);

    private void ToggleBranchBase() => _branchBaseOpen.Value = !_branchBaseOpen.Peek();

    private void PickBranchBase(string name)
    {
        _branchBaseOpen.Value = false;
        _sourceBranch = name;
    }

    private void SelectRepo(string path)
    {
        CloseChooser();
        Git.Open(path);
        if (Git.HasRepo)
        {
            Vm.SetStatus(Vm.T(Lang.GitPane.GitRepoSwitchedFormat, Path.GetFileName(path)));
        }
    }

    private bool IsCurrentRepo(string path) =>
        string.Equals(Git.RepoRoot, path, StringComparison.OrdinalIgnoreCase);

    private string RepoOptionClass(string path) =>
        IsCurrentRepo(path) ? "git-choose-repo current" : "git-choose-repo";

    private string RepoOptionLabel(string path) =>
        IsCurrentRepo(path) ? "✓ " + Path.GetFileName(path) : Path.GetFileName(path);

    private void OpenAnotherFolder()
    {
        CloseChooser();
        OpenFolder();
    }

    private void ApplyBranch(string action, string source)
    {
        var error = Git.ApplyBranch(action, source, _branchName.Peek());
        if (error is not null)
        {
            _branchError.Value = error;
            return;
        }
        CloseChooser();
        Vm.RefreshGitStatus(force: true);
    }

    private string ChooserClass(string mode) => mode switch
    {
        "repos" => "git-chooser",
        "branches" => "git-chooser git-branches",
        _ => "git-chooser git-branches git-branch-form"
    };

    private string BranchLabel(string mode) => T(mode switch
    {
        "create" => Lang.GitPane.GitBranchCreate,
        "rename" => Lang.GitPane.GitBranchRename,
        "delete" => Lang.GitPane.GitBranchDelete,
        "merge" or "merge-pick" => Lang.GitPane.GitMergeButton,
        "repos" => Lang.GitPane.GitRecentRepos,
        _ => Lang.GitPane.GitBranchManageMenu
    });
    private readonly State<string> _summary = new(string.Empty);
    private readonly State<string> _description = new(string.Empty);
    private readonly State<string> _commitError = new(string.Empty);
    private readonly State<bool> _remoteOpen = new(false);
    private readonly State<string> _remoteUrl = new(string.Empty);
    private readonly State<string> _remoteError = new(string.Empty);
    private readonly State<string> _diffMode = new("unified");
    private readonly State<bool> _hideWhitespace = new(false);
    private readonly State<bool> _diffOptionsOpen = new(false);
    private readonly State<bool> _changeMenuOpen = new(false);
    private readonly State<string> _changeMenuPath = new(string.Empty);
    private readonly State<bool> _commitMenuOpen = new(false);
    private readonly State<string> _commitMenuSha = new(string.Empty);
    private readonly State<float> _menuX = new(0f);
    private readonly State<float> _menuY = new(0f);
    private readonly State<bool> _discardVisible = new(false);
    private readonly State<string> _discardTargetPath = new(string.Empty);
    private readonly State<bool> _tagVisible = new(false);
    private readonly State<string> _tagValue = new(string.Empty);
    private readonly State<bool> _tagPush = new(false);
    private readonly State<string> _tagError = new(string.Empty);
    private string? _createdTag;
    private readonly State<bool> _patVisible = new(false);
    private readonly State<string> _patValue = new(string.Empty);
    private string? _folder;

    private readonly GitDiffHighlighter _highlighter = new();
    private AwAUI.Css.Cascade.CascadeStyleSheet? _tokenSheet;

    protected override void OnMount()
    {
        _folder = Git.Folder;
        Vm.Git.PropertyChanged += OnGitPropertyChanged;
        Vm.GitActionRequested += OnGitAction;
        Vm.ThemeService.ThemeChanged += ApplyTokenStylesheet;
        ApplyTokenStylesheet();
        if (Vm.ConsumePendingGitAction() is { } pending) OnGitAction(pending);
    }

    protected override void OnUnmount()
    {
        Vm.Git.PropertyChanged -= OnGitPropertyChanged;
        Vm.GitActionRequested -= OnGitAction;
        Vm.ThemeService.ThemeChanged -= ApplyTokenStylesheet;
        if (_tokenSheet is not null && Root?.Pipeline is RenderPipeline pipeline)
        {
            pipeline.RemoveStyleSheet(_tokenSheet);
            _tokenSheet = null;
        }
    }

    private void ApplyTokenStylesheet()
    {
        if (Root?.Pipeline is not RenderPipeline pipeline) return;
        if (_tokenSheet is not null)
        {
            pipeline.RemoveStyleSheet(_tokenSheet);
            _tokenSheet = null;
        }
        var dark = Vm.ThemeService.IsDark;
        var css = _highlighter.BuildTokenCss(dark);
        if (css.Length == 0) return;
        _tokenSheet = pipeline.AddStyleSheet(css, "vex-git-tokens-" + (dark ? "dark" : "light"));
    }

    private void OnGitAction(string action)
    {
        CloseMenus();
        switch (action)
        {
            case "changes" or "history": Git.SetTab(action); break;
            case "create" or "branches" or "merge": OpenChooser(action); break;
            case "init": InitRepository(); break;
            case "remote": ShowRemote(); break;
            case "push" or "pull" or "fetch": SyncAction(action); break;
            case "tag" or "push-tag":
                _commitMenuSha.Value = string.Empty;
                ShowTagDialog(action == "push-tag");
                break;
        }
    }

    private GitViewModel Git => Vm.Git;

    private void OnGitPropertyChanged(object? sender, PropertyChangedEventArgs e)
    {
        if (e.PropertyName is nameof(GitViewModel.Version) or nameof(GitViewModel.SyncVersion))
        {
            if (!string.Equals(_folder, Git.Folder, StringComparison.OrdinalIgnoreCase))
            {
                _folder = Git.Folder;
                Reactive.Batch(() =>
                {
                    _filter.Value = string.Empty;
                    _summary.Value = string.Empty;
                    _description.Value = string.Empty;
                    _commitError.Value = string.Empty;
                    _remoteOpen.Value = false;
                });
            }
            Invalidate();
        }
    }

    private string TabClass(string tab) => Git.Tab == tab ? "git-tab on" : "git-tab";

    private string ChangeRowClass(GitViewModel.GitChangeRow row) =>
        Git.SelectedChangePath == row.Path ? "git-row change-item selected" : "git-row change-item";

    private string CommitRowClass(GitViewModel.GitCommitRow commit) =>
        Git.SelectedCommitSha == commit.Sha ? "git-row commit-item selected" : "git-row commit-item";

    private string CommitFileRowClass(GitViewModel.GitCommitFileRow file) =>
        Git.SelectedCommitFilePath == file.Path ? "git-row change-item selected" : "git-row change-item";

    private bool? AllChecked() => Git.Changes.Count > 0 && Git.CheckedCount == Git.Changes.Count;

    private void OnToggleAll(bool? value) => Git.SetAllChecked(value ?? false);

    private void OnFilterInput(string value)
    {
        _filter.Value = value;
        Git.SetFilter(value);
    }

    private void OnSummaryInput(string value) => _summary.Value = value;

    private void OnDescriptionInput(string value) => _description.Value = value;

    private string SyncLabel()
    {
        if (Git.RemoteLabel is null)
        {
            return T(Lang.GitPane.GitPublishRepository);
        }
        if ((Git.AheadBy ?? 0) > 0)
        {
            return T(Lang.GitPane.GitPushOrigin);
        }
        return (Git.BehindBy ?? 0) > 0 ? T(Lang.GitPane.GitPullOrigin) : T(Lang.GitPane.GitFetchOrigin);
    }

    private string SyncSub()
    {
        if (Git.RemoteLabel is null)
        {
            return T(Lang.GitPane.GitNoRemoteHint);
        }
        if (Git.LastSync is { } last)
        {
            return T(Lang.GitPane.GitLastPull) + " " + last;
        }
        return T(Lang.GitPane.GitNeverPulled);
    }

    private string? _syncAction;

    private void Sync() => SyncAction(null);

    private async void SyncAction(string? action)
    {
        _syncAction = action;
        if (Git.RemoteLabel is null)
        {
            ShowRemote();
            return;
        }
        if (Git.NeedsCredentials)
        {
            OpenPatDialog();
            return;
        }
        await Git.SyncAsync(action);
        if (Git.NeedsCredentials)
        {
            OpenPatDialog();
        }
    }

    private void OpenFolder() => Vm.RunCommand("file.open-folder");

    private void ShowRemote()
    {
        Reactive.Batch(() =>
        {
            _remoteUrl.Value = string.Empty;
            _remoteError.Value = string.Empty;
            _remoteOpen.Value = true;
        });
    }

    private void HideRemote() => _remoteOpen.Value = false;

    private void RemoteChanged(string value) => _remoteUrl.Value = value;

    private void SaveRemote()
    {
        var error = Git.ConfigureRemote(_remoteUrl.Peek());
        if (error is null) HideRemote();
        else _remoteError.Value = error;
    }

    private void ShowChanges() => Git.SetTab("changes");

    private void ShowHistory() => Git.SetTab("history");

    private void SelectChange(GitViewModel.GitChangeRow row)
    {
        Git.SelectChange(row.Path);
    }

    private void ShowChangeContextMenu(PointerEvent e, string path)
    {
        if (e.Button != PointerButtons.Right)
        {
            return;
        }
        _changeMenuPath.Value = path;
        _menuX.Value = Math.Max(8f, Math.Min(e.Position.X, Root?.ViewportSize.Width ?? e.Position.X) - 170f);
        _menuY.Value = Math.Max(8f, e.Position.Y - 100f);
        _changeMenuOpen.Value = true;
        e.StopPropagation();
        e.PreventDefault();
    }

    private void CloseMenus()
    {
        _changeMenuOpen.Value = false;
        _commitMenuOpen.Value = false;
        _diffOptionsOpen.Value = false;
    }

    private string AbsoluteChangePath(string changePath) =>
        Git.RepoRoot is null ? changePath : Path.Combine(Git.RepoRoot, changePath.Replace('/', System.IO.Path.DirectorySeparatorChar));

    private void OpenChangeInExplorer()
    {
        var path = AbsoluteChangePath(_changeMenuPath.Peek());
        CloseMenus();
        if (Vex.Core.Shell.ShellRevealService.Reveal(path))
        {
            Vm.SetStatus(Vm.T(Lang.FileTreeView.OpenFileLocation));
        }
        else
        {
            Vm.SetStatus(Vm.T(Lang.GitPane.GitRevealMissingToast));
        }
    }

    private void RequestDiscard()
    {
        _discardTargetPath.Value = _changeMenuPath.Peek();
        _changeMenuOpen.Value = false;
        _discardVisible.Value = true;
    }

    private void AddChangeToGitignore()
    {
        var path = _changeMenuPath.Peek();
        CloseMenus();
        var error = Git.AddToGitignore(path);
        if (error is not null)
        {
            Vm.SetStatus(error);
            return;
        }
        Vm.SetStatus(Vm.T(Lang.GitPane.GitIgnoredToastFormat, path));
        Vm.RefreshGitStatus(force: true);
    }

    private void CancelDiscard() => _discardVisible.Value = false;

    private void ConfirmDiscard()
    {
        var path = _discardTargetPath.Peek();
        _discardVisible.Value = false;
        var error = Git.DiscardChange(path);
        Vm.SetStatus(error is null ? Vm.T(Lang.GitPane.GitDiscardedToast) : error);
    }

    private void ShowCommitContextMenu(PointerEvent e, string sha)
    {
        if (e.Button != PointerButtons.Right)
        {
            return;
        }
        _commitMenuSha.Value = sha;
        _menuX.Value = Math.Max(8f, Math.Min(e.Position.X, Root?.ViewportSize.Width ?? e.Position.X) - 170f);
        _menuY.Value = Math.Max(8f, e.Position.Y - 100f);
        _commitMenuOpen.Value = true;
        e.StopPropagation();
        e.PreventDefault();
    }

    private void OpenCommitInExplorer()
    {
        CloseMenus();
        if (Git.RepoRoot is { } root && Vex.Core.Shell.ShellRevealService.Reveal(root))
        {
            Vm.SetStatus(Vm.T(Lang.FileTreeView.OpenFileLocation));
        }
    }

    private readonly State<bool> _pushOnly = new(false);

    private void OpenTagDialog() => ShowTagDialog(false);

    private void ShowTagDialog(bool pushOnly)
    {
        CloseMenus();
        _pushOnly.Value = pushOnly;
        _createdTag = null;
        _tagValue.Value = string.Empty;
        _tagError.Value = string.Empty;
        _tagPush.Value = false;
        _tagVisible.Value = true;
    }

    private void CancelTag() => _tagVisible.Value = false;

    private void ToggleTagPush() => _tagPush.Value = !_tagPush.Peek();

    private void ConfirmTag()
    {
        var name = _tagValue.Peek().Trim();
        if (name.Length == 0)
        {
            _tagError.Value = T(Lang.GitViewModel.GitTagNameInvalid);
            return;
        }
        var sha = _commitMenuSha.Peek();
        if (!_pushOnly.Peek() && _createdTag != name && Git.CreateTag(name, sha.Length > 0 ? sha : null) is { } createError)
        {
            _tagError.Value = createError;
            return;
        }
        _createdTag = name;
        if (_pushOnly.Peek() || _tagPush.Peek())
        {
            var error = Git.PushTag(name);
            if (error is not null)
            {
                _tagError.Value = error;
                return;
            }
            Vm.SetStatus(Vm.T(Lang.GitPane.GitTagPushedFormat, name));
        }
        else
        {
            Vm.SetStatus(Vm.T(Lang.GitPane.GitTagCreatedFormat, name));
        }
        _tagVisible.Value = false;
    }

    private void OpenPatDialog()
    {
        _patValue.Value = string.Empty;
        _patVisible.Value = true;
    }

    private void CancelPat() => _patVisible.Value = false;

    private void ConfirmPat()
    {
        var error = Git.SaveCredential(_patValue.Peek());
        if (error is not null)
        {
            Vm.SetStatus(error);
            return;
        }
        _patVisible.Value = false;
        _ = Git.SyncAsync(_syncAction);
    }

    private void LoadMoreHistory() => Git.LoadMoreHistory();

    private string ImageKey(string path, string? commit) => $"{Git.RepoRoot}:{commit}:{path}:{Git.Version}";

    private void ToggleChecked(GitViewModel.GitChangeRow row) => Git.ToggleChecked(row.Path);

    private void SelectCommit(GitViewModel.GitCommitRow commit) => Git.SelectCommit(commit.Sha);

    private void SelectCommitFile(GitViewModel.GitCommitFileRow file) => Git.SelectCommitFile(file.Path);

    private void InitRepository() => Git.Initialize();

    private void Commit()
    {
        if (Git.TryCommit(_summary.Value, _description.Value, out var error))
        {
            _commitError.Value = string.Empty;
            _summary.Value = string.Empty;
            _description.Value = string.Empty;
        }
        else
        {
            _commitError.Value = error;
        }
        Invalidate();
    }

    private string StatusClass(string kindLabel) => kindLabel switch
    {
        "A" => "git-status a",
        "D" => "git-status d",
        "M" => "git-status m",
        "R" => "git-status m",
        "C" => "git-status c",
        _ => "git-status u",
    };

    private string RowClass(char kind) => kind switch
    {
        '+' => "git-diff-row add",
        '-' => "git-diff-row del",
        _ => "git-diff-row ctx",
    };

    private string SelectedStatusElementClass()
    {
        var row = Git.Changes.FirstOrDefault(item => item.Path == Git.SelectedChangePath);
        return "git-status " + (row?.StatusClass ?? "u");
    }

    private string StatusLabel(string kindLabel) => kindLabel switch
    {
        "A" => T(Lang.GitPane.GitStatusAdded),
        "D" => T(Lang.GitPane.GitStatusDeleted),
        "M" => T(Lang.GitPane.GitStatusModified),
        "R" => T(Lang.GitPane.GitStatusRenamed),
        "C" => T(Lang.GitPane.GitStatusConflicted),
        _ => T(Lang.GitPane.GitStatusUntracked),
    };

    private string SelectedCommitSubject() =>
        Git.History.FirstOrDefault(item => item.Sha == Git.SelectedCommitSha)?.Subject ?? string.Empty;

    private string? SelectedCommitTag() =>
        Git.History.FirstOrDefault(item => item.Sha == Git.SelectedCommitSha)?.Tag;

    private string SelectedCommitMeta()
    {
        var commit = Git.History.FirstOrDefault(item => item.Sha == Git.SelectedCommitSha);
        return commit is null ? string.Empty : commit.Author + " · " + commit.Time;
    }

    private readonly List<DiffBlock> _diffBlocks = [];
    private TextDiff? _diffForBlocks;
    private string? _blocksMode;
    private bool _blocksHideWhitespace;

    private IReadOnlyList<DiffBlock> DiffBlocks()
    {
        var mode = _diffMode.Peek();
        var hideWhitespace = _hideWhitespace.Peek();
        if (!ReferenceEquals(_diffForBlocks, Git.CurrentDiff)
            || !string.Equals(_blocksMode, mode, StringComparison.Ordinal)
            || _blocksHideWhitespace != hideWhitespace)
        {
            _diffForBlocks = Git.CurrentDiff;
            _blocksMode = mode;
            _blocksHideWhitespace = hideWhitespace;
            _diffBlocks.Clear();
            _highlighter.SetSource(_diffForBlocks?.OldPath);
            if (_diffForBlocks is { } diff)
            {
                var left = 1;
                var right = 1;
                foreach (var hunk in diff.Hunks)
                {
                    var hunkStart = _diffBlocks.Count;
                    _diffBlocks.Add(new DiffBlock(hunk.Header, null));
                    var pendingLeft = (DiffLine?)null;
                    foreach (var line in hunk.Lines)
                    {
                        if (hideWhitespace && line.Kind != ' ' && line.Text.Trim().Length == 0)
                        {
                            if (line.Kind == '-') left++;
                            if (line.Kind == '+') right++;
                            continue;
                        }
                        if (mode == "split")
                        {
                            if (line.Kind == '-')
                            {
                                pendingLeft = line;
                            }
                            else if (line.Kind == '+')
                            {
                                var leftSide = pendingLeft;
                                _diffBlocks.Add(new DiffBlock(null, new DiffBlockRow(
                                    leftSide?.Text ?? string.Empty, rightLine: line.Text,
                                    leftKind: leftSide?.Kind, rightKind: line.Kind,
                                    leftNo: leftSide is null ? null : left++,
                                    rightNo: right++)));
                                pendingLeft = null;
                            }
                            else
                            {
                                if (pendingLeft is { } orphan)
                                {
                                    _diffBlocks.Add(new DiffBlock(null, new DiffBlockRow(
                                        orphan.Text, rightLine: string.Empty,
                                        leftKind: orphan.Kind, rightKind: null,
                                        leftNo: left++, rightNo: null)));
                                }
                                _diffBlocks.Add(new DiffBlock(null, new DiffBlockRow(
                                    line.Text, rightLine: line.Text,
                                    leftKind: null, rightKind: null,
                                    leftNo: left++, rightNo: right++)));
                                pendingLeft = null;
                            }
                        }
                        else
                        {
                            int? lno = null;
                            int? rno = null;
                            if (line.Kind == '+')
                            {
                                rno = right++;
                            }
                            else if (line.Kind == '-')
                            {
                                lno = left++;
                            }
                            else
                            {
                                lno = left++;
                                rno = right++;
                            }
                            _diffBlocks.Add(new DiffBlock(null, new DiffBlockRow(line.Text, lno, rno, line.Kind)));
                        }
                    }
                    if (pendingLeft is { } trailing)
                    {
                        _diffBlocks.Add(new DiffBlock(null, new DiffBlockRow(
                            trailing.Text, rightLine: string.Empty,
                            leftKind: trailing.Kind, rightKind: null,
                            leftNo: left++, rightNo: null)));
                    }
                    AttachHunkHighlighting(_diffBlocks, hunkStart);
                }
            }
        }
        return _diffBlocks;
    }

    private void AttachHunkHighlighting(List<DiffBlock> blocks, int start)
    {
        var rows = new List<DiffBlockRow>();
        for (var i = start; i < blocks.Count; i++)
        {
            if (blocks[i].Row is { } row) rows.Add(row);
        }
        if (rows.Count == 0) return;
        if (rows[0].RightText is null)
        {
            var pieces = _highlighter.TokenizeLines(rows.Select(row => row.Text).ToArray());
            var index = 0;
            for (var i = start; i < blocks.Count; i++)
            {
                if (blocks[i].Row is not { } row) continue;
                row.LeftPieces = pieces[index++];
                blocks[i] = new DiffBlock(null, row);
            }
            return;
        }
        var leftLines = rows.Where(row => row.LeftText.Length > 0).Select(row => row.LeftText).ToArray();
        var rightLines = rows.Where(row => row.RightText!.Length > 0).Select(row => row.RightText!).ToArray();
        var leftPieces = _highlighter.TokenizeLines(leftLines);
        var rightPieces = _highlighter.TokenizeLines(rightLines);
        var leftIndex = 0;
        var rightIndex = 0;
        for (var i = start; i < blocks.Count; i++)
        {
            if (blocks[i].Row is not { } row) continue;
            if (row.LeftText.Length > 0) row.LeftPieces = leftPieces[leftIndex++];
            if (row.RightText!.Length > 0) row.RightPieces = rightPieces[rightIndex++];
            blocks[i] = new DiffBlock(null, row);
        }
    }

    private const string ModeUnified = "unified";
    private const string ModeSplit = "split";
    private string DiffModeClassUnified() => DiffModeClass(ModeUnified);
    private string DiffModeClassSplit() => DiffModeClass(ModeSplit);
    private string DiffModeClass(string mode) => _diffMode.Peek() == mode ? "pref-choice on" : "pref-choice";
    private void SetDiffModeUnified() => SetDiffMode(ModeUnified);
    private void SetDiffModeSplit() => SetDiffMode(ModeSplit);
    private void ToggleHideWhitespace() => _hideWhitespace.Value = !_hideWhitespace.Peek();
    private void SetDiffMode(string mode)
    {
        _diffMode.Value = mode;
        _diffOptionsOpen.Value = false;
        Invalidate();
    }

    private static string CellClass(char? kind) => kind switch
    {
        '-' => "del",
        '+' => "add",
        _ => "ctx",
    };

    private static string SplitRowKey(DiffBlockRow row) =>
        "s-" + (row.Left?.ToString() ?? "x") + "-" + (row.Right?.ToString() ?? "x") + "-" + (row.LeftKind?.ToString() ?? "n") + "-" + row.LeftText.GetHashCode(StringComparison.Ordinal).ToString() + "-" + (row.RightText?.GetHashCode(StringComparison.Ordinal).ToString() ?? "x");

    private static string UnifiedRowKey(DiffBlockRow row) =>
        "u-" + (row.Left?.ToString() ?? "x") + "-" + (row.Right?.ToString() ?? "x") + "-" + row.Kind + "-" + row.Text.GetHashCode(StringComparison.Ordinal).ToString();

    private readonly record struct DiffBlock(string? Header, DiffBlockRow? Row);

    private record struct DiffBlockRow
    {
        public DiffBlockRow(string text, int? left, int? right, char kind)
        {
            LeftText = text;
            RightText = null;
            Left = left;
            Right = right;
            LeftKind = kind;
        }

        public DiffBlockRow(string leftText, string rightLine, char? leftKind, char? rightKind, int? leftNo, int? rightNo)
        {
            LeftText = leftText;
            RightText = rightLine;
            LeftKind = leftKind;
            RightKind = rightKind;
            Left = leftNo;
            Right = rightNo;
        }

        public string LeftText { get; }
        public string? RightText { get; }
        public char? LeftKind { get; }
        public char? RightKind { get; }
        public int? Left { get; }
        public int? Right { get; }
        public DiffTokenPiece[] LeftPieces { get; set; } = [];
        public DiffTokenPiece[] RightPieces { get; set; } = [];
        public bool IsSplit => RightText is not null;
        public char Kind => LeftKind ?? RightKind ?? ' ';
        public string Text => LeftText;
    }

    private string T(string key) => Vm.T(key);

    private const double LeftMinPx = 220;
    private const double LeftMaxPx = 560;
    private const double FilesMinPx = 220;
    private const double FilesMaxPx = 480;
    private const double DefaultPaneWidth = 300;
    private readonly Ref<Element> _leftPanel = new();
    private double _leftWidth = Vex.Core.Services.AppSettingsStore.Shared.Current.GitLeftWidth is { } width
        ? Math.Clamp(width, LeftMinPx, LeftMaxPx) : 0;
    private double _filesWidth = LoadWidth(Vex.Core.Services.AppSettingsStore.Shared.Current.GitFilesWidth);
    private bool _draggingLeft;
    private bool _draggingFiles;
    private double _dragStartX;
    private double _dragStartLeft;
    private double _dragStartFiles;

    private static double LoadWidth(double? stored) =>
        stored is { } value && value is >= 220 and <= 800 ? value : DefaultPaneWidth;

    private string GitLeftWidthStyle() =>
        _leftWidth == 0 ? string.Empty :
            "width:" + ((int)Math.Round(_leftWidth)).ToString(System.Globalization.CultureInfo.InvariantCulture) + "px";

    private string GitFilesWidthStyle() =>
        "width:" + ((int)Math.Round(_filesWidth)).ToString(System.Globalization.CultureInfo.InvariantCulture) + "px";

    private void OnLeftSplitterDown(PointerEvent e)
    {
        _leftWidth = _leftPanel.Current?.GetBoundingClientRect().Width ?? DefaultPaneWidth;
        BeginDrag(e, ref _draggingLeft, ref _dragStartX, ref _dragStartLeft, _leftWidth);
    }
    private void OnFilesSplitterDown(PointerEvent e) => BeginDrag(e, ref _draggingFiles, ref _dragStartX, ref _dragStartFiles, _filesWidth);

    private void BeginDrag(PointerEvent e, ref bool dragging, ref double startX, ref double startWidth, double currentWidth)
    {
        dragging = true;
        startX = e.Position.X;
        startWidth = currentWidth;
        (e.CurrentTarget ?? e.Target)?.SetPointerCapture(e.PointerId);
    }

    private void OnLeftSplitterMove(PointerEvent e) => MoveSplitter(e, ref _draggingLeft, _dragStartX, _dragStartLeft, ref _leftWidth, LeftMinPx, LeftMaxPx);
    private void OnFilesSplitterMove(PointerEvent e) => MoveSplitter(e, ref _draggingFiles, _dragStartX, _dragStartFiles, ref _filesWidth, FilesMinPx, FilesMaxPx);

    private void MoveSplitter(PointerEvent e, ref bool dragging, double startX, double startWidth, ref double width, double min, double max)
    {
        if (!dragging) return;
        var next = Math.Clamp(startWidth + (e.Position.X - startX), min, max);
        if (Math.Abs(next - width) >= 1)
        {
            width = next;
            Invalidate();
        }
    }

    private void OnLeftSplitterUp(PointerEvent e) => EndLeftDrag();
    private void OnFilesSplitterUp(PointerEvent e) => EndFilesDrag();

    private void EndLeftDrag()
    {
        if (!_draggingLeft) return;
        _draggingLeft = false;
        Vex.Core.Services.AppSettingsStore.Shared.Update(s => s with { GitLeftWidth = _leftWidth });
    }

    private void EndFilesDrag()
    {
        if (!_draggingFiles) return;
        _draggingFiles = false;
        Vex.Core.Services.AppSettingsStore.Shared.Update(s => s with { GitFilesWidth = _filesWidth });
    }
}
