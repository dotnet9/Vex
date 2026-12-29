using System.Text.Json;
using Vex.Modules.Appearance.Services;
using Vex.Core.Mcp;
using Vex.Modules.Mcp.Services;
using Vex.Modules.Workspace.Services;
using Vex.Modules.Workspace.ViewModels;
using Vex.Services;
using Xunit;

namespace Vex.Tests.Services;

[Collection("VexSequential")]
public sealed class WorkbenchToolsTests : IDisposable
{
    private readonly string _root;

    public WorkbenchToolsTests()
    {
        _root = Path.Combine(Path.GetTempPath(), "vex-mcp-tools-tests", Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(_root);
    }

    public void Dispose()
    {
        Directory.Delete(_root, recursive: true);
    }

    private WorkbenchViewModel CreateViewModel()
    {
        return new WorkbenchViewModel(
            new DocumentStore(),
            new FileTreeService(new DocumentStore()),
            new I18nService(),
            new RecentFilesService(Path.Combine(_root, "recent.json")),
            new AutoSaveDraftService(Path.Combine(_root, "Drafts")),
            new ThemeService(),
            new WorkspaceRootsService(new FileTreeService(new DocumentStore())),
            new TypographyService(Path.Combine(AppContext.BaseDirectory, "Styles", "typography-themes.json")),
            new AttachmentService());
    }

    [Fact]
    public async Task SelectedRootsUsePhysicalOwnershipAndRevokeOnUnmount()
    {
        var vm = CreateViewModel();
        var child = Directory.CreateDirectory(Path.Combine(_root, "nested")).FullName;
        var first = Path.Combine(_root, "allowed.md");
        var second = Path.Combine(child, "private.md");
        File.WriteAllText(first, "a");
        File.WriteAllText(second, "private-content");
        try
        {
            vm.MountRoot(_root);
            vm.MountRoot(child);
            vm.SetMcpRoots([_root]);
            Assert.Null(vm.AssignFileToRoot(second, _root));
            Assert.True(vm.AllowsMcpDocument(first));
            Assert.False(vm.AllowsMcpDocument(second));
            var list = Call(vm, "vex_list_files", "{}");
            Assert.Contains("allowed.md", list);
            Assert.DoesNotContain("private.md", list);
            await vm.OpenPathAsync(second);
            Assert.DoesNotContain("private-content", Call(vm, "vex_get_current_document", "{}"));
            vm.ToggleMcpRoot(child);
            Assert.Contains("private-content", Call(vm, "vex_get_current_document", "{}"));
            vm.RemoveRoot(child);
            vm.MountRoot(child);
            Assert.False(vm.AllowsMcpDocument(second));
            vm.SetMcpRoots([]);
            Assert.False(vm.AllowsMcpDocument(first));
        }
        finally { vm.StopWatching(); }
    }

    private static string Call(WorkbenchViewModel vm, string name, string argumentsJson)
    {
        var registry = new McpToolRegistry();
        var tools = new WorkbenchTools(vm);
        tools.RegisterAll(registry);
        var protocol = new McpProtocol(registry);
        var response = protocol.Dispatch(
            "{\"jsonrpc\":\"2.0\",\"id\":1,\"method\":\"tools/call\",\"params\":{\"name\":\"" + name +
            "\",\"arguments\":" + argumentsJson + "}}");
        return response ?? string.Empty;
    }

    private static JsonElement PayloadOf(string response)
    {
        var responseDoc = JsonDocument.Parse(response);
        var content = responseDoc.RootElement.GetProperty("result").GetProperty("content")[0].GetProperty("text").GetString();
        return JsonDocument.Parse(content!).RootElement;
    }

    private static JsonElement ResultOf(string response)
    {
        return JsonDocument.Parse(response).RootElement.GetProperty("result");
    }

    [Fact]
    public void LayoutThemeAndReplaceChangeWorkBenchState()
    {
        var vm = CreateViewModel();
        var layout = PayloadOf(Call(vm, "vex_ui_set_layout",
            """{"statusBarVisible":false,"lineNumbersVisible":false,"compactLayout":true,"previewVisible":true,"sourceMode":true}"""));
        Assert.True(layout.GetProperty("applied").GetBoolean());
        Assert.False(vm.StatusBarVisible);
        Assert.False(vm.Writing.LineNumbers);
        Assert.Equal("compact", vm.ThemeService.Density);
        Assert.Equal("source-render", vm.Layout);
        vm.ThemeService.SetSystemDark(true);
        PayloadOf(Call(vm, "vex_ui_set_theme", """{"themeKey":"system"}"""));
        Assert.Equal("system", vm.ThemeService.Mode);
        Assert.True(vm.ThemeService.IsDark);
        PayloadOf(Call(vm, "vex_ui_open_panel", """{"panel":"replace"}"""));
        Assert.True(vm.FindBarVisible);
        Assert.True(vm.ReplaceVisible);
        Assert.True(ResultOf(Call(vm, "vex_ui_show_sidebar_tab", """{"tab":"files"}""")).GetProperty("isError").GetBoolean());
        Assert.True(ResultOf(Call(vm, "vex_ui_open_panel", """{"panel":"wordCount"}""")).GetProperty("isError").GetBoolean());
        Assert.True(ResultOf(Call(vm, "vex_ui_copy_rendered_html", """{"target":"wechat"}""")).GetProperty("isError").GetBoolean());
    }

    [Fact]
    public async Task WorkerWaitsForUiDispatchBeforeReportingCompletion()
    {
        var vm = CreateViewModel();
        var registry = new McpToolRegistry();
        var callback = new TaskCompletionSource<Action>(TaskCreationOptions.RunContinuationsAsynchronously);
        new WorkbenchTools(vm).RegisterAll(registry, callback.SetResult);
        var call = Task.Run(() => registry.Find("vex_ui_set_layout")!.Invoke("""{"lineNumbersVisible":false}"""));
        var apply = await callback.Task.WaitAsync(TimeSpan.FromSeconds(5));
        Assert.False(call.IsCompleted);
        Assert.True(vm.Writing.LineNumbers);
        apply();
        await call.WaitAsync(TimeSpan.FromSeconds(5));
        Assert.False(vm.Writing.LineNumbers);
    }

    [Fact]
    public void GetCurrentDocument_ReturnsMarkdownAndDirtyState()
    {
        var vm = CreateViewModel();
        vm.NewDocument();
        vm.SetMarkdown("# 标题");

        var payload = PayloadOf(Call(vm, "vex_get_current_document", "{}"));
        Assert.Equal("# 标题", payload.GetProperty("markdown").GetString());
        Assert.True(payload.GetProperty("isDirty").GetBoolean());
    }

    [Fact]
    public void ReplaceCurrentDocument_ReplacesMarkdown()
    {
        var vm = CreateViewModel();
        vm.NewDocument();

        var payload = PayloadOf(Call(vm, "vex_replace_current_document", "{\"markdown\":\"新正文\"}"));
        Assert.True(payload.GetProperty("replaced").GetBoolean());
        Assert.Equal("新正文", vm.Markdown);
    }

    [Fact]
    public void ReplaceCurrentDocument_MissingMarkdownIsToolError()
    {
        var vm = CreateViewModel();
        var result = ResultOf(Call(vm, "vex_replace_current_document", "{}"));
        Assert.True(result.GetProperty("isError").GetBoolean());
    }

    [Fact]
    public void GetAppStatus_ReturnsCountersAndLayout()
    {
        var vm = CreateViewModel();
        vm.NewDocument();
        vm.SetMarkdown("你好 hello");

        var raw = Call(vm, "vex_get_app_status", "{}");
        var payload = PayloadOf(raw);
        Assert.Equal(3, payload.GetProperty("wordCount").GetInt32());
        Assert.Equal("instant", payload.GetProperty("layout").GetString());
    }

    [Fact]
    public void GetDocumentOutline_ReturnsNumberedHeadings()
    {
        var vm = CreateViewModel();
        vm.NewDocument();
        vm.SetMarkdown("# 甲\n\n## 乙\n");

        var payload = PayloadOf(Call(vm, "vex_get_document_outline", "{}"));
        var items = payload.GetProperty("outline");
        Assert.Equal(2, items.GetArrayLength());
        Assert.Equal("1.1", items[1].GetProperty("number").GetString());
    }

    [Fact]
    public void RegisterAll_RegistersThirtyFourContractTools()
    {
        var registry = new McpToolRegistry();
        var vm = CreateViewModel();
        new WorkbenchTools(vm).RegisterAll(registry);
        Assert.Equal(34, registry.Tools.Count);
    }

    [Fact]
    public void ApplyTextEdit_ReplacesRangeAndIsUndoable()
    {
        var vm = CreateViewModel();
        vm.NewDocument();
        vm.SetMarkdown("ABCDE");

        var payload = PayloadOf(Call(vm, "vex_apply_text_edit", "{\"startOffset\":1,\"length\":3,\"replacement\":\"XY\"}"));
        Assert.True(payload.GetProperty("applied").GetBoolean());
        Assert.Equal("AXYE", vm.Markdown);

        vm.Undo();
        Assert.Equal("ABCDE", vm.Markdown);
    }

    [Fact]
    public void ReplaceText_NonUniqueTargetIsToolError()
    {
        var vm = CreateViewModel();
        vm.NewDocument();
        vm.SetMarkdown("甲甲乙");

        var result = ResultOf(Call(vm, "vex_replace_text", "{\"find\":\"甲\",\"replacement\":\"丙\"}"));
        Assert.True(result.GetProperty("isError").GetBoolean());
    }

    [Fact]
    public void InsertText_AtOffsetInsertsSnippet()
    {
        var vm = CreateViewModel();
        vm.NewDocument();
        vm.SetMarkdown("前后");

        var payload = PayloadOf(Call(vm, "vex_insert_text", "{\"text\":\"中\",\"offset\":1}"));
        Assert.True(payload.GetProperty("inserted").GetBoolean());
        Assert.Equal("前中后", vm.Markdown);
    }

    [Fact]
    public void UiSetTheme_RejectsUnknownKey()
    {
        var vm = CreateViewModel();
        var result = ResultOf(Call(vm, "vex_ui_set_theme", "{\"themeKey\":\"neon\"}"));
        Assert.True(result.GetProperty("isError").GetBoolean());
    }

    [Fact]
    public void GetSelectionAndReplaceSelectionUseEditorDefaults()
    {
        var vm = CreateViewModel();
        vm.NewDocument();
        vm.SetMarkdown("前后");

        var selection = PayloadOf(Call(vm, "vex_get_selection", "{}"));
        Assert.Equal(0, selection.GetProperty("startOffset").GetInt32());
        Assert.Equal(0, selection.GetProperty("length").GetInt32());
        Assert.Equal(string.Empty, selection.GetProperty("text").GetString());

        var payload = PayloadOf(Call(vm, "vex_replace_selection", "{\"text\":\"中\"}"));
        Assert.True(payload.GetProperty("replaced").GetBoolean());
        Assert.Equal(0, payload.GetProperty("offset").GetInt32());
        Assert.Equal("中前后", vm.Markdown);
        vm.Undo();
        Assert.Equal("前后", vm.Markdown);
    }

    [Fact]
    public void GetRenderedHtmlReturnsBodyHtml()
    {
        var vm = CreateViewModel();
        vm.NewDocument();
        vm.SetMarkdown("# 标题\n\n正文段落");

        var payload = PayloadOf(Call(vm, "vex_get_rendered_html", "{}"));
        var html = payload.GetProperty("html").GetString();
        Assert.Contains("<h1", html);
        Assert.Contains("标题", html);
        Assert.Contains("正文段落", html);
    }

    [Fact]
    public void GetOperationAuditReportsEntriesWithinContract()
    {
        var vm = CreateViewModel();
        var payload = PayloadOf(Call(vm, "vex_get_operation_audit", "{}"));
        var entries = payload.GetProperty("entries");
        Assert.True(entries.GetArrayLength() <= 50);
        Assert.EndsWith("mcp-audit.jsonl", payload.GetProperty("logPath").GetString());
        for (var i = 0; i < entries.GetArrayLength(); i++)
        {
            Assert.False(entries[i].GetString() is null or "");
        }
    }

    [Fact]
    public void RefreshPreviewToolsPublishPreviewCommand()
    {
        var vm = CreateViewModel();
        vm.NewDocument();
        vm.SetMarkdown("# 预览正文");
        var probe = new PreviewRefreshProbe();
        CodeWF.Toolkit.EventBus.EventBus.Default.Subscribe(probe);
        try
        {
            var direct = PayloadOf(Call(vm, "vex_refresh_preview", "{}"));
            Assert.True(direct.GetProperty("refreshed").GetBoolean());
            Assert.Equal("# 预览正文", probe.Last?.Markdown);

            var uiChannel = PayloadOf(Call(vm, "vex_ui_refresh_preview", "{}"));
            Assert.True(uiChannel.GetProperty("refreshed").GetBoolean());
            Assert.Equal("# 预览正文", probe.Last?.Markdown);
        }
        finally
        {
            CodeWF.Toolkit.EventBus.EventBus.Default.Unsubscribe(probe);
        }
    }

    [Fact]
    public void UiGetStateReportsModesAndCounters()
    {
        var vm = CreateViewModel();
        vm.NewDocument();
        vm.SetMarkdown("你好 hello");
        vm.ToggleFocusMode();

        var payload = PayloadOf(Call(vm, "vex_ui_get_state", "{}"));
        Assert.Equal("instant", payload.GetProperty("layout").GetString());
        Assert.True(payload.GetProperty("isFocusMode").GetBoolean());
        Assert.False(payload.GetProperty("isTypewriterMode").GetBoolean());
        Assert.False(payload.GetProperty("isGitVisible").GetBoolean());
        Assert.Equal(3, payload.GetProperty("wordCount").GetInt32());
    }

    [Fact]
    public void UiSetTypographyAppliesKnownKeyAndRejectsUnknown()
    {
        var vm = CreateViewModel();
        var payload = PayloadOf(Call(vm, "vex_ui_set_typography", "{\"typographyKey\":\"Simple\"}"));
        Assert.Equal("Simple", payload.GetProperty("typography").GetString());
        Assert.Equal("Simple", vm.TypographyKey);

        var result = ResultOf(Call(vm, "vex_ui_set_typography", "{\"typographyKey\":\"不存在的排版\"}"));
        Assert.True(result.GetProperty("isError").GetBoolean());
    }

    [Fact]
    public void UiSetLanguageSwitchesAllFourCultures()
    {
        var vm = CreateViewModel();
        foreach (var culture in new[] { "zh-CN", "zh-Hant", "en-US", "ja-JP" })
        {
            var payload = PayloadOf(Call(vm, "vex_ui_set_language", "{\"cultureName\":\"" + culture + "\"}"));
            Assert.Equal(culture, payload.GetProperty("language").GetString());
            Assert.Equal(culture, vm.I18n.Culture);
        }
        var result = ResultOf(Call(vm, "vex_ui_set_language", "{\"cultureName\":\"fr-FR\"}"));
        Assert.True(result.GetProperty("isError").GetBoolean());
    }

    [Fact]
    public void UiApplyEditorCommandInsertsSnippetAndRejectsUnknown()
    {
        var vm = CreateViewModel();
        vm.NewDocument();
        vm.SetMarkdown("起点");

        var payload = PayloadOf(Call(vm, "vex_ui_apply_editor_command", "{\"command\":\"insert_rule\"}"));
        Assert.Equal("insert_rule", payload.GetProperty("command").GetString());
        Assert.True(payload.GetProperty("applied").GetBoolean());
        Assert.Contains("---", vm.Markdown);
        vm.Undo();
        Assert.Equal("起点", vm.Markdown);

        var result = ResultOf(Call(vm, "vex_ui_apply_editor_command", "{\"command\":\"format_disk\"}"));
        Assert.True(result.GetProperty("isError").GetBoolean());
    }

    [Fact]
    public void ReplaceTextCountsSingleAndAllOccurrences()
    {
        var vm = CreateViewModel();
        vm.NewDocument();
        vm.SetMarkdown("甲乙丙");

        var single = PayloadOf(Call(vm, "vex_replace_text", "{\"find\":\"甲\",\"replacement\":\"丁\"}"));
        Assert.Equal(1, single.GetProperty("replaced").GetInt32());
        Assert.Equal("丁乙丙", vm.Markdown);

        vm.SetMarkdown("甲甲乙");
        var all = PayloadOf(Call(vm, "vex_replace_text", "{\"find\":\"甲\",\"replacement\":\"丙\",\"replace_all\":true}"));
        Assert.Equal(2, all.GetProperty("replaced").GetInt32());
        Assert.Equal("丙丙乙", vm.Markdown);

        var missing = ResultOf(Call(vm, "vex_replace_text", "{\"find\":\"不存在\",\"replacement\":\"x\"}"));
        Assert.True(missing.GetProperty("isError").GetBoolean());
    }

    [Fact]
    public void ShowSidebarTabInvokesViewCallback()
    {
        var vm = CreateViewModel();
        string? received = null;
        vm.ChangeSidebar = tab => { received = tab; return true; };
        try
        {
            var payload = PayloadOf(Call(vm, "vex_ui_show_sidebar_tab", "{\"tab\":\"outline\"}"));
            Assert.Equal("outline", payload.GetProperty("tab").GetString());
            Assert.True(payload.GetProperty("applied").GetBoolean());
            Assert.Equal("outline", received);

            vm.ChangeSidebar = _ => false;
            var rejected = ResultOf(Call(vm, "vex_ui_show_sidebar_tab", "{\"tab\":\"files\"}"));
            Assert.True(rejected.GetProperty("isError").GetBoolean());
        }
        finally
        {
            vm.ChangeSidebar = null;
        }
    }

    [Fact]
    public async Task CopyRenderedHtmlStripsFrontMatterAndReturnsPlatformHtml()
    {
        var vm = CreateViewModel();
        vm.NewDocument();
        vm.SetMarkdown("---\nmeta唯一键: 元数据值\n---\n\n# 正文标题");
        string? captured = null;
        vm.WriteClipboardHtml = html => { captured = html; return Task.FromResult(true); };
        try
        {
            var wechat = PayloadOf(Call(vm, "vex_ui_copy_rendered_html", "{\"target\":\"wechat\"}"));
            Assert.Equal("wechat", wechat.GetProperty("target").GetString());
            Assert.Equal(captured, wechat.GetProperty("html").GetString());
            Assert.Contains("正文标题", captured);
            Assert.DoesNotContain("meta唯一键", captured);

            var juejin = PayloadOf(Call(vm, "vex_ui_copy_rendered_html", "{\"target\":\"juejin\"}"));
            Assert.Equal("juejin", juejin.GetProperty("target").GetString());
            Assert.Contains("# 正文标题", juejin.GetProperty("text").GetString());
            Assert.DoesNotContain("meta唯一键", juejin.GetProperty("text").GetString());

            vm.WriteClipboardHtml = _ => Task.FromResult(false);
            var failed = ResultOf(Call(vm, "vex_ui_copy_rendered_html", "{\"target\":\"wechat\"}"));
            Assert.True(failed.GetProperty("isError").GetBoolean());
        }
        finally
        {
            vm.WriteClipboardHtml = null;
        }
    }

    [Fact]
    public void OpenDocumentHonorsScopeDirtyAndMissingPaths()
    {
        var vm = CreateViewModel();
        var inside = Path.Combine(_root, "scope.md");
        var outside = Path.Combine(Path.GetTempPath(), "vex-mcp-outside.md");
        File.WriteAllText(inside, "范围内内容");
        File.WriteAllText(outside, "范围外内容");
        try
        {
            vm.MountRoot(_root);
            vm.SetMcpRoots([_root]);

            var outsideResult = ResultOf(Call(vm, "vex_open_document", "{\"path\":\"" + outside.Replace("\\", "\\\\") + "\"}"));
            Assert.True(outsideResult.GetProperty("isError").GetBoolean());

            var missing = ResultOf(Call(vm, "vex_open_document", "{\"path\":\"" + _root.Replace("\\", "\\\\") + "\\\\缺失.md\"}"));
            Assert.True(missing.GetProperty("isError").GetBoolean());

            vm.NewDocument();
            vm.SetMarkdown("未保存");
            var dirty = ResultOf(Call(vm, "vex_open_document", "{\"path\":\"" + inside.Replace("\\", "\\\\") + "\"}"));
            Assert.True(dirty.GetProperty("isError").GetBoolean());
            Assert.Equal("未保存", vm.Markdown);

            vm.SetMarkdown("");
            var payload = PayloadOf(Call(vm, "vex_open_document", "{\"path\":\"" + inside.Replace("\\", "\\\\") + "\"}"));
            Assert.True(payload.GetProperty("opened").GetBoolean());
            Assert.Equal(inside, payload.GetProperty("filePath").GetString());
            Assert.Equal("范围内内容", vm.Markdown);
        }
        finally
        {
            vm.StopWatching();
            File.Delete(outside);
        }
    }

    [Fact]
    public async Task CreateDocumentWritesFileAndRequiresOverwriteFlag()
    {
        var vm = CreateViewModel();
        var target = Path.Combine(_root, "created.md");
        try
        {
            vm.MountRoot(_root);
            vm.SetMcpRoots([_root]);
            vm.NewDocument();

            var payload = PayloadOf(Call(vm, "vex_create_document",
                "{\"path\":\"" + target.Replace("\\", "\\\\") + "\",\"content\":\"# 创建内容\"}"));
            Assert.True(payload.GetProperty("created").GetBoolean());
            Assert.Equal(target, payload.GetProperty("filePath").GetString());
            Assert.Equal("# 创建内容", await File.ReadAllTextAsync(target, TestContext.Current.CancellationToken));
            Assert.Equal("# 创建内容", vm.Markdown);

            var duplicate = ResultOf(Call(vm, "vex_create_document",
                "{\"path\":\"" + target.Replace("\\", "\\\\") + "\",\"content\":\"覆盖\"}"));
            Assert.True(duplicate.GetProperty("isError").GetBoolean());
            Assert.Equal("# 创建内容", await File.ReadAllTextAsync(target, TestContext.Current.CancellationToken));

            vm.SetMarkdown("# 创建内容");
            var overwritten = PayloadOf(Call(vm, "vex_create_document",
                "{\"path\":\"" + target.Replace("\\", "\\\\") + "\",\"content\":\"# 覆盖后\",\"overwrite\":true}"));
            Assert.True(overwritten.GetProperty("created").GetBoolean());
            Assert.Equal("# 覆盖后", await File.ReadAllTextAsync(target, TestContext.Current.CancellationToken));
        }
        finally
        {
            vm.StopWatching();
        }
    }

    private sealed class PreviewRefreshProbe
    {
        public Vex.Core.Messaging.MarkdownPreviewRefreshCommand? Last;
        [CodeWF.Toolkit.EventBus.EventHandler]
        public void Handle(Vex.Core.Messaging.MarkdownPreviewRefreshCommand command) => Last = command;
    }
}
