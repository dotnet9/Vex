using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using AwAUI;
using AwAUI.Headless;
using AwAUI.Platform;
using AwAUI.Render;
using AwAUI.Text;
using AwAUI.Themes.Fluent;
using AwAUI.UI;
using StreamMark.AwAUI;
using StreamMark.AwAUI.Selection;
using Vex.Modules.Appearance.Services;
using Vex.Modules.Workspace.Services;
using Vex.Modules.Workspace.ViewModels;
using Vex.Modules.Workspace.Views.Workbench;
using Vex.Services;
using Xunit;

namespace Vex.Tests.UiVerification;

[Collection("VexSequential")]
public sealed class ReaderSelectionTests : IDisposable
{
    private const string Sample = "甲乙丙丁\n\n**戊己庚辛**带加粗\n\n| 层 | 约束 |\n| --- | --- |\n| Core | 零 UI |\n\n子丑寅卯";

    private sealed class Probe(WorkbenchViewModel vm, DocumentTemplates templates, PreviewPane? preview) : Application
    {
        public override void OnFrameworkInitializationCompleted()
        {
            ((SingleViewApplicationLifetime)Lifetime!).MainView = preview is null ? new WorkbenchView { Vm = vm, Templates = templates } : preview;
        }
    }

    private readonly string _workspaceRoot;
    private IDisposable? _lifetimeSession;

    public ReaderSelectionTests()
    {
        _workspaceRoot = Path.Combine(Path.GetTempPath(), "vex-reader-selection", Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(_workspaceRoot);
    }

    public void Dispose()
    {
        _lifetimeSession?.Dispose();
        _lifetimeSession = null;
        try
        {
            Directory.Delete(_workspaceRoot, recursive: true);
        }
        catch (Exception error)
        {
            Console.Error.WriteLine($"[ReaderSelectionTests] {error.Message}");
        }
    }

    private (UIRoot Root, WorkbenchViewModel Vm, HeadlessWindow Window, ManualUIClock Clock, HeadlessPlatform Platform) Mount(string theme = "light", PreviewPane? preview = null)
    {
        var vm = CreateViewModel();
        vm.ThemeService.Set(theme);
        var platform = new HeadlessPlatform { DefaultScale = 1 };
        var window = (HeadlessWindow)platform.CreateWindow(new WindowOptions { Size = new Size(1180, 760) });
        var renderer = new SoftwareRenderBackend();
        var clock = new ManualUIClock();
        var fonts = new FontCollection { SystemFonts = SystemFonts.Default };
        UIRoot? root = null;
        var templates = new DocumentTemplates(Path.Combine(AppContext.BaseDirectory, "Templates"), Path.Combine(_workspaceRoot, "templates"));
        var lifetime = new SingleViewApplicationLifetime(window, platform, renderer, new DefaultTextEngine(fonts))
        {
            HostConfiguring = host =>
            {
                root = host.Root;
                root.Clock = clock;
                host.UseFluentTheme();
                AwA.Arc.ArcTheme.Attach(host.Root);
            }
        };
        if (preview is not null) preview.Vm = vm;
        _lifetimeSession = lifetime.Attach(new Probe(vm, templates, preview), []);
        Pump(platform, clock, 12);
        return (root!, vm, window, clock, platform);
    }

    private WorkbenchViewModel CreateViewModel()
    {
        var store = new DocumentStore();
        var files = new FileTreeService(store);
        return new WorkbenchViewModel(
            store,
            files,
            new I18nService(),
            new RecentFilesService(Path.Combine(_workspaceRoot, "recent.json")),
            new AutoSaveDraftService(Path.Combine(_workspaceRoot, "drafts")),
            new ThemeService(),
            new WorkspaceRootsService(files),
            new TypographyService(Path.Combine(AppContext.BaseDirectory, "Styles", "typography-themes.json")),
            new AttachmentService());
    }

    private static void Pump(HeadlessPlatform platform, ManualUIClock clock, int frames)
    {
        for (var i = 0; i < frames; i++)
        {
            clock.Advance(platform.FrameInterval);
            platform.RunFrame();
        }
    }

    private static void PumpAll(HeadlessPlatform platform, ManualUIClock clock, UIRoot root)
    {
        for (var i = 0; i < 30; i++)
        {
            clock.Advance(platform.FrameInterval);
            platform.RunFrame();
        }
    }

    private static void SendPointer(HeadlessWindow window, RawPointerEventType type, Point point, PointerButtons buttons, PointerButtons pressed)
    {
        window.SendPointer(new RawPointerEvent(type, PointerType.Mouse, 1, point, buttons, pressed, KeyModifiers.None, TimeSpan.Zero));
    }

    private static void SendDrag(HeadlessWindow window, HeadlessPlatform platform, ManualUIClock clock, UIRoot root, Point from, Point to)
    {
        SendPointer(window, RawPointerEventType.Down, from, PointerButtons.Left, PointerButtons.Left);
        Pump(platform, clock, 2);
        for (var step = 1; step <= 6; step++)
        {
            var x = from.X + (to.X - from.X) * step / 6f;
            var y = from.Y + (to.Y - from.Y) * step / 6f;
            SendPointer(window, RawPointerEventType.Move, new Point(x, y), PointerButtons.None, PointerButtons.Left);
            Pump(platform, clock, 3);
        }
        SendPointer(window, RawPointerEventType.Up, to, PointerButtons.Left, PointerButtons.None);
        PumpAll(platform, clock, root);
    }

    private static List<ISelectionHost> ReadersOf(PreviewPane preview)
    {
        return (List<ISelectionHost>)typeof(PreviewPane).GetField("_readers",
            System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance)!.GetValue(preview)!;
    }

    private (UIRoot Root, WorkbenchViewModel Vm, HeadlessWindow Window, ManualUIClock Clock, HeadlessPlatform Platform, MarkdownView Host) MountReaderWithView(string document, string theme = "light")
    {
        var preview = new PreviewPane();
        var (root, vm, window, clock, platform) = Mount(theme, preview);
        vm.SetMarkdown(document);
        vm.SetLayout("read");
        PumpAll(platform, clock, root);
        var host = Assert.IsType<MarkdownView>(Assert.Single(ReadersOf(preview), reader => reader.Root == root));
        return (root, vm, window, clock, platform, host);
    }

    private static string SelectedText(MarkdownView host) => host.SelectionController.GetSelectedText();

    private static void AssertCoverage(MarkdownView host, string marker)
    {
        var segment = Segments(host).First(item => item.Text.Contains(marker));
        var covered = host.Selection.GetSegmentRange(segment.Key, segment.Text.Length);
        Assert.NotNull(covered);
        Assert.Equal(0, covered!.Value.Start);
        Assert.Equal(segment.Text.Length, covered.Value.End);
    }

    private static System.Collections.Generic.IEnumerable<ISelectableSegment> Segments(MarkdownView host) =>
        ((ISelectionHost)host).RealizedSegments();

    private static Point CenterOf(Element element) => element.GetBoundingClientRect() is { } rect
        ? new Point(rect.X + rect.Width / 2, rect.Y + rect.Height / 2)
        : throw new InvalidOperationException("element has no layout");

    [Fact]
    public void ReaderFind_NestedLinkDestinationDoesNotCaptureTheVisibleHitAfterFiftyThousandCharacters()
    {
        var preview = new PreviewPane();
        var (root, vm, _, clock, platform) = Mount(preview: preview);
        var article = string.Concat(Enumerable.Repeat(new string('文', 250) + "\r\n\r\n", 200));
        var tail = "[**链接**](https://site.example/(part)alpha)alpha";
        vm.SetMarkdown(article + tail);
        PumpAll(platform, clock, root);
        vm.OpenFind(false);
        vm.UpdateFindQuery("alpha");
        Assert.Equal(2, vm.FindMatches.Count);
        vm.FindNext(article.Length + tail.LastIndexOf("alpha", StringComparison.Ordinal));
        PumpAll(platform, clock, root);
        var host = Assert.Single(ReadersOf(preview), reader => reader.Root == root);
        var segment = host.RealizedSegments().Last(item => item.Text.Contains("链接"));
        var hit = Assert.Single(host.Selection.GetHighlights(segment.Key, segment.Text.Length));
        Assert.Equal("alpha", segment.Text[hit.Start..hit.End]);
        Assert.True(hit.Current);
        vm.CloseFind();
        PumpAll(platform, clock, root);
        Assert.Empty(host.Selection.GetHighlights(segment.Key, segment.Text.Length));
    }

    [Fact]
    public void ReaderView_RendersSingleMarkdownInstance()
    {
        var preview = new PreviewPane();
        var (root, vm, _, clock, platform) = Mount("light", preview);
        vm.SetMarkdown(Sample);
        vm.SetLayout("read");
        PumpAll(platform, clock, root);

        Assert.NotNull(root.RootElement.ByClass("preview-body"));
        Assert.Empty(root.RootElement.CollectByClass("instant-pane-root"));
        Assert.Single(ReadersOf(preview), reader => reader.Root == root);
        Assert.Equal(vm.TypographyKey, root.RootElement.ByClass("preview-pane").GetAttribute("data-typography"));
    }

    [Fact]
    public void InstantPlainTask_SpaceTogglesOnlyTheFocusedTask()
    {
        var (root, vm, window, clock, platform) = Mount("light");
        const string prefix = "- [ ] 同名\n\n独立段落\n\n";
        const string source = prefix + "- [ ] 同名";
        vm.SetMarkdown(source);
        vm.SetLayout("instant");
        PumpAll(platform, clock, root);
        var tasks = root.RootElement.CollectByClass("task-mark");
        Assert.Equal(2, tasks.Count);
        Assert.Contains(tasks[1], root.FocusManager.GetTabOrder(root.RootElement));
        tasks[1].Focus();
        window.TypeKey(PhysicalKey.Space);
        PumpAll(platform, clock, root);
        Assert.Equal(prefix + "- [x] 同名", vm.Markdown);
        vm.Undo();
        Assert.Equal(source, vm.Markdown);
        vm.Redo();
        Assert.Equal(prefix + "- [x] 同名", vm.Markdown);
    }

    [Fact]
    public void InstantRichTask_OnlyTogglesTheClickedBlock()
    {
        var (root, vm, window, clock, platform) = Mount("light");
        const string prefix = "- [ ] **同名**\n\n独立段落\n\n";
        const string source = prefix + "- [ ] **同名**";
        vm.SetMarkdown(source);
        vm.SetLayout("instant");
        PumpAll(platform, clock, root);
        static IEnumerable<Element> Tasks(Element element)
        {
            if (element is DrawingSurfaceElement && element.Role == Role.CheckBox) yield return element;
            foreach (var child in element.ElementChildren)
                foreach (var item in Tasks(child))
                    yield return item;
        }
        var markers = Tasks(root.RootElement).ToArray();
        Assert.Equal(2, markers.Length);
        var target = CenterOf(markers[1]);
        SendPointer(window, RawPointerEventType.Down, target, PointerButtons.Left, PointerButtons.Left);
        SendPointer(window, RawPointerEventType.Up, target, PointerButtons.Left, PointerButtons.None);
        PumpAll(platform, clock, root);
        Assert.Equal(prefix + "- [x] **同名**", vm.Markdown);
        Tasks(root.RootElement).Last().Focus();
        window.TypeKey(PhysicalKey.Space);
        PumpAll(platform, clock, root);
        Assert.Equal(source, vm.Markdown);
        vm.Undo();
        Assert.Equal(prefix + "- [x] **同名**", vm.Markdown);
        vm.Undo();
        Assert.Equal(source, vm.Markdown);
    }

    [Fact]
    public void ReadingTaskAfterMetadata_ChangesOnlyClickedOccurrenceAndSupportsUndo()
    {
        const string prefix = "---\r\ntitle: 旅行\r\n---\r\n\r\n";
        const string first = "- [ ] 同名\r\n";
        const string second = "- [x] 同名\r\n";
        var source = prefix + first + first;
        var (root, vm, window, clock, platform, host) = MountReaderWithView(source);
        var segment = Segments(host).Last(s => s.Text == "同名");
        var box = segment.Element!.GetBoundingClientRect();
        var point = new Point(box.Left - 12, box.Top + box.Height / 2);
        SendPointer(window, RawPointerEventType.Down, point, PointerButtons.Left, PointerButtons.Left);
        SendPointer(window, RawPointerEventType.Up, point, PointerButtons.Left, PointerButtons.None);
        PumpAll(platform, clock, root);
        Assert.Equal(prefix + first + second, vm.Markdown);
        vm.Undo();
        Assert.Equal(source, vm.Markdown);
        vm.Redo();
        Assert.Equal(prefix + first + second, vm.Markdown);
    }

    [Fact]
    public void ReadingTable_UsesContentWidthsAndZoomWithoutChangingSurroundingText()
    {
        const string source = "正文\n\n| 项 | 比较长的说明文字 |\n| --- | ---: |\n| 甲 | 选择这段正文 |\n\n尾段";
        var (root, vm, _, clock, platform, host) = MountReaderWithView(source);
        ISelectableSegment Get(string text) => Segments(host).First(item => item.Text == text);
        float Advance(string text)
        {
            var segment = Get(text);
            return segment.GetCharacterBounds(1).Left - segment.GetCharacterBounds(0).Left;
        }
        var shortCell = Get("项").Element!.GetBoundingClientRect();
        var longCell = Get("比较长的说明文字").Element!.GetBoundingClientRect();
        Assert.True(longCell.Width > shortCell.Width, $"first {shortCell}, second {longCell}");
        var normal = Advance("正文");
        var small = Advance("选择这段正文");
        Assert.InRange(small / normal, 0.95f, 1.05f);
        vm.SetReadingZoom(150);
        PumpAll(platform, clock, root);
        Assert.InRange(Advance("选择这段正文") / small, 1.38f, 1.62f);
        Assert.Equal(source, vm.Markdown);
    }

    [Fact]
    public void ReadingActions_TargetTheVisibleTableAndReleaseStaleControls()
    {
        const string second = "| 表二 | 备注 |\n| --- | --- |\n| **乙** | 末行 |";
        var (root, vm, window, clock, platform, host) = MountReaderWithView(Sample + "\n\n" + second);
        void Click(Element element)
        {
            var point = CenterOf(element);
            SendPointer(window, RawPointerEventType.Down, point, PointerButtons.Left, PointerButtons.Left);
            SendPointer(window, RawPointerEventType.Up, point, PointerButtons.Left, PointerButtons.None);
            PumpAll(platform, clock, root);
        }
        var bars = root.RootElement.CollectByClass("reader-table-actions");
        Assert.Equal(2, bars.Count);
        var buttons = bars[1].CollectByClass("table-action");
        Assert.Equal(3, buttons.Count);
        Assert.True(buttons[0].GetBoundingClientRect().Bottom <= Segments(host).First(s => s.Text == "表二").Element!.GetBoundingClientRect().Top);
        Click(buttons[0]);
        Assert.Equal(second, root.Input.Clipboard!.GetTextAsync().GetAwaiter().GetResult());
        var path = Path.Combine(_workspaceRoot, "table.csv");
        platform.HeadlessStorageProvider.EnqueueSaveFile(HeadlessStorageFile.FromTempPath(path));
        Click(buttons[1]);
        Assert.True(System.Threading.SpinWait.SpinUntil(() => File.Exists(path) && new FileInfo(path).Length > 0, 3000));
        Assert.Contains("末行", File.ReadAllText(path));
        Click(buttons[2]);
        Assert.Contains("末行", root.RootElement.ByClass("reader-table-dialog").TextContent);
        window.TypeKey(PhysicalKey.Escape);
        PumpAll(platform, clock, root);
        Assert.Empty(root.RootElement.CollectByClass("reader-table-dialog"));
        Click(bars[0].ByClass("show-table"));
        Assert.Contains("零 UI", root.RootElement.ByClass("reader-table-dialog").TextContent);
        vm.SetMarkdown("替换正文");
        PumpAll(platform, clock, root);
        Assert.Empty(root.RootElement.CollectByClass("reader-table-dialog"));
        Assert.Empty(root.RootElement.CollectByClass("reader-table-actions"));
    }

    [Fact]
    public void NativeDragAcrossBlocksAndTable_SelectsContinuously()
    {
        var (root, _, window, clock, platform, host) = MountReaderWithView(Sample);

        var segments = Segments(host).ToArray();
        Assert.True(segments.Length >= 4, $"segments={segments.Length}");
        var first = segments.First(segment => segment.Text.Contains("甲乙丙丁"));
        var last = segments.Last(segment => segment.Text.Contains("子丑寅卯"));
        var firstBounds = first.Element!.GetBoundingClientRect();
        var firstGlyph = first.GetCharacterBounds(0);
        var lastBounds = last.Element!.GetBoundingClientRect();
        var lastGlyph = last.GetCharacterBounds(last.Text.Length - 1);
        SendDrag(window, platform, clock, root,
            new Point(firstBounds.X + firstGlyph.X + 1, firstBounds.Y + firstGlyph.Y + firstGlyph.Height / 2),
            new Point(lastBounds.X + lastGlyph.X + 10, lastBounds.Y + lastGlyph.Y + lastGlyph.Height / 2));

        Assert.False(host.Selection.IsEmpty);
        AssertCoverage(host, "甲乙丙丁");
        AssertCoverage(host, "零 UI");
        AssertCoverage(host, "子丑寅卯");
    }

    [Fact]
    public void DragInsideTable_SelectsCellText()
    {
        var (root, _, window, clock, platform, host) = MountReaderWithView(Sample);

        var cell = Segments(host).First(segment => segment.Text.Contains("零 UI"));
        var rect = cell.Element!.GetBoundingClientRect();
        SendDrag(window, platform, clock, root,
            new Point(rect.X + 2f, rect.Y + rect.Height / 2),
            new Point(rect.X + rect.Width - 2f, rect.Y + rect.Height / 2));

        Assert.Contains("零 UI", SelectedText(host));
    }

    [Fact]
    public void PlainClick_ClearsNativeSelection()
    {
        var (root, _, window, clock, platform, host) = MountReaderWithView(Sample);
        var firstRect = Segments(host).First().Element!.GetBoundingClientRect();
        SendDrag(window, platform, clock, root,
            new Point(firstRect.X + 2f, firstRect.Y + firstRect.Height / 2),
            new Point(firstRect.X + firstRect.Width - 2f, firstRect.Y + firstRect.Height / 2));
        Assert.False(host.Selection.IsEmpty);

        var point = new Point(firstRect.X + 4f, firstRect.Y + 4f);
        SendPointer(window, RawPointerEventType.Down, point, PointerButtons.Left, PointerButtons.Left);
        SendPointer(window, RawPointerEventType.Up, point, PointerButtons.Left, PointerButtons.None);
        PumpAll(platform, clock, root);

        Assert.True(host.Selection.IsEmpty);
    }

    [Fact]
    public void CtrlC_CopiesNativeSelectionToClipboard()
    {
        var (root, _, window, clock, platform, host) = MountReaderWithView(Sample);
        var segment = Segments(host).First(item => item.Text.Contains("甲乙丙丁"));
        var rect = segment.Element!.GetBoundingClientRect();
        SendDrag(window, platform, clock, root,
            new Point(rect.X + 2f, rect.Y + rect.Height / 2),
            new Point(rect.X + rect.Width - 2f, rect.Y + rect.Height / 2));

        window.TypeKey(PhysicalKey.KeyC, KeyModifiers.Control);
        PumpAll(platform, clock, root);

        var clipboard = root.Input.Clipboard ?? throw new InvalidOperationException("clipboard unavailable");
        var text = clipboard.GetTextAsync().GetAwaiter().GetResult();
        Assert.Contains("甲乙丙丁", text);
    }

    [Fact]
    public void SelectAll_SelectsWholeDocument()
    {
        var (root, _, window, clock, platform, host) = MountReaderWithView(Sample);

        window.TypeKey(PhysicalKey.KeyA, KeyModifiers.Control);
        PumpAll(platform, clock, root);

        Assert.False(host.Selection.IsEmpty);
        var selected = SelectedText(host);
        Assert.Contains("甲乙丙丁", selected);
        Assert.Contains("子丑寅卯", selected);
    }

    [Fact]
    public void Escape_ClearsNativeSelection()
    {
        var (root, _, window, clock, platform, host) = MountReaderWithView(Sample);
        var firstRect = Segments(host).First().Element!.GetBoundingClientRect();
        SendDrag(window, platform, clock, root,
            new Point(firstRect.X + 2f, firstRect.Y + firstRect.Height / 2),
            new Point(firstRect.X + firstRect.Width - 2f, firstRect.Y + firstRect.Height / 2));
        Assert.False(host.Selection.IsEmpty);

        window.TypeKey(PhysicalKey.Escape);
        PumpAll(platform, clock, root);

        Assert.True(host.Selection.IsEmpty);
    }

    [Fact]
    public void OpenFind_SeedsQueryFromReaderSelection()
    {
        var (root, vm, window, clock, platform) = Mount();
        vm.SetMarkdown(Sample);
        vm.SetLayout("read");
        PumpAll(platform, clock, root);

        window.TypeKey(PhysicalKey.KeyA, KeyModifiers.Control);
        PumpAll(platform, clock, root);
        window.TypeKey(PhysicalKey.KeyF, KeyModifiers.Control);
        PumpAll(platform, clock, root);

        Assert.True(vm.FindBarVisible);
        Assert.Equal("甲乙丙丁", vm.FindQuery);
    }

    [Fact]
    public void SequentialSelections_EachSelectionReflectsLatestDrag()
    {
        var (root, _, window, clock, platform, host) = MountReaderWithView(Sample);
        var segments = Segments(host).ToArray();
        var first = segments.First(segment => segment.Text.Contains("甲乙丙丁"));
        var firstRect = first.Element!.GetBoundingClientRect();
        SendDrag(window, platform, clock, root,
            new Point(firstRect.X + 2f, firstRect.Y + firstRect.Height / 2),
            new Point(firstRect.X + firstRect.Width - 2f, firstRect.Y + firstRect.Height / 2));
        Assert.Contains("甲乙丙丁", SelectedText(host));

        var last = segments.Last(segment => segment.Text.Contains("子丑寅卯"));
        var lastRect = last.Element!.GetBoundingClientRect();
        SendDrag(window, platform, clock, root,
            new Point(lastRect.X + 2f, lastRect.Y + lastRect.Height / 2),
            new Point(lastRect.X + lastRect.Width - 2f, lastRect.Y + lastRect.Height / 2));
        Assert.Contains("子丑寅卯", SelectedText(host));
        Assert.DoesNotContain("甲乙丙丁", SelectedText(host));
    }

    [Fact]
    public void TypographySwitch_KeepsSingleReaderInstance()
    {
        var preview = new PreviewPane();
        var (root, vm, _, clock, platform) = Mount("light", preview);
        vm.SetMarkdown(Sample);
        vm.SetLayout("read");
        PumpAll(platform, clock, root);
        vm.SetTypography("GeekBlack");
        PumpAll(platform, clock, root);

        Assert.Single(ReadersOf(preview), reader => reader.Root == root);
        Assert.NotEmpty(root.RootElement.CollectByClass("preview-body"));
        Assert.Equal("GeekBlack", root.RootElement.ByClass("preview-pane").GetAttribute("data-typography"));
    }

    [Theory]
    [InlineData("`code](alpha)` tail alpha")]
    [InlineData(@"text\](alpha) tail alpha")]
    [InlineData("[link](https://example.com/alpha) `code](alpha)` tail alpha")]
    public void ReaderFind_PreservesLiteralClosingBracketsAlongsideLinkDestinations(string markdown)
    {
        var preview = new PreviewPane();
        var (root, vm, _, clock, platform) = Mount(preview: preview);
        vm.SetMarkdown(markdown);
        PumpAll(platform, clock, root);
        vm.OpenFind(false);
        vm.UpdateFindQuery("alpha");
        PumpAll(platform, clock, root);
        var host = Assert.Single(ReadersOf(preview), reader => reader.Root == root);
        var segment = host.RealizedSegments().Single(item => item.Text.Contains("tail"));
        var hits = host.Selection.GetHighlights(segment.Key, segment.Text.Length).ToArray();
        Assert.Equal(2, hits.Length);
        Assert.All(hits, hit => Assert.Equal("alpha", segment.Text[hit.Start..hit.End]));
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void ReaderHighlightsRenderedMatchesAndOffersLinkActions(bool longDocument)
    {
        var preview = new PreviewPane();
        var (root, vm, window, clock, platform) = Mount(preview: preview);
        var source = "前言 **alpha** [site.example](https://target.example/alpha) alpha";
        vm.SetMarkdown(longDocument ? "---\r\ntitle: alpha\r\n---\r\n" + source + "\r\n\r\n" + new string('文', 25000) : source);
        PumpAll(platform, clock, root);
        vm.OpenFind(false);
        vm.UpdateFindQuery("alpha");
        PumpAll(platform, clock, root);
        var host = Assert.Single(ReadersOf(preview), reader => reader.Root == root);
        var segment = host.RealizedSegments().First(item => item.Text.Contains("site.example"));
        var highlights = host.Selection.GetHighlights(segment.Key, segment.Text.Length).ToList();
        Assert.Equal(2, highlights.Count);
        Assert.All(highlights, hit => Assert.Equal("alpha", segment.Text[hit.Start..hit.End]));
        Assert.Equal(!longDocument, highlights[0].Current);
        vm.CloseFind();
        PumpAll(platform, clock, root);
        Assert.Empty(host.Selection.GetHighlights(segment.Key, segment.Text.Length));
        var bounds = segment.Element!.GetBoundingClientRect();
        var glyph = segment.GetCharacterBounds(segment.Text.IndexOf("site.example", StringComparison.Ordinal) + 2);
        var point = new Point(bounds.X + glyph.X + 1, bounds.Y + glyph.Y + glyph.Height / 2);
        SendPointer(window, RawPointerEventType.Down, point, PointerButtons.Right, PointerButtons.Right);
        SendPointer(window, RawPointerEventType.Up, point, PointerButtons.Right, PointerButtons.None);
        PumpAll(platform, clock, root);
        Assert.Single(root.RootElement.CollectByClass("reader-copy"));
        Assert.Empty(root.RootElement.CollectByClass("act-block-delete"));
        string? requested = null;
        vm.LinkConfirmationRequested += (_, url) => requested = url;
        var button = root.RootElement.ByClass("reader-open").GetBoundingClientRect();
        var click = new Point(button.X + 12, button.Y + 12);
        SendPointer(window, RawPointerEventType.Down, click, PointerButtons.Left, PointerButtons.Left);
        SendPointer(window, RawPointerEventType.Up, click, PointerButtons.Left, PointerButtons.None);
        PumpAll(platform, clock, root);
        Assert.Equal("https://target.example/alpha", requested);
        Assert.Empty(root.RootElement.CollectByClass("reader-link-menu"));
    }
}
