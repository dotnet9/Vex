using System;
using System.Collections.Generic;
using System.Threading.Tasks;
using Vex.Modules.Mcp.Services;
using Xunit;

namespace Vex.Tests.Services;

public sealed class McpConfirmationGateTests
{
    private static readonly string[] AllContractTools =
    [
        "vex_git_status", "vex_git_commit", "vex_git_push", "vex_git_tag", "vex_git_pull",
        "vex_get_current_document", "vex_get_document_outline", "vex_get_selection",
        "vex_get_rendered_html", "vex_get_app_status", "vex_get_operation_audit", "vex_list_files",
        "vex_replace_current_document", "vex_apply_text_edit", "vex_insert_text",
        "vex_replace_selection", "vex_replace_text", "vex_undo", "vex_redo",
        "vex_open_document", "vex_create_document", "vex_save_current_document",
        "vex_refresh_preview", "vex_ui_get_state", "vex_ui_set_theme", "vex_ui_set_typography",
        "vex_ui_set_language", "vex_ui_set_layout", "vex_ui_show_sidebar_tab", "vex_ui_open_panel",
        "vex_ui_refresh_preview", "vex_ui_apply_editor_command", "vex_ui_export_current_document",
        "vex_ui_copy_rendered_html",
    ];

    private static readonly string[] GatedTools =
    [
        "vex_replace_current_document", "vex_apply_text_edit", "vex_insert_text",
        "vex_replace_selection", "vex_replace_text", "vex_undo", "vex_redo",
        "vex_create_document", "vex_open_document", "vex_save_current_document",
        "vex_ui_copy_rendered_html",
    ];

    private static McpConfirmationGate CreateGate(
        bool enabled,
        Func<string, McpConfirmationDecision>? prompt = null,
        List<string>? promptLog = null)
    {
        return new McpConfirmationGate(
            () => enabled,
            (tool, args) =>
            {
                promptLog?.Add(tool);
                return Task.FromResult(prompt is null
                    ? new McpConfirmationDecision(true, false)
                    : prompt(tool));
            });
    }

    [Fact]
    public void RequiresConfirmation_CoversExactlyWriteOperationTools()
    {
        var gate = CreateGate(enabled: true);
        var gated = new HashSet<string>(GatedTools);
        foreach (var tool in AllContractTools)
        {
            Assert.Equal(gated.Contains(tool), gate.RequiresConfirmation(tool));
        }
        Assert.False(gate.RequiresConfirmation("vex_unknown"));
    }

    [Fact]
    public void Confirm_DisabledSettingAllowsWithoutPrompt()
    {
        var prompts = new List<string>();
        var gate = CreateGate(enabled: false, promptLog: prompts);
        Assert.True(gate.Confirm("vex_undo", "{}"));
        Assert.Empty(prompts);
    }

    [Fact]
    public void Confirm_ApprovedWithoutRememberAsksAgain()
    {
        var prompts = new List<string>();
        var gate = CreateGate(
            enabled: true,
            prompt: _ => new McpConfirmationDecision(true, false),
            promptLog: prompts);
        Assert.True(gate.Confirm("vex_undo", "{}"));
        Assert.True(gate.Confirm("vex_undo", "{}"));
        Assert.Equal(2, prompts.Count);
    }

    [Fact]
    public void Confirm_RememberedAllowSkipsLaterPrompts()
    {
        var prompts = new List<string>();
        var gate = CreateGate(
            enabled: true,
            prompt: _ => new McpConfirmationDecision(true, true),
            promptLog: prompts);
        Assert.True(gate.Confirm("vex_save_current_document", "{}"));
        Assert.True(gate.Confirm("vex_save_current_document", "{}"));
        Assert.Single(prompts);
    }

    [Fact]
    public void Confirm_RememberedDenyBlocksLaterCalls()
    {
        var prompts = new List<string>();
        var gate = CreateGate(
            enabled: true,
            prompt: _ => new McpConfirmationDecision(false, true),
            promptLog: prompts);
        Assert.False(gate.Confirm("vex_replace_current_document", "{}"));
        Assert.False(gate.Confirm("vex_replace_current_document", "{}"));
        Assert.Single(prompts);
    }

    [Fact]
    public void Confirm_DenyAndAllowDecisionsAreIndependentPerTool()
    {
        var gate = CreateGate(enabled: true, prompt: tool =>
            tool == "vex_undo"
                ? new McpConfirmationDecision(true, true)
                : new McpConfirmationDecision(false, true));
        Assert.True(gate.Confirm("vex_undo", "{}"));
        Assert.False(gate.Confirm("vex_redo", "{}"));
        Assert.True(gate.Confirm("vex_undo", "{}"));
        Assert.False(gate.Confirm("vex_redo", "{}"));
    }
}
