using System;
using System.Linq;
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

    public void RegisterAll(McpToolRegistry registry)
    {
        registry.Register(new GetDocumentTool(_vm));
        registry.Register(new SetDocumentTool(_vm));
        registry.Register(new GetStatusTool(_vm));
        registry.Register(new SetStatusTool(_vm));
        registry.Register(new GetOutlineTool(_vm));
    }
}

internal sealed class GetDocumentTool : IMcpTool
{
    private readonly WorkbenchViewModel _vm;

    public GetDocumentTool(WorkbenchViewModel vm)
    {
        _vm = vm;
    }

    public string Name => "vex_get_document";

    public string Description => "Read the current Markdown document with file path and dirty state.";

    public string Invoke(string argumentsJson)
    {
        return JsonSerializer.Serialize(new
        {
            filePath = _vm.FilePath,
            fileName = _vm.FileName,
            markdown = _vm.Markdown,
            isDirty = _vm.IsDirty,
        });
    }
}

internal sealed class SetDocumentTool : IMcpTool
{
    private readonly WorkbenchViewModel _vm;

    public SetDocumentTool(WorkbenchViewModel vm)
    {
        _vm = vm;
    }

    public string Name => "vex_set_document";

    public string Description => "Replace the current Markdown content. The change joins the shared undo history.";

    public string Invoke(string argumentsJson)
    {
        using var document = JsonDocument.Parse(string.IsNullOrWhiteSpace(argumentsJson) ? "{}" : argumentsJson);
        if (!document.RootElement.TryGetProperty("markdown", out var markdownElement) ||
            markdownElement.ValueKind != JsonValueKind.String)
        {
            throw new ArgumentException("arguments.markdown (string) is required.");
        }
        _vm.SetMarkdown(markdownElement.GetString() ?? string.Empty);
        return JsonSerializer.Serialize(new { applied = true, isDirty = _vm.IsDirty });
    }
}

internal sealed class GetStatusTool : IMcpTool
{
    private readonly WorkbenchViewModel _vm;

    public GetStatusTool(WorkbenchViewModel vm)
    {
        _vm = vm;
    }

    public string Name => "vex_get_status";

    public string Description => "Read workbench status text, word count and layout.";

    public string Invoke(string argumentsJson)
    {
        return JsonSerializer.Serialize(new
        {
            status = _vm.StatusText,
            wordCount = _vm.WordCount,
            characterCount = _vm.CharacterCount,
            layout = _vm.Layout,
            isDark = _vm.ThemeService.IsDark,
            palette = _vm.ThemeService.Palette,
            language = _vm.I18n.Culture,
        });
    }
}

internal sealed class SetStatusTool : IMcpTool
{
    private readonly WorkbenchViewModel _vm;

    public SetStatusTool(WorkbenchViewModel vm)
    {
        _vm = vm;
    }

    public string Name => "vex_set_status";

    public string Description => "Write a status bar message.";

    public string Invoke(string argumentsJson)
    {
        using var document = JsonDocument.Parse(string.IsNullOrWhiteSpace(argumentsJson) ? "{}" : argumentsJson);
        if (!document.RootElement.TryGetProperty("text", out var textElement) ||
            textElement.ValueKind != JsonValueKind.String)
        {
            throw new ArgumentException("arguments.text (string) is required.");
        }
        _vm.SetStatus(textElement.GetString() ?? string.Empty);
        return JsonSerializer.Serialize(new { applied = true });
    }
}

internal sealed class GetOutlineTool : IMcpTool
{
    private readonly WorkbenchViewModel _vm;

    public GetOutlineTool(WorkbenchViewModel vm)
    {
        _vm = vm;
    }

    public string Name => "vex_get_outline";

    public string Description => "Read the heading outline with numbering and source offsets.";

    public string Invoke(string argumentsJson)
    {
        var items = _vm.OutlineItems.Select(item => new
        {
            level = item.Level,
            title = item.Title,
            line = item.Line,
            number = item.Number,
        });
        return JsonSerializer.Serialize(new { items });
    }
}
