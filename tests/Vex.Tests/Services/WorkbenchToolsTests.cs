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

    [Fact]
    public void GetDocument_ReturnsMarkdownAndDirtyState()
    {
        var vm = CreateViewModel();
        vm.NewDocument();
        vm.SetMarkdown("# 标题");

        var response = JsonDocument.Parse(Call(vm, "vex_get_document", "{}"));
        var content = response.RootElement.GetProperty("result").GetProperty("content")[0].GetProperty("text").GetString();
        var payload = JsonDocument.Parse(content!);
        Assert.Equal("# 标题", payload.RootElement.GetProperty("markdown").GetString());
        Assert.True(payload.RootElement.GetProperty("isDirty").GetBoolean());
    }

    [Fact]
    public void SetDocument_ReplacesMarkdown()
    {
        var vm = CreateViewModel();
        vm.NewDocument();

        var response = JsonDocument.Parse(Call(vm, "vex_set_document", "{\"markdown\":\"新正文\"}"));
        var content = response.RootElement.GetProperty("result").GetProperty("content")[0].GetProperty("text").GetString();
        var payload = JsonDocument.Parse(content!);
        Assert.True(payload.RootElement.GetProperty("applied").GetBoolean());
        Assert.Equal("新正文", vm.Markdown);
    }

    [Fact]
    public void SetDocument_MissingMarkdownIsToolError()
    {
        var vm = CreateViewModel();
        var response = JsonDocument.Parse(Call(vm, "vex_set_document", "{}"));
        Assert.True(response.RootElement.GetProperty("result").GetProperty("isError").GetBoolean());
    }

    [Fact]
    public void GetStatus_ReturnsCountersAndTheme()
    {
        var vm = CreateViewModel();
        vm.NewDocument();
        vm.SetMarkdown("你好 hello");

        var response = JsonDocument.Parse(Call(vm, "vex_get_status", "{}"));
        var content = response.RootElement.GetProperty("result").GetProperty("content")[0].GetProperty("text").GetString();
        var payload = JsonDocument.Parse(content!);
        Assert.Equal(3, payload.RootElement.GetProperty("wordCount").GetInt32());
        Assert.Equal("instant", payload.RootElement.GetProperty("layout").GetString());
    }

    [Fact]
    public void GetOutline_ReturnsNumberedHeadings()
    {
        var vm = CreateViewModel();
        vm.NewDocument();
        vm.SetMarkdown("# 甲\n\n## 乙\n");

        var response = JsonDocument.Parse(Call(vm, "vex_get_outline", "{}"));
        var content = response.RootElement.GetProperty("result").GetProperty("content")[0].GetProperty("text").GetString();
        var payload = JsonDocument.Parse(content!);
        var items = payload.RootElement.GetProperty("items");
        Assert.Equal(2, items.GetArrayLength());
        Assert.Equal("1.1", items[1].GetProperty("number").GetString());
    }

    [Fact]
    public void RegisterAll_RegistersFiveTools()
    {
        var registry = new McpToolRegistry();
        var vm = CreateViewModel();
        new WorkbenchTools(vm).RegisterAll(registry);
        Assert.Equal(5, registry.Tools.Count);
    }
}
