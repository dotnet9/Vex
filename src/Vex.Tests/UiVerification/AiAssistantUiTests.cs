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
            View = new AiWindowView { Vm = vm, ThemeAttr = vm.ThemeService.Theme, PaletteAttr = vm.ThemeService.Palette };
            vm.ThemeService.ThemeChanged += OnThemeChanged;
        }

        private void OnThemeChanged()
        {
            var theme = _vm.ThemeService;
            View.ApplyTheme(theme.Theme, theme.Palette, theme.CurrentCustom?.Colors(theme.IsDark).Styles() ?? string.Empty);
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

        public Task<IReadOnlyList<string>> ListModelsAsync(AiEndpointConfig config, CancellationToken cancellationToken = default)
        {
            return Task.FromResult<IReadOnlyList<string>>([]);
        }
    }

    private sealed class GatedStubClient : IAiChatClient
    {
        public async IAsyncEnumerable<string> StreamChatAsync(AiEndpointConfig config, IReadOnlyList<AiChatMessage> messages, [System.Runtime.CompilerServices.EnumeratorCancellation] CancellationToken cancellationToken = default)
        {
            await Task.Yield();
            yield return "部分输出";
            await Task.Delay(Timeout.InfiniteTimeSpan, cancellationToken).ConfigureAwait(true);
            yield break;
        }

        public Task<string> ChatAsync(AiEndpointConfig config, IReadOnlyList<AiChatMessage> messages, CancellationToken cancellationToken = default)
        {
            return Task.FromResult("ok");
        }

        public Task<AiEndpointProbeResult> ProbeAsync(AiEndpointConfig config, CancellationToken cancellationToken = default)
        {
            return Task.FromResult(new AiEndpointProbeResult(true, config.Model));
        }

        public Task<IReadOnlyList<string>> ListModelsAsync(AiEndpointConfig config, CancellationToken cancellationToken = default)
        {
            return Task.FromResult<IReadOnlyList<string>>([]);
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
            System.Threading.Thread.Sleep(1);
        }
        Assert.True(condition(), message);
    }

    private static void Wheel(HeadlessWindow window, Element element, float deltaY, int times)
    {
        var bounds = element.GetBoundingClientRect();
        var point = new Point(bounds.X + bounds.Width / 2, Math.Min(bounds.Y + bounds.Height / 2, bounds.Y + 40));
        for (var i = 0; i < times; i++)
        {
            window.SendPointer(RawPointerEvent.CreateWheel(point, 0, deltaY, AwAUI.Platform.WheelDeltaMode.Pixel, precise: true, AwAUI.Platform.ScrollPhase.None, AwAUI.Platform.ScrollPhase.None, PointerButtons.None, KeyModifiers.None, TimeSpan.Zero));
        }
    }

    private (HeadlessWindow Window, UIRoot Root) OpenSettingsWindowUi(HeadlessPlatform platform, HeadlessWindow workWindow, UIRoot workRoot, ManualUIClock clock)
    {
        Click(workWindow, workRoot.RootElement.ByClass("rail-bottom"));
        for (var i = 0; i < 10; i++)
        {
            clock.Advance(platform.FrameInterval);
            platform.RunFrame();
            workRoot.RunFrame();
        }
        return (workWindow, workRoot);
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
            vm.Ai.SendAsync("总结全文").Wait();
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

            var (settingsWindow, settingsRoot) = OpenSettingsWindowUi(platform, window, appRoot!, _clock);
            var tabs = settingsRoot.RootElement.CollectByClass("pref-tab");
            Assert.True(tabs.Count >= 8, "设置页应有八个分区标签");
            Click(settingsWindow, tabs[7]);
            Pump(platform, settingsRoot, 8);

            Assert.Empty(vm.Ai.Providers);
            Click(settingsWindow, settingsRoot.RootElement.ByClass("ai-add-provider"));
            Pump(platform, settingsRoot, 8);
            Assert.Single(vm.Ai.Providers);
            var rows = settingsRoot.RootElement.CollectByClass("ai-provider-row");
            Assert.Single(rows);
            Assert.Contains("供应商 1", rows[0].TextContent);

            var providerId = vm.Ai.Providers[0].Id;
            vm.Ai.UpdateProvider(providerId, "供应商 A", "https://a.example/v1", "sk-a");
            vm.Ai.AddModel(providerId, "m-large", "demo-large");
            Pump(platform, settingsRoot, 8);
            Assert.Single(settingsRoot.RootElement.CollectByClass("ai-model-row"));
            Assert.Contains("供应商 A", settingsRoot.RootElement.CollectByClass("ai-provider-row")[0].TextContent);

            var stored = Vex.Core.Services.AppSettingsStore.Shared.Current;
            Assert.Contains("https://a.example/v1", AiProviderCatalog.Deserialize(stored.AiProviders)[0].BaseUrl);

            vm.Ai.RenameModel(providerId, "m-large", "demo-large-renamed");
            Pump(platform, settingsRoot, 8);
            Assert.Contains("demo-large-renamed", vm.Ai.Providers[0].Models[0].Name);
            Assert.Contains("demo-large-renamed", settingsRoot.RootElement.CollectByClass("ai-model-row")[0].TextContent);

            var switches = settingsRoot.RootElement.CollectByClass("ai-model-row")[0].CollectByClass("pref-switch");
            Assert.Single(switches);
            Click(settingsWindow, switches[0]);
            Pump(platform, settingsRoot, 8);
            Assert.False(vm.Ai.Providers[0].Models[0].Enabled);
            Click(settingsWindow, switches[0]);
            Pump(platform, settingsRoot, 8);
            Assert.True(vm.Ai.Providers[0].Models[0].Enabled);

            vm.Ai.Activate(providerId, "m-large");
            Pump(platform, settingsRoot, 8);
            Assert.Equal("m-large", vm.Ai.ActiveModelId);
            Assert.Single(settingsRoot.RootElement.CollectByClass("ai-provider-del"));
            Assert.Single(settingsRoot.RootElement.CollectByClass("ai-model-del"));
            Assert.Single(appRoot!.RootElement.CollectByClass("rail-item"), el => el.GetAttribute("aria-label")?.Contains("AI") == true);

            var delButton = settingsRoot.RootElement.CollectByClass("ai-model-row")[0].CollectByClass("ai-model-del").First();
            Click(settingsWindow, delButton);
            Pump(platform, settingsRoot, 8);
            Assert.Empty(vm.Ai.Providers[0].Models);

            Click(settingsWindow, settingsRoot.RootElement.CollectByClass("ai-provider-row").First().CollectByClass("ai-provider-del").First());
            Pump(platform, settingsRoot, 8);
            Assert.Empty(vm.Ai.Providers);
            Assert.Empty(settingsRoot.RootElement.CollectByClass("ai-provider-row"));
        }
        finally
        {
            directory.Delete(recursive: true);
        }
    }

    [Fact]
    public void AiSettings_PresetChips_AddPreFilledProvider()
    {
        var directory = Directory.CreateTempSubdirectory("vex-ai-preset-");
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

            var (settingsWindow, settingsRoot) = OpenSettingsWindowUi(platform, window, appRoot!, _clock);
            Click(settingsWindow, settingsRoot.RootElement.CollectByClass("pref-tab")[7]);
            Pump(platform, settingsRoot, 8);

            var chips = settingsRoot.RootElement.CollectByClass("ai-preset-chip");
            Assert.True(chips.Count >= 5, "预设芯片应来自配置文件目录");
            Assert.Equal(vm.Ai.Presets.Count, chips.Count);

            var preset = vm.Ai.Presets[0];
            Click(settingsWindow, chips[0]);
            Pump(platform, settingsRoot, 8);
            Assert.Single(vm.Ai.Providers);
            Assert.Equal(preset.Name, vm.Ai.Providers[0].Name);
            Assert.Equal(preset.BaseUrl, vm.Ai.Providers[0].BaseUrl);
            Assert.Equal(preset.Models.Count, vm.Ai.Providers[0].Models.Count);
            Assert.All(vm.Ai.Providers[0].Models, m => Assert.True(m.Enabled));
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

            var (settingsWindow, settingsRoot) = OpenSettingsWindowUi(platform, window, appRoot!, _clock);
            Click(settingsWindow, settingsRoot.RootElement.CollectByClass("pref-tab")[7]);
            Pump(platform, settingsRoot, 8);

            Click(settingsWindow, settingsRoot.RootElement.ByClass("ai-add-provider"));
            Pump(platform, settingsRoot, 8);
            var providerId = vm.Ai.Providers[0].Id;
            vm.Ai.UpdateProvider(providerId, "供应商 A", "https://a.example/v1", "sk-a");
            vm.Ai.AddModel(providerId, "m-large", "demo-large");
            Pump(platform, settingsRoot, 8);

            Wheel(settingsWindow, settingsRoot.RootElement.ByClass("settings-body"), -400, 3);
            Pump(platform, settingsRoot, 8);
            Click(settingsWindow, settingsRoot.RootElement.ByClass("ai-test-btn"));
            PumpUntil(platform, settingsRoot, () => stub.ProbeCalls >= 1 && vm.Ai.ActiveModelId == "m-large", "测试连接成功后应自动激活启用模型");
            Assert.True(stub.ProbeCalls >= 1);
            Assert.Equal("m-large", vm.Ai.ActiveModelId);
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
            Click(window, appRoot.RootElement.ByClass("ai-send-round"));
            PumpUntil(platform, appRoot!, () => vm.Ai.Messages.Count >= 2 && vm.Ai.Messages[^1].Done, "流式回复应在有限帧内完成");
            Pump(platform, appRoot!, 4);
            Assert.Equal("修改完成", vm.Ai.Messages[^1].Text);
            Assert.Contains("view-read", vm.Ai.Messages[^1].Ops);

            var bubbles = appRoot.RootElement.CollectByClass("assistant-bubble");
            Assert.NotEmpty(bubbles);

            var ops = appRoot.RootElement.CollectByClass("ai-op");
            Assert.True(ops.Count >= 1, "回复应携带软件操作 chips");
            vm.RegisterCommand("view.layout-read", "layout-read", () => vm.SetLayout("read"));
            var readChip = ops.First(el => el.TextContent.Contains("转到阅读视图", StringComparison.Ordinal));
            Click(window, readChip);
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
            Click(window, appRoot.RootElement.ByClass("ai-send-round"));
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

    [Fact]
    public void AiWindow_ModelMenu_RendersRichItemsAndPicks()
    {
        var directory = Directory.CreateTempSubdirectory("vex-ai-menu-");
        try
        {
            var vm = CreateVm(directory.FullName);
            SeedActiveProvider(vm, "prov", "供应商 A");
            var providerId = vm.Ai.Providers[0].Id;
            vm.Ai.AddModel(providerId, "m-small", "demo-small");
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
            using var session = lifetime.Attach(new AiPreview(vm), []);
            Assert.NotNull(appRoot);
            Pump(platform, appRoot!, 12);

            Click(window, appRoot!.RootElement.ByClass("ai-model-chip"));
            Pump(platform, appRoot!, 6);
            var menu = appRoot.RootElement.ByClass("ai-model-menu");
            var items = menu.CollectByClass("ai-model-item");
            Assert.True(items.Count >= 2, "菜单应列出全部启用模型");
            Assert.All(items, item =>
            {
                Assert.Contains("供应商 A", item.TextContent);
                Assert.NotNull(item.CollectByClass("ai-model-item-ico").FirstOrDefault());
            });
            var activeItem = items.First(item => item.CollectByClass("ai-model-check").Count > 0);
            Assert.Contains("demo-large", activeItem.TextContent);
            Assert.Contains("demo-large", appRoot.RootElement.ByClass("ai-model-label").TextContent);

            var other = items.First(item => item.TextContent.Contains("demo-small", StringComparison.Ordinal));
            Click(window, other);
            Pump(platform, appRoot!, 6);
            Assert.Equal("m-small", vm.Ai.ActiveModelId);
            Assert.Contains("demo-small", appRoot.RootElement.ByClass("ai-model-label").TextContent);
            Assert.Empty(appRoot.RootElement.CollectByClass("ai-model-menu"));
        }
        finally
        {
            directory.Delete(recursive: true);
        }
    }

    [Fact]
    public void AiWindow_ModelMenu_OpensWithEnabledModelWithoutActive_AndRequestsSettingsWithoutAny()
    {
        var directory = Directory.CreateTempSubdirectory("vex-ai-menu-gate-");
        try
        {
            var vm = CreateVm(directory.FullName);
            vm.Ai.AddProvider("供应商 A");
            var providerId = vm.Ai.Providers[0].Id;
            vm.Ai.UpdateProvider(providerId, "供应商 A", "https://a.example/v1", "sk-a");
            vm.Ai.AddModel(providerId, "m-large", "demo-large");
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
            var preview = new AiPreview(vm);
            var settingsCalls = 0;
            preview.View.OpenSettingsRequested += () => settingsCalls++;
            using var session = lifetime.Attach(preview, []);
            Assert.NotNull(appRoot);
            Pump(platform, appRoot!, 12);

            Click(window, appRoot!.RootElement.ByClass("ai-model-chip"));
            Pump(platform, appRoot!, 6);
            Assert.NotNull(appRoot.RootElement.ByClass("ai-model-menu"));
            Click(window, appRoot.RootElement.ByClass("ai-model-chip"));
            Pump(platform, appRoot!, 6);
            Assert.Empty(appRoot.RootElement.CollectByClass("ai-model-menu"));

            vm.Ai.RemoveProvider(providerId);
            Pump(platform, appRoot!, 4);
            Click(window, appRoot.RootElement.ByClass("ai-model-chip"));
            Pump(platform, appRoot!, 6);
            Assert.Empty(appRoot.RootElement.CollectByClass("ai-model-menu"));
            Assert.Equal(1, settingsCalls);
        }
        finally
        {
            directory.Delete(recursive: true);
        }
    }

    [Fact]
    public void AiWindow_ModeMenu_FourTiers_PersistAndPlanChipToggles()
    {
        var directory = Directory.CreateTempSubdirectory("vex-ai-mode-");
        try
        {
            var vm = CreateVm(directory.FullName);
            SeedActiveProvider(vm, "prov", "供应商 A");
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
            using var session = lifetime.Attach(new AiPreview(vm), []);
            Assert.NotNull(appRoot);
            Pump(platform, appRoot!, 12);

            Assert.Equal(AiPermissionMode.Auto, vm.Ai.PermissionMode);
            Click(window, appRoot!.RootElement.CollectByClass("ai-tool-chip")[1]);
            Pump(platform, appRoot!, 6);
            Assert.Equal(AiPermissionMode.Plan, vm.Ai.PermissionMode);
            var planChip = appRoot.RootElement.CollectByClass("ai-tool-chip")[1];
            Assert.Contains("on", planChip.GetAttribute("class") ?? string.Empty, StringComparison.Ordinal);
            var stored = Vex.Core.Services.AppSettingsStore.Shared.Current;
            Assert.Equal("plan", stored.AiPermissionMode);

            Click(window, appRoot.RootElement.CollectByClass("ai-tool-chip")[0]);
            Pump(platform, appRoot!, 6);
            var items = appRoot.RootElement.CollectByClass("ai-mode-item");
            Assert.Equal(4, items.Count);
            Assert.All(items, item => Assert.NotNull(item.CollectByClass("ai-mode-desc").FirstOrDefault()));
            var onItem = items.First(item => item.CollectByClass("ai-model-check").Count > 0);
            Assert.Contains("计划模式", onItem.TextContent);

            Click(window, items.First(item => item.TextContent.Contains("完全访问", StringComparison.Ordinal)));
            Pump(platform, appRoot!, 6);
            Assert.Equal(AiPermissionMode.FullAccess, vm.Ai.PermissionMode);
            Assert.Empty(appRoot.RootElement.CollectByClass("ai-mode-menu"));
            Assert.Equal("full", Vex.Core.Services.AppSettingsStore.Shared.Current.AiPermissionMode);
        }
        finally
        {
            directory.Delete(recursive: true);
        }
    }

    [Fact]
    public void AiWindow_Enter_SubmitsAndShiftEnterKeepsLine()
    {
        var directory = Directory.CreateTempSubdirectory("vex-ai-enter-");
        try
        {
            var vm = CreateVm(directory.FullName);
            SeedActiveProvider(vm, "prov", "供应商 A");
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
            var preview = new AiPreview(vm);
            using var session = lifetime.Attach(preview, []);
            Assert.NotNull(appRoot);
            Pump(platform, appRoot!, 12);

            preview.View.SetInput("你好");
            Pump(platform, appRoot!, 4);
            Click(window, appRoot!.RootElement.ByClass("ai-input"));
            Pump(platform, appRoot!, 4);
            window.TypeKey(PhysicalKey.Enter);
            Pump(platform, appRoot!, 6);
            Assert.True(vm.Ai.Messages.Count >= 2, "回车应提交消息");
            Assert.Equal("你好", vm.Ai.Messages[^2].Text);

            preview.View.SetInput("第二行");
            Pump(platform, appRoot!, 4);
            window.TypeKey(PhysicalKey.Enter, KeyModifiers.Shift);
            Pump(platform, appRoot!, 6);
            Assert.True(vm.Ai.Messages.Count == 3,
                $"count={vm.Ai.Messages.Count} last=[{vm.Ai.Messages[^1].Role}|{vm.Ai.Messages[^1].Text}] prev=[{vm.Ai.Messages[^2].Role}|{vm.Ai.Messages[^2].Text}]");
            Assert.Equal("你好", vm.Ai.Messages[^2].Text);
        }
        finally
        {
            directory.Delete(recursive: true);
        }
    }

    [Fact]
    public void AiWindow_SendRound_DimsWhenEmptyAndSendsWithText()
    {
        var directory = Directory.CreateTempSubdirectory("vex-ai-send-");
        try
        {
            var vm = CreateVm(directory.FullName);
            SeedActiveProvider(vm, "prov", "供应商 A");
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
            var preview = new AiPreview(vm);
            using var session = lifetime.Attach(preview, []);
            Assert.NotNull(appRoot);
            Pump(platform, appRoot!, 12);

            var send = appRoot!.RootElement.ByClass("ai-send-round");
            Assert.Contains("dim", send.GetAttribute("class") ?? string.Empty, StringComparison.Ordinal);
            var before = vm.Ai.Messages.Count;
            Click(window, send);
            Pump(platform, appRoot!, 4);
            Assert.Equal(before, vm.Ai.Messages.Count);

            preview.View.SetInput("你好");
            Pump(platform, appRoot!, 4);
            Assert.DoesNotContain("dim", appRoot.RootElement.ByClass("ai-send-round").GetAttribute("class") ?? string.Empty, StringComparison.Ordinal);
            Click(window, appRoot.RootElement.ByClass("ai-send-round"));
            PumpUntil(platform, appRoot!, () => vm.Ai.Messages.Count >= 2 && vm.Ai.Messages[^1].Done, "圆钮应能发送");
            Assert.Equal("user", vm.Ai.Messages[^2].Role);
        }
        finally
        {
            directory.Delete(recursive: true);
        }
    }

    [Fact]
    public void AiWindow_StopRound_StopsStreamingAndKeepsPartial()
    {
        var directory = Directory.CreateTempSubdirectory("vex-ai-stop-");
        try
        {
            var vm = CreateVm(directory.FullName);
            SeedActiveProvider(vm, "prov", "供应商 A");
            vm.Ai.UseClient(new GatedStubClient());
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
            var preview = new AiPreview(vm);
            using var session = lifetime.Attach(preview, []);
            Assert.NotNull(appRoot);
            Pump(platform, appRoot!, 12);

            preview.View.SetInput("讲个长故事");
            Pump(platform, appRoot!, 4);
            Click(window, appRoot.RootElement.ByClass("ai-send-round"));
            PumpUntil(platform, appRoot!, () =>
            {
                var streaming = vm.Ai.IsStreaming && vm.Ai.Messages.Count >= 2 && !vm.Ai.Messages[^1].Done;
                if (!streaming) return false;
                var stop = appRoot.RootElement.CollectByClass("ai-send-round").FirstOrDefault(el => (el.GetAttribute("class") ?? string.Empty).Contains("stop", StringComparison.Ordinal));
                return stop is not null;
            }, "流式中应出现停止圆钮");
            Assert.Contains("部分输出", vm.Ai.Messages[^1].Text);

            var stopButton = appRoot.RootElement.CollectByClass("ai-send-round").First(el => (el.GetAttribute("class") ?? string.Empty).Contains("stop", StringComparison.Ordinal));
            Click(window, stopButton);
            PumpUntil(platform, appRoot!, () => vm.Ai.Messages[^1].Done, "停止后流式应结束");
            Assert.True(vm.Ai.Messages[^1].Stopped);
            Assert.Contains("部分输出", vm.Ai.Messages[^1].Text);
            Assert.NotNull(appRoot.RootElement.ByClass("ai-send-round"));
        }
        finally
        {
            directory.Delete(recursive: true);
        }
    }
}
