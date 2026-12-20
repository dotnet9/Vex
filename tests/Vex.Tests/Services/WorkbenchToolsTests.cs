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
}
