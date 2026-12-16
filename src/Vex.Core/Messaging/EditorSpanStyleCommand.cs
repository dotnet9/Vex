using CodeWF.Toolkit.EventBus;

namespace Vex.Core.Messaging;

public sealed class EditorSpanStyleCommand : Command
{
    public EditorSpanStyleCommand(string property, string value)
    {
        Property = property;
        Value = value;
    }

    public string Property { get; }

    public string Value { get; }
}
