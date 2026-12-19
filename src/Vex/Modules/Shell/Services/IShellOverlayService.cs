using Vex.Modules.Shell.ViewModels;

namespace Vex.Modules.Shell.Services;

public interface IShellOverlayService
{
    Task<Vex.Modules.Shell.Views.DocumentReviewChoice> ShowDocumentReviewAsync(Vex.Modules.Shell.Views.ShellDocumentReviewModel model);
    Task<Vex.Modules.Workspace.Services.TableDimensions?> ShowInsertTableAsync();

        Task<bool> ConfirmDeleteAsync(string confirmationText, string warningText, string deletePath);

    Task<bool> ConfirmOpenLinkAsync(string url);



    Task ShowAboutAsync();

        Task ShowUpdatesAsync();

        ShellUpdateViewModel UpdateSession { get; }

        Vex.Modules.Shell.Views.ShellUpdateWindow? UpdateWindow { get; }

        void StartUpdateWatch();

    Task ShowPreferencesAsync(ShellPreferencesViewModel viewModel, string category = "general");

    Task ShowMcpSettingsAsync(McpSettingsViewModel viewModel);

        Task ShowTemplateCenterAsync(Vex.Modules.Templates.ViewModels.TemplateViewMode initialMode = Vex.Modules.Templates.ViewModels.TemplateViewMode.Picker, string? initialSourceFile = null);

        Task ShowTemplateSaveAsync(string? sourceFilePath = null);

    Task ShowMcpAuditAsync(Vex.Modules.Mcp.Services.IMcpOperationAuditService auditService, string title, string refreshText, string emptyText);

        Task<string?> ShowQuickOpenAsync(Vex.Modules.Shell.ViewModels.ShellQuickOpenViewModel viewModel);

        Task<string?> ShowGitRemoteAsync(string? currentUrl);

        Task<string?> ShowGitPatAsync();

        Task<Vex.Modules.Git.ViewModels.GitBranchDialogResult?> ShowGitBranchDialogAsync(
        Vex.Modules.Git.ViewModels.GitBranchDialogRequest request);

        Task<string?> ShowGitMergeDialogAsync(string currentBranch, IReadOnlyList<string> sourceBranches);

        Task<bool> ShowGitBranchDeleteConfirmAsync(string branchName);
}
