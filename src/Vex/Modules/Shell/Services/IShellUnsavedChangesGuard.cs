using Vex.Modules.Shell.ViewModels;

namespace Vex.Modules.Shell.Services;

public interface IShellUnsavedChangesGuard
{
        Task RunAsync(
        bool isModified,
        string? currentFilePath,
        Func<Task> continuation,
        Action? cancellation = null,
        Func<Task>? saveAsync = null,
        Func<bool>? isStillModified = null,
        ShellUnsavedFlow flow = ShellUnsavedFlow.Switch);
}
