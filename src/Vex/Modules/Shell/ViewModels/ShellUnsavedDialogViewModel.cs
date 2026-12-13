using System.Runtime.CompilerServices;
using Irihi.Avalonia.Shared.Contracts;
using ReactiveUI;

namespace Vex.Modules.Shell.ViewModels;

public enum ShellUnsavedDecision
{
        Save = 1,

        Discard = 2,

        Cancel = 0
}

public enum ShellUnsavedFlow
{
    Switch,
    Exit,
}

public sealed class ShellUnsavedDialogViewModel : ReactiveObject, IDialogContext
{
    private ShellUnsavedDecision? _decision;

    public ShellUnsavedDialogViewModel(ShellUnsavedFlow flow)
    {
        Flow = flow;
    }

    public ShellUnsavedFlow Flow { get; }

    public ShellUnsavedDecision Decision => _decision ?? ShellUnsavedDecision.Cancel;

    public event EventHandler<object?>? RequestClose;

    public void Save() => Complete(ShellUnsavedDecision.Save);

    public void Discard() => Complete(ShellUnsavedDecision.Discard);

    public void Cancel() => Complete(ShellUnsavedDecision.Cancel);

    public void Close() => Cancel();

    private void Complete(ShellUnsavedDecision decision)
    {
        if (_decision is not null)
        {
            return;
        }

        _decision = decision;
        RequestClose?.Invoke(this, decision);
    }
}
