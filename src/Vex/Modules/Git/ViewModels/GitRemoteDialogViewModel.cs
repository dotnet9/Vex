using Irihi.Avalonia.Shared.Contracts;
using ReactiveUI;

namespace Vex.Modules.Git.ViewModels;

public sealed class GitRemoteDialogViewModel : ReactiveObject, IDialogContext
{
    private readonly Func<string, string> _localize;
    private string _url = string.Empty;
    private string _errorText = string.Empty;

    public GitRemoteDialogViewModel(string? currentUrl, Func<string, string> localize)
    {
        _localize = localize;
        _url = currentUrl ?? string.Empty;
    }

    public event EventHandler<object?>? RequestClose;

        public string Url { get => _url; set { this.RaiseAndSetIfChanged(ref _url, value); ErrorText = string.Empty; } }

    public bool HasError => ErrorText.Length > 0;

    public string ErrorText { get => _errorText; private set { this.RaiseAndSetIfChanged(ref _errorText, value); this.RaisePropertyChanged(nameof(HasError)); } }

        public void Save()
    {
        var value = Url.Trim();
        if (!ShellGitViewModel.IsValidRemoteUrl(value))
        {
            ErrorText = _localize(Vex.VexL.GitRemoteUrlError);
            return;
        }
        RequestClose?.Invoke(this, value);
    }

    public void Cancel() => RequestClose?.Invoke(this, null);

    public void Close() => Cancel();
}
