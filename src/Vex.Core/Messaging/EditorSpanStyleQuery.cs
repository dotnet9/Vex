using CodeWF.Toolkit.EventBus;

namespace Vex.Core.Messaging;

public sealed class EditorSpanStyleQuery : Query<EditorSpanStyleInfo>
{
    public override EditorSpanStyleInfo Result { get; set; } = new(string.Empty);

    public EditorSpanStyleQuery(string property) => Property = property;

    public string Property { get; }
}

public sealed record EditorSpanStyleInfo(string Value);
