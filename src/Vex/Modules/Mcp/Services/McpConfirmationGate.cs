using System;
using System.Collections.Generic;
using System.Threading;
using System.Threading.Tasks;
using Vex.Core.Mcp;

namespace Vex.Modules.Mcp.Services;

public sealed record McpConfirmationDecision(bool Approved, bool Remember);

public sealed class McpConfirmationGate : IMcpConfirmationGate
{
    private static readonly HashSet<string> GatedTools =
    [
        "vex_replace_current_document",
        "vex_apply_text_edit",
        "vex_insert_text",
        "vex_replace_selection",
        "vex_replace_text",
        "vex_undo",
        "vex_redo",
        "vex_create_document",
        "vex_open_document",
        "vex_save_current_document",
        "vex_ui_copy_rendered_html",
    ];

    private readonly Func<bool> _isEnabled;
    private readonly Func<string, string, Task<McpConfirmationDecision>> _prompt;
    private readonly object _gate = new();
    private readonly HashSet<string> _allowed = new(StringComparer.Ordinal);
    private readonly HashSet<string> _denied = new(StringComparer.Ordinal);
    private readonly SemaphoreSlim _serial = new(1, 1);

    public McpConfirmationGate(
        Func<bool> isEnabled,
        Func<string, string, Task<McpConfirmationDecision>> prompt)
    {
        _isEnabled = isEnabled;
        _prompt = prompt;
    }

    public bool RequiresConfirmation(string toolName) => GatedTools.Contains(toolName);

    public bool Confirm(string toolName, string argumentsJson)
    {
        if (_isEnabled() is false)
        {
            return true;
        }
        if (HasRemembered(toolName) is { } remembered)
        {
            return remembered;
        }
        _serial.Wait();
        try
        {
            if (HasRemembered(toolName) is { } decided)
            {
                return decided;
            }
            var decision = _prompt(toolName, argumentsJson).GetAwaiter().GetResult();
            if (decision.Remember)
            {
                lock (_gate)
                {
                    (decision.Approved ? _allowed : _denied).Add(toolName);
                }
            }
            return decision.Approved;
        }
        finally
        {
            _serial.Release();
        }
    }

    private bool? HasRemembered(string toolName)
    {
        lock (_gate)
        {
            if (_allowed.Contains(toolName))
            {
                return true;
            }
            if (_denied.Contains(toolName))
            {
                return false;
            }
        }
        return null;
    }
}
