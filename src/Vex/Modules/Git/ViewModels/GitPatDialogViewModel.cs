using Irihi.Avalonia.Shared.Contracts;
using ReactiveUI;

namespace Vex.Modules.Git.ViewModels;

public sealed class GitPatDialogViewModel : ReactiveObject, IDialogContext
{
    private string _token = string.Empty;
    private bool _remember = true;

    public event EventHandler<object?>? RequestClose;

    public string Token { get => _token; set => this.RaiseAndSetIfChanged(ref _token, value); }

        public bool Remember { get => _remember; set => this.RaiseAndSetIfChanged(ref _remember, value); }

    public bool CanSave => !string.IsNullOrWhiteSpace(Token);

    public void Save()
    {
        if (!CanSave) return;
        RequestClose?.Invoke(this, ShellGitViewModel.EncodePatAnswer(Token.Trim(), Remember));
    }

    public void Cancel() => RequestClose?.Invoke(this, null);

    public void Close() => Cancel();
}
