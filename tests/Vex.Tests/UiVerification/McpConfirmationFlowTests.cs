using System;
using System.Collections.Generic;
using System.IO;
using System.Net.Http;
using System.Text;
using System.Threading;
using System.Threading.Tasks;
using AwAUI;
using AwAUI.Headless;
using AwAUI.Platform;
using AwAUI.Render;
using AwAUI.Text;
using AwAUI.Themes.Fluent;
using AwAUI.UI;
using Vex.Modules.Appearance.Services;
using Vex.Modules.Workspace.Services;
using Vex.Modules.Workspace.ViewModels;
using Vex.Modules.Workspace.Views.Workbench;
using Vex.Services;
using Xunit;

namespace Vex.Tests.UiVerification;

[Collection("VexSequential")]
public sealed class McpConfirmationFlowTests : IDisposable
{
    private const int Port = 17931;
    private const string Token = "vex-test-mcp-token-0123456789abcdef";
    private static readonly string SettingsPath = Path.Combine(
        Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "VexNext", "settings.json");

    private readonly byte[]? _originalSettings;
    private readonly bool _hadOriginalSettings;
    private readonly ManualUIClock _clock = new();

    public McpConfirmationFlowTests()
    {
        if (File.Exists(SettingsPath))
        {
            _originalSettings = File.ReadAllBytes(SettingsPath);
            _hadOriginalSettings = true;
        }
        WriteSettings();
    }

    public void Dispose()
    {
        if (_hadOriginalSettings)
        {
            File.WriteAllBytes(SettingsPath, _originalSettings!);
        }
        else if (File.Exists(SettingsPath))
        {
            File.Delete(SettingsPath);
        }
    }

    private static void WriteSettings()
    {
        var source = File.Exists(SettingsPath)
            ? System.Text.Json.JsonDocument.Parse(File.ReadAllText(SettingsPath)).RootElement.Clone()
            : (System.Text.Json.JsonElement?)null;
        var buffer = new MemoryStream();
        using (var writer = new System.Text.Json.Utf8JsonWriter(buffer, new System.Text.Json.JsonWriterOptions { Indented = true }))
        {
            writer.WriteStartObject();
            if (source is { } root)
            {
                foreach (var property in root.EnumerateObject())
                {
                    if (property.Name is "McpToken" or "McpPort" or "McpRequireConfirmation")
                    {
                        continue;
                    }
                    property.WriteTo(writer);
                }
            }
            writer.WriteString("McpToken", Token);
            writer.WriteNumber("McpPort", Port);
            writer.WriteBoolean("McpRequireConfirmation", true);
            writer.WriteEndObject();
        }
        Directory.CreateDirectory(Path.GetDirectoryName(SettingsPath)!);
        File.WriteAllBytes(SettingsPath, buffer.ToArray());
    }

    private sealed class Preview(WorkbenchViewModel vm) : Application
    {
        public override void OnFrameworkInitializationCompleted()
        {
            ((SingleViewApplicationLifetime)Lifetime!).MainView = new WorkbenchView { Vm = vm };
        }
    }

    [Fact]
    public void McpGatedTool_PromptsDeniesAndRemembersAcrossCalls()
    {
        var directory = Directory.CreateTempSubdirectory("vex-mcp-flow-");
        try
        {
            var store = new DocumentStore();
            var files = new FileTreeService(store);
            var workspace = Path.Combine(directory.FullName, "ws");
            Directory.CreateDirectory(workspace);
            var vm = new WorkbenchViewModel(store, files, new I18nService(),
                new RecentFilesService(Path.Combine(workspace, "recent.json")),
                new AutoSaveDraftService(Path.Combine(workspace, "Drafts")),
                new ThemeService(),
                new WorkspaceRootsService(files),
                new TypographyService(Path.Combine(AppContext.BaseDirectory, "Styles", "typography-themes.json")),
                new AttachmentService());

            var platform = new HeadlessPlatform { DefaultScale = 1 };
            var window = (HeadlessWindow)platform.CreateWindow(new WindowOptions { Size = new Size(1440, 900) });
            using var renderer = new SoftwareRenderBackend();
            var fonts = new FontCollection { SystemFonts = SystemFonts.Default };
            UIRoot? appRoot = null;
            var lifetime = new SingleViewApplicationLifetime(window, platform, renderer, new DefaultTextEngine(fonts))
            {
                HostConfiguring = host =>
                {
                    appRoot = host.Root;
                    host.Root.Clock = _clock;
                    host.UseFluentTheme();
                }
            };
            using var session = lifetime.Attach(new Preview(vm), []);
            Assert.NotNull(appRoot);
            Pump(platform, appRoot!, 12);

            Click(window, appRoot!.RootElement.ByClass("rail-bottom"));
            Pump(platform, appRoot!, 8);
            var tabs = appRoot.RootElement.CollectByClass("pref-tab");
            Assert.True(tabs.Count >= 7, "设置页应有七个分区标签");
            Click(window, tabs[6]);
            Pump(platform, appRoot!, 8);

            var enableButton = FindButtonByLabel(appRoot, "启用");
            Assert.NotNull(enableButton);
            Click(window, enableButton!);
            Pump(platform, appRoot!, 8);
            Assert.True(vm.McpRunning, "启用后 MCP 服务应处于运行状态");

            using var http = new HttpClient();
            http.DefaultRequestHeaders.ConnectionClose = true;
            var initResponse = PostAsync(http, "{\"jsonrpc\":\"2.0\",\"id\":1,\"method\":\"initialize\",\"params\":{}}").GetAwaiter().GetResult();
            Assert.Contains("protocolVersion", initResponse);

            var firstCall = PostAsync(http, UndoCall(2));
            PumpUntilDialog(platform, appRoot, "第一次调用应弹出确认框 status=" + vm.StatusText
                + " http=" + (firstCall.IsCompleted ? SafeResult(firstCall) : "pending"));
            Click(window, appRoot.RootElement.ByClass("mcp-confirm-deny"));
            var firstResult = firstCall.WaitAsync(TimeSpan.FromSeconds(10)).GetAwaiter().GetResult();
            Assert.Contains("\"isError\":true", firstResult);
            Assert.Contains("rejected", firstResult);
            Assert.Contains(vm.T(VexL.McpOperationRejected), vm.StatusText);

            var secondCall = PostAsync(http, UndoCall(3));
            PumpUntilDialog(platform, appRoot, "未记住选择时第二次调用应再次弹框");
            Click(window, appRoot.RootElement.ByClass("mcp-confirm-remember"));
            Pump(platform, appRoot!, 4);
            Click(window, appRoot.RootElement.ByClass("mcp-confirm-deny"));
            var secondResult = secondCall.WaitAsync(TimeSpan.FromSeconds(10)).GetAwaiter().GetResult();
            Assert.Contains("rejected", secondResult);

            var thirdCall = PostAsync(http, UndoCall(4));
            PumpWithoutDialog(platform, appRoot);
            var thirdResult = thirdCall.WaitAsync(TimeSpan.FromSeconds(10)).GetAwaiter().GetResult();
            Assert.Contains("\"isError\":true", thirdResult);
            Assert.Contains("rejected", thirdResult);

            var disableButton = FindButtonByLabel(appRoot, "停用");
            Assert.NotNull(disableButton);
            Click(window, disableButton!);
            Pump(platform, appRoot!, 8);
            Assert.False(vm.McpRunning);
        }
        finally
        {
            directory.Delete(recursive: true);
        }
    }

    private void Pump(HeadlessPlatform platform, UIRoot root, int frames)
    {
        for (var i = 0; i < frames; i++)
        {
            _clock.Advance(platform.FrameInterval);
            platform.RunFrame();
            root.RunFrame();
        }
    }

    private void PumpUntilDialog(HeadlessPlatform platform, UIRoot appRoot, string message)
    {
        for (var i = 0; i < 400; i++)
        {
            Pump(platform, appRoot, 1);
            if (HasDialog(appRoot))
            {
                return;
            }
            Thread.Sleep(10);
        }
        Assert.True(HasDialog(appRoot), message);
    }

    private void PumpWithoutDialog(HeadlessPlatform platform, UIRoot appRoot)
    {
        for (var i = 0; i < 60; i++)
        {
            Pump(platform, appRoot, 1);
            if (HasDialog(appRoot))
            {
                break;
            }
            Thread.Sleep(10);
        }
        Assert.False(HasDialog(appRoot), "记住拒绝后不应再弹框");
    }

    private static string SafeResult(Task<string> call)
    {
        try
        {
            return call.GetAwaiter().GetResult();
        }
        catch (Exception error)
        {
            return "error:" + error.Message;
        }
    }

    private static bool HasDialog(UIRoot root)
    {
        return root.RootElement.CollectByClass("mcp-confirm-deny").Count > 0;
    }

    private static void Click(HeadlessWindow window, Element element)
    {
        var bounds = element.GetBoundingClientRect();
        var point = new Point(bounds.X + bounds.Width / 2, bounds.Y + bounds.Height / 2);
        window.SendPointer(new RawPointerEvent(RawPointerEventType.Down, PointerType.Mouse, 1, point, PointerButtons.Left, PointerButtons.Left, KeyModifiers.None, TimeSpan.Zero));
        window.SendPointer(new RawPointerEvent(RawPointerEventType.Up, PointerType.Mouse, 1, point, PointerButtons.Left, PointerButtons.None, KeyModifiers.None, TimeSpan.Zero));
    }

    private static Element? FindButtonByLabel(UIRoot root, string label)
    {
        var stack = new Stack<Element>();
        stack.Push(root.RootElement);
        while (stack.Count > 0)
        {
            var current = stack.Pop();
            if (current is ButtonElement && LabelOf(current) == label)
            {
                return current;
            }
            for (var i = current.Children.Count - 1; i >= 0; i--)
            {
                stack.Push(current.Children[i]);
            }
        }
        return null;
    }

    private static string LabelOf(Element element)
    {
        if (element is TextNodeElement text)
        {
            return text.Text;
        }
        foreach (var child in element.Children)
        {
            var value = LabelOf(child);
            if (value.Length > 0)
            {
                return value;
            }
        }
        return string.Empty;
    }

    private static string UndoCall(int id)
    {
        return "{\"jsonrpc\":\"2.0\",\"id\":" + id.ToString() + ",\"method\":\"tools/call\",\"params\":{\"name\":\"vex_undo\",\"arguments\":{}}}";
    }

    private static async Task<string> PostAsync(HttpClient http, string body)
    {
        using var request = new HttpRequestMessage(HttpMethod.Post, "http://127.0.0.1:" + Port.ToString() + "/mcp/");
        request.Headers.Add("Authorization", "Bearer " + Token);
        request.Content = new StringContent(body, Encoding.UTF8, "application/json");
        var response = await http.SendAsync(request);
        return await response.Content.ReadAsStringAsync();
    }
}
