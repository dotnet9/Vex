using Vex.Core.Messaging;

namespace Vex.Core.Services;

public interface IWorkspaceDocumentState
{
    string Markdown { get; }

    string? FilePath { get; }

        event EventHandler<MarkdownDocumentChangedCommand>? DocumentChanged;

    void UpdateDocument(string markdown, string? filePath);
}
