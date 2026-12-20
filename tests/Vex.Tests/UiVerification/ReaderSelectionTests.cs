using System;
using System.IO;
using AwAUI;
using AwAUI.Headless;
using AwAUI.Platform;
using AwAUI.Render;
using AwAUI.Text;
using AwAUI.Themes.Fluent;
using AwAUI.UI;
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
    private const string Sample = "甲乙丙丁\n\n戊己庚辛壬癸\n\n子丑寅卯";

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
            Console.Error.WriteLine(error);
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

    private static string SegmentText(Element element)
    {
        var text = string.Empty;
        foreach (var child in element.Children)
        {
            if (child is TextNodeElement node) text += node.Text;
            else text += SegmentText(child);
        }
        return text;
    }

    private (UIRoot Root, WorkbenchViewModel Vm, HeadlessWindow Window, HeadlessPlatform Platform, ManualUIClock Clock) MountReader(string theme = "light")
    {
        var session = Mount(theme);
        session.Vm.SetMarkdown(Sample);
        session.Vm.SetLayout("read");
        PumpAll(session.Platform, session.Clock, session.Root);
        return (session.Root, session.Vm, session.Window, session.Platform, session.Clock);
    }

    private static Element FirstParagraph(UIRoot root) =>
        root.RootElement.CollectByClass("plain-paragraph")[0];

    private static (Point Left, Point Right) EdgePoints(Element block)
    {
        var rect = block.GetBoundingClientRect();
        return (new Point(rect.X + 2f, rect.Y + rect.Height / 2), new Point(rect.X + rect.Width - 2f, rect.Y + rect.Height / 2));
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

    private static void SendPointer(HeadlessWindow window, RawPointerEventType type, Point point, PointerButtons buttons, PointerButtons pressed)
    {
        window.SendPointer(new RawPointerEvent(type, PointerType.Mouse, 1, point, buttons, pressed, KeyModifiers.None, TimeSpan.Zero));
    }

    [Fact]
    public void SelectAll_CopiesJoinedPlainText()
    {
        var (root, vm, _, platform, clock) = MountReader();
        InstantPane.ReaderSelectionSelectAll?.Invoke();
        PumpAll(platform, clock, root);

        Assert.Equal(Sample, InstantPane.ReaderSelectionCopyQuery?.Invoke());
        Assert.Equal(3, root.RootElement.CollectByClass("instant-sel").Count);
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
        var readers = (List<ISelectionHost>)typeof(PreviewPane).GetField("_readers",
            System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance)!.GetValue(preview)!;
        var host = Assert.Single(readers.Where(reader => reader.Root == root));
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

    [Fact]
    public void EscapeKey_ClearsSelection()
    {
        var (root, vm, window, platform, clock) = MountReader();
        var (clickFrom, clickTo) = EdgePoints(FirstParagraph(root));
        SendPointer(window, RawPointerEventType.Down, clickFrom, PointerButtons.Left, PointerButtons.Left);
        SendPointer(window, RawPointerEventType.Up, clickTo, PointerButtons.Left, PointerButtons.None);
        PumpAll(platform, clock, root);
        InstantPane.ReaderSelectionSelectAll?.Invoke();
        PumpAll(platform, clock, root);
        Assert.Equal(Sample, InstantPane.ReaderSelectionCopyQuery?.Invoke());

        window.TypeKey(PhysicalKey.Escape);
        PumpAll(platform, clock, root);

        Assert.Null(InstantPane.ReaderSelectionCopyQuery?.Invoke());
        Assert.Empty(root.RootElement.CollectByClass("instant-sel"));
    }

    [Fact]
    public void DragWithinSingleBlock_SelectsWholeText()
    {
        var (root, vm, window, platform, clock) = MountReader();
        var (from, to) = EdgePoints(FirstParagraph(root));
        SendDrag(window, platform, clock, root, from, to);

        Assert.Equal("甲乙丙丁", InstantPane.ReaderSelectionCopyQuery?.Invoke());
        Assert.All(root.RootElement.CollectByClass("instant-sel"), span => Assert.Contains("甲", SegmentText(span)));
    }

    [Fact]
    public void DragAcrossBlocks_SelectionSpansBothAndCopyJoins()
    {
        var (root, vm, window, platform, clock) = MountReader();
        var first = FirstParagraph(root);
        var second = root.RootElement.CollectByClass("plain-paragraph")[1];
        var from = EdgePoints(first).Left;
        var secondRect = second.GetBoundingClientRect();
        SendDrag(window, platform, clock, root, from, new Point(secondRect.X + secondRect.Width - 2f, secondRect.Y + secondRect.Height / 2));

        var selection = InstantPane.ReaderSelectionCopyQuery?.Invoke();
        Assert.False(string.IsNullOrWhiteSpace(selection));
        Assert.Contains("甲乙丙丁", selection);

        var markedBlocks = root.RootElement.CollectByClass("instant-sel")
            .Select(span => span.Parent)
            .Distinct()
            .Count();
        Assert.True(markedBlocks >= 2, "selection should mark two blocks");
    }

    [Fact]
    public void PlainClick_ClearsSelection()
    {
        var (root, vm, window, platform, clock) = MountReader();
        InstantPane.ReaderSelectionSelectAll?.Invoke();
        PumpAll(platform, clock, root);

        var (point, other) = EdgePoints(FirstParagraph(root));
        SendPointer(window, RawPointerEventType.Down, point, PointerButtons.Left, PointerButtons.Left);
        SendPointer(window, RawPointerEventType.Up, other, PointerButtons.Left, PointerButtons.None);
        PumpAll(platform, clock, root);

        Assert.Null(InstantPane.ReaderSelectionCopyQuery?.Invoke());
        Assert.Empty(root.RootElement.CollectByClass("instant-sel"));
    }

    [Fact]
    public void ShiftClick_ExtendsFromAnchor()
    {
        var (root, vm, window, platform, clock) = MountReader();
        var first = FirstParagraph(root);
        var (from, to) = EdgePoints(first);
        SendDrag(window, platform, clock, root, from, to);

        var last = root.RootElement.CollectByClass("plain-paragraph")[2];
        var rect = last.GetBoundingClientRect();
        var extend = new Point(rect.X + rect.Width - 2f, rect.Y + rect.Height / 2);
        window.SendPointer(new RawPointerEvent(RawPointerEventType.Down, PointerType.Mouse, 1, extend, PointerButtons.Left, PointerButtons.Left, KeyModifiers.Shift, TimeSpan.Zero));
        window.SendPointer(new RawPointerEvent(RawPointerEventType.Up, PointerType.Mouse, 1, extend, PointerButtons.Left, PointerButtons.None, KeyModifiers.Shift, TimeSpan.Zero));
        PumpAll(platform, clock, root);

        var selection = InstantPane.ReaderSelectionCopyQuery?.Invoke();
        Assert.StartsWith("甲乙丙丁", selection ?? string.Empty);
        Assert.Contains("子丑寅卯", selection ?? string.Empty);
    }

    [Fact]
    public void RichMiddleBlock_GetsWashAndCopyKeepsRaw()
    {
        var document = "甲乙丙丁\n\n**戊己庚辛**带加粗\n\n子丑寅卯";
        var (root, vm, window, platform, clock) = MountReader();
        vm.SetMarkdown(document);
        vm.SetLayout("read");
        PumpAll(platform, clock, root);

        var paragraphs = root.RootElement.CollectByClass("plain-paragraph");
        Assert.True(paragraphs.Count >= 2, "plain paragraphs should render");
        var rich = root.RootElement.CollectByClass("instant-block").First(block => block.HasClass("instant-block") && !block.HasClass("plain-paragraph") && !block.HasClass("instant-heading") && !block.HasClass("plain-quote") && !block.HasClass("task-line") && !block.HasClass("plain-table"));
        var last = paragraphs.Last();
        var firstRect = paragraphs[0].GetBoundingClientRect();
        var lastRect = last.GetBoundingClientRect();
        SendDrag(window, platform, clock, root,
            new Point(firstRect.X + 2f, firstRect.Y + firstRect.Height / 2),
            new Point(lastRect.X + lastRect.Width - 2f, lastRect.Y + lastRect.Height / 2));

        var selection = InstantPane.ReaderSelectionCopyQuery?.Invoke();
        Assert.NotNull(selection);
        Assert.Contains("甲乙丙丁", selection);
        Assert.Contains("**戊己庚辛**带加粗", selection);
        Assert.Contains("子丑寅卯", selection);
        Assert.Equal("true", rich.GetAttribute("data-selected"));
    }

    [Fact]
    public async Task CtrlC_CopiesSelectionToClipboard()
    {
        var (root, vm, window, platform, clock) = MountReader();
        InstantPane.ReaderSelectionSelectAll?.Invoke();
        PumpAll(platform, clock, root);

        window.TypeKey(PhysicalKey.KeyC, KeyModifiers.Control);
        PumpAll(platform, clock, root);

        var clipboard = root.Input.Clipboard ?? throw new InvalidOperationException("clipboard unavailable");
        var text = await clipboard.GetTextAsync();
        Assert.Equal(Sample, text);
    }

    [Fact]
    public void SequentialSelections_EachCopyReflectsLatestSelection()
    {
        var (root, vm, window, platform, clock) = MountReader();
        var paragraphs = root.RootElement.CollectByClass("plain-paragraph");
        Assert.True(paragraphs.Count >= 3);

        var (from0, to0) = EdgePoints(paragraphs[0]);
        SendDrag(window, platform, clock, root, from0, to0);
        Assert.Equal("甲乙丙丁", InstantPane.ReaderSelectionCopyQuery?.Invoke());

        var (from1, to1) = EdgePoints(paragraphs[1]);
        SendDrag(window, platform, clock, root, from1, to1);
        Assert.Equal("戊己庚辛壬癸", InstantPane.ReaderSelectionCopyQuery?.Invoke());

        var last = root.RootElement.CollectByClass("plain-paragraph")[2];
        var (from2, to2) = EdgePoints(last);
        SendDrag(window, platform, clock, root, from2, to2);
        Assert.Equal("子丑寅卯", InstantPane.ReaderSelectionCopyQuery?.Invoke());
    }

    [Fact]
    public void Selection_CoexistsWithTypographyScopes()
    {
        var (root, vm, _, platform, clock) = MountReader();
        vm.SetTypography("GeekBlack");
        PumpAll(platform, clock, root);
        InstantPane.ReaderSelectionSelectAll?.Invoke();
        PumpAll(platform, clock, root);

        var reader = root.RootElement.ByClass("instant-pane-root");
        Assert.Equal("GeekBlack", reader.GetAttribute("data-typography"));
        Assert.Equal(3, root.RootElement.CollectByClass("instant-sel").Count);

        vm.SetTypography("InkBlack");
        PumpAll(platform, clock, root);
        Assert.Equal("InkBlack", reader.GetAttribute("data-typography"));
        Assert.Equal(3, root.RootElement.CollectByClass("instant-sel").Count);
    }

    [Fact]
    public void Selection_CoexistsWithSearchHitsInOtherBlocks()
    {
        var (root, vm, window, platform, clock) = MountReader();
        var first = FirstParagraph(root);
        var (from, to) = EdgePoints(first);
        SendDrag(window, platform, clock, root, from, to);

        vm.OpenFind(false);
        vm.UpdateFindQuery("戊己庚");
        PumpAll(platform, clock, root);

        Assert.NotEmpty(root.RootElement.CollectByClass("instant-sel"));
        Assert.NotEmpty(root.RootElement.CollectByClass("instant-hit"));
    }
}
