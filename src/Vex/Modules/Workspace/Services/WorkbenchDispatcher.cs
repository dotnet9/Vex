using System;
using System.Threading;
using System.Threading.Tasks;

namespace Vex.Modules.Workspace.Services;

internal sealed class WorkbenchDispatcher(Action<Action> post) : SynchronizationContext
{
    public override SynchronizationContext CreateCopy() => this;

    public override void Post(SendOrPostCallback callback, object? state) =>
        post(() => Run(() =>
        {
            callback(state);
            return Task.CompletedTask;
        }));

    public T Run<T>(Func<T> action) where T : Task
    {
        var previous = Current;
        SetSynchronizationContext(this);
        try { return action(); }
        finally { SetSynchronizationContext(previous); }
    }
}
