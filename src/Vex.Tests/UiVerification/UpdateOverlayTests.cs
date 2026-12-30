using System;
using System.IO;
using System.Linq;
using System.Net;
using System.Net.Http;
using System.Reflection;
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
using Vex.Modules.Help.Services;
using Vex.Modules.Workspace.Services;
using Vex.Modules.Workspace.ViewModels;
using Vex.Modules.Workspace.Views.Workbench;
using Vex.Services;
using Xunit;

namespace Vex.Tests.UiVerification;

[Collection("VexSequential")]
public sealed class UpdateOverlayTests
{
    static UpdateOverlayTests() => TitleBar.WindowsChromeOverride = true;

    private static string CurrentVersion
    {
        get
        {
            var version = typeof(WorkbenchViewModel).Assembly.GetName().Version!;
            return $"{version.Major}.{version.Minor}.{version.Build}.{version.Revision}";
        }
    }

    [Fact]
    public void ChangelogMarkersComeFromLanguageResources()
    {
        var markers = MarkersFor("en-US");
        Assert.Equal("new", markers["New"]);
        Assert.Equal("opt", markers["Improved"]);
        Assert.Equal("fix", markers["Fixed"]);
        Assert.Equal("remove", markers["Removed"]);
        const string changelog = """
            # Changelog

            ## V99.0.0（2026-12-28）

            - ✨[New]-Added feature entry.
            - 🔨[Improved]-Improved entry.
            - 🐛[Fixed]-Fixed entry.
            - 🗑️[Removed]-Removed entry.
            """;
        var sections = UpdateController.ParseNewerReleases(changelog, "3.0.0.9", markers);
        var entries = sections.Single().Entries;
        Assert.Equal(["new", "opt", "fix", "remove"], entries.Select(entry => entry.Tag).ToArray());
        Assert.Equal(["New", "Improved", "Fixed", "Removed"], entries.Select(entry => entry.Label).ToArray());
    }

    [Fact]
    public void LocalizedChangelogFilesMatchSourceShape()
    {
        Assert.True(TryFindRepoRoot(out var root), "repository root not found");
        var source = UpdateController.ParseNewerReleases(
            File.ReadAllText(Path.Combine(root, "docs/bundle", "更新日志.md")), "0", MarkersFor("zh-CN"));
        Assert.NotEmpty(source);
        foreach (var culture in new[] { "zh-Hant", "en-US", "ja-JP" })
        {
            var path = Path.Combine(root, "docs/bundle", $"更新日志-{culture}.md");
            Assert.True(File.Exists(path), "missing " + culture);
            var localized = UpdateController.ParseNewerReleases(File.ReadAllText(path), "0", MarkersFor(culture));
            Assert.Equal(source.Count, localized.Count);
            Assert.Equal(
                source.SelectMany(section => section.Entries).Select(entry => entry.Tag).ToArray(),
                localized.SelectMany(section => section.Entries).Select(entry => entry.Tag).ToArray());
            for (var i = 0; i < source.Count; i++)
            {
                Assert.Equal(source[i].Version, localized[i].Version);
                Assert.Equal(source[i].Date, localized[i].Date);
                Assert.Equal(source[i].Entries.Count, localized[i].Entries.Count);
            }
        }
    }

    private static IReadOnlyDictionary<string, string> MarkersFor(string culture)
    {
        var i18n = new I18nService();
        i18n.SetCulture(culture);
        return ChangelogMarkers.For(i18n);
    }

    private static bool TryFindRepoRoot(out string root)
    {
        var directory = new DirectoryInfo(AppContext.BaseDirectory);
        while (directory is not null && !Directory.Exists(Path.Combine(directory.FullName, "src")))
        {
            directory = directory.Parent;
        }
        root = directory?.FullName ?? string.Empty;
        return directory is not null;
    }

    private sealed class RedirectHandler : HttpMessageHandler
    {
        public string Mode = "forbidden";
        public int Calls;

        protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
        {
            Interlocked.Increment(ref Calls);
            var url = request.RequestUri!.ToString();
            if (url.Contains("/releases/latest", StringComparison.Ordinal) && !url.Contains("api.github.com", StringComparison.Ordinal))
            {
                var response = new HttpResponseMessage(Mode is "available" or "current" or "nolocation"
                    ? HttpStatusCode.Found : HttpStatusCode.NotFound);
                if (Mode == "available") response.Headers.Location = new Uri("https://github.com/dotnet9/Vex/releases/tag/v99.0.0");
                if (Mode == "current") response.Headers.Location = new Uri("https://github.com/dotnet9/Vex/releases/tag/v" + CurrentVersion);
                return Task.FromResult(response);
            }
            if (Mode is "api" or "nolocation")
            {
                return Task.FromResult(new HttpResponseMessage
                {
                    Content = new StringContent("{\"tag_name\":\"v99.0.0\",\"assets\":[]}", Encoding.UTF8, "application/json"),
                });
            }
            return Task.FromResult(new HttpResponseMessage(HttpStatusCode.Forbidden));
        }
    }

    private sealed class DownloadGateHandler : HttpMessageHandler
    {
        public TaskCompletionSource Gate = new(TaskCreationOptions.RunContinuationsAsynchronously);
        public long TotalBytes;
        public static readonly byte[] Pattern = "file"u8.ToArray();

        protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
        {
            if (request.RequestUri!.AbsolutePath.EndsWith(".sha256", StringComparison.Ordinal))
            {
                var total = TotalBytes > 0 ? TotalBytes : Pattern.Length;
                using var incremental = System.Security.Cryptography.IncrementalHash.CreateHash(
                    System.Security.Cryptography.HashAlgorithmName.SHA256);
                var block = new byte[4096];
                for (var i = 0; i < block.Length; i++) block[i] = Pattern[i % Pattern.Length];
                var remaining = total;
                while (remaining > 0)
                {
                    var take = (int)Math.Min(remaining, block.Length);
                    incremental.AppendData(block, 0, take);
                    remaining -= take;
                }
                var hash = Convert.ToHexString(incremental.GetHashAndReset());
                var path = request.RequestUri.AbsolutePath;
                var asset = Path.GetFileName(path.EndsWith(".sha256", StringComparison.Ordinal) ? path[..^".sha256".Length] : path);
                return Task.FromResult(new HttpResponseMessage { Content = new StringContent(hash + "  " + asset) });
            }
            var total2 = TotalBytes > 0 ? TotalBytes : Pattern.Length;
            var content = new StreamContent(new GateStream(Pattern, total2, Gate.Task));
            content.Headers.ContentLength = total2;
            return Task.FromResult(new HttpResponseMessage { Content = content });
        }
    }

    private sealed class GateStream(byte[] pattern, long total, Task gate) : Stream
    {
        private long _position;

        public override bool CanRead => true;
        public override bool CanSeek => false;
        public override bool CanWrite => false;
        public override long Length => total;
        public override long Position { get => _position; set => throw new NotSupportedException(); }
        public override void Flush() { }
        public override int Read(byte[] buffer, int offset, int count) => throw new NotSupportedException();
        public override long Seek(long offset, SeekOrigin origin) => throw new NotSupportedException();
        public override void SetLength(long value) => throw new NotSupportedException();
        public override void Write(byte[] buffer, int offset, int count) => throw new NotSupportedException();

        public override async Task<int> ReadAsync(byte[] buffer, int offset, int count, CancellationToken cancellationToken)
        {
            while (!gate.IsCompleted)
            {
                await Task.Delay(20, cancellationToken);
            }
            if (_position == 0)
            {
                await Task.Delay(15, CancellationToken.None);
            }
            if (_position >= total) return 0;
            var copy = (int)Math.Min(count, total - _position);
            for (var i = 0; i < copy; i++) buffer[offset + i] = pattern[(_position + i) % pattern.Length];
            _position += copy;
            return copy;
        }
    }

    private sealed class Probe(WorkbenchViewModel vm, DocumentTemplates templates) : Application
    {
        public override void OnFrameworkInitializationCompleted()
        {
            ((SingleViewApplicationLifetime)Lifetime!).MainView = new WorkbenchView { Vm = vm, Templates = templates };
        }
    }

    private sealed class Harness : IDisposable
    {
        public WorkbenchViewModel Vm = null!;
        public UIRoot Root = null!;
        public HeadlessWindow Window = null!;
        private readonly HeadlessPlatform _platform;
        private readonly ManualUIClock _clock;
        private readonly SoftwareRenderBackend _renderer;
        private readonly IDisposable _session;
        private readonly RedirectHandler _redirect;
        private readonly string _directory;
        private readonly SingleViewApplicationLifetime _lifetime;
        private readonly string _changelogPath;
        private readonly string? _changelogBackup;

        public Harness(RedirectHandler? redirect = null)
        {
            _redirect = redirect ?? new RedirectHandler { Mode = "forbidden" };
            UpdateCheckService.SharedCheckTransport = _redirect;
            UpdateCheckService.ResetSharedCheckCache();
            _directory = Directory.CreateTempSubdirectory("vex-update-overlay-").FullName;
            var store = new DocumentStore();
            var files = new FileTreeService(store);
            Vm = new WorkbenchViewModel(
                store,
                files,
                new I18nService(),
                new RecentFilesService(Path.Combine(_directory, "recent.json")),
                new AutoSaveDraftService(Path.Combine(_directory, "drafts")),
                new ThemeService(),
                new WorkspaceRootsService(files),
                new TypographyService(Path.Combine(AppContext.BaseDirectory, "Styles", "typography-themes.json")),
                new AttachmentService());
            _changelogPath = Path.Combine(AppContext.BaseDirectory, "docs", "更新日志.md");
            if (File.Exists(_changelogPath))
            {
                _changelogBackup = File.ReadAllText(_changelogPath);
                File.WriteAllText(_changelogPath,
                    "# 更新日志\n\n## V99.9.9（2026-12-28）\n\n- ✨[新增]-新增功能条目：可在此查看更新日志。\n- 🔨[优化]-优化条目示例文本。\n- 🐛[修复]-修复条目示例文本。\n- 🔥[删除]-移除条目示例文本。\n\n## V99.8.0（2026-12-20）\n\n- ✨[新增]-较早版本的条目。\n",
                    new UTF8Encoding(false));
            }
            _platform = new HeadlessPlatform { DefaultScale = 1 };
            Window = (HeadlessWindow)_platform.CreateWindow(new WindowOptions { Size = new Size(1440, 900) });
            _renderer = new SoftwareRenderBackend();
            _clock = new ManualUIClock();
            var fonts = new FontCollection { SystemFonts = SystemFonts.Default };
            UIRoot? root = null;
            _lifetime = new SingleViewApplicationLifetime(Window, _platform, _renderer, new DefaultTextEngine(fonts))
            {
                HostConfiguring = host =>
                {
                    root = host.Root;
                    root.Clock = _clock;
                    host.UseFluentTheme();
                    AwA.Arc.ArcTheme.Attach(host.Root);
                    typeof(UIHost).GetProperty("TopLevel", BindingFlags.Public | BindingFlags.Instance)!
                        .SetValue(host, new Window(new WindowOptions { Size = new Size(1440, 900) }));
                }
            };
            var templates = new DocumentTemplates(Path.Combine(AppContext.BaseDirectory, "Templates"), Path.Combine(_directory, "templates"));
            _session = _lifetime.Attach(new Probe(Vm, templates), []);
            Root = root!;
            Pump(12);
        }

        public void Pump(int frames = 1)
        {
            for (var i = 0; i < frames; i++)
            {
                _clock.Advance(_platform.FrameInterval);
                _platform.RunFrame();
            }
        }

        public Element WaitFor(string className)
        {
            Assert.True(SpinWait.SpinUntil(() =>
            {
                Pump();
                return Root.RootElement.CollectByClass(className).Count > 0;
            }, TimeSpan.FromSeconds(10)), "missing " + className);
            return Root.RootElement.ByClass(className);
        }

        public bool WaitForState(Func<bool> condition)
        {
            return SpinWait.SpinUntil(() =>
            {
                Pump();
                return condition();
            }, TimeSpan.FromSeconds(10));
        }

        public bool WaitForDownloadState(Func<bool> condition)
        {
            return SpinWait.SpinUntil(condition, TimeSpan.FromSeconds(10));
        }

        public void Click(Element element)
        {
            var rect = element.GetBoundingClientRect();
            var point = new Point(rect.X + rect.Width / 2, rect.Y + rect.Height / 2);
            Window.SendPointer(new RawPointerEvent(RawPointerEventType.Down, PointerType.Mouse, 1, point, PointerButtons.Left, PointerButtons.Left, KeyModifiers.None, TimeSpan.Zero));
            Window.SendPointer(new RawPointerEvent(RawPointerEventType.Up, PointerType.Mouse, 1, point, PointerButtons.Left, PointerButtons.None, KeyModifiers.None, TimeSpan.Zero));
            Pump(8);
        }

        public void OpenOverlay() => Vm.RunCommand("help.check-update");

        public void Dispose()
        {
            _session.Dispose();
            _renderer.Dispose();
            UpdateCheckService.SharedCheckTransport = null;
            UpdateCheckService.ResetSharedCheckCache();
            if (_changelogBackup is not null && File.Exists(_changelogPath))
            {
                File.WriteAllText(_changelogPath, _changelogBackup, new UTF8Encoding(false));
            }
            try { Directory.Delete(_directory, true); }
            catch (IOException) { }
        }
    }

    [Theory]
    [InlineData("/dotnet9/Vex/releases/tag/v3.0.1.0", "3.0.1.0")]
    [InlineData("https://github.com/dotnet9/Vex/releases/tag/v12.1.3", "12.1.3")]
    [InlineData("/dotnet9/Vex/releases/tag/2.4.0", "2.4.0")]
    [InlineData("/dotnet9/Vex/releases/latest", null)]
    [InlineData("", null)]
    [InlineData(null, null)]
    public void ParseLatestTagFromLocationReadsTagPaths(string? location, string? expected)
    {
        Assert.Equal(expected, UpdateCheckService.ParseLatestTagFromLocation(location));
    }

    [Fact]
    public async Task RedirectCheckParsesTagAndBuildsAssetUrl()
    {
        var handler = new RedirectHandler { Mode = "available" };
        var service = new UpdateCheckService(
            UpdateCheckService.UpdateOwner, UpdateCheckService.UpdateRepository, UpdateCheckService.UpdateAssetTemplate);
        var result = await service.CheckAsync("3.0.0.9", force: true, transport: handler);
        Assert.Null(result.Error);
        Assert.True(result.HasUpdate);
        Assert.Equal("99.0.0", result.LatestVersion);
        Assert.NotNull(result.MatchedAsset);
        Assert.Contains("/releases/download/v99.0.0/", result.MatchedAsset!.DownloadUrl, StringComparison.Ordinal);
        Assert.EndsWith("Vex-v99.0.0-win-x64-setup.exe", result.MatchedAsset!.DownloadUrl, StringComparison.Ordinal);
        Assert.Equal(1, handler.Calls);
    }

    [Fact]
    public async Task RedirectCheckFallsBackToApiWhenLocationMissing()
    {
        var handler = new RedirectHandler { Mode = "nolocation" };
        var service = new UpdateCheckService(
            UpdateCheckService.UpdateOwner, UpdateCheckService.UpdateRepository, UpdateCheckService.UpdateAssetTemplate);
        var result = await service.CheckAsync("3.0.0.9", force: true, transport: handler);
        Assert.Null(result.Error);
        Assert.True(result.HasUpdate);
        Assert.Equal("99.0.0", result.LatestVersion);
        Assert.Null(result.MatchedAsset);
    }

    [Fact]
    public async Task RateLimitedFlagSurvivesApiFallback403()
    {
        var handler = new RedirectHandler { Mode = "forbidden" };
        var service = new UpdateCheckService(
            UpdateCheckService.UpdateOwner, UpdateCheckService.UpdateRepository, UpdateCheckService.UpdateAssetTemplate);
        var result = await service.CheckAsync("3.0.0.9", force: true, transport: handler);
        Assert.NotNull(result.Error);
        Assert.True(result.RateLimited);
    }

    [Fact]
    public async Task SharedCheckDedupsInFlightAndRecentResults()
    {
        var handler = new RedirectHandler { Mode = "available" };
        UpdateCheckService.SharedCheckTransport = handler;
        UpdateCheckService.ResetSharedCheckCache();
        try
        {
            var service = new UpdateCheckService(
                UpdateCheckService.UpdateOwner, UpdateCheckService.UpdateRepository, UpdateCheckService.UpdateAssetTemplate);
            var first = service.CheckAsync("3.0.0.9");
            var second = service.CheckAsync("3.0.0.9");
            var results = await Task.WhenAll(first, second);
            Assert.Equal("99.0.0", results[0].LatestVersion);
            Assert.Same(results[0], results[1]);
            var inFlightCalls = Interlocked.CompareExchange(ref handler.Calls, 0, 0);
            var third = await service.CheckAsync("3.0.0.9");
            Assert.Equal("99.0.0", third.LatestVersion);
            Assert.Equal(inFlightCalls, Interlocked.CompareExchange(ref handler.Calls, 0, 0));
        }
        finally
        {
            UpdateCheckService.SharedCheckTransport = null;
            UpdateCheckService.ResetSharedCheckCache();
        }
    }

    [Fact]
    public void ParseNewerReleasesFiltersTypedEntriesNewestFirst()
    {
        var changelog = "# 更新日志\n\n## V9.0.0（2026-02-01）\n\n- ✨[新增]-顶层条目一。\n- 🔨[优化]-顶层条目二。\n- 🐛[修复]-顶层条目三。\n- 🔥[删除]-顶层条目四。\n- [注意]-普通条目原样保留。\n\n## V8.5.0（2026-01-01）\n\n- ✨[新增]-较早条目。\n\n## V3.0.0.9（2025-12-01）\n\n- ✨[新增]-当前版本条目。\n";
        var sections = UpdateController.ParseNewerReleases(changelog, "3.0.0.9", MarkersFor("zh-CN"));
        Assert.Equal(2, sections.Count);
        Assert.Equal("9.0.0", sections[0].Version);
        Assert.Equal("8.5.0", sections[1].Version);
        Assert.Equal("2026-02-01", sections[0].Date);
        Assert.Equal(
            [("new", "顶层条目一。"), ("opt", "顶层条目二。"), ("fix", "顶层条目三。"), ("remove", "顶层条目四。")],
            sections[0].Entries.Take(4).Select(e => (e.Tag, e.Text)).ToArray());
        Assert.Equal("[注意]-普通条目原样保留。", sections[0].Entries[4].Text);
        Assert.Equal(string.Empty, sections[0].Entries[4].Tag);
    }

    [Fact]
    public void ParseNewerReleasesIgnoresCurrentAndEmptyInput()
    {
        var markers = MarkersFor("zh-CN");
        Assert.Empty(UpdateController.ParseNewerReleases(null, "3.0.0.9", markers));
        Assert.Empty(UpdateController.ParseNewerReleases("# 更新日志\n\n## V9.0.0（2026-02-01）\n\n- ✨[新增]-条目。\n", "", markers));
    }

    [Fact]
    public void OverlayShowsMiniTitlebarCaptionButtonsAndCurrentState()
    {
        using var h = new Harness(new RedirectHandler { Mode = "current" });
        h.OpenOverlay();
        h.WaitFor("update-root");
        var titlebar = h.Root.RootElement.ByClass("update-titlebar");
        var bounds = titlebar.GetBoundingClientRect();
        Assert.Equal(36, bounds.Height, 1);
        Assert.Contains("检查更新", h.Root.RootElement.ByClass("update-title").TextContent, StringComparison.Ordinal);
        var caption = Assert.Single(h.Root.RootElement.CollectByClass("update-caption-btn"));
        Assert.Contains("close", caption.GetAttribute("class") ?? string.Empty, StringComparison.Ordinal);
        Assert.True(h.WaitForState(() => h.Vm.Update.Phase == UpdatePhase.Current));
        h.Pump(4);
        Assert.Contains("已是最新版本", h.Root.RootElement.ByClass("update-heading").TextContent, StringComparison.Ordinal);
        Assert.Contains(CurrentVersion, h.Root.RootElement.ByClass("update-sub").TextContent, StringComparison.Ordinal);
        Assert.Single(h.Root.RootElement.CollectByClass("update-action"));
    }

    [Fact]
    public void OverlayAvailableShowsChangelogTypedTagsAndActions()
    {
        using var h = new Harness(new RedirectHandler { Mode = "available" });
        h.OpenOverlay();
        h.WaitFor("update-root");
        Assert.True(h.WaitForState(() => h.Vm.Update.Phase == UpdatePhase.Available));
        h.Pump(4);
        Assert.Contains("Vex最新99.0.0版本来了！", h.Root.RootElement.ByClass("update-heading").TextContent, StringComparison.Ordinal);
        var tags = h.Root.RootElement.CollectByClass("update-tag");
        Assert.Equal(5, tags.Count);
        Assert.Contains(tags, node => (node.GetAttribute("class") ?? string.Empty).Contains("tag-new", StringComparison.Ordinal));
        Assert.Contains(tags, node => (node.GetAttribute("class") ?? string.Empty).Contains("tag-opt", StringComparison.Ordinal));
        Assert.Contains(tags, node => (node.GetAttribute("class") ?? string.Empty).Contains("tag-fix", StringComparison.Ordinal));
        Assert.Contains(tags, node => (node.GetAttribute("class") ?? string.Empty).Contains("tag-remove", StringComparison.Ordinal));
        var versions = h.Root.RootElement.CollectByClass("update-version");
        Assert.Equal(2, versions.Count);
        Assert.Contains("V99.9.9", versions[0].TextContent, StringComparison.Ordinal);
        var actions = h.Root.RootElement.CollectByClass("update-action");
        Assert.Equal(2, actions.Count);
        Assert.Contains(actions, node => node.TextContent.Contains("稍后升级", StringComparison.Ordinal));
        Assert.Contains(actions, node => node.TextContent.Contains("立即升级", StringComparison.Ordinal));
        var primary = actions.First(node => (node.GetAttribute("class") ?? string.Empty).Contains("primary", StringComparison.Ordinal));
        Assert.True(primary.GetBoundingClientRect().Height >= 36, "primary action min-height");
        Assert.True(primary.GetBoundingClientRect().Width >= 104, "primary action min-width");
    }

    [Fact]
    public async Task OverlayDownloadingShowsProgressAndCancel()
    {
        var handler = new RedirectHandler { Mode = "available" };
        using var h = new Harness(handler);
        h.OpenOverlay();
        h.WaitFor("update-root");
        Assert.True(h.WaitForState(() => h.Vm.Update.Phase == UpdatePhase.Available));

        var gate = new DownloadGateHandler();
        using var gateClient = new HttpClient(gate);
        var download = h.Vm.Update.StartDownloadAsync(
            Path.Combine(Path.GetTempPath(), "vex-overlay-test-" + Guid.NewGuid().ToString("N") + ".exe"),
            transport: gateClient);
        Assert.True(h.WaitForState(() => h.Vm.Update.Phase == UpdatePhase.Downloading));
        h.Pump(4);
        Assert.Single(h.Root.RootElement.CollectByClass("update-progress"));
        Assert.Contains("取消", h.Root.RootElement.CollectByClass("update-action").Single().TextContent, StringComparison.Ordinal);
        Assert.Contains("正在下载更新", h.Root.RootElement.ByClass("update-heading").TextContent, StringComparison.Ordinal);
        Assert.Contains("下载中", h.Root.RootElement.ByClass("update-sub").TextContent, StringComparison.Ordinal);

        h.Vm.Update.CancelDownload();
        Assert.True(h.WaitForDownloadState(() => h.Vm.Update.Phase == UpdatePhase.Available && download.IsCompleted));
        Assert.False(download.Result);
    }

    [Fact]
    public async Task OverlayDownloadCompletesToReadyUi()
    {
        var handler = new RedirectHandler { Mode = "available" };
        using var h = new Harness(handler);
        h.OpenOverlay();
        h.WaitFor("update-root");
        Assert.True(h.WaitForState(() => h.Vm.Update.Phase == UpdatePhase.Available));

        var gate = new DownloadGateHandler { TotalBytes = 64 };
        gate.Gate.SetResult();
        using var gateClient = new HttpClient(gate);
        var destination = Path.Combine(Path.GetTempPath(), "vex-overlay-test-" + Guid.NewGuid().ToString("N") + ".exe");
        var download = h.Vm.Update.StartDownloadAsync(destination, transport: gateClient);
        Assert.True(h.WaitForDownloadState(() => h.Vm.Update.Phase == UpdatePhase.Ready && download.IsCompleted));
        Assert.True(download.Result);
        Assert.Equal(UpdatePhase.Ready, h.Vm.Update.Phase);
        h.Pump(4);
        Assert.Contains("下载完成", h.Root.RootElement.ByClass("update-heading").TextContent, StringComparison.Ordinal);
        Assert.Empty(h.Root.RootElement.CollectByClass("update-progress"));
        var readyActions = h.Root.RootElement.CollectByClass("update-action");
        Assert.Equal(2, readyActions.Count);
        Assert.Contains(readyActions, node => node.TextContent.Contains("稍后升级", StringComparison.Ordinal));
        Assert.Contains(readyActions, node => node.TextContent.Contains("立即安装", StringComparison.Ordinal));
        var pill = h.Root.RootElement.ByClass("update-pill");
        Assert.Contains("ready", pill.GetAttribute("class") ?? string.Empty, StringComparison.Ordinal);
        Assert.Contains("重启以更新", pill.TextContent, StringComparison.Ordinal);
        File.Delete(destination);
    }

    [Fact]
    public void ResolveSetupDestinationUsesFileNameAndPrunesStaleInstallers()
    {
        var root = Directory.CreateTempSubdirectory("vex-update-dest-");
        try
        {
            var stale = Path.Combine(root.FullName, "Vex-v1.0.0.0-win-x64-setup.exe");
            var partial = Path.Combine(root.FullName, "Vex-v1.0.0.0-win-x64-setup.exeabcd.partial");
            var current = Path.Combine(root.FullName, "Vex-v9.9.9.9-win-x64-setup.exe");
            File.WriteAllText(stale, "old");
            File.WriteAllText(partial, "partial");
            File.WriteAllText(current, "keep");
            var destination = UpdateController.ResolveSetupDestination(null, "9.9.9.9", root.FullName);
            Assert.Equal(current, destination);
            Assert.False(File.Exists(stale));
            Assert.False(File.Exists(partial));
            Assert.True(File.Exists(current));
        }
        finally
        {
            root.Delete(true);
        }
    }

    [Fact]
    public async Task OverlayUpgradeNowDownloadsToUpdatesDirectoryWithoutPicker()
    {
        var handler = new RedirectHandler { Mode = "available" };
        using var h = new Harness(handler);
        h.OpenOverlay();
        h.WaitFor("update-root");
        Assert.True(h.WaitForState(() => h.Vm.Update.Phase == UpdatePhase.Available));

        var root = Directory.CreateTempSubdirectory("vex-update-default-");
        try
        {
            h.Vm.Update.UpdatesDirectory = root.FullName;
            var gate = new DownloadGateHandler { TotalBytes = 32 };
            gate.Gate.SetResult();
            using var gateClient = new HttpClient(gate);
            var download = h.Vm.Update.StartDefaultDownloadAsync(transport: gateClient);
            Assert.True(h.WaitForDownloadState(() => h.Vm.Update.Phase == UpdatePhase.Ready && download.IsCompleted));
            Assert.True(download.Result);
            var fileName = h.Vm.Update.DownloadUrl!.Split('/').Last();
            var destination = Path.Combine(root.FullName, fileName);
            Assert.Equal(destination, h.Vm.Update.InstallerPath);
            Assert.True(File.Exists(destination));
        }
        finally
        {
            root.Delete(true);
        }
    }

    [Fact]
    public async Task OverlayDownloadSubShowsMegabytesWhenTotalKnown()
    {
        var handler = new RedirectHandler { Mode = "available" };
        using var h = new Harness(handler);
        h.OpenOverlay();
        h.WaitFor("update-root");
        Assert.True(h.WaitForState(() => h.Vm.Update.Phase == UpdatePhase.Available));

        var gate = new DownloadGateHandler { TotalBytes = 20971520 };
        gate.Gate.SetResult();
        using var gateClient = new HttpClient(gate);
        var download = h.Vm.Update.StartDownloadAsync(
            Path.Combine(Path.GetTempPath(), "vex-overlay-test-" + Guid.NewGuid().ToString("N") + ".exe"),
            transport: gateClient);
        Assert.True(h.WaitForDownloadState(() => h.Vm.Update.Phase == UpdatePhase.Ready && download.IsCompleted));
        Assert.Equal(UpdatePhase.Ready, h.Vm.Update.Phase);
        Assert.Equal(20.0, h.Vm.Update.TotalMegabytes, 1);
        Assert.True(h.Vm.Update.ProgressPercent is >= 99 and <= 100);
    }

    [Fact]
    public void OverlayCheckFailureShowsCheckFailedTitleAndRateLimitHint()
    {
        using var h = new Harness(new RedirectHandler { Mode = "forbidden" });
        h.OpenOverlay();
        h.WaitFor("update-root");
        Assert.True(h.WaitForDownloadState(() => h.Vm.Update.Phase == UpdatePhase.Failed));
        h.Pump(4);
        Assert.Contains("检查失败，请重试。", h.Root.RootElement.ByClass("update-heading").TextContent, StringComparison.Ordinal);
        Assert.Contains("更新源暂时限流", h.Root.RootElement.ByClass("update-sub").TextContent, StringComparison.Ordinal);
        var retry = Assert.Single(h.Root.RootElement.CollectByClass("update-action"));
        Assert.Contains("重试", retry.TextContent, StringComparison.Ordinal);
    }

    [Fact]
    public async Task OverlayCloseDuringDownloadKeepsTaskRunning()
    {
        var handler = new RedirectHandler { Mode = "available" };
        using var h = new Harness(handler);
        h.OpenOverlay();
        h.WaitFor("update-root");
        Assert.True(h.WaitForState(() => h.Vm.Update.Phase == UpdatePhase.Available));

        var gate = new DownloadGateHandler();
        using var gateClient = new HttpClient(gate);
        var destination = Path.Combine(Path.GetTempPath(), "vex-overlay-test-" + Guid.NewGuid().ToString("N") + ".exe");
        var download = h.Vm.Update.StartDownloadAsync(destination, transport: gateClient);
        Assert.True(h.WaitForState(() => h.Vm.Update.Phase == UpdatePhase.Downloading));

        var close = Assert.Single(h.Root.RootElement.CollectByClass("update-caption-btn"));
        Assert.Contains("close", close.GetAttribute("class") ?? string.Empty, StringComparison.Ordinal);
        h.Click(close);
        Assert.True(h.WaitForState(() => h.Root.RootElement.CollectByClass("update-root").Count == 0), "overlay not hidden after close");
        Assert.Contains("下载继续进行", h.Root.RootElement.ByClass("proto-toast-text").TextContent, StringComparison.Ordinal);
        Assert.Equal(UpdatePhase.Downloading, h.Vm.Update.Phase);

        gate.Gate.SetResult();
        Assert.True(h.WaitForDownloadState(() => h.Vm.Update.Phase == UpdatePhase.Ready && download.IsCompleted));
        Assert.True(download.Result);
        Assert.Empty(h.Root.RootElement.CollectByClass("update-root"));
        File.Delete(destination);
    }

    [Fact]
    public void TitleBarPillFollowsPhaseMachine()
    {
        var handler = new RedirectHandler { Mode = "current" };
        using var h = new Harness(handler);
        h.OpenOverlay();
        h.WaitFor("update-root");
        Assert.True(h.WaitForState(() => h.Vm.Update.Phase == UpdatePhase.Current));
        h.Pump(4);
        Assert.Empty(h.Root.RootElement.CollectByClass("update-pill"));
        handler.Mode = "available";
        h.Vm.Update.EnsureCheckedAsync(force: true).GetAwaiter().GetResult();
        Assert.True(h.WaitForState(() => h.Vm.Update.Phase == UpdatePhase.Available));
        h.Pump(4);
        var pill = h.WaitFor("update-pill");
        Assert.DoesNotContain("ready", pill.GetAttribute("class") ?? string.Empty, StringComparison.Ordinal);
        Assert.Contains("更新", pill.TextContent, StringComparison.Ordinal);

        var gate = new DownloadGateHandler();
        using var gateClient = new HttpClient(gate);
        var download = h.Vm.Update.StartDownloadAsync(
            Path.Combine(Path.GetTempPath(), "vex-pill-test-" + Guid.NewGuid().ToString("N") + ".exe"),
            transport: gateClient);
        Assert.True(h.WaitForState(() => h.Vm.Update.Phase == UpdatePhase.Downloading));
        h.Pump(4);
        pill = h.Root.RootElement.ByClass("update-pill");
        Assert.Contains("下载中", pill.TextContent, StringComparison.Ordinal);
        Assert.Contains("%", pill.TextContent, StringComparison.Ordinal);
        Assert.Contains("linear-gradient", pill.GetAttribute("style") ?? string.Empty, StringComparison.Ordinal);

        h.Vm.Update.CancelDownload();
        Assert.True(h.WaitForDownloadState(() => h.Vm.Update.Phase == UpdatePhase.Available && download.IsCompleted));
        Assert.False(download.Result);
    }

    [Fact]
    public async Task WindowCloseDuringDownloadShowsGuardAndConfirmCancelsDownload()
    {
        var handler = new RedirectHandler { Mode = "available" };
        using var h = new Harness(handler);
        h.OpenOverlay();
        h.WaitFor("update-root");
        Assert.True(h.WaitForState(() => h.Vm.Update.Phase == UpdatePhase.Available));

        var gate = new DownloadGateHandler();
        using var gateClient = new HttpClient(gate);
        var destination = Path.Combine(Path.GetTempPath(), "vex-guard-test-" + Guid.NewGuid().ToString("N") + ".exe");
        var download = h.Vm.Update.StartDownloadAsync(destination, transport: gateClient);
        Assert.True(h.WaitForState(() => h.Vm.Update.Phase == UpdatePhase.Downloading));

        var close = h.Root.RootElement.CollectByClass("caption-btn")
            .First(node => (node.GetAttribute("class") ?? string.Empty).Contains("close", StringComparison.Ordinal));
        h.Click(close);
        h.WaitFor("update-exit-confirm");
        Assert.Contains("更新正在下载", h.Root.RootElement.ByClass("dlg-msg").TextContent, StringComparison.Ordinal);

        h.Click(h.Root.RootElement.ByClass("update-exit-cancel"));
        Assert.True(h.WaitForState(() => h.Root.RootElement.CollectByClass("update-exit-confirm").Count == 0));
        Assert.Equal(UpdatePhase.Downloading, h.Vm.Update.Phase);

        h.Click(close);
        h.WaitFor("update-exit-confirm");
        h.Click(h.Root.RootElement.ByClass("update-exit-confirm"));
        Assert.True(h.WaitForDownloadState(() => h.Vm.Update.Phase == UpdatePhase.Available && download.IsCompleted));
        Assert.False(download.Result);
        File.Delete(destination);
    }
}
