using Irihi.Avalonia.Shared.Contracts;
using ReactiveUI;

namespace Vex.Modules.Git.ViewModels;

public sealed class GitMergeDialogViewModel : ReactiveObject, IDialogContext
{
    private readonly Func<string, string> _localize;
    private string _selectedSource;

    public GitMergeDialogViewModel(string currentBranch, IReadOnlyList<string> sourceBranches, Func<string, string> localize)
    {
        _localize = localize;
        CurrentBranch = currentBranch;
        Sources = sourceBranches;
        _selectedSource = sourceBranches.FirstOrDefault() ?? string.Empty;
    }

    public event EventHandler<object?>? RequestClose;

    public string CurrentBranch { get; }

    public IReadOnlyList<string> Sources { get; }

        public string Title => _localize(Vex.VexL.GitMergeInto) + " " + CurrentBranch;

        public string SourceLabel => _localize(Vex.VexL.GitMergeChoose);

        public string NoteText => string.Format(_localize(Vex.VexL.GitMergeNoteFormat), SelectedSource, CurrentBranch);

    public string SelectedSource
    {
        get => _selectedSource;
        set
        {
            if (_selectedSource == value) return;
            _selectedSource = value;
            this.RaisePropertyChanged(nameof(SelectedSource));
            this.RaisePropertyChanged(nameof(NoteText));
        }
    }

    public void Save()
    {
        if (string.IsNullOrWhiteSpace(SelectedSource)) return;
        RequestClose?.Invoke(this, SelectedSource);
    }

    public void Cancel() => RequestClose?.Invoke(this, null);

    public void Close() => Cancel();
}
