using System;
using System.Collections.Generic;
using System.ComponentModel;
using System.Linq;
using System.IO;
using AwAUI.Mvvm;
using AwAUI.Platform;
using AwAUI.UI;
using Vex.Git;
using Vex.Modules.Workspace.ViewModels;
using Vex.Services;

namespace Vex.Modules.Workspace.Views.Workbench;

public sealed partial class GitPane
{
    public WorkbenchViewModel Vm { get; set; } = null!;
    public int LanguageVersion { get; set; }

    private readonly State<string> _filter = new(string.Empty);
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
    private readonly State<bool> _patVisible = new(false);
    private readonly State<string> _patValue = new(string.Empty);
    private readonly State<string> _imageDiffOld = new(string.Empty);
    private readonly State<string> _imageDiffNew = new(string.Empty);
    private readonly State<string> _imageDiffNote = new(string.Empty);
    private string? _imageDiffForPath;
    private string? _folder;

    protected override void OnMount()
    {
        _folder = Git.Folder;
        Vm.Git.PropertyChanged += OnGitPropertyChanged;
    }

    protected override void OnUnmount()
    {
        Vm.Git.PropertyChanged -= OnGitPropertyChanged;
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
            return T(VexL.GitPublishRepository);
        }
        if ((Git.AheadBy ?? 0) > 0)
        {
            return T(VexL.GitPushOrigin);
        }
        return (Git.BehindBy ?? 0) > 0 ? T(VexL.GitPullOrigin) : T(VexL.GitFetchOrigin);
    }

    private string SyncSub()
    {
        if (Git.LastSync is { } last)
        {
            return T(VexL.GitLastPull) + " " + last;
        }
        return T(VexL.GitNeverPulled);
    }

    private async void Sync()
    {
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
        await Git.SyncAsync();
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
        RefreshImageDiff();
    }

    private void ShowChangeContextMenu(PointerEvent e, string path)
    {
        if (e.Button != PointerButtons.Right)
        {
            return;
        }
        _changeMenuPath.Value = path;
        _menuX.Value = e.Position.X;
        _menuY.Value = e.Position.Y;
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
            Vm.SetStatus(Vm.T(VexL.OpenFileLocation));
        }
        else
        {
            Vm.SetStatus(Vm.T(VexL.GitRevealMissingToast));
        }
    }

    private void RequestDiscard()
    {
        _discardTargetPath.Value = _changeMenuPath.Peek();
        _changeMenuOpen.Value = false;
        _discardVisible.Value = true;
    }

    private void CancelDiscard() => _discardVisible.Value = false;

    private void ConfirmDiscard()
    {
        var path = _discardTargetPath.Peek();
        _discardVisible.Value = false;
        var error = Git.DiscardChange(path);
        Vm.SetStatus(error is null ? Vm.T(VexL.GitDiscardedToast) : error);
    }

    private void ShowCommitContextMenu(PointerEvent e, string sha)
    {
        if (e.Button != PointerButtons.Right)
        {
            return;
        }
        _commitMenuSha.Value = sha;
        _menuX.Value = e.Position.X;
        _menuY.Value = e.Position.Y;
        _commitMenuOpen.Value = true;
        e.StopPropagation();
        e.PreventDefault();
    }

    private void OpenCommitInExplorer()
    {
        CloseMenus();
        if (Git.RepoRoot is { } root && Vex.Core.Shell.ShellRevealService.Reveal(root))
        {
            Vm.SetStatus(Vm.T(VexL.OpenFileLocation));
        }
    }

    private void OpenTagDialog()
    {
        CloseMenus();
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
        if (name.Length == 0 || name.Any(character => char.IsWhiteSpace(character)) ||
            name.Any(character => character is '~' or '^' or ':' or '?' or '*' or '[' or '\\'))
        {
            _tagError.Value = T(VexL.GitTagNameInvalid);
            return;
        }
        if (Git.CreateTagForCurrentRepo(name) is false)
        {
            _tagError.Value = T(VexL.GitTagNoCommits);
            return;
        }
        if (_tagPush.Peek())
        {
            var error = Git.PushTag(name);
            if (error is not null)
            {
                _tagError.Value = error;
                return;
            }
            Vm.SetStatus(Vm.T(VexL.GitTagPushedFormat, name));
        }
        else
        {
            Vm.SetStatus(Vm.T(VexL.GitTagCreatedFormat, name));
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
        _ = Git.SyncAsync();
    }

    private void LoadMoreHistory() => Git.LoadMoreHistory();

    private bool IsImageChangeSelected() =>
        Git.SelectedChangePath is { } path
        && Git.RepoRoot is { } root
        && GitService.IsImageDiffPath(Path.Combine(root, path.Replace('/', System.IO.Path.DirectorySeparatorChar)));

    private void RefreshImageDiff()
    {
        _imageDiffForPath = Git.SelectedChangePath;
        _imageDiffOld.Value = string.Empty;
        _imageDiffNew.Value = string.Empty;
        _imageDiffNote.Value = string.Empty;
        if (Git.SelectedChangePath is not { } changePath || Git.RepoRoot is not { } root)
        {
            return;
        }
        var absolute = Path.Combine(root, changePath.Replace('/', System.IO.Path.DirectorySeparatorChar));
        if (GitService.IsImageDiffPath(absolute) is false)
        {
            return;
        }
        try
        {
            using var service = new Vex.Git.GitService(root);
            var (oldStream, newStream) = service.OpenImageStreams(changePath);
            var folder = System.IO.Path.Combine(System.IO.Path.GetTempPath(), "VexNext", "GitImageDiff");
            Directory.CreateDirectory(folder);
            string? oldPath = null;
            string? newPath = null;
            try
            {
                if (oldStream is not null)
                {
                    oldPath = System.IO.Path.Combine(folder, "old-" + Guid.NewGuid().ToString("N") + System.IO.Path.GetExtension(absolute));
                    using var oldOutput = File.Create(oldPath);
                    oldStream.CopyTo(oldOutput);
                }
                if (newStream is not null)
                {
                    newPath = System.IO.Path.Combine(folder, "new-" + Guid.NewGuid().ToString("N") + System.IO.Path.GetExtension(absolute));
                    using var newOutput = File.Create(newPath);
                    newStream.CopyTo(newOutput);
                }
            }
            finally
            {
                oldStream?.Dispose();
                newStream?.Dispose();
            }
            if (oldPath is null && newPath is null)
            {
                _imageDiffNote.Value = T(VexL.GitBinaryFileNote);
                return;
            }
            _imageDiffOld.Value = oldPath ?? string.Empty;
            _imageDiffNew.Value = newPath ?? string.Empty;
            _imageDiffNote.Value = oldPath is not null && newPath is not null && FilesEqual(oldPath, newPath)
                ? T(VexL.GitImageDiffSamePixels)
                : T(VexL.GitImageDiffChangedPixels);
        }
        catch (Exception exception)
        {
            CodeWF.Toolkit.Logging.Logger.Warn($"[GitPane] {exception}", exception);
            _imageDiffNote.Value = T(VexL.GitDocumentDiffFailedNote);
        }
    }

    private static bool FilesEqual(string left, string right)
    {
        return File.ReadAllBytes(left).AsSpan().SequenceEqual(File.ReadAllBytes(right));
    }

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
        "A" => T(VexL.GitStatusAdded),
        "D" => T(VexL.GitStatusDeleted),
        "M" => T(VexL.GitStatusModified),
        "R" => T(VexL.GitStatusRenamed),
        "C" => T(VexL.GitStatusConflicted),
        _ => T(VexL.GitStatusUntracked),
    };

    private string SelectedCommitSubject() =>
        Git.History.FirstOrDefault(item => item.Sha == Git.SelectedCommitSha)?.Subject ?? string.Empty;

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
            if (_diffForBlocks is { } diff)
            {
                var left = 1;
                var right = 1;
                foreach (var hunk in diff.Hunks)
                {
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
                }
            }
        }
        return _diffBlocks;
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
    }

    private static string CellClass(char? kind) => kind switch
    {
        '-' => "del",
        '+' => "add",
        _ => "ctx",
    };

    private static string SplitRowKey(DiffBlockRow row) =>
        "s-" + (row.Left?.ToString() ?? "x") + "-" + (row.Right?.ToString() ?? "x") + "-" + (row.LeftKind?.ToString() ?? "n") + "-" + row.LeftText.GetHashCode(StringComparison.Ordinal).ToString() + "-" + row.RightText.GetHashCode(StringComparison.Ordinal).ToString();

    private static string UnifiedRowKey(DiffBlockRow row) =>
        "u-" + (row.Left?.ToString() ?? "x") + "-" + (row.Right?.ToString() ?? "x") + "-" + row.Kind + "-" + row.Text.GetHashCode(StringComparison.Ordinal).ToString();

    private readonly record struct DiffBlock(string? Header, DiffBlockRow? Row);

    private readonly record struct DiffBlockRow
    {
        public DiffBlockRow(string text, int? left, int? right, char kind)
        {
            LeftText = text;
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
        public string RightText { get; }
        public char? LeftKind { get; }
        public char? RightKind { get; }
        public int? Left { get; }
        public int? Right { get; }
        public bool IsSplit => RightText is not null;
        public char Kind => LeftKind ?? RightKind ?? ' ';
        public string Text => LeftText;
    }

    private string T(string key) => Vm.T(key);
}
