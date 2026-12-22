using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.Json;
using System.Threading.Tasks;
using CodeWF.Toolkit.EventBus;
using Vex.Core.Export;
using Vex.Core.FrontMatter;
using Vex.Core.Messaging;
using Vex.Core.Mcp;
using Vex.Core.Models;
using Vex.Modules.Mcp.Models;
using Vex.Modules.Mcp.Serialization;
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

    internal Action<Action>? Post { get; set; }

    public string Invoke(string argumentsJson)
    {
        if (Post is not { } post) return ExecuteAsync(argumentsJson).GetAwaiter().GetResult();
        var started = new TaskCompletionSource<Task<string>>(TaskCreationOptions.RunContinuationsAsynchronously);
        post(() => started.TrySetResult(ExecuteAsync(argumentsJson)));
        return started.Task.Unwrap().GetAwaiter().GetResult();
    }

    private async Task<string> ExecuteAsync(string argumentsJson)
    {
        if (Vm.IsGuiding) return Fail("Guide is active.");
        if (Vm.McpAccessScope == "SelectedRoots" && Name is not ("vex_list_files" or "vex_open_document" or "vex_create_document"))
        {
            var allowed = Name.StartsWith("vex_git_", StringComparison.Ordinal)
                ? Vm.Git.Folder is { } folder && Vm.AllowsMcpRootPath(folder)
                : Vm.FilePath is { } file && Vm.AllowsMcpDocument(file);
            if (!allowed) return Fail("Current document or workspace outside authorized roots.");
        }
        using var document = JsonDocument.Parse(string.IsNullOrWhiteSpace(argumentsJson) ? "{}" : argumentsJson);
        return await InvokeAsync(document.RootElement);
    }

    protected virtual Task<string> InvokeAsync(JsonElement args) => Task.FromResult(InvokeCore(args));
    protected virtual string InvokeCore(JsonElement args) => throw new NotSupportedException();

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

    protected static string Ok<T>(T payload) => JsonSerializer.Serialize(payload, typeof(T), McpJsonContext.Default);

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
        return Ok(new McpGitStatusResult(git.HasRepo, git.RepoName, git.Branch, git.AheadBy, git.BehindBy, git.Changes.Select(c => new McpChangeRow(c.Path, c.KindLabel)).ToArray()));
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
        return committed ? Ok(new CommittedResult(true)) : Fail(error);
    }
}

internal sealed class GitPushTool : ContractTool
{
    public GitPushTool(WorkbenchViewModel vm) : base(vm) { }

    public override string Name => "vex_git_push";

    public override string Description => "Push the current branch to its remote.";

    protected override async Task<string> InvokeAsync(JsonElement args)
    {
        var pushed = await Vm.Git.PushAsync();
        return pushed ? Ok(new PushedResult(true)) : Fail("No repository is open.");
    }
}

internal sealed class GitTagTool : ContractTool
{
    public GitTagTool(WorkbenchViewModel vm) : base(vm) { }

    public override string Name => "vex_git_tag";

    public override string Description => "Create a tag on the current commit and optionally push it.";

    public override string InputSchema =>
        "{\"type\":\"object\",\"properties\":{\"name\":{\"type\":\"string\"},\"push\":{\"type\":\"boolean\"}},\"required\":[\"name\"]}";

    protected override async Task<string> InvokeAsync(JsonElement args)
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
        var pushed = ArgBool(args, "push") && await Vm.Git.PushAsync();
        return Ok(new TagCreatedResult(true, pushed));
    }
}

internal sealed class GitPullTool : ContractTool
{
    public GitPullTool(WorkbenchViewModel vm) : base(vm) { }

    public override string Name => "vex_git_pull";

    public override string Description => "Pull and fast-forward the current branch from its remote.";

    protected override async Task<string> InvokeAsync(JsonElement args)
    {
        var pulled = await Vm.Git.PullAsync();
        return pulled ? Ok(new PulledResult(true)) : Fail("No repository is open.");
    }
}

internal sealed class GetCurrentDocumentTool : ContractTool
{
    public GetCurrentDocumentTool(WorkbenchViewModel vm) : base(vm) { }

    public override string Name => "vex_get_current_document";

    public override string Description => "Read the current Markdown document content with file path and dirty state.";

    protected override string InvokeCore(JsonElement args)
    {
        return Ok(new McpDocumentResult(Vm.FilePath, Vm.FileName, Vm.Markdown, Vm.IsDirty));
    }
}

internal sealed class GetDocumentOutlineTool : ContractTool
{
    public GetDocumentOutlineTool(WorkbenchViewModel vm) : base(vm) { }

    public override string Name => "vex_get_document_outline";

    public override string Description => "Heading outline of the current document.";

    protected override string InvokeCore(JsonElement args)
    {
        return Ok(new McpOutlineResult(Vm.OutlineItems.Select(item => new McpOutlineRow(item.Level, item.Number, item.Title, item.Line)).ToArray()));
    }
}

internal sealed class GetSelectionTool : ContractTool
{
    public GetSelectionTool(WorkbenchViewModel vm) : base(vm) { }

    public override string Name => "vex_get_selection";

    public override string Description => "Current editor selection offsets (UTF-16 units) and selected text.";

    protected override string InvokeCore(JsonElement args)
    {
        var selection = Vm.EditorSelection();
        return Ok(new McpSelectionResult(selection.StartOffset, selection.Length, selection.Text));
    }
}

internal sealed class GetRenderedHtmlTool : ContractTool
{
    public GetRenderedHtmlTool(WorkbenchViewModel vm) : base(vm) { }

    public override string Name => "vex_get_rendered_html";

    public override string Description => "Rendered HTML body of the current Markdown document.";

    protected override string InvokeCore(JsonElement args)
    {
        return Ok(new HtmlResult(ExportService.RenderBodyHtml(Vm.Markdown)));
    }
}

internal sealed class GetAppStatusTool : ContractTool
{
    public GetAppStatusTool(WorkbenchViewModel vm) : base(vm) { }

    public override string Name => "vex_get_app_status";

    public override string Description => "Application status: layout, appearance, document identity and counters.";

    protected override string InvokeCore(JsonElement args)
    {
        return Ok(new McpAppStatusResult(Vm.StatusText, Vm.Layout, Vm.ThemeService.Theme, Vm.ThemeService.Palette, Vm.TypographyKey, Vm.I18n.Culture, Vm.FilePath, Vm.IsDirty, Vm.WordCount, Vm.CharacterCount));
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
            Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "Vex", "mcp-audit.jsonl");
        if (!File.Exists(logPath))
        {
            return Ok(new AuditEntriesResult(Array.Empty<string>(), logPath));
        }
        var lines = File.ReadAllLines(logPath);
        return Ok(new AuditEntriesResult(lines.Skip(Math.Max(0, lines.Length - 50)).ToArray(), logPath));
    }
}

internal sealed class ListFilesTool : ContractTool
{
    public ListFilesTool(WorkbenchViewModel vm) : base(vm) { }

    public override string Name => "vex_list_files";

    public override string Description => "Markdown file list inside the authorized workspace roots.";

    protected override string InvokeCore(JsonElement args)
    {
        if (Vm.McpAccessScope == "CurrentDocument")
            return Ok(new FilesResult(Vm.FilePath is { } current && Vm.AllowsMcpDocument(current) ? [current] : []));
        string[] directories = Vm.McpAccessScope == "SelectedRoots"
            ? Vm.McpAllowedRoots.Where(Vm.AllowsMcpRootPath).ToArray()
            : Vm.McpDirectory is { } directory ? [directory] : [];
        var options = new EnumerationOptions
        {
            RecurseSubdirectories = true,
            AttributesToSkip = FileAttributes.ReparsePoint | FileAttributes.Hidden | FileAttributes.System
        };
        var files = directories.Where(Directory.Exists).SelectMany(root => Directory.EnumerateFiles(root, "*", options))
            .Where(Vm.AllowsMcpDocument).Distinct(OperatingSystem.IsWindows() ? StringComparer.OrdinalIgnoreCase : StringComparer.Ordinal);
        return Ok(new FilesResult(files.ToArray()));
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
        return Ok(new ReplaceCharactersResult(true, Vm.CharacterCount));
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
        return Ok(new ApplyInsertResult(true, start, replacement.Length));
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
        return Ok(new InsertedResult(true, offset));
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
        var (_, start, length) = Vm.EditorSelection();
        var markdown = Vm.Markdown;
        if (start < 0 || start + length > markdown.Length)
        {
            return Fail("Selection is out of bounds.");
        }
        Vm.SetMarkdown(markdown[..start] + text + markdown[(start + length)..]);
        return Ok(new ReplacedOffsetResult(true, start));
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
        return Ok(new ReplacedCountResult(replaceAll ? occurrences : 1));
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
        return Ok(new UndoResult(canUndo, Vm.CharacterCount));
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
        return Ok(new RedoResult(canRedo, Vm.CharacterCount));
    }
}

internal sealed class OpenDocumentTool : ContractTool
{
    public OpenDocumentTool(WorkbenchViewModel vm) : base(vm) { }

    public override string Name => "vex_open_document";

    public override string Description => "Open a document by path. Refuses while the current document has unsaved changes.";

    public override string InputSchema =>
        "{\"type\":\"object\",\"properties\":{\"path\":{\"type\":\"string\"},\"encodingName\":{\"type\":\"string\"}},\"required\":[\"path\"]}";

    protected override async Task<string> InvokeAsync(JsonElement args)
    {
        var path = ArgString(args, "path");
        if (!Vm.AllowsMcpDocument(path)) return Fail("Document outside authorized scope.");
        if (!File.Exists(path))
        {
            return Fail("File not found: " + path);
        }
        if (Vm.IsDirty)
        {
            return Fail("Current document has unsaved changes; save or discard first.");
        }
        var encodingName = ArgString(args, "encodingName");
        var encoding = encodingName.Length == 0 ? null : System.Text.Encoding.GetEncoding(encodingName);
        await Vm.OpenPathAsync(Path.GetFullPath(path), selectedEncoding: encoding);
        if (!Vm.Store.IsCurrent(path)) return Fail("Document changed.");
        return Ok(new OpenedResult(true, Vm.FilePath!));
    }
}

internal sealed class CreateDocumentTool : ContractTool
{
    public CreateDocumentTool(WorkbenchViewModel vm) : base(vm) { }

    public override string Name => "vex_create_document";

    public override string Description => "Create a Markdown file with content and open it.";

    public override string InputSchema =>
        "{\"type\":\"object\",\"properties\":{\"path\":{\"type\":\"string\"},\"content\":{\"type\":\"string\"},\"overwrite\":{\"type\":\"boolean\"},\"reason\":{\"type\":\"string\"}},\"required\":[\"path\",\"content\"]}";

    protected override async Task<string> InvokeAsync(JsonElement args)
    {
        var requested = ArgString(args, "path");
        if (!Vm.AllowsMcpDocument(requested)) return Fail("Document outside authorized scope.");
        if (Vm.IsDirty) return Fail("Current document has unsaved changes.");
        var path = Path.GetFullPath(requested);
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
        using (var stream = new FileStream(path, overwrite ? FileMode.Create : FileMode.CreateNew, FileAccess.Write))
        using (var writer = new StreamWriter(stream)) writer.Write(content);
        await Vm.OpenPathAsync(path);
        if (!Vm.Store.IsCurrent(path)) return Fail("Document changed.");
        return Ok(new CreatedResult(true, path));
    }
}

internal sealed class SaveCurrentDocumentTool : ContractTool
{
    public SaveCurrentDocumentTool(WorkbenchViewModel vm) : base(vm) { }

    public override string Name => "vex_save_current_document";

    public override string Description => "Save the current document to its file.";

    protected override async Task<string> InvokeAsync(JsonElement args)
    {
        if (!Vm.HasPath)
        {
            return Fail("Current document has no file path; open or create one first.");
        }
        var path = Vm.FilePath!;
        await Vm.SaveAsync();
        if (Vm.IsDirty || !Vm.Store.IsCurrent(path)) return Fail("Document changed.");
        return Ok(new SavedResult(true, path));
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
        return Ok(new RefreshedResult(true));
    }
}

internal sealed class UiGetStateTool : ContractTool
{
    public UiGetStateTool(WorkbenchViewModel vm) : base(vm) { }

    public override string Name => "vex_ui_get_state";

    public override string Description => "Read UI state: layout, appearance, panes and document counters.";

    protected override string InvokeCore(JsonElement args)
    {
        return Ok(new McpUiStateResult(Vm.Layout, Vm.ThemeService.Theme, Vm.ThemeService.Palette, Vm.TypographyKey, Vm.I18n.Culture, Vm.IsFocusMode, Vm.IsTypewriterMode, Vm.IsGitVisible, Vm.WordCount));
    }
}

internal sealed class UiSetThemeTool : ContractTool
{
    public UiSetThemeTool(WorkbenchViewModel vm) : base(vm) { }

    public override string Name => "vex_ui_set_theme";

    public override string Description => "Set the theme to light, dark or system.";

    public override string InputSchema =>
        "{\"type\":\"object\",\"properties\":{\"themeKey\":{\"type\":\"string\",\"enum\":[\"system\",\"light\",\"dark\"]}},\"required\":[\"themeKey\"]}";

    protected override string InvokeCore(JsonElement args)
    {
        var themeKey = ArgString(args, "themeKey");
        if (themeKey is not ("light" or "dark" or "system"))
        {
            return Fail("themeKey must be system, light or dark.");
        }
        Vm.ThemeService.Set(themeKey);
        return Ok(new ThemeResult(Vm.ThemeService.Mode));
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
            ? Ok(new TypographyResult(Vm.TypographyKey))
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
        return Ok(new LanguageResult(Vm.I18n.Culture));
    }
}

internal sealed class UiSetLayoutTool : ContractTool
{
    public UiSetLayoutTool(WorkbenchViewModel vm) : base(vm) { }

    public override string Name => "vex_ui_set_layout";

    public override string Description => "Set sidebar, status bar, preview, source mode, line numbers and compact layout.";

    public override string InputSchema =>
        "{\"type\":\"object\",\"properties\":{\"sidebarVisible\":{\"type\":\"boolean\"},\"statusBarVisible\":{\"type\":\"boolean\"},\"previewVisible\":{\"type\":\"boolean\"},\"sourceMode\":{\"type\":\"boolean\"},\"lineNumbersVisible\":{\"type\":\"boolean\"},\"compactLayout\":{\"type\":\"boolean\"}}}";

    protected override string InvokeCore(JsonElement args)
    {
        foreach (var option in args.EnumerateObject())
        {
            if (option.Name is not ("sourceMode" or "previewVisible" or "sidebarVisible" or "statusBarVisible" or "lineNumbersVisible" or "compactLayout")
                || option.Value.ValueKind is not (JsonValueKind.True or JsonValueKind.False))
                return Fail("Invalid layout option: " + option.Name);
        }
        if (args.TryGetProperty("sidebarVisible", out _) && Vm.ChangeSidebar is null) return Fail("Sidebar unavailable.");
        if (args.TryGetProperty("sourceMode", out _) || args.TryGetProperty("previewVisible", out _))
        {
            var source = ArgBool(args, "sourceMode", Vm.Layout is "source" or "source-render" or "source-map" or "three");
            var preview = ArgBool(args, "previewVisible", Vm.ShowPreview);
            Vm.SetLayout((source, preview) switch
            {
                (true, true) => "source-render",
                (true, false) => "source",
                (false, true) => "read",
                _ => "instant"
            });
        }
        if (args.TryGetProperty("sidebarVisible", out var sidebar)
            && Vm.ChangeSidebar!(sidebar.GetBoolean() ? "files" : "hidden") is false) return Fail("Sidebar unavailable.");
        if (args.TryGetProperty("statusBarVisible", out var status)) Vm.SetStatusBarVisible(status.GetBoolean());
        if (args.TryGetProperty("lineNumbersVisible", out var lines)) Vm.ConfigureWriting(Vm.Writing with { LineNumbers = lines.GetBoolean() });
        if (args.TryGetProperty("compactLayout", out var compact)) Vm.ThemeService.SetDensity(compact.GetBoolean() ? "compact" : "normal");
        return Ok(new LayoutResult(true, Vm.Layout));
    }
}

internal sealed class UiShowSidebarTabTool : ContractTool
{
    public UiShowSidebarTabTool(WorkbenchViewModel vm) : base(vm) { }

    public override string Name => "vex_ui_show_sidebar_tab";

    public override string Description => "Show the files or outline pane.";

    public override string InputSchema =>
        "{\"type\":\"object\",\"properties\":{\"tab\":{\"type\":\"string\",\"enum\":[\"files\",\"outline\"]}},\"required\":[\"tab\"]}";

    protected override string InvokeCore(JsonElement args)
    {
        var tab = ArgString(args, "tab");
        if (tab is not ("files" or "outline")) return Fail("tab must be files or outline.");
        if (Vm.ChangeSidebar?.Invoke(tab) != true) return Fail("Sidebar unavailable.");
        return Ok(new TabResult(tab, true, string.Empty));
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
        if (!Vm.TryOpenPanel(panel)) return Fail("Panel unavailable: " + panel);
        return Ok(new PanelResult(panel, true));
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
        return Ok(new RefreshedResult(true));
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
        var (_, start, length) = Vm.EditorSelection();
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
            case "insert_link": Vm.InsertAt(start, $"[{Vm.T(Lang.McpContractTools.SnippetLink)}](https://example.com)"); break;
            case "insert_table": Vm.InsertAt(start, "\n| | | |\n| --- | --- | --- |\n| | | |\n| | | |\n"); break;
            case "insert_code_block": Vm.InsertAt(start, $"\n```\n{Vm.T(Lang.McpContractTools.SnippetCode)}\n```\n"); break;
            case "insert_math": Vm.InsertAt(start, "\n$$\nx^2 + y^2 = z^2\n$$\n"); break;
            case "insert_rule": Vm.InsertAt(start, "\n\n---\n\n"); break;
            case "insert_footnote": Vm.InsertAt(start, $"[^1]\n\n[^1]: {Vm.T(Lang.McpContractTools.SnippetFootnote)}\n"); break;
        }
        return Ok(new CommandResult(command, true));
    }
}

internal sealed class UiExportTool : ContractTool
{
    public UiExportTool(WorkbenchViewModel vm) : base(vm) { }

    public override string Name => "vex_ui_export_current_document";

    public override string Description => "Export the current document as HTML, image-based PDF, PNG or Word next to the source file.";

    public override string InputSchema =>
        "{\"type\":\"object\",\"properties\":{\"format\":{\"type\":\"string\",\"enum\":[\"HTML\",\"PDF\",\"PNG\",\"Word\"]}},\"required\":[\"format\"]}";

    protected override async Task<string> InvokeAsync(JsonElement args)
    {
        var format = ArgString(args, "format");
        if (Vm.HasPath is false)
        {
            return Fail("Current document has no file path.");
        }
        if (format is not ("HTML" or "PDF" or "PNG" or "Word"))
        {
            return Fail($"Unknown export format {format}. Supported formats are HTML, PDF, PNG and Word.");
        }
        var extension = format switch
        {
            "PDF" => ".pdf",
            "PNG" => ".png",
            "Word" => ".docx",
            _ => ".html"
        };
        var target = Path.Combine(
            Path.GetDirectoryName(Path.GetFullPath(Vm.FilePath!)) ?? ".",
            Path.ChangeExtension(Path.GetFileName(Vm.FilePath!), extension));
        await Vm.WriteExportAsync(extension[1..], target);
        return Ok(new ExportedResult(true, target));
    }
}

internal sealed class UiCopyRenderedHtmlTool : ContractTool
{
    public UiCopyRenderedHtmlTool(WorkbenchViewModel vm) : base(vm) { }

    public override string Name => "vex_ui_copy_rendered_html";

    public override string Description => "Copy rendered HTML to the clipboard for wechat, zhihu or juejin. For juejin also return Markdown text.";

    public override string InputSchema =>
        "{\"type\":\"object\",\"properties\":{\"target\":{\"type\":\"string\",\"enum\":[\"wechat\",\"zhihu\",\"juejin\"]}},\"required\":[\"target\"]}";

    protected override async Task<string> InvokeAsync(JsonElement args)
    {
        var target = ArgString(args, "target");
        if (target is not ("wechat" or "zhihu" or "juejin"))
        {
            return Fail("target must be wechat, zhihu or juejin.");
        }
        var text = FrontMatterService.Parse(Vm.Markdown).Body;
        var copyTarget = SocialCopyProfiles.Resolve(target).Target;
        var html = WorkbenchViewModel.BuildPlatformHtml(copyTarget, Vm.PreparePlatformCopy(copyTarget));
        if (Vm.WriteClipboardHtml is not { } write || !await write(html)) return Fail("Clipboard unavailable.");
        return target == "juejin" ? Ok(new CopyTextResult(target, text, html)) : Ok(new CopyHtmlResult(target, html));
    }
}
