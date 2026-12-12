using System.Reflection;
using Vex.Core.Models;
using System.Text;
using System.Text.Json;
using Avalonia.Threading;
using CodeWF.Toolkit.EventBus;
using Markdig;
using Vex.Core.Messaging;
using Vex.Core.Services;
using Vex.Modules.Mcp.Models;
using ModelContextProtocol.Protocol;
using Vex.Modules.Mcp.Serialization;
using Vex.Modules.Shell.ViewModels;

namespace Vex.Modules.Mcp.Services;

public sealed class McpToolDispatcher : IMcpToolDispatcher
{
    private static readonly MarkdownPipeline MarkdownPipeline = new MarkdownPipelineBuilder().UseAdvancedExtensions().Build();
    private static readonly StringComparer PathComparer = OperatingSystem.IsWindows()
        ? StringComparer.OrdinalIgnoreCase
        : StringComparer.Ordinal;
    private static readonly StringComparison PathComparison = OperatingSystem.IsWindows()
        ? StringComparison.OrdinalIgnoreCase
        : StringComparison.Ordinal;
    private const string EmptySchema = """{"type":"object","properties":{},"additionalProperties":false}""";
    private const string GitCommitSchema = """{"type":"object","properties":{"summary":{"type":"string"},"description":{"type":"string"}},"required":["summary"],"additionalProperties":false}""";
    private const string GitTagSchema = """{"type":"object","properties":{"name":{"type":"string"},"push":{"type":"boolean"}},"required":["name"],"additionalProperties":false}""";
    private const string ReplaceDocumentSchema = """{"type":"object","properties":{"markdown":{"type":"string"},"reason":{"type":"string"}},"required":["markdown"],"additionalProperties":false}""";
    private const string ApplyTextEditSchema = """{"type":"object","properties":{"startOffset":{"type":"integer","minimum":0},"length":{"type":"integer","minimum":0},"replacement":{"type":"string"},"reason":{"type":"string"}},"required":["startOffset","length","replacement"],"additionalProperties":false}""";
    private const string InsertTextSchema = """{"type":"object","properties":{"offset":{"type":"integer","minimum":0},"text":{"type":"string"}},"required":["text"],"additionalProperties":false}""";
    private const string ReplaceSelectionSchema = """{"type":"object","properties":{"text":{"type":"string"},"reason":{"type":"string"}},"required":["text"],"additionalProperties":false}""";
    private const string OpenDocumentSchema = """{"type":"object","properties":{"path":{"type":"string"},"encodingName":{"type":"string"}},"required":["path"],"additionalProperties":false}""";
    private const string UiSetThemeSchema = """{"type":"object","properties":{"themeKey":{"type":"string","enum":["system","light","dark"]}},"required":["themeKey"],"additionalProperties":false}""";
    private const string UiSetTypographySchema = """{"type":"object","properties":{"typographyKey":{"type":"string"}},"required":["typographyKey"],"additionalProperties":false}""";
    private const string UiSetLanguageSchema = """{"type":"object","properties":{"cultureName":{"type":"string","enum":["zh-CN","zh-Hant","en-US","ja-JP"]}},"required":["cultureName"],"additionalProperties":false}""";
    private const string UiSetLayoutSchema = """{"type":"object","properties":{"sidebarVisible":{"type":"boolean"},"previewVisible":{"type":"boolean"},"sourceMode":{"type":"boolean"},"lineNumbersVisible":{"type":"boolean"},"compactLayout":{"type":"boolean"}},"additionalProperties":false}""";
    private const string UiShowSidebarTabSchema = """{"type":"object","properties":{"tab":{"type":"string","enum":["files","outline"]}},"required":["tab"],"additionalProperties":false}""";
    private const string UiOpenPanelSchema = """{"type":"object","properties":{"panel":{"type":"string","enum":["find","replace","mcpSettings","changelog","thanks","about"]}},"required":["panel"],"additionalProperties":false}""";
    private const string UiApplyEditorCommandSchema = """{"type":"object","properties":{"command":{"type":"string","enum":["undo","redo","copy","selectAll","paragraph","heading1","heading2","heading3","bold","italic","inlineCode","link","image","quote","orderedList","unorderedList","taskList","codeFence","mathBlock","table","horizontalRule","clearFormatting"]}},"required":["command"],"additionalProperties":false}""";
    private const string ExportCurrentDocumentSchema = """{"type":"object","properties":{"format":{"type":"string","enum":["HTML","PDF","PNG","Word"]}},"required":["format"],"additionalProperties":false}""";
    private const string CopyRenderedHtmlSchema = """{"type":"object","properties":{"target":{"type":"string","enum":["wechat","zhihu","juejin"]}},"required":["target"],"additionalProperties":false}""";
    private const string ReplaceTextSchema = """{"type":"object","properties":{"find":{"type":"string","minLength":1},"replacement":{"type":"string"},"replace_all":{"type":"boolean"}},"required":["find","replacement"],"additionalProperties":false}""";
    private const string CreateDocumentSchema = """{"type":"object","properties":{"path":{"type":"string"},"content":{"type":"string"},"overwrite":{"type":"boolean"},"reason":{"type":"string"}},"required":["path","content"],"additionalProperties":false}""";

    private readonly MainWindowViewModel _shell;
    private readonly Modules.Git.ViewModels.ShellGitViewModel _git;
    private readonly IMarkdownOutlineService _outlineService;
    private readonly IDocumentService _documentService;
    private readonly IAppSettingsStore _settingsStore;
    private readonly IMcpOperationConfirmationService _confirmationService;
    private readonly IMcpOperationAuditService _auditService;
    private readonly IAppLocalizer _localizer;
    private readonly List<McpEditSnapshot> _undoStack = [];
    private readonly List<McpEditSnapshot> _redoStack = [];

    private sealed record McpEditSnapshot(string? FilePath, string Markdown);

    public McpToolDispatcher(
        MainWindowViewModel shell,
        Modules.Git.ViewModels.ShellGitViewModel git,
        IMarkdownOutlineService outlineService,
        IDocumentService documentService,
        IAppSettingsStore settingsStore,
        IMcpOperationConfirmationService confirmationService,
        IMcpOperationAuditService auditService,
        IAppLocalizer localizer)
    {
        _shell = shell;
        _git = git;
        _outlineService = outlineService;
        _documentService = documentService;
        _settingsStore = settingsStore;
        _confirmationService = confirmationService;
        _auditService = auditService;
        _localizer = localizer;
    }

    public ListToolsResult ListTools() => new() { Tools = BuildTools() };

    private Tool[] BuildTools()
    {
        return
        [
            Tool("vex_git_status", _localizer.Get(VexL.McpToolGitStatus)),
            Tool("vex_git_commit", _localizer.Get(VexL.McpToolGitCommit), GitCommitSchema),
            Tool("vex_git_push", _localizer.Get(VexL.McpToolGitPush)),
            Tool("vex_git_tag", _localizer.Get(VexL.McpToolGitTag), GitTagSchema),
            Tool("vex_git_pull", _localizer.Get(VexL.McpToolGitPull)),
            Tool("vex_get_current_document", _localizer.Get(VexL.McpToolGetDocument)),
            Tool("vex_get_document_outline", _localizer.Get(VexL.McpToolGetOutline)),
            Tool("vex_get_selection", _localizer.Get(VexL.McpToolGetSelection)),
            Tool("vex_replace_current_document", _localizer.Get(VexL.McpToolReplaceDocument), ReplaceDocumentSchema),
            Tool("vex_apply_text_edit", _localizer.Get(VexL.McpToolApplyTextEdit), ApplyTextEditSchema),
            Tool("vex_insert_text", _localizer.Get(VexL.McpToolInsertText), InsertTextSchema),
            Tool("vex_replace_selection", _localizer.Get(VexL.McpToolReplaceSelection), ReplaceSelectionSchema),
            Tool("vex_replace_text", _localizer.Get(VexL.McpToolReplaceText), ReplaceTextSchema),
            Tool("vex_open_document", _localizer.Get(VexL.McpToolOpenDocument), OpenDocumentSchema),
            Tool("vex_save_current_document", _localizer.Get(VexL.McpToolSaveDocument)),
            Tool("vex_undo", _localizer.Get(VexL.McpToolUndo)),
            Tool("vex_redo", _localizer.Get(VexL.McpToolRedo)),
            Tool("vex_list_files", _localizer.Get(VexL.McpToolListFiles)),
            Tool("vex_create_document", _localizer.Get(VexL.McpToolCreateDocument), CreateDocumentSchema),
            Tool("vex_refresh_preview", _localizer.Get(VexL.McpToolRefreshPreview)),
            Tool("vex_get_rendered_html", _localizer.Get(VexL.McpToolGetRenderedHtml)),
            Tool("vex_get_app_status", _localizer.Get(VexL.McpToolGetAppStatus)),
            Tool("vex_get_operation_audit", _localizer.Get(VexL.McpToolGetAudit)),
            Tool("vex_ui_get_state", _localizer.Get(VexL.McpToolUiGetState)),
            Tool("vex_ui_set_theme", _localizer.Get(VexL.McpToolUiSetTheme), UiSetThemeSchema),
            Tool("vex_ui_set_typography", _localizer.Get(VexL.McpToolUiSetTypography), UiSetTypographySchema),
            Tool("vex_ui_set_language", _localizer.Get(VexL.McpToolUiSetLanguage), UiSetLanguageSchema),
            Tool("vex_ui_set_layout", _localizer.Get(VexL.McpToolUiSetLayout), UiSetLayoutSchema),
            Tool("vex_ui_show_sidebar_tab", _localizer.Get(VexL.McpToolUiShowSidebarTab), UiShowSidebarTabSchema),
            Tool("vex_ui_open_panel", _localizer.Get(VexL.McpToolUiOpenPanel), UiOpenPanelSchema),
            Tool("vex_ui_refresh_preview", _localizer.Get(VexL.McpToolUiRefreshPreview)),
            Tool("vex_ui_apply_editor_command", _localizer.Get(VexL.McpToolUiApplyEditorCommand), UiApplyEditorCommandSchema),
            Tool("vex_ui_export_current_document", _localizer.Get(VexL.McpToolUiExport), ExportCurrentDocumentSchema),
            Tool("vex_ui_copy_rendered_html", _localizer.Get(VexL.McpToolUiCopyHtml), CopyRenderedHtmlSchema)
        ];
    }

    public async Task<CallToolResult> CallToolAsync(string name, JsonElement? arguments)
    {
        var toolName = NormalizeToolName(name);
        try
        {
            var result = await Dispatcher.UIThread.InvokeAsync(async () => await CallToolOnUiThreadAsync(toolName, arguments));
            RecordAudit(toolName, result, error: null);
            return TextResult(SerializeToolResult(result));
        }
        catch (Exception exception)
        {
            CodeWF.Toolkit.Logging.Logger.Warn($"[McpToolDispatcher] {exception}", exception);
            RecordAudit(toolName, result: null, exception.Message);
            return TextResult(exception.Message, isError: true);
        }
    }

    private async Task<object> CallToolOnUiThreadAsync(string name, JsonElement? arguments)
    {
        switch (name)
        {
            case "vex_git_status":
                return await GitStatusAsync();
            case "vex_git_commit":
                return await GitCommitAsync(Read(arguments, McpJsonContext.Default.GitCommitInput));
            case "vex_git_push":
                return await GitPushAsync();
            case "vex_git_tag":
                return await GitTagAsync(Read(arguments, McpJsonContext.Default.GitTagInput));
            case "vex_git_pull":
                return await GitPullAsync();
            case "vex_get_current_document":
                return GetCurrentDocument();
            case "vex_get_document_outline":
                return GetOutline();
            case "vex_get_selection":
                return GetSelection();
            case "vex_replace_current_document":
                return await ReplaceCurrentDocumentAsync(Read(arguments, McpJsonContext.Default.ReplaceCurrentDocumentInput));
            case "vex_apply_text_edit":
                return await ApplyTextEditAsync(Read(arguments, McpJsonContext.Default.ApplyTextEditInput));
            case "vex_insert_text":
                return await InsertTextAsync(Read(arguments, McpJsonContext.Default.InsertTextInput));
            case "vex_replace_selection":
                return await ReplaceSelectionAsync(Read(arguments, McpJsonContext.Default.ReplaceSelectionInput));
            case "vex_replace_text":
                return await ReplaceTextAsync(Read(arguments, McpJsonContext.Default.ReplaceTextInput));
            case "vex_undo":
                return await UndoRedoAsync(undo: true, "vex_undo");
            case "vex_redo":
                return await UndoRedoAsync(undo: false, "vex_redo");
            case "vex_list_files":
                return await ListFilesAsync();
            case "vex_create_document":
                return await CreateDocumentAsync(Read(arguments, McpJsonContext.Default.CreateDocumentInput));
            case "vex_open_document":
                return await OpenDocumentAsync(Read(arguments, McpJsonContext.Default.OpenDocumentInput));
            case "vex_save_current_document":
                return await SaveCurrentDocumentAsync();
            case "vex_refresh_preview":
            case "vex_ui_refresh_preview":
                _shell.RefreshPreview();
                return new OperationResult("ok", "preview refreshed");
            case "vex_get_rendered_html":
                return new RenderedHtmlResult(Markdig.Markdown.ToHtml(_shell.Markdown, MarkdownPipeline));
            case "vex_get_app_status":
                return GetAppStatus();
            case "vex_get_operation_audit":
                return GetOperationAudit();
            case "vex_ui_get_state":
                return GetUiState();
            case "vex_ui_set_theme":
                return SetTheme(Read(arguments, McpJsonContext.Default.UiSetThemeInput));
            case "vex_ui_set_typography":
                return SetTypography(Read(arguments, McpJsonContext.Default.UiSetTypographyInput));
            case "vex_ui_set_language":
                return SetLanguage(Read(arguments, McpJsonContext.Default.UiSetLanguageInput));
            case "vex_ui_set_layout":
                return SetLayout(Read(arguments, McpJsonContext.Default.UiSetLayoutInput));
            case "vex_ui_show_sidebar_tab":
                return ShowSidebarTab(Read(arguments, McpJsonContext.Default.UiShowSidebarTabInput));
            case "vex_ui_open_panel":
                return await OpenPanelAsync(Read(arguments, McpJsonContext.Default.UiOpenPanelInput));
            case "vex_ui_apply_editor_command":
                return ApplyEditorCommand(Read(arguments, McpJsonContext.Default.UiApplyEditorCommandInput));
            case "vex_ui_export_current_document":
                return await ExportCurrentDocumentAsync(Read(arguments, McpJsonContext.Default.ExportCurrentDocumentInput));
            case "vex_ui_copy_rendered_html":
                return await CopyRenderedHtmlAsync(Read(arguments, McpJsonContext.Default.CopyRenderedHtmlInput));
            default:
                throw new InvalidOperationException($"Unknown tool: {name}");
        }
    }

    private CurrentDocumentResult GetCurrentDocument()
    {
        var document = _shell.GetCurrentDocumentSnapshot();
        return new CurrentDocumentResult(
            document.FilePath,
            document.FileName,
            _shell.Markdown,
            _shell.DocumentInfo.IsModified,
            GetEncodingDisplayName(document.Encoding),
            _shell.DocumentVersion);
    }

    private OutlineResult GetOutline()
    {
        return new OutlineResult(_outlineService.BuildOutline(_shell.Markdown)
            .Select(item => new OutlineItemResult(item.Level, item.Title, item.Line))
            .ToArray());
    }

    private static SelectionResult GetSelection()
    {
        var selection = CodeWF.Toolkit.EventBus.EventBus.Default.Query(new EditorSelectionQuery());
        return new SelectionResult(selection.Text, selection.StartOffset, selection.Length);
    }

    private async Task<CallToolResult> GitStatusAsync()
    {
        var folder = _shell.WorkspaceFolderPath;
        if (string.IsNullOrWhiteSpace(folder) || !Vex.Git.GitService.IsRepository(folder))
            return Text("工作区不是 Git 仓库（尚未初始化）。");
        var service = new Vex.Git.GitService(folder);
        var (branch, ahead, behind) = service.BranchState();
        var lines = new StringBuilder();
        lines.AppendLine("branch: " + branch + (ahead is > 0 ? $" (ahead {ahead})" : "") + (behind is > 0 ? $" (behind {behind})" : ""));
        foreach (var change in service.Changes())
            lines.AppendLine($"{change.KindLabel} {change.Path}");
        if (service.RemoteRawUrl() is { } remote) lines.AppendLine("remote: " + remote);
        return Text(lines.ToString().TrimEnd());
    }

    private async Task<CallToolResult> GitCommitAsync(GitCommitInput? input)
    {
        if (input is null || string.IsNullOrWhiteSpace(input.Summary)) return Text("summary 必填。");
        var folder = _shell.WorkspaceFolderPath;
        if (string.IsNullOrWhiteSpace(folder) || !Vex.Git.GitService.IsRepository(folder))
            return Text("工作区不是 Git 仓库（尚未初始化）。");
        var service = new Vex.Git.GitService(folder);
        var paths = service.Changes().Select(change => change.Path).ToArray();
        if (paths.Length == 0) return Text("工作区干净，没有可提交的变更。");
        var message = input.Description is { Length: > 0 } description ? input.Summary + "\n\n" + description : input.Summary;
        var commit = service.CommitPaths(paths, message);
        CodeWF.Toolkit.EventBus.EventBus.Default.Publish(new WorkspaceGitMutatedCommand(folder));
        return Text($"已提交 {paths.Length} 个文件：{commit.Sha[..7]} {commit.MessageShort}");
    }

    private async Task<CallToolResult> GitPushAsync()
    {
        var folder = _shell.WorkspaceFolderPath;
        if (string.IsNullOrWhiteSpace(folder) || !Vex.Git.GitService.IsRepository(folder))
            return Text("工作区不是 Git 仓库（尚未初始化）。");
        var service = new Vex.Git.GitService(folder);
        service.Push(pat: string.Empty);
        CodeWF.Toolkit.EventBus.EventBus.Default.Publish(new WorkspaceGitMutatedCommand(folder));
        return Text("已推送到 origin。");
    }
    private async Task<CallToolResult> GitPullAsync()
    {
        var folder = _shell.WorkspaceFolderPath;
        if (string.IsNullOrWhiteSpace(folder) || !Vex.Git.GitService.IsRepository(folder))
            return Text("工作区不是 Git 仓库（尚未初始化）。");
        var service = new Vex.Git.GitService(folder);
        var pat = _git.ResolveStoredPat();
        try
        {
            var pulled = service.PullFastForward(pat: pat ?? string.Empty);
            CodeWF.Toolkit.EventBus.EventBus.Default.Publish(new WorkspaceGitMutatedCommand(folder));
            return Text(pulled > 0 ? $"已快进合入 {pulled} 个提交。" : "已是最新，无新提交。");
        }
        catch (Exception ex)
        {
            CodeWF.Toolkit.Logging.Logger.Warn($"[McpToolDispatcher] {ex}", ex);
            return Text("拉取失败：" + ex.Message);
        }
    }

    private async Task<CallToolResult> GitTagAsync(GitTagInput? input)
    {
        if (input is null || string.IsNullOrWhiteSpace(input.Name)) return Text("tag 名称必填。");
        var folder = _shell.WorkspaceFolderPath;
        if (string.IsNullOrWhiteSpace(folder) || !Vex.Git.GitService.IsRepository(folder))
            return Text("工作区不是 Git 仓库（尚未初始化）。");
        var service = new Vex.Git.GitService(folder);
        service.CreateTag(input.Name.Trim());
        CodeWF.Toolkit.EventBus.EventBus.Default.Publish(new WorkspaceGitMutatedCommand(folder));
        if (input.Push == true)
        {
            service.Push(pat: string.Empty, tag: input.Name.Trim());
            return Text($"tag {input.Name.Trim()} 已创建并推送。");
        }
        return Text($"tag {input.Name.Trim()} 已创建。");
    }

    private static CallToolResult Text(string text) => new() { Content = [new TextContentBlock { Text = text }] };

    private async Task<OperationResult> ReplaceCurrentDocumentAsync(ReplaceCurrentDocumentInput input)
    {
        if (!await ConfirmIfRequiredAsync(
                "vex_replace_current_document",
                GetCurrentTargetName(),
                input.Reason ?? "replace current markdown"))
        {
            return new OperationResult("canceled", "operation rejected");
        }

        PushUndoSnapshot();
        _shell.ReplaceMarkdownFromMcp(input.Markdown);
        return new OperationResult("ok", "document replaced");
    }

    private async Task<OperationResult> ApplyTextEditAsync(ApplyTextEditInput input)
    {
        if (!await ConfirmIfRequiredAsync(
                "vex_apply_text_edit",
                GetCurrentTargetName(),
                input.Reason ?? $"offset {input.StartOffset}, length {input.Length}"))
        {
            return new OperationResult("canceled", "operation rejected");
        }

        PushUndoSnapshot();
        _shell.ApplyTextEditFromMcp(input.StartOffset, input.Length, input.Replacement);
        return new OperationResult("ok", "text edit applied");
    }

    private async Task<OperationResult> InsertTextAsync(InsertTextInput input)
    {
        if (!await ConfirmIfRequiredAsync(
                "vex_insert_text",
                GetCurrentTargetName(),
                $"insert {input.Text.Length} characters"))
        {
            return new OperationResult("canceled", "operation rejected");
        }

        PushUndoSnapshot();
        var offset = input.Offset ?? _shell.Markdown.Length;
        _shell.ApplyTextEditFromMcp(offset, 0, input.Text);
        return new OperationResult("ok", "text inserted");
    }

    private async Task<OperationResult> ReplaceSelectionAsync(ReplaceSelectionInput input)
    {
        var selection = CodeWF.Toolkit.EventBus.EventBus.Default.Query(new EditorSelectionQuery());
        if (selection.Length <= 0)
        {
            throw new InvalidOperationException("No active editor selection.");
        }

        if (!await ConfirmIfRequiredAsync(
                "vex_replace_selection",
                GetCurrentTargetName(),
                input.Reason ?? $"replace selection at offset {selection.StartOffset}"))
        {
            return new OperationResult("canceled", "operation rejected");
        }

        PushUndoSnapshot();
        _shell.ApplyTextEditFromMcp(selection.StartOffset, selection.Length, input.Text);
        return new OperationResult("ok", "selection replaced");
    }

    private async Task<OperationResult> ReplaceTextAsync(ReplaceTextInput input)
    {
        if (string.IsNullOrEmpty(input.Find))
        {
            throw new InvalidOperationException("find must not be empty.");
        }

        var markdown = _shell.Markdown;
        var occurrences = CountOccurrences(markdown, input.Find);
        if (occurrences == 0)
        {
            throw new InvalidOperationException("target text not found.");
        }

        if (occurrences > 1 && !input.ReplaceAll)
        {
            throw new InvalidOperationException(
                $"target text appears {occurrences} times; use a unique string or set replace_all.");
        }

        if (!await ConfirmIfRequiredAsync(
                "vex_replace_text",
                GetCurrentTargetName(),
                (input.ReplaceAll ? $"replace all {occurrences} occurrence(s) of " : "replace occurrence of ")
                + Summarize(input.Find)))
        {
            return new OperationResult("canceled", "operation rejected");
        }

        PushUndoSnapshot();
        if (input.ReplaceAll)
        {
            _shell.ReplaceMarkdownFromMcp(markdown.Replace(input.Find, input.Replacement));
            return new OperationResult("ok", $"replaced {occurrences} occurrence(s)");
        }

        var index = markdown.IndexOf(input.Find, StringComparison.Ordinal);
        _shell.ApplyTextEditFromMcp(index, input.Find.Length, input.Replacement);
        return new OperationResult("ok", "replaced");
    }

    private async Task<OperationResult> UndoRedoAsync(bool undo, string toolName)
    {
        if (!await ConfirmIfRequiredAsync(
                toolName,
                GetCurrentTargetName(),
                undo ? "undo last MCP-applied change" : "redo last undone change"))
        {
            return new OperationResult("canceled", "operation rejected");
        }

        var currentPath = NormalizePathSeparators(GetCurrentTargetName());
        var source = undo ? _undoStack : _redoStack;
        if (source.Count == 0)
        {
            return new OperationResult("ok", undo ? "nothing to undo" : "nothing to redo");
        }

        var snapshot = source[^1];
        if (!PathComparer.Equals(snapshot.FilePath, currentPath))
        {
            return new OperationResult("canceled", "the recorded change belongs to a different document");
        }

        source.RemoveAt(source.Count - 1);
        var current = _shell.GetCurrentDocumentSnapshot();
        var redoOrUndo = undo ? _redoStack : _undoStack;
        redoOrUndo.Add(new McpEditSnapshot(currentPath, current.Markdown));
        _shell.ReplaceMarkdownFromMcp(snapshot.Markdown);
        return new OperationResult("ok", undo ? "undone" : "redone");
    }

    public async Task<ListResourcesResult> ListResourcesAsync()
    {
        var files = await _shell.GetWorkspaceFilesAsync();
        return await Dispatcher.UIThread.InvokeAsync(() => BuildResources(files));
    }

    private ListResourcesResult BuildResources(IReadOnlyList<Vex.Core.Models.DocumentFile> files)
    {
        var document = _shell.GetCurrentDocumentSnapshot();
        var resources = new List<Resource>
        {
            new() { Uri = "vex://current-document", Name = document.FileName, MimeType = "text/markdown" },
        };

        foreach (var file in files)
        {
            resources.Add(new Resource { Uri = ResourceUriForPath(file.Path), Name = file.Name, MimeType = "text/markdown" });
        }

        return new ListResourcesResult { Resources = resources };
    }

    public ReadResourceResult ReadResource(string uri)
    {
        if (string.Equals(uri, "vex://current-document", StringComparison.Ordinal))
        {
            return TextResource(uri, _shell.Markdown);
        }

        const string filePrefix = "vex://file/";
        if (!uri.StartsWith(filePrefix, StringComparison.Ordinal))
        {
            throw new InvalidOperationException($"Unknown resource uri: {uri}");
        }

        var path = ResolveAuthorizedDocumentPath(uri[filePrefix.Length..]);
        if (!File.Exists(path))
        {
            throw new FileNotFoundException("Resource not found.", path);
        }

        return TextResource(uri, File.ReadAllText(path));
    }

    private static string ResourceUriForPath(string path)
    {
        return "vex://file/" + path;
    }

    private async Task<ListFilesResult> ListFilesAsync()
    {
        var workspaceFiles = await _shell.GetWorkspaceFilesAsync();
        var current = NormalizePathSeparators(GetCurrentTargetName());
        var files = workspaceFiles
            .Select(file => new FileEntryResult(
                file.Path,
                file.Name,
                PathComparer.Equals(NormalizePathSeparators(file.Path), current)))
            .ToArray();
        return new ListFilesResult(_shell.WorkspaceFolderPath, files);
    }

    private static string? NormalizePathSeparators(string? path)
    {
        return path?.Replace('/', Path.DirectorySeparatorChar);
    }

    private async Task<OperationResult> CreateDocumentAsync(CreateDocumentInput input)
    {
        if (string.IsNullOrWhiteSpace(input.Path))
        {
            throw new InvalidOperationException("Document path is required.");
        }

        if (!_documentService.IsSupportedDocumentPath(input.Path))
        {
            throw new InvalidOperationException("Unsupported document path.");
        }

        var fullPath = ResolveAuthorizedDocumentPath(input.Path);
        if (File.Exists(fullPath) && !input.Overwrite)
        {
            throw new InvalidOperationException("File already exists; set overwrite to replace it.");
        }

        if (!await ConfirmIfRequiredAsync(
                "vex_create_document",
                fullPath,
                $"create document ({input.Content.Length} characters)"))
        {
            return new OperationResult("canceled", "operation rejected");
        }

        var directory = Path.GetDirectoryName(fullPath);
        if (!string.IsNullOrWhiteSpace(directory))
        {
            Directory.CreateDirectory(directory);
        }

        // 复用文档服务的逐路径写锁与原子替换，避免 MCP 创建/覆盖绕过普通保存保护。
        await _documentService.SaveAsync(new DocumentSnapshot(
            fullPath,
            Path.GetFileName(fullPath),
            input.Content,
            new UTF8Encoding(encoderShouldEmitUTF8Identifier: false),
            false));
        var opened = await _shell.OpenPathFromMcpAsync(fullPath);
        return opened
            ? new OperationResult("ok", "document created and opened")
            : new OperationResult("canceled", "document created; opening was rejected");
    }

    private void PushUndoSnapshot()
    {
        var document = _shell.GetCurrentDocumentSnapshot();
        _undoStack.Add(new McpEditSnapshot(
            NormalizePathSeparators(document.FilePath ?? document.FileName),
            document.Markdown));
        _redoStack.Clear();
        if (_undoStack.Count > 50)
        {
            _undoStack.RemoveAt(0);
        }
    }

    private static int CountOccurrences(string source, string value)
    {
        var count = 0;
        var index = 0;
        while ((index = source.IndexOf(value, index, StringComparison.Ordinal)) >= 0)
        {
            count++;
            index += value.Length;
        }

        return count;
    }

    private static string Summarize(string text)
    {
        var clipped = text.Length <= 40 ? text : text[..40] + "…";
        return '"' + clipped + '"';
    }

    private async Task<OperationResult> SaveCurrentDocumentAsync()
    {
        if (!await ConfirmIfRequiredAsync(
                "vex_save_current_document",
                GetCurrentTargetName(),
                "save current document"))
        {
            return new OperationResult("canceled", "operation rejected");
        }

        await _shell.SaveAsync();
        return new OperationResult("ok", "saved");
    }

    private async Task<OperationResult> OpenDocumentAsync(OpenDocumentInput input)
    {
        if (string.IsNullOrWhiteSpace(input.Path))
        {
            throw new InvalidOperationException("Document path is required.");
        }

        if (!_documentService.IsSupportedDocumentPath(input.Path))
        {
            throw new InvalidOperationException("Unsupported document path.");
        }

        var fullPath = ResolveAuthorizedDocumentPath(input.Path);
        if (!await ConfirmIfRequiredAsync("vex_open_document", fullPath, "open document"))
        {
            return new OperationResult("canceled", "operation rejected");
        }

        if (!await _shell.OpenPathFromMcpAsync(fullPath, input.EncodingName))
        {
            return new OperationResult("canceled", "operation rejected");
        }

        return new OperationResult("ok", "document opened");
    }

    private string ResolveAuthorizedDocumentPath(string path)
    {
        var fullPath = Path.GetFullPath(path);
        if (fullPath.StartsWith(@"\\", StringComparison.Ordinal))
        {
            throw new InvalidOperationException("UNC paths are not allowed.");
        }

        var settings = _settingsStore.Current;
        var scope = settings.McpAccessScope;
        if (scope == McpAccessScope.CurrentFolder)
        {
            var currentFolder = _shell.DocumentInfo.CurrentFilePath is { Length: > 0 } currentPath
                ? Path.GetDirectoryName(currentPath)
                : null;
            EnsureUnderRoot(fullPath, currentFolder, "Current document folder is unavailable.");
            return fullPath;
        }

        if (scope == McpAccessScope.CustomFolder)
        {
            EnsureUnderRoot(fullPath, settings.McpAllowedWorkspacePath, "Custom MCP folder is unavailable.");
            return fullPath;
        }

        var currentDocumentPath = _shell.DocumentInfo.CurrentFilePath;
        if (string.IsNullOrWhiteSpace(currentDocumentPath) || !PathComparer.Equals(fullPath, Path.GetFullPath(currentDocumentPath)))
        {
            throw new InvalidOperationException("Path is outside the current document scope.");
        }

        return fullPath;
    }

    private static void EnsureUnderRoot(string fullPath, string? rootPath, string missingRootMessage)
    {
        if (string.IsNullOrWhiteSpace(rootPath))
        {
            throw new InvalidOperationException(missingRootMessage);
        }

        var root = Path.GetFullPath(rootPath);
        if (!Directory.Exists(root))
        {
            throw new InvalidOperationException("Authorized folder does not exist.");
        }

        var normalizedRoot = root.EndsWith(Path.DirectorySeparatorChar)
            ? root
            : root + Path.DirectorySeparatorChar;
        if (!PathComparer.Equals(fullPath, root) && !fullPath.StartsWith(normalizedRoot, PathComparison))
        {
            throw new InvalidOperationException("Path is outside the authorized folder.");
        }
    }

    private Task<bool> ConfirmIfRequiredAsync(string toolName, string target, string summary)
    {
        return _settingsStore.Current.McpRequireConfirmation == false
            ? Task.FromResult(true)
            : _confirmationService.ConfirmAsync(toolName, target, summary);
    }

    private void RecordAudit(string toolName, object? result, string? error)
    {
        var operationResult = result as OperationResult;
        var succeeded = error is null && operationResult?.Status != "canceled";
        var confirmed = error is null && operationResult?.Status != "canceled";
        var requiresConfirmation = ToolRequiresConfirmation(toolName);
        _auditService.Record(new McpOperationRecord(
            DateTimeOffset.Now,
            toolName,
            ResolveAuditTarget(toolName),
            ResolveOperationType(toolName),
            requiresConfirmation,
            !requiresConfirmation || confirmed,
            succeeded,
            error ?? (operationResult?.Status == "canceled" ? operationResult.Detail : null)));
    }

    private string ResolveAuditTarget(string toolName)
    {
        return toolName switch
        {
            "vex_ui_copy_rendered_html" => "clipboard",
            "vex_ui_set_theme" or "vex_ui_set_typography" or "vex_ui_set_language" or "vex_ui_set_layout"
                or "vex_ui_show_sidebar_tab" or "vex_ui_open_panel" or "vex_ui_refresh_preview"
                or "vex_ui_apply_editor_command" => "ui",
            _ => GetCurrentTargetName()
        };
    }

    private static string ResolveOperationType(string toolName)
    {
        return toolName switch
        {
            "vex_get_current_document" or "vex_get_document_outline" or "vex_get_selection"
                or "vex_get_rendered_html" or "vex_get_app_status" or "vex_ui_get_state"
                or "vex_list_files" => WorkbenchLayoutKeys.Read,
            "vex_replace_current_document" or "vex_apply_text_edit" or "vex_insert_text"
                or "vex_replace_selection" => WorkbenchLayoutKeys.ViewEdit,
            "vex_open_document" => "open",
            "vex_create_document" => "create",
            "vex_save_current_document" => "save",
            "vex_ui_export_current_document" => "export",
            "vex_ui_copy_rendered_html" => "clipboard",
            _ => "ui"
        };
    }

    private static bool ToolRequiresConfirmation(string toolName)
    {
        return toolName is "vex_replace_current_document"
            or "vex_apply_text_edit"
            or "vex_insert_text"
            or "vex_replace_selection"
            or "vex_replace_text"
            or "vex_undo"
            or "vex_redo"
            or "vex_create_document"
            or "vex_open_document"
            or "vex_save_current_document"
            or "vex_ui_copy_rendered_html";
    }

    private string GetCurrentTargetName()
    {
        var document = _shell.GetCurrentDocumentSnapshot();
        return document.FilePath ?? document.FileName;
    }

    private AppStatusResult GetAppStatus()
    {
        return new AppStatusResult(
            Assembly.GetEntryAssembly()?.GetName().Version?.ToString() ?? "unknown",
            _shell.Appearance.SelectedTheme?.Key,
            _shell.Appearance.SelectedTypography?.Key,
            _shell.DocumentInfo.CurrentFilePath,
            _shell.DocumentInfo.IsModified);
    }

    private OperationAuditResult GetOperationAudit()
    {
        return new OperationAuditResult(_auditService.GetRecent());
    }

    private UiStateResult GetUiState()
    {
        return new UiStateResult(
            _shell.Appearance.SelectedTheme?.Key,
            _shell.Appearance.SelectedTypography?.Key,
            _shell.Appearance.SelectedLanguage?.CultureName,
            _shell.Appearance.IsCompactLayout,
            _shell.Layout.IsSidebarVisible,
            _shell.Navigation.SelectedSideTabIndex == 1 ? "outline" : "files",
            _shell.Layout.IsPreviewVisible,
            _shell.Layout.IsSourceMode,
            _shell.EditorDisplay.ShowLineNumbers);
    }

    private OperationResult SetTheme(UiSetThemeInput input)
    {
        _shell.Appearance.SelectThemeByKey(input.ThemeKey);
        return new OperationResult("ok", "theme updated");
    }

    private OperationResult SetTypography(UiSetTypographyInput input)
    {
        _shell.Appearance.SelectTypographyByKey(input.TypographyKey);
        return new OperationResult("ok", "typography updated");
    }

    private OperationResult SetLanguage(UiSetLanguageInput input)
    {
        _shell.Appearance.SelectLanguageByCulture(input.CultureName);
        return new OperationResult("ok", "language updated");
    }

    private OperationResult SetLayout(UiSetLayoutInput input)
    {
        if (input.SidebarVisible is { } sidebar)
        {
            _shell.Layout.IsSidebarVisible = sidebar;
        }


        if (input.PreviewVisible is { } preview)
        {
            _shell.Layout.IsPreviewVisible = preview;
        }

        if (input.LineNumbersVisible is { } lineNumbers)
        {
            _shell.EditorDisplay.ShowLineNumbers = lineNumbers;
        }

        if (input.CompactLayout is { } compact)
        {
            _shell.Appearance.IsCompactLayout = compact;
        }

        if (input.SourceMode is { } sourceMode && sourceMode != _shell.Layout.IsSourceMode)
        {
            if (_shell.Workbench.IsSourceEditing) _shell.Workbench.ShowInstant();
            else _shell.Workbench.ShowSource();
        }

        return new OperationResult("ok", "layout updated");
    }

    private OperationResult ShowSidebarTab(UiShowSidebarTabInput input)
    {
        if (input.Tab.Equals("outline", StringComparison.OrdinalIgnoreCase))
        {
            _shell.Layout.ShowOutline();
        }
        else
        {
            _shell.Layout.ShowFiles();
        }

        return new OperationResult("ok", "sidebar tab updated");
    }

    private async Task<OperationResult> OpenPanelAsync(UiOpenPanelInput input)
    {
        switch (NormalizeToolToken(input.Panel))
        {
            case "find":
                _shell.ShowFindPanel();
                break;
            case "replace":
                _shell.ShowReplacePanel();
                break;
            case "changelog":
                await _shell.Help.OpenHelpTopic("changelog");
                break;
            case "thanks":
                await _shell.Help.OpenHelpTopic("thanks");
                break;
            case "about":
                await _shell.Help.OpenHelpTopic("about");
                break;
            case "mcpsettings":
                CodeWF.Toolkit.EventBus.EventBus.Default.Publish(new ShellActionCommand(ShellActionKind.ShowMcpSettings));
                break;
            default:
                throw new InvalidOperationException($"Unsupported panel: {input.Panel}");
        }

        return new OperationResult("ok", "panel opened");
    }

    private async Task<OperationResult> ExportCurrentDocumentAsync(ExportCurrentDocumentInput input)
    {
        if (NormalizeToolToken(input.Format) is not ("html" or "pdf" or "png" or "word"))
        {
            throw new InvalidOperationException($"Unsupported export format: {input.Format}");
        }

        await _shell.Export(input.Format);
        return new OperationResult("ok", "export requested");
    }

    private async Task<OperationResult> CopyRenderedHtmlAsync(CopyRenderedHtmlInput input)
    {
        if (NormalizeToolToken(input.Target) is not ("wechat" or "zhihu" or "juejin"))
        {
            throw new InvalidOperationException($"Unsupported copy target: {input.Target}");
        }

        if (!await ConfirmIfRequiredAsync("vex_ui_copy_rendered_html", "clipboard", $"copy rendered HTML for {input.Target}"))
        {
            return new OperationResult("canceled", "operation rejected");
        }

        await _shell.CopyHtml(input.Target);
        return new OperationResult("ok", "rendered HTML copied");
    }

    private static OperationResult ApplyEditorCommand(UiApplyEditorCommandInput input)
    {
        if (!TryMapEditorAction(input.Command, out var action))
        {
            throw new InvalidOperationException($"Unsupported editor command: {input.Command}");
        }

        CodeWF.Toolkit.EventBus.EventBus.Default.Publish(new EditorActionCommand(action));
        return new OperationResult("ok", "editor command applied");
    }

    private static bool TryMapEditorAction(string command, out EditorActionKind action)
    {
        var normalized = NormalizeToolToken(command);
        action = normalized switch
        {
            "undo" => EditorActionKind.Undo,
            "redo" => EditorActionKind.Redo,
            "copy" => EditorActionKind.Copy,
            "selectall" => EditorActionKind.SelectAll,
            "paragraph" => EditorActionKind.Paragraph,
            "heading1" => EditorActionKind.Heading1,
            "heading2" => EditorActionKind.Heading2,
            "heading3" => EditorActionKind.Heading3,
            "bold" => EditorActionKind.Bold,
            "italic" => EditorActionKind.Italic,
            "inlinecode" => EditorActionKind.InlineCode,
            "link" => EditorActionKind.Link,
            "image" => EditorActionKind.Image,
            "quote" => EditorActionKind.Quote,
            "orderedlist" => EditorActionKind.OrderedList,
            "unorderedlist" => EditorActionKind.UnorderedList,
            "tasklist" => EditorActionKind.TaskList,
            "codefence" => EditorActionKind.CodeFence,
            "mathblock" => EditorActionKind.MathBlock,
            "table" => EditorActionKind.Table,
            "horizontalrule" => EditorActionKind.HorizontalRule,
            "clearformatting" => EditorActionKind.ClearFormatting,
            _ => default
        };
        return normalized is "undo" or "redo" or "copy" or "selectall" or "paragraph"
            or "heading1" or "heading2" or "heading3" or "bold" or "italic" or "inlinecode"
            or "link" or "image" or "quote" or "orderedlist" or "unorderedlist" or "tasklist"
            or "codefence" or "mathblock" or "table" or "horizontalrule" or "clearformatting";
    }

    private static T Read<T>(JsonElement? arguments, System.Text.Json.Serialization.Metadata.JsonTypeInfo<T> typeInfo)
    {
        if (arguments is null || arguments.Value.ValueKind is JsonValueKind.Null or JsonValueKind.Undefined)
        {
            return JsonSerializer.Deserialize("{}", typeInfo)!;
        }

        return arguments.Value.Deserialize(typeInfo)!;
    }

    private static CallToolResult TextResult(string text, bool isError = false)
    {
        return new CallToolResult { Content = [new TextContentBlock { Text = text }], IsError = isError };
    }

    private static ReadResourceResult TextResource(string uri, string text)
    {
        return new ReadResourceResult
        {
            Contents = [new TextResourceContents { Uri = uri, MimeType = "text/markdown", Text = text }],
        };
    }

    private static string SerializeToolResult(object result)
    {
        return result switch
        {
            CurrentDocumentResult value => JsonSerializer.Serialize(value, McpJsonContext.Default.CurrentDocumentResult),
            OutlineResult value => JsonSerializer.Serialize(value, McpJsonContext.Default.OutlineResult),
            SelectionResult value => JsonSerializer.Serialize(value, McpJsonContext.Default.SelectionResult),
            AppStatusResult value => JsonSerializer.Serialize(value, McpJsonContext.Default.AppStatusResult),
            UiStateResult value => JsonSerializer.Serialize(value, McpJsonContext.Default.UiStateResult),
            RenderedHtmlResult value => JsonSerializer.Serialize(value, McpJsonContext.Default.RenderedHtmlResult),
            OperationResult value => JsonSerializer.Serialize(value, McpJsonContext.Default.OperationResult),
            OperationAuditResult value => JsonSerializer.Serialize(value, McpJsonContext.Default.OperationAuditResult),
            ListFilesResult value => JsonSerializer.Serialize(value, McpJsonContext.Default.ListFilesResult),
            _ => JsonSerializer.Serialize(new OperationResult("ok", result.ToString()), McpJsonContext.Default.OperationResult)
        };
    }

    private static Tool Tool(string name, string description, string inputSchema = EmptySchema)
    {
        using var document = JsonDocument.Parse(inputSchema);
        return new Tool { Name = name, Description = description, InputSchema = document.RootElement.Clone() };
    }

    private static string NormalizeToolName(string name)
    {
        return name.Replace('.', '_');
    }

    private static string NormalizeToolToken(string value)
    {
        return value.Replace("-", string.Empty, StringComparison.Ordinal)
            .Replace("_", string.Empty, StringComparison.Ordinal)
            .ToLowerInvariant();
    }

    private static string GetEncodingDisplayName(Encoding encoding)
    {
        if (encoding is UTF8Encoding { Preamble.Length: > 0 })
        {
            return "UTF-8 BOM";
        }

        if (encoding.CodePage == Encoding.UTF8.CodePage)
        {
            return "UTF-8";
        }

        return encoding.WebName.ToUpperInvariant();
    }
}
