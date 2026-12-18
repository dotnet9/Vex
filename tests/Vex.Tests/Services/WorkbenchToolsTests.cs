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
        try { Directory.Delete(_root, recursive: true); } catch { }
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
