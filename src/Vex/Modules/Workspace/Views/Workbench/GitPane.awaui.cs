using System;
using System.Collections.Generic;
using System.ComponentModel;
using System.Linq;
using AwAUI.Mvvm;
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

    private void Sync()
    {
        if (Git.RemoteLabel is null) ShowRemote();
        else _ = Git.SyncAsync();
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

    private void SelectChange(GitViewModel.GitChangeRow row) => Git.SelectChange(row.Path);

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

    private IReadOnlyList<DiffBlock> DiffBlocks()
    {
        if (!ReferenceEquals(_diffForBlocks, Git.CurrentDiff))
        {
            _diffForBlocks = Git.CurrentDiff;
            _diffBlocks.Clear();
            if (_diffForBlocks is { } diff)
            {
                var left = 1;
                var right = 1;
                foreach (var hunk in diff.Hunks)
                {
                    _diffBlocks.Add(new DiffBlock(hunk.Header, null));
                    foreach (var line in hunk.Lines)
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
                        _diffBlocks.Add(new DiffBlock(null, new DiffRow(line.Kind, line.Text, lno, rno)));
                    }
                }
            }
        }
        return _diffBlocks;
    }

    private readonly record struct DiffBlock(string? Header, DiffRow? Row);

    private readonly record struct DiffRow(char Kind, string Text, int? Left, int? Right);

    private string T(string key) => Vm.T(key);
}
