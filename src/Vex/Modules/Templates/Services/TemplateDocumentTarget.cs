using Vex.Modules.Shell.ViewModels;

namespace Vex.Modules.Templates.Services;

public interface ITemplateDocumentTarget
{
        string Markdown { get; }

        string CurrentDocumentName { get; }

        bool IsEditing { get; }

        void ApplyMarkdown(string markdown);

        Task NewDocumentFromTemplateAsync(string fileName, string markdown);
}

public sealed class MainWindowTemplateTarget(MainWindowViewModel main) : ITemplateDocumentTarget
{
    public string Markdown => main.Markdown;
    public string CurrentDocumentName => main.DocumentInfo.CurrentDocumentName;
    public bool IsEditing => main.Workbench.IsEditing;
    public void ApplyMarkdown(string markdown) => main.ApplyTemplateToCurrentDocument(markdown);
    public Task NewDocumentFromTemplateAsync(string fileName, string markdown) =>
        main.NewDocumentFromTemplateAsync(fileName, markdown);
}
