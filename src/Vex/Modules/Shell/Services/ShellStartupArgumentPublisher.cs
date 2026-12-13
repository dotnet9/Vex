using Vex.Core.Messaging;

namespace Vex.Modules.Shell.Services;

public sealed class ShellStartupArgumentPublisher : IShellStartupArgumentPublisher
{
    public void PublishStartupArguments(IEnumerable<string> arguments)
    {
        var normalizedArguments = arguments.ToArray();
        
        CodeWF.Toolkit.EventBus.EventBus.Default.Publish(new ShellStartupArgumentsCommand(normalizedArguments));
    }
}
