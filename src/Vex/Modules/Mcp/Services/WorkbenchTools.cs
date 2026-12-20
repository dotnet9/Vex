using System;
using System.Text.Json;
using Vex.Core.Mcp;
using Vex.Modules.Workspace.ViewModels;

namespace Vex.Modules.Mcp.Services;

public sealed class WorkbenchTools
{
    private readonly WorkbenchViewModel _vm;

    public WorkbenchTools(WorkbenchViewModel vm)
    {
        _vm = vm;
    }

    public void RegisterAll(McpToolRegistry registry, Action<Action>? post = null)
    {
        registry.Register(new GitStatusTool(_vm));
        registry.Register(new GitCommitTool(_vm));
        registry.Register(new GitPushTool(_vm));
        registry.Register(new GitTagTool(_vm));
        registry.Register(new GitPullTool(_vm));
        registry.Register(new GetCurrentDocumentTool(_vm));
        registry.Register(new GetDocumentOutlineTool(_vm));
        registry.Register(new GetSelectionTool(_vm));
        registry.Register(new GetRenderedHtmlTool(_vm));
        registry.Register(new GetAppStatusTool(_vm));
        registry.Register(new GetOperationAuditTool(_vm));
        registry.Register(new ListFilesTool(_vm));
        registry.Register(new ReplaceCurrentDocumentTool(_vm));
        registry.Register(new ApplyTextEditTool(_vm));
        registry.Register(new InsertTextTool(_vm));
        registry.Register(new ReplaceSelectionTool(_vm));
        registry.Register(new ReplaceTextTool(_vm));
        registry.Register(new UndoTool(_vm));
        registry.Register(new RedoTool(_vm));
        registry.Register(new OpenDocumentTool(_vm));
        registry.Register(new CreateDocumentTool(_vm));
        registry.Register(new SaveCurrentDocumentTool(_vm));
        registry.Register(new RefreshPreviewTool(_vm));
        registry.Register(new UiGetStateTool(_vm));
        registry.Register(new UiSetThemeTool(_vm));
        registry.Register(new UiSetTypographyTool(_vm));
        registry.Register(new UiSetLanguageTool(_vm));
        registry.Register(new UiSetLayoutTool(_vm));
        registry.Register(new UiShowSidebarTabTool(_vm));
        registry.Register(new UiOpenPanelTool(_vm));
        registry.Register(new UiRefreshPreviewTool(_vm));
        registry.Register(new UiApplyEditorCommandTool(_vm));
        registry.Register(new UiExportTool(_vm));
        registry.Register(new UiCopyRenderedHtmlTool(_vm));
        if (post is not null)
            foreach (var tool in registry.Tools)
                if (tool is ContractTool contract) contract.Post = post;
    }
}
