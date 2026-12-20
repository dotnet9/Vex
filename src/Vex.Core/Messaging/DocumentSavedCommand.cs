using CodeWF.Toolkit.EventBus;

namespace Vex.Core.Messaging;

public sealed class DocumentSavedCommand : Command
{
    public DocumentSavedCommand(string filePath) => FilePath = filePath;

    public Guid? DocumentSource { get; init; }

    public string FilePath { get; }
}
