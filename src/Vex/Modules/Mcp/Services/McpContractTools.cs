using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.Json;
using CodeWF.Toolkit.EventBus;
using Vex.Core.Export;
using Vex.Core.Messaging;
using Vex.Core.Mcp;
using Vex.Core.Models;
using Vex.Modules.Workspace.Services;
using Vex.Modules.Workspace.ViewModels;

namespace Vex.Modules.Mcp.Services;

internal abstract class ContractTool : IMcpTool
{
    protected ContractTool(WorkbenchViewModel vm)
    {
        Vm = vm;
    }

    protected WorkbenchViewModel Vm { get; }

    public abstract string Name { get; }

    public abstract string Description { get; }

    public virtual string InputSchema => "{\"type\":\"object\",\"properties\":{},\"required\":[]}";

    public string Invoke(string argumentsJson)
    {
        using var document = JsonDocument.Parse(
            string.IsNullOrWhiteSpace(argumentsJson) ? "{}" : argumentsJson);
        return InvokeCore(document.RootElement);
    }

    protected abstract string InvokeCore(JsonElement args);

    protected static string ArgString(JsonElement args, string name, string? fallback = null)
    {
        if (args.TryGetProperty(name, out var element) && element.ValueKind == JsonValueKind.String)
        {
            return element.GetString() ?? fallback ?? string.Empty;
        }
        return fallback ?? string.Empty;
    }

    protected static bool ArgBool(JsonElement args, string name, bool fallback = false)
    {
        return args.TryGetProperty(name, out var element) && element.ValueKind == JsonValueKind.True
            ? true
            : args.TryGetProperty(name, out element) && element.ValueKind == JsonValueKind.False
                ? false
                : fallback;
    }

    protected static int ArgInt(JsonElement args, string name, int fallback = 0)
    {
        return args.TryGetProperty(name, out var element) && element.TryGetInt32(out var value) ? value : fallback;
    }

    protected static string Ok(object payload) => JsonSerializer.Serialize(payload);

    protected static string Fail(string message) => throw new ArgumentException(message);
}

internal sealed class GitStatusTool : ContractTool
{
    public GitStatusTool(WorkbenchViewModel vm) : base(vm) { }

    public override string Name => "vex_git_status";

    public override string Description => "Workspace status of the Git repository containing the current document.";

    protected override string InvokeCore(JsonElement args)
    {
        var git = Vm.Git;
        git.Refresh();
        return Ok(new
        {
            hasRepo = git.HasRepo,
            repoName = git.RepoName,
            branch = git.Branch,
            aheadBy = git.AheadBy,
            behindBy = git.BehindBy,
            changes = git.Changes.Select(c => new { c.Path, c.KindLabel }).ToArray(),
        });
    }
}

internal sealed class GitCommitTool : ContractTool
{
    public GitCommitTool(WorkbenchViewModel vm) : base(vm) { }

    public override string Name => "vex_git_commit";

    public override string Description => "Commit current workspace changes. summary is required, description optional.";

    public override string InputSchema =>
        "{\"type\":\"object\",\"properties\":{\"summary\":{\"type\":\"string\"},\"description\":{\"type\":\"string\"}},\"required\":[\"summary\"]}";

    protected override string InvokeCore(JsonElement args)
    {
        var summary = ArgString(args, "summary");
        var description = ArgString(args, "description");
        if (string.IsNullOrWhiteSpace(summary))
        {
            return Fail("summary is required.");
        }
        var committed = Vm.Git.TryCommit(summary, string.IsNullOrEmpty(description) ? null : description, out var error);
        return committed ? Ok(new { committed = true }) : Fail(error);
    }
}

internal sealed class GitPushTool : ContractTool
{
    public GitPushTool(WorkbenchViewModel vm) : base(vm) { }

    public override string Name => "vex_git_push";

    public override string Description => "Push the current branch to its remote.";

    protected override string InvokeCore(JsonElement args)
    {
        var pushed = Vm.Git.PushAsync().GetAwaiter().GetResult();
        return pushed ? Ok(new { pushed = true }) : Fail("No repository is open.");
    }
}

internal sealed class GitTagTool : ContractTool
{
    public GitTagTool(WorkbenchViewModel vm) : base(vm) { }

    public override string Name => "vex_git_tag";

    public override string Description => "Create a tag on the current commit and optionally push it.";

    public override string InputSchema =>
        "{\"type\":\"object\",\"properties\":{\"name\":{\"type\":\"string\"},\"push\":{\"type\":\"boolean\"}},\"required\":[\"name\"]}";

    protected override string InvokeCore(JsonElement args)
    {
        var name = ArgString(args, "name");
        if (string.IsNullOrWhiteSpace(name))
        {
            return Fail("name is required.");
        }
        var created = Vm.Git.CreateTagForCurrentRepo(name);
        if (!created)
        {
            return Fail("No repository is open.");
        }
        var pushed = ArgBool(args, "push") && Vm.Git.PushAsync().GetAwaiter().GetResult();
        return Ok(new { created = true, pushed });
    }
}

internal sealed class GitPullTool : ContractTool
{
    public GitPullTool(WorkbenchViewModel vm) : base(vm) { }

    public override string Name => "vex_git_pull";

    public override string Description => "Pull and fast-forward the current branch from its remote.";

    protected override string InvokeCore(JsonElement args)
    {
        var pulled = Vm.Git.PullAsync().GetAwaiter().GetResult();
        return pulled ? Ok(new { pulled = true }) : Fail("No repository is open.");
    }
}

internal sealed class GetCurrentDocumentTool : ContractTool
{
    public GetCurrentDocumentTool(WorkbenchViewModel vm) : base(vm) { }

    public override string Name => "vex_get_current_document";

    public override string Description => "Read the current Markdown document content with file path and dirty state.";

    protected override string InvokeCore(JsonElement args)
    {
        return Ok(new
        {
            filePath = Vm.FilePath,
            fileName = Vm.FileName,
            markdown = Vm.Markdown,
            isDirty = Vm.IsDirty,
        });
    }
}

internal sealed class GetDocumentOutlineTool : ContractTool
{
    public GetDocumentOutlineTool(WorkbenchViewModel vm) : base(vm) { }

    public override string Name => "vex_get_document_outline";

    public override string Description => "Heading outline of the current document.";

    protected override string InvokeCore(JsonElement args)
    {
        return Ok(new
        {
            outline = Vm.OutlineItems.Select(item => new
            {
                level = item.Level,
                number = item.Number,
                title = item.Title,
                line = item.Line,
            }).ToArray(),
        });
    }
}

internal sealed class GetSelectionTool : ContractTool
{
    public GetSelectionTool(WorkbenchViewModel vm) : base(vm) { }

    public override string Name => "vex_get_selection";

    public override string Description => "Current editor selection offsets (UTF-16 units) and selected text.";

    protected override string InvokeCore(JsonElement args)
    {
        var request = new EditorSelectionQuery();
        EventBus.Default.Query(request);
        return Ok(new
        {
            startOffset = request.Result.StartOffset,
            length = request.Result.Length,
            text = request.Result.Text,
        });
    }
}

internal sealed class GetRenderedHtmlTool : ContractTool
{
    public GetRenderedHtmlTool(WorkbenchViewModel vm) : base(vm) { }

    public override string Name => "vex_get_rendered_html";

    public override string Description => "Rendered HTML body of the current Markdown document.";

    protected override string InvokeCore(JsonElement args)
    {
        return Ok(new { html = ExportService.RenderBodyHtml(Vm.Markdown) });
    }
}

internal sealed class GetAppStatusTool : ContractTool
{
    public GetAppStatusTool(WorkbenchViewModel vm) : base(vm) { }

    public override string Name => "vex_get_app_status";

    public override string Description => "Application status: layout, appearance, document identity and counters.";

    protected override string InvokeCore(JsonElement args)
    {
        return Ok(new
        {
            statusText = Vm.StatusText,
            layout = Vm.Layout,
            theme = Vm.ThemeService.Theme,
            palette = Vm.ThemeService.Palette,
            typography = Vm.TypographyKey,
            language = Vm.I18n.Culture,
            filePath = Vm.FilePath,
            isDirty = Vm.IsDirty,
            wordCount = Vm.WordCount,
            characterCount = Vm.CharacterCount,
        });
    }
}

internal sealed class GetOperationAuditTool : ContractTool
{
    public GetOperationAuditTool(WorkbenchViewModel vm) : base(vm) { }

    public override string Name => "vex_get_operation_audit";

    public override string Description => "Most recent MCP operation audit entries.";

    protected override string InvokeCore(JsonElement args)
    {
        var logPath = Path.Combine(
            Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "VexNext", "mcp-audit.jsonl");
        if (!File.Exists(logPath))
        {
            return Ok(new { entries = Array.Empty<string>(), logPath });
        }
        var lines = File.ReadAllLines(logPath);
        return Ok(new { entries = lines.Skip(Math.Max(0, lines.Length - 50)).ToArray(), logPath });
    }
}

internal sealed class ListFilesTool : ContractTool
{
    public ListFilesTool(WorkbenchViewModel vm) : base(vm) { }

    public override string Name => "vex_list_files";

    public override string Description => "Markdown file list inside the authorized workspace roots.";

    protected override string InvokeCore(JsonElement args)
    {
        var files = new List<string>();
        Collect(Vm.TreeRoot, files);
        return Ok(new { files = files.Select(Path.GetFullPath).ToArray() });
    }

    private static void Collect(FileNode? node, List<string> files)
    {
        if (node is null)
        {
            return;
        }
        if (node.IsDirectory is false)
        {
            files.Add(node.FullPath);
            return;
        }
        foreach (var child in node.Children)
        {
            Collect(child, files);
        }
    }
}

internal sealed class ReplaceCurrentDocumentTool : ContractTool
{
    public ReplaceCurrentDocumentTool(WorkbenchViewModel vm) : base(vm) { }

    public override string Name => "vex_replace_current_document";

    public override string Description => "Replace the whole document body. Recoverable via undo.";

    public override string InputSchema =>
        "{\"type\":\"object\",\"properties\":{\"markdown\":{\"type\":\"string\"},\"reason\":{\"type\":\"string\"}},\"required\":[\"markdown\"]}";

    protected override string InvokeCore(JsonElement args)
    {
        if (args.TryGetProperty("markdown", out var markdownElement) is false || markdownElement.ValueKind is not JsonValueKind.String)
        {
            return Fail("markdown is required.");
        }
        Vm.SetMarkdown(markdownElement.GetString() ?? string.Empty);
        return Ok(new { replaced = true, characters = Vm.CharacterCount });
    }
}

internal sealed class ApplyTextEditTool : ContractTool
{
    public ApplyTextEditTool(WorkbenchViewModel vm) : base(vm) { }

    public override string Name => "vex_apply_text_edit";

    public override string Description => "Replace a range of the document (UTF-16 offsets). Recoverable via undo.";

    public override string InputSchema =>
        "{\"type\":\"object\",\"properties\":{\"startOffset\":{\"type\":\"integer\"},\"length\":{\"type\":\"integer\"},\"replacement\":{\"type\":\"string\"},\"reason\":{\"type\":\"string\"}},\"required\":[\"startOffset\",\"length\",\"replacement\"]}";

    protected override string InvokeCore(JsonElement args)
    {
        var start = ArgInt(args, "startOffset");
        var length = ArgInt(args, "length");
        var replacement = ArgString(args, "replacement");
        var markdown = Vm.Markdown;
        if (start < 0 || length < 0 || start + length > markdown.Length)
        {
            return Fail($"Range out of bounds: document has {markdown.Length} characters.");
        }
        Vm.SetMarkdown(markdown[..start] + replacement + markdown[(start + length)..]);
        return Ok(new { applied = true, offset = start, inserted = replacement.Length });
    }
}

internal sealed class InsertTextTool : ContractTool
{
    public InsertTextTool(WorkbenchViewModel vm) : base(vm) { }

    public override string Name => "vex_insert_text";

    public override string Description => "Insert text at an offset (defaults to the end). Recoverable via undo.";

    public override string InputSchema =>
        "{\"type\":\"object\",\"properties\":{\"text\":{\"type\":\"string\"},\"offset\":{\"type\":\"integer\"}},\"required\":[\"text\"]}";

    protected override string InvokeCore(JsonElement args)
    {
        var text = ArgString(args, "text");
        var offset = ArgInt(args, "offset", Vm.Markdown.Length);
        if (offset < 0 || offset > Vm.Markdown.Length)
        {
            return Fail($"Offset out of bounds: document has {Vm.Markdown.Length} characters.");
        }
        Vm.InsertAt(offset, text);
        return Ok(new { inserted = true, offset });
    }
}

internal sealed class ReplaceSelectionTool : ContractTool
{
    public ReplaceSelectionTool(WorkbenchViewModel vm) : base(vm) { }

    public override string Name => "vex_replace_selection";

    public override string Description => "Replace the current editor selection with text.";

    public override string InputSchema =>
        "{\"type\":\"object\",\"properties\":{\"text\":{\"type\":\"string\"},\"reason\":{\"type\":\"string\"}},\"required\":[\"text\"]}";

    protected override string InvokeCore(JsonElement args)
    {
        var text = ArgString(args, "text");
        var request = new EditorSelectionQuery();
        EventBus.Default.Query(request);
        var start = request.Result.StartOffset;
        var length = request.Result.Length;
        var markdown = Vm.Markdown;
        if (start < 0 || start + length > markdown.Length)
        {
            return Fail("Selection is out of bounds.");
        }
        Vm.SetMarkdown(markdown[..start] + text + markdown[(start + length)..]);
        return Ok(new { replaced = true, offset = start });
    }
}

internal sealed class ReplaceTextTool : ContractTool
{
    public ReplaceTextTool(WorkbenchViewModel vm) : base(vm) { }

    public override string Name => "vex_replace_text";

    public override string Description => "Replace a unique occurrence of find, or all occurrences with replace_all.";

    public override string InputSchema =>
        "{\"type\":\"object\",\"properties\":{\"find\":{\"type\":\"string\"},\"replacement\":{\"type\":\"string\"},\"replace_all\":{\"type\":\"boolean\"}},\"required\":[\"find\",\"replacement\"]}";

    protected override string InvokeCore(JsonElement args)
    {
        var find = ArgString(args, "find");
        var replacement = ArgString(args, "replacement");
        var replaceAll = ArgBool(args, "replace_all");
        var markdown = Vm.Markdown;
        var occurrences = CountOccurrences(markdown, find);
        if (find.Length == 0 || occurrences == 0)
        {
            return Fail("Target text not found.");
        }
        if (replaceAll is false && occurrences > 1)
        {
            return Fail("Target text is not unique; provide replace_all or a longer target.");
        }
        Vm.SetMarkdown(replaceAll
            ? markdown.Replace(find, replacement, StringComparison.Ordinal)
            : ReplaceFirst(markdown, find, replacement));
        return Ok(new { replaced = replaceAll ? occurrences : 1 });
    }

    private static int CountOccurrences(string text, string token)
    {
        var count = 0;
        var index = 0;
        while ((index = text.IndexOf(token, index, StringComparison.Ordinal)) >= 0)
        {
            count++;
            index += token.Length;
        }
        return count;
    }

    private static string ReplaceFirst(string text, string token, string replacement)
    {
        var index = text.IndexOf(token, StringComparison.Ordinal);
        return index < 0 ? text : text[..index] + replacement + text[(index + token.Length)..];
    }
}

internal sealed class UndoTool : ContractTool
{
    public UndoTool(WorkbenchViewModel vm) : base(vm) { }

    public override string Name => "vex_undo";

    public override string Description => "Undo the most recent document edit.";

    protected override string InvokeCore(JsonElement args)
    {
        var canUndo = Vm.CanUndo;
        Vm.Undo();
        return Ok(new { undone = canUndo, characters = Vm.CharacterCount });
    }
}

internal sealed class RedoTool : ContractTool
{
    public RedoTool(WorkbenchViewModel vm) : base(vm) { }

    public override string Name => "vex_redo";

    public override string Description => "Redo the most recently undone document edit.";

    protected override string InvokeCore(JsonElement args)
    {
        var canRedo = Vm.CanRedo;
        Vm.Redo();
        return Ok(new { redone = canRedo, characters = Vm.CharacterCount });
    }
}

internal sealed class OpenDocumentTool : ContractTool
{
    public OpenDocumentTool(WorkbenchViewModel vm) : base(vm) { }

    public override string Name => "vex_open_document";

    public override string Description => "Open a document by path. Refuses while the current document has unsaved changes.";

    public override string InputSchema =>
        "{\"type\":\"object\",\"properties\":{\"path\":{\"type\":\"string\"},\"encodingName\":{\"type\":\"string\"}},\"required\":[\"path\"]}";

    protected override string InvokeCore(JsonElement args)
    {
        var path = ArgString(args, "path");
        if (!File.Exists(path))
        {
            return Fail("File not found: " + path);
        }
        if (Vm.IsDirty)
        {
            return Fail("Current document has unsaved changes; save or discard first.");
        }
        Vm.OpenPathAsync(Path.GetFullPath(path)).GetAwaiter().GetResult();
        return Ok(new { opened = true, filePath = Vm.FilePath });
    }
}

internal sealed class CreateDocumentTool : ContractTool
{
    public CreateDocumentTool(WorkbenchViewModel vm) : base(vm) { }

    public override string Name => "vex_create_document";

    public override string Description => "Create a Markdown file with content and open it.";

    public override string InputSchema =>
        "{\"type\":\"object\",\"properties\":{\"path\":{\"type\":\"string\"},\"content\":{\"type\":\"string\"},\"overwrite\":{\"type\":\"boolean\"},\"reason\":{\"type\":\"string\"}},\"required\":[\"path\",\"content\"]}";

    protected override string InvokeCore(JsonElement args)
    {
        var path = Path.GetFullPath(ArgString(args, "path"));
        var content = ArgString(args, "content");
        var overwrite = ArgBool(args, "overwrite");
        if (File.Exists(path) && overwrite is false)
        {
            return Fail("File already exists; pass overwrite=true to replace it.");
        }
        var directory = Path.GetDirectoryName(path);
        if (!string.IsNullOrEmpty(directory))
        {
            Directory.CreateDirectory(directory);
        }
        File.WriteAllText(path, content);
        Vm.OpenPathAsync(path).GetAwaiter().GetResult();
        return Ok(new { created = true, filePath = path });
    }
}

internal sealed class SaveCurrentDocumentTool : ContractTool
{
    public SaveCurrentDocumentTool(WorkbenchViewModel vm) : base(vm) { }

    public override string Name => "vex_save_current_document";

    public override string Description => "Save the current document to its file.";

    protected override string InvokeCore(JsonElement args)
    {
        if (!Vm.HasPath)
        {
            return Fail("Current document has no file path; open or create one first.");
        }
        Vm.SaveAsync().GetAwaiter().GetResult();
        return Ok(new { saved = true, filePath = Vm.FilePath });
    }
}

internal sealed class RefreshPreviewTool : ContractTool
{
    public RefreshPreviewTool(WorkbenchViewModel vm) : base(vm) { }

    public override string Name => "vex_refresh_preview";

    public override string Description => "Refresh the preview pane with the current document.";

    protected override string InvokeCore(JsonElement args)
    {
        EventBus.Default.Publish(new MarkdownPreviewRefreshCommand(Vm.Markdown, Vm.FilePath, Vm.MapVersion));
        return Ok(new { refreshed = true });
    }
}

internal sealed class UiGetStateTool : ContractTool
{
    public UiGetStateTool(WorkbenchViewModel vm) : base(vm) { }

    public override string Name => "vex_ui_get_state";

    public override string Description => "Read UI state: layout, appearance, panes and document counters.";

    protected override string InvokeCore(JsonElement args)
    {
        return Ok(new
        {
            layout = Vm.Layout,
            theme = Vm.ThemeService.Theme,
            palette = Vm.ThemeService.Palette,
            typography = Vm.TypographyKey,
            language = Vm.I18n.Culture,
            isFocusMode = Vm.IsFocusMode,
            isTypewriterMode = Vm.IsTypewriterMode,
            isGitVisible = Vm.IsGitVisible,
            wordCount = Vm.WordCount,
        });
    }
}

internal sealed class UiSetThemeTool : ContractTool
{
    public UiSetThemeTool(WorkbenchViewModel vm) : base(vm) { }

    public override string Name => "vex_ui_set_theme";

    public override string Description => "Set the theme. themeKey: light or dark (system is mapped to light).";

    public override string InputSchema =>
        "{\"type\":\"object\",\"properties\":{\"themeKey\":{\"type\":\"string\",\"enum\":[\"system\",\"light\",\"dark\"]}},\"required\":[\"themeKey\"]}";

    protected override string InvokeCore(JsonElement args)
    {
        var themeKey = ArgString(args, "themeKey");
        if (themeKey is not ("light" or "dark" or "system"))
        {
            return Fail("themeKey must be system, light or dark.");
        }
        Vm.ThemeService.Set(themeKey == "dark" ? "dark" : "light");
        return Ok(new { theme = Vm.ThemeService.Theme });
    }
}

internal sealed class UiSetTypographyTool : ContractTool
{
    public UiSetTypographyTool(WorkbenchViewModel vm) : base(vm) { }

    public override string Name => "vex_ui_set_typography";

    public override string Description => "Set the typography theme by key.";

    public override string InputSchema =>
        "{\"type\":\"object\",\"properties\":{\"typographyKey\":{\"type\":\"string\"}},\"required\":[\"typographyKey\"]}";

    protected override string InvokeCore(JsonElement args)
    {
        var key = ArgString(args, "typographyKey");
        Vm.SetTypography(key);
        return Vm.TypographyKey == key
            ? Ok(new { typography = Vm.TypographyKey })
            : Fail("Unknown typography key: " + key);
    }
}

internal sealed class UiSetLanguageTool : ContractTool
{
    public UiSetLanguageTool(WorkbenchViewModel vm) : base(vm) { }

    public override string Name => "vex_ui_set_language";

    public override string Description => "Set UI language: zh-CN, zh-Hant, en-US or ja-JP.";

    public override string InputSchema =>
        "{\"type\":\"object\",\"properties\":{\"cultureName\":{\"type\":\"string\",\"enum\":[\"zh-CN\",\"zh-Hant\",\"en-US\",\"ja-JP\"]}},\"required\":[\"cultureName\"]}";

    protected override string InvokeCore(JsonElement args)
    {
        var culture = ArgString(args, "cultureName");
        if (culture is not ("zh-CN" or "zh-Hant" or "en-US" or "ja-JP"))
        {
            return Fail("cultureName must be zh-CN, zh-Hant, en-US or ja-JP.");
        }
        Vm.I18n.SetCulture(culture);
        return Ok(new { language = Vm.I18n.Culture });
    }
}

internal sealed class UiSetLayoutTool : ContractTool
{
    public UiSetLayoutTool(WorkbenchViewModel vm) : base(vm) { }

    public override string Name => "vex_ui_set_layout";

    public override string Description => "Legacy boolean layout switches. sourceMode switches instant/source; previewVisible toggles preview.";

    public override string InputSchema =>
        "{\"type\":\"object\",\"properties\":{\"sidebarVisible\":{\"type\":\"boolean\"},\"statusBarVisible\":{\"type\":\"boolean\"},\"previewVisible\":{\"type\":\"boolean\"},\"sourceMode\":{\"type\":\"boolean\"},\"lineNumbersVisible\":{\"type\":\"boolean\"},\"compactLayout\":{\"type\":\"boolean\"}}}";

    protected override string InvokeCore(JsonElement args)
    {
        if (args.TryGetProperty("sourceMode", out var sourceMode) && sourceMode.ValueKind is JsonValueKind.True or JsonValueKind.False)
        {
            Vm.SetLayout(sourceMode.GetBoolean() ? "source" : "instant");
        }
        if (args.TryGetProperty("previewVisible", out var previewVisible) && previewVisible.ValueKind is JsonValueKind.True or JsonValueKind.False)
        {
            var previewVisibleNow = Vm.ShowPreview;
            if (previewVisible.GetBoolean() != previewVisibleNow)
            {
                Vm.TogglePreview();
            }
        }
        return Ok(new { applied = true, layout = Vm.Layout });
    }
}

internal sealed class UiShowSidebarTabTool : ContractTool
{
    public UiShowSidebarTabTool(WorkbenchViewModel vm) : base(vm) { }

    public override string Name => "vex_ui_show_sidebar_tab";

    public override string Description => "Select the sidebar tab: files or outline (both panes are always mounted in this build).";

    public override string InputSchema =>
        "{\"type\":\"object\",\"properties\":{\"tab\":{\"type\":\"string\",\"enum\":[\"files\",\"outline\"]}},\"required\":[\"tab\"]}";

    protected override string InvokeCore(JsonElement args)
    {
        var tab = ArgString(args, "tab");
        return tab is "files" or "outline"
            ? Ok(new { tab, applied = false, note = "Both sidebar panes are always visible in this build." })
            : Fail("tab must be files or outline.");
    }
}

internal sealed class UiOpenPanelTool : ContractTool
{
    private static readonly HashSet<string> Panels = new(StringComparer.Ordinal)
    {
        "find", "replace", "properties", "wordCount", "mcpSettings", "changelog", "thanks", "about",
    };

    public UiOpenPanelTool(WorkbenchViewModel vm) : base(vm) { }

    public override string Name => "vex_ui_open_panel";

    public override string Description => "Open a UI panel by name.";

    public override string InputSchema =>
        "{\"type\":\"object\",\"properties\":{\"panel\":{\"type\":\"string\",\"enum\":[\"find\",\"replace\",\"properties\",\"wordCount\",\"mcpSettings\",\"changelog\",\"thanks\",\"about\"]}},\"required\":[\"panel\"]}";

    protected override string InvokeCore(JsonElement args)
    {
        var panel = ArgString(args, "panel");
        if (Panels.Contains(panel) is false)
        {
            return Fail("Unknown panel: " + panel);
        }
        switch (panel)
        {
            case "find" or "replace":
                Vm.RunCommand("view.find");
                break;
            case "mcpSettings":
                Vm.RunCommand("tools.settings");
                break;
            case "changelog":
                Vm.RunCommand("help.changelog");
                break;
            case "thanks":
                Vm.RunCommand("help.credits");
                break;
            case "about":
                Vm.RunCommand("help.about");
                break;
        }
        return Ok(new { panel, opened = true });
    }
}

internal sealed class UiRefreshPreviewTool : ContractTool
{
    public UiRefreshPreviewTool(WorkbenchViewModel vm) : base(vm) { }

    public override string Name => "vex_ui_refresh_preview";

    public override string Description => "Refresh the preview pane from the UI command channel.";

    protected override string InvokeCore(JsonElement args)
    {
        EventBus.Default.Publish(new MarkdownPreviewRefreshCommand(Vm.Markdown, Vm.FilePath, Vm.MapVersion));
        return Ok(new { refreshed = true });
    }
}

internal sealed class UiApplyEditorCommandTool : ContractTool
{
    private static readonly HashSet<string> Commands = new(StringComparer.Ordinal)
    {
        "undo", "redo", "bold", "italic", "strikethrough", "highlight", "inline_code",
        "heading1", "heading2", "heading3", "heading4", "heading5", "heading6",
        "unordered_list", "ordered_list", "task_list", "quote",
        "insert_link", "insert_table", "insert_code_block", "insert_math", "insert_rule", "insert_footnote",
    };

    public UiApplyEditorCommandTool(WorkbenchViewModel vm) : base(vm) { }

    public override string Name => "vex_ui_apply_editor_command";

    public override string Description => "Apply a whitelisted editor command to the current selection or caret.";

    public override string InputSchema =>
        "{\"type\":\"object\",\"properties\":{\"command\":{\"type\":\"string\"}},\"required\":[\"command\"]}";

    protected override string InvokeCore(JsonElement args)
    {
        var command = ArgString(args, "command");
        if (Commands.Contains(command) is false)
        {
            return Fail("Unknown editor command: " + command);
        }
        var request = new EditorSelectionQuery();
        EventBus.Default.Query(request);
        var start = request.Result.StartOffset;
        var length = request.Result.Length;
        switch (command)
        {
            case "undo": Vm.Undo(); break;
            case "redo": Vm.Redo(); break;
            case "bold": Vm.WrapSelection(start, length, "**"); break;
            case "italic": Vm.WrapSelection(start, length, "*"); break;
            case "strikethrough": Vm.WrapSelection(start, length, "~~"); break;
            case "highlight": Vm.WrapSelection(start, length, "=="); break;
            case "inline_code": Vm.WrapSelection(start, length, "`"); break;
            case "heading1" or "heading2" or "heading3" or "heading4" or "heading5" or "heading6":
                Vm.ToggleHeading(start, Math.Max(length, 0), command[^1] - '0');
                break;
            case "unordered_list": Vm.ToggleUnorderedList(start); break;
            case "ordered_list": Vm.ToggleOrderedList(start); break;
            case "task_list": Vm.ToggleTaskList(start); break;
            case "quote": Vm.ToggleQuote(start); break;
            case "insert_link": Vm.InsertAt(start, "[链接文字](https://example.com)"); break;
            case "insert_table": Vm.InsertAt(start, "\n| 列一 | 列二 |\n| --- | --- |\n| 内容 | 内容 |\n"); break;
            case "insert_code_block": Vm.InsertAt(start, "\n```\n代码内容\n```\n"); break;
            case "insert_math": Vm.InsertAt(start, "\n$$\nx^2 + y^2 = z^2\n$$\n"); break;
            case "insert_rule": Vm.InsertAt(start, "\n\n---\n\n"); break;
            case "insert_footnote": Vm.InsertAt(start, "[^1]\n\n[^1]: 脚注内容\n"); break;
        }
        return Ok(new { command, applied = true });
    }
}

internal sealed class UiExportTool : ContractTool
{
    public UiExportTool(WorkbenchViewModel vm) : base(vm) { }

    public override string Name => "vex_ui_export_current_document";

    public override string Description => "Export the current document. HTML, PNG and Word are supported; PDF is not available yet.";

    public override string InputSchema =>
        "{\"type\":\"object\",\"properties\":{\"format\":{\"type\":\"string\",\"enum\":[\"HTML\",\"PDF\",\"PNG\",\"Word\"]}},\"required\":[\"format\"]}";

    protected override string InvokeCore(JsonElement args)
    {
        var format = ArgString(args, "format");
        if (Vm.HasPath is false)
        {
            return Fail("Current document has no file path.");
        }
        if (format == "PDF")
        {
            return Fail("Export format PDF is not available in this build yet; the PDF export route is undecided.");
        }
        if (format is not ("HTML" or "PNG" or "Word"))
        {
            return Fail($"Export format {format} is not available in this build yet; HTML, PNG and Word are supported.");
        }
        var extension = format switch
        {
            "PNG" => ".png",
            "Word" => ".docx",
            _ => ".html"
        };
        var target = Path.Combine(
            Path.GetDirectoryName(Path.GetFullPath(Vm.FilePath!)) ?? ".",
            Path.ChangeExtension(Path.GetFileName(Vm.FilePath!), extension));
        switch (format)
        {
            case "PNG":
                ExportService.ExportPngAsync(Vm.Markdown, target).GetAwaiter().GetResult();
                break;
            case "Word":
                ExportService.ExportDocxAsync(Vm.Markdown, target).GetAwaiter().GetResult();
                break;
            default:
                Vm.ExportHtmlAsync(target).GetAwaiter().GetResult();
                break;
        }
        return Ok(new { exported = true, target });
    }
}

internal sealed class UiCopyRenderedHtmlTool : ContractTool
{
    public UiCopyRenderedHtmlTool(WorkbenchViewModel vm) : base(vm) { }

    public override string Name => "vex_ui_copy_rendered_html";

    public override string Description => "Build platform-ready rich HTML (wechat/zhihu) or Markdown text (juejin) and return it.";

    public override string InputSchema =>
        "{\"type\":\"object\",\"properties\":{\"target\":{\"type\":\"string\",\"enum\":[\"wechat\",\"zhihu\",\"juejin\"]}},\"required\":[\"target\"]}";

    protected override string InvokeCore(JsonElement args)
    {
        var target = ArgString(args, "target");
        if (target is not ("wechat" or "zhihu" or "juejin"))
        {
            return Fail("target must be wechat, zhihu or juejin.");
        }
        if (target == "juejin")
        {
            return Ok(new { target, text = Vm.Markdown, note = "Set this Markdown text into the target editor." });
        }
        return Ok(new { target, html = PlatformCopyService.BuildHtml(Vm.Markdown) });
    }
}
