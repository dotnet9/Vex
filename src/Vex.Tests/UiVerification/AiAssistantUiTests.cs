using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using AwAUI;
using AwAUI.Headless;
using AwAUI.Platform;
using AwAUI.Imaging;
using AwAUI.Render;
using AwAUI.Text;
using AwAUI.Themes.Fluent;
using AwAUI.UI;
using Vex.Core.Ai;
using Vex.Modules.Appearance.Services;
using Vex.Modules.Workspace.Services;
using Vex.Modules.Workspace.ViewModels;
using Vex.Modules.Workspace.Views.Workbench;
using Vex.Services;
using Xunit;

namespace Vex.Tests.UiVerification;

[Collection("VexSequential")]
public sealed class AiAssistantUiTests : IDisposable
{
    private readonly ManualUIClock _clock = new();

    public AiAssistantUiTests()
    {
        SettingsIsolation.Begin();
        if (File.Exists(SettingsIsolation.StorePath)) File.Delete(SettingsIsolation.StorePath);
    }

    public void Dispose()
    {
        if (File.Exists(SettingsIsolation.StorePath)) File.Delete(SettingsIsolation.StorePath);
        SettingsIsolation.Begin();
    }

    private static WorkbenchViewModel CreateVm(string workspace)
    {
        var store = new DocumentStore();
        var files = new FileTreeService(store);
        return new WorkbenchViewModel(store, files, new I18nService(),
            new RecentFilesService(Path.Combine(workspace, "recent.json")),
            new AutoSaveDraftService(Path.Combine(workspace, "Drafts")),
            new ThemeService(),
            new WorkspaceRootsService(files),
            new TypographyService(Path.Combine(AppContext.BaseDirectory, "Styles", "typography-themes.json")),
            new AttachmentService());
    }

    private sealed class WorkbenchPreview(WorkbenchViewModel vm) : Application
    {
        public override void OnFrameworkInitializationCompleted()
        {
            ((SingleViewApplicationLifetime)Lifetime!).MainView = new WorkbenchView { Vm = vm };
        }
    }

    private sealed class AiPreview : Application
    {
        private readonly WorkbenchViewModel _vm;
        public AiWindowView View { get; }

        public AiPreview(WorkbenchViewModel vm)
        {
            _vm = vm;
            View = new AiWindowView { Vm = vm, ThemeAttr = "light", PaletteAttr = "teal" };
        }

        public override void OnFrameworkInitializationCompleted()
        {
            ((SingleViewApplicationLifetime)Lifetime!).MainView = View;
        }
    }

    private sealed class StubAiClient : IAiChatClient
    {
        public int ProbeCalls { get; private set; }

        public async Task<AiEndpointProbeResult> ProbeAsync(AiEndpointConfig config, CancellationToken cancellationToken = default)
        {
            ProbeCalls++;
            await Task.Yield();
            return new AiEndpointProbeResult(true, config.Model);
        }

        public async IAsyncEnumerable<string> StreamChatAsync(AiEndpointConfig config, IReadOnlyList<AiChatMessage> messages, [System.Runtime.CompilerServices.EnumeratorCancellation] CancellationToken cancellationToken = default)
        {
            await Task.Yield();
            yield return "修改";
            await Task.Yield();
            yield return "完成";
        }

        public async Task<string> ChatAsync(AiEndpointConfig config, IReadOnlyList<AiChatMessage> messages, CancellationToken cancellationToken = default)
        {
            await Task.Yield();
            return "ok";
        }
    }

    private static void SeedActiveProvider(WorkbenchViewModel vm, string id, string name)
    {
        vm.Ai.AddProvider(name);
        var providerId = vm.Ai.Providers[^1].Id;
        vm.Ai.UpdateProvider(providerId, name, "https://" + id + ".example/v1", "sk-" + id);
        vm.Ai.AddModel(providerId, "m-large", "demo-large");
        vm.Ai.Activate(providerId, "m-large");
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

    private static void Click(HeadlessWindow window, Element element)
    {
        var bounds = element.GetBoundingClientRect();
        var point = new Point(bounds.X + bounds.Width / 2, bounds.Y + bounds.Height / 2);
        window.SendPointer(new RawPointerEvent(RawPointerEventType.Down, PointerType.Mouse, 1, point, PointerButtons.Left, PointerButtons.None, KeyModifiers.None, TimeSpan.Zero));
        window.SendPointer(new RawPointerEvent(RawPointerEventType.Up, PointerType.Mouse, 1, point, PointerButtons.Left, PointerButtons.None, KeyModifiers.None, TimeSpan.Zero));
    }

    private void PumpUntil(HeadlessPlatform platform, UIRoot root, Func<bool> condition, string message)
    {
        for (var i = 0; i < 400; i++)
        {
            if (condition()) return;
            Pump(platform, root, 1);
        }
        Assert.True(condition(), message);
    }

    [Fact]
    public void CapturesAiSurfacesWhenRequested()
    {
        var outDir = Environment.GetEnvironmentVariable("VEX_AI_CAPTURE");
        if (string.IsNullOrWhiteSpace(outDir))
        {
            Assert.Skip("Set VEX_AI_CAPTURE to capture AI surface screenshots.");
            return;
        }
        Directory.CreateDirectory(outDir);
        var directory = Directory.CreateTempSubdirectory("vex-ai-shot-");
        try
        {
            var vm = CreateVm(directory.FullName);
            SeedActiveProvider(vm, "prov", "供应商 A");
            vm.Ai.AddModel(vm.Ai.Providers[0].Id, "m-small", "demo-small");
            vm.Store.CommitContent("# 演示标题\n\n正文段落，用于浮窗消息渲染对照。\n");

            var platform = new HeadlessPlatform { DefaultScale = 1 };
            var window = (HeadlessWindow)platform.CreateWindow(new WindowOptions { Size = new Size(360, 560) });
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
            using var session = lifetime.Attach(new AiPreview(vm), []);
            Pump(platform, appRoot!, 12);

            void Snap(string name)
            {
                for (var i = 0; i < 10; i++)
                {
                    _clock.Advance(platform.FrameInterval);
                    platform.RunFrame();
                    appRoot!.RunFrame();
                }
                Assert.NotNull(window.Framebuffer);
                PngCodec.Save(window.Framebuffer, Path.Combine(outDir, name + ".png"));
            }

            Snap("ai-window-light");
            vm.Ai.RunQuickActionAsync("summarize", AiContextMode.Document).Wait();
            Snap("ai-window-stream-done");
            VmThemeSet(vm, "dark");
            Snap("ai-window-dark");
            VmThemeSet(vm, "light");
        }
        finally
        {
            directory.Delete(recursive: true);
        }
    }

    [Fact]
    public void CapturesAiSettingsWhenRequested()
    {
        var outDir = Environment.GetEnvironmentVariable("VEX_AI_CAPTURE");
        if (string.IsNullOrWhiteSpace(outDir))
        {
            Assert.Skip("Set VEX_AI_CAPTURE to capture AI settings screenshots.");
            return;
        }
        Directory.CreateDirectory(outDir);
        var directory = Directory.CreateTempSubdirectory("vex-ai-shot-");
        try
        {
            var workVm = CreateVm(directory.FullName);
            var fonts = new FontCollection { SystemFonts = SystemFonts.Default };
            SeedActiveProvider(workVm, "prov", "供应商 A");
            var workPlatform = new HeadlessPlatform { DefaultScale = 1 };
            var workWindow = (HeadlessWindow)workPlatform.CreateWindow(new WindowOptions { Size = new Size(1440, 900) });
            using var workRenderer = new SoftwareRenderBackend();
            UIRoot? workRoot = null;
            var workLifetime = new SingleViewApplicationLifetime(workWindow, workPlatform, workRenderer, new DefaultTextEngine(fonts))
            {
                HostConfiguring = host =>
                {
                    workRoot = host.Root;
                    workRoot.Clock = _clock;
                    host.UseFluentTheme();
                }
            };
            using var workSession = workLifetime.Attach(new WorkbenchPreview(workVm), []);
            for (var i = 0; i < 12; i++)
            {
                _clock.Advance(workPlatform.FrameInterval);
                workPlatform.RunFrame();
                workRoot!.RunFrame();
            }
            Click(workWindow, workRoot!.RootElement.ByClass("rail-bottom"));
            for (var i = 0; i < 8; i++)
            {
                _clock.Advance(workPlatform.FrameInterval);
                workPlatform.RunFrame();
                workRoot!.RunFrame();
            }
            var tabs = workRoot.RootElement.CollectByClass("pref-tab");
            Click(workWindow, tabs[7]);
            for (var i = 0; i < 10; i++)
            {
                _clock.Advance(workPlatform.FrameInterval);
                workPlatform.RunFrame();
                workRoot!.RunFrame();
            }
            Assert.NotNull(workWindow.Framebuffer);
            PngCodec.Save(workWindow.Framebuffer, Path.Combine(outDir, "ai-settings-light.png"));
        }
        finally
        {
            directory.Delete(recursive: true);
        }
    }

    private static void VmThemeSet(WorkbenchViewModel vm, string mode) => vm.ThemeService.Set(mode);

    [Fact]
    public void AiSettings_ProviderAndModelCrud_RendersAndPersists()
    {
        var directory = Directory.CreateTempSubdirectory("vex-ai-crud-");
        try
        {
            var vm = CreateVm(directory.FullName);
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
            using var session = lifetime.Attach(new WorkbenchPreview(vm), []);
            Assert.NotNull(appRoot);
            Pump(platform, appRoot!, 12);

            Click(window, appRoot!.RootElement.ByClass("rail-bottom"));
            Pump(platform, appRoot!, 8);
            var tabs = appRoot.RootElement.CollectByClass("pref-tab");
            Assert.True(tabs.Count >= 8, "设置页应有八个分区标签");
            Click(window, tabs[7]);
            Pump(platform, appRoot!, 8);

            Assert.Empty(vm.Ai.Providers);
            Click(window, appRoot.RootElement.ByClass("ai-add-provider"));
            Pump(platform, appRoot!, 8);
            Assert.Single(vm.Ai.Providers);
            var rows = appRoot.RootElement.CollectByClass("ai-provider-row");
            Assert.Single(rows);
            Assert.Contains("供应商 1", rows[0].TextContent);

            var providerId = vm.Ai.Providers[0].Id;
            vm.Ai.UpdateProvider(providerId, "供应商 A", "https://a.example/v1", "sk-a");
            vm.Ai.AddModel(providerId, "m-large", "demo-large");
            Pump(platform, appRoot!, 8);
            Assert.Single(appRoot.RootElement.CollectByClass("ai-model-row"));
            Assert.Contains("供应商 A", appRoot.RootElement.CollectByClass("ai-provider-row")[0].TextContent);

            var stored = Vex.Core.Services.AppSettingsStore.Shared.Current;
            Assert.Contains("https://a.example/v1", AiProviderCatalog.Deserialize(stored.AiProviders)[0].BaseUrl);

            vm.Ai.RenameModel(providerId, "m-large", "demo-large-renamed");
            Pump(platform, appRoot!, 8);
            Assert.Contains("demo-large-renamed", vm.Ai.Providers[0].Models[0].Name);
            Assert.Contains("demo-large-renamed", appRoot.RootElement.CollectByClass("ai-model-row")[0].TextContent);

            var switches = appRoot.RootElement.CollectByClass("ai-model-row")[0].CollectByClass("pref-switch");
            Assert.Single(switches);
            Click(window, switches[0]);
            Pump(platform, appRoot!, 8);
            Assert.False(vm.Ai.Providers[0].Models[0].Enabled);
            Click(window, switches[0]);
            Pump(platform, appRoot!, 8);
            Assert.True(vm.Ai.Providers[0].Models[0].Enabled);

            vm.Ai.Activate(providerId, "m-large");
            Pump(platform, appRoot!, 8);
            Assert.Equal("m-large", vm.Ai.ActiveModelId);
            Assert.Single(appRoot.RootElement.CollectByClass("ai-provider-del"));
            Assert.Single(appRoot.RootElement.CollectByClass("ai-model-del"));
            Assert.Single(appRoot.RootElement.CollectByClass("rail-item"), el => el.GetAttribute("aria-label")?.Contains("AI") == true);

            var delButton = appRoot.RootElement.CollectByClass("ai-model-row")[0].CollectByClass("ai-model-del").First();
            Click(window, delButton);
            Pump(platform, appRoot!, 8);
            Assert.Empty(vm.Ai.Providers[0].Models);

            Click(window, appRoot.RootElement.CollectByClass("ai-provider-row").First().CollectByClass("ai-provider-del").First());
            Pump(platform, appRoot!, 8);
            Assert.Empty(vm.Ai.Providers);
            Assert.Empty(appRoot.RootElement.CollectByClass("ai-provider-row"));
        }
        finally
        {
            directory.Delete(recursive: true);
        }
    }

    [Fact]
    public void AiSettings_TestConnection_UpdatesProbeStatus()
    {
        var directory = Directory.CreateTempSubdirectory("vex-ai-probe-");
        try
        {
            var vm = CreateVm(directory.FullName);
            var stub = new StubAiClient();
            vm.Ai.UseClient(stub);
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
            using var session = lifetime.Attach(new WorkbenchPreview(vm), []);
            Pump(platform, appRoot!, 12);

            Click(window, appRoot!.RootElement.ByClass("rail-bottom"));
            Pump(platform, appRoot!, 8);
            Click(window, appRoot.RootElement.CollectByClass("pref-tab")[7]);
            Pump(platform, appRoot!, 8);

            Click(window, appRoot.RootElement.ByClass("ai-add-provider"));
            Pump(platform, appRoot!, 8);
            var providerId = vm.Ai.Providers[0].Id;
            vm.Ai.UpdateProvider(providerId, "供应商 A", "https://a.example/v1", "sk-a");
            vm.Ai.AddModel(providerId, "m-large", "demo-large");
            Pump(platform, appRoot!, 8);

            Click(window, appRoot.RootElement.ByClass("ai-test-btn"));
            PumpUntil(platform, appRoot!, () => vm.Ai.Providers.Count > 0 && stub.ProbeCalls >= 1, "测试连接应调用探针");
            Assert.True(stub.ProbeCalls >= 1);
        }
        finally
        {
            directory.Delete(recursive: true);
        }
    }

    [Fact]
    public void AiWindow_StreamsReply_ShowsOpsAndAppliesResult()
    {
        var directory = Directory.CreateTempSubdirectory("vex-ai-window-");
        try
        {
            var vm = CreateVm(directory.FullName);
            SeedActiveProvider(vm, "prov", "供应商 A");
            var stub = new StubAiClient();
            vm.Ai.UseClient(stub);
            vm.Store.CommitContent("# 标题\n\n正文段落。\n");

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
            var aiPreview = new AiPreview(vm);
            using var session = lifetime.Attach(aiPreview, []);
            Assert.NotNull(appRoot);
            Pump(platform, appRoot!, 12);
            Assert.Empty(appRoot!.RootElement.CollectByClass("ai-config-note"));

            aiPreview.View.SetInput("帮我转到阅读视图");
            Pump(platform, appRoot!, 4);
            Click(window, appRoot.RootElement.ByClass("ai-send"));
            PumpUntil(platform, appRoot!, () => vm.Ai.Messages.Count >= 2 && vm.Ai.Messages[^1].Done, "流式回复应在有限帧内完成");
            Pump(platform, appRoot!, 4);
            Assert.Equal("修改完成", vm.Ai.Messages[^1].Text);
            Assert.Contains("view-read", vm.Ai.Messages[^1].Ops);

            var bubbles = appRoot.RootElement.CollectByClass("assistant-bubble");
            Assert.NotEmpty(bubbles);

            var ops = appRoot.RootElement.CollectByClass("ai-op");
            Assert.True(ops.Count >= 1, "回复应携带软件操作 chips");
            vm.RegisterCommand("view.layout-read", "layout-read", () => vm.SetLayout("read"));
            Click(window, ops[0]);
            Pump(platform, appRoot!, 8);
            Assert.Equal("read", vm.Layout);

            var applyActions = appRoot.RootElement.CollectByClass("ai-action");
            Assert.True(applyActions.Count >= 3, "完成回复应有落稿三动作");
            Click(window, applyActions[^1]);
            Pump(platform, appRoot!, 8);
            Assert.Contains("修改完成", vm.Store.Markdown);
        }
        finally
        {
            directory.Delete(recursive: true);
        }
    }

    [Fact]
    public void AiWindow_UnconfiguredFlow_ShowsGuidanceAndBanner()
    {
        var directory = Directory.CreateTempSubdirectory("vex-ai-unconfig-");
        try
        {
            var vm = CreateVm(directory.FullName);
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
            var unconfiguredPreview = new AiPreview(vm);
            using var session = lifetime.Attach(unconfiguredPreview, []);
            Assert.NotNull(appRoot);
            Pump(platform, appRoot!, 12);

            var banner = appRoot!.RootElement.ByClass("ai-config-note");
            Assert.NotNull(banner);
            Assert.Contains("AI", banner!.TextContent);

            unconfiguredPreview.View.SetInput("你好");
            Pump(platform, appRoot!, 4);
            Click(window, appRoot.RootElement.ByClass("ai-send"));
            PumpUntil(platform, appRoot!, () => vm.Ai.Messages.Count >= 2 && vm.Ai.Messages[^1].Done, "未配置回复应即时完成");
            Pump(platform, appRoot!, 4);
            Assert.True(vm.Ai.Messages[^1].NeedsConfigure);
            Assert.Contains("AI", appRoot.RootElement.CollectByClass("assistant-bubble")[^1].TextContent);
            Assert.NotNull(appRoot.RootElement.ByClass("ai-open-settings"));
        }
        finally
        {
            directory.Delete(recursive: true);
        }
    }
}
