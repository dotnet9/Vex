using Vex.Core.Messaging;
using Vex.Core.Services;

namespace Vex.Modules.Workspace.Services;

public sealed class WorkspaceDocumentState : IWorkspaceDocumentState
{
    private string _markdown = string.Empty;
    private string? _filePath;

    public string Markdown => _markdown;

    public string? FilePath => _filePath;

        public event EventHandler<MarkdownDocumentChangedCommand>? DocumentChanged;

    public void UpdateDocument(string markdown, string? filePath)
    {
        var normalized = markdown ?? string.Empty;
        var normalizedPath = string.IsNullOrWhiteSpace(filePath) ? null : filePath;
        
        if (_markdown == normalized && string.Equals(_filePath, normalizedPath, StringComparison.Ordinal))
        {
            return;
        }

        _markdown = normalized;
        _filePath = normalizedPath;

        var command = new MarkdownDocumentChangedCommand(_markdown, _filePath);
        
        CodeWF.Toolkit.EventBus.EventBus.Default.Publish(command);
        DocumentChanged?.Invoke(this, command);
    }
}
