using System;
using System.IO;
using System.Linq;
using AwA.Arc;
using AwAUI;
using AwAUI.Headless;
using AwAUI.Imaging;
using AwAUI.Platform;
using AwAUI.Render;
using AwAUI.Text;
using AwAUI.Themes.Fluent;
using AwAUI.UI;
using Vex;
using Vex.Modules.Appearance.Services;
using Vex.Modules.Workspace.Services;
using Vex.Services;
using Vex.Modules.Workspace.ViewModels;
using Vex.Modules.Workspace.Views.Workbench;
using StreamMark.AwAUI;
using StreamMark.AwAUI.Extensions;
using Xunit;

namespace Vex.Tests.UiVerification;

[Collection("VexSequential")]
public sealed class MermaidGalleryTests : IDisposable
{
    private readonly DirectoryInfo _directory;
    private IDisposable? _session;

    public MermaidGalleryTests()
    {
        _directory = Directory.CreateTempSubdirectory("vex-mermaid-gallery-");
        ArcTheme.Register();
    }

    public void Dispose()
    {
        _session?.Dispose();
        TestDirectory.Delete(_directory);
    }

    private sealed class Preview(PreviewPane pane) : Application
    {
        public override void OnFrameworkInitializationCompleted()
        {
            ((SingleViewApplicationLifetime)Lifetime!).MainView = pane;
        }
    }

    private static string GalleryMarkdown()
    {
        var path = Path.Combine(AppContext.BaseDirectory, "docs", "samples", "Mermaid 图表图鉴.md");
        Assert.True(File.Exists(path), "gallery document missing: " + path);
        return File.ReadAllText(path);
    }

    [Fact]
    public void Gallery_RendersAllThirtyThreeFamiliesWithoutErrors()
    {
        var store = new DocumentStore();
        var files = new FileTreeService(store);
        var theme = new ThemeService();
        theme.SetPalette("indigo");
        var vm = new WorkbenchViewModel(store, files, new I18nService(),
            new RecentFilesService(Path.Combine(_directory.FullName, "recent.json")),
            new AutoSaveDraftService(Path.Combine(_directory.FullName, "drafts")),
            theme, new WorkspaceRootsService(files),
            new TypographyService(Path.Combine(AppContext.BaseDirectory, "Styles", "typography-themes.json")),
            new AttachmentService());
        var markdown = GalleryMarkdown();
        var fenceCount = CountFences(markdown);
        Assert.Equal(33, fenceCount);
        vm.SetMarkdown(markdown);
        var templates = new DocumentTemplates(Path.Combine(AppContext.BaseDirectory, "Templates"), Path.Combine(_directory.FullName, "templates"));
        var pane = new PreviewPane { Vm = vm };
        var captureMode = Environment.GetEnvironmentVariable("VEX_MERMAID_CAPTURE") is { Length: > 0 };
        var platform = new HeadlessPlatform { DefaultScale = 1 };
        var window = (HeadlessWindow)platform.CreateWindow(new WindowOptions { Size = captureMode ? new Size(1280, 20000) : new Size(1280, 900) });
        using var renderer = new SoftwareRenderBackend();
        var clock = new ManualUIClock();
        var fonts = new FontCollection { SystemFonts = SystemFonts.Default };
        UIRoot? root = null;
        var lifetime = new SingleViewApplicationLifetime(window, platform, renderer, new DefaultTextEngine(fonts))
        {
            HostConfiguring = host =>
            {
                root = host.Root;
                root.Clock = clock;
                host.UseFluentTheme();
                ArcTheme.Attach(host.Root);
            }
        };
        _session = lifetime.Attach(new Preview(pane), []);
        Assert.NotNull(root);
        void Pump()
        {
            try
            {
                clock.Advance(platform.FrameInterval);
            }
            catch (InvalidOperationException error)
            {
                Console.Error.WriteLine($"[MermaidGallery] clock tick raced with reschedule: {error.Message}");
            }
            platform.RunFrame();
            root!.RunFrame();
        }

        for (var frame = 0; frame < 30; frame++) Pump();
        vm.SetLayout("read");
        for (var frame = 0; frame < 30; frame++) Pump();

        var rendered = false;
        for (var second = 0; second < 150 && !rendered; second++)
        {
            var deadline = DateTime.UtcNow.AddSeconds(1);
            while (DateTime.UtcNow < deadline && !rendered)
            {
                Pump();
                rendered = root.RootElement.CollectByClass("md-diagram").Count == fenceCount;
            }
            if (!rendered && second % 10 == 9)
            {
                var errors = root.RootElement.CollectByClass("md-diagram-error");
                Console.WriteLine($"[GALLERY] t={second + 1}s rendered={root.RootElement.CollectByClass("md-diagram").Count}/{fenceCount} errors={errors.Count}");
                foreach (var error in errors.Take(12)) Console.WriteLine("[GALLERY-ERR] " + error.TextContent);
            }
        }
        Assert.True(rendered, $"diagrams rendered {root.RootElement.CollectByClass("md-diagram").Count}/{fenceCount}");
        Assert.Empty(root.RootElement.CollectByClass("md-diagram-error"));

        var captureDir = Environment.GetEnvironmentVariable("VEX_MERMAID_CAPTURE");
        if (captureDir is not { Length: > 0 }) return;
        Directory.CreateDirectory(captureDir);
        var rects = new System.Collections.Generic.List<string>();
        foreach (var diagram in root.RootElement.CollectByClass("md-diagram"))
        {
            var r = diagram.GetBoundingClientRect();
            rects.Add($"{{\"x\":{r.X:F0},\"y\":{r.Y:F0},\"w\":{r.Width:F0},\"h\":{r.Height:F0}}}");
        }
        File.WriteAllText(Path.Combine(captureDir, "rects.json"), "[" + string.Join(",", rects) + "]");
        PngCodec.Save(window.Framebuffer!, Path.Combine(captureDir, "full.png"));
    }

    private static MarkdownView? Readers(PreviewPane pane, UIRoot root)
    {
        var field = typeof(PreviewPane).GetField("_readers",
            System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance);
        var readers = field?.GetValue(pane) as System.Collections.IEnumerable;
        if (readers is null) return null;
        foreach (var reader in readers)
        {
            if (reader is MarkdownView view && view.Root == root) return view;
        }
        return null;
    }

    internal static int CountFences(string markdown)
    {
        var count = 0;
        var index = 0;
        while ((index = markdown.IndexOf("```mermaid", index, StringComparison.Ordinal)) >= 0)
        {
            count++;
            index += 10;
        }
        return count;
    }

    internal static System.Collections.Generic.List<int> FenceOffsets(string markdown)
    {
        var offsets = new System.Collections.Generic.List<int>();
        var index = 0;
        while ((index = markdown.IndexOf("```mermaid", index, StringComparison.Ordinal)) >= 0)
        {
            offsets.Add(index);
            index += 10;
        }
        return offsets;
    }

    private static System.Collections.Generic.List<string> FamilyNames(string markdown)
    {
        var names = new System.Collections.Generic.List<string>();
        foreach (var line in markdown.Split('\n'))
        {
            if (line.StartsWith("## ")) names.Add(line[3..].Trim());
        }
        return names;
    }

    private static string Sanitize(string name)
    {
        var chars = name.Where(char.IsLetterOrDigit).Take(24).ToArray();
        return chars.Length == 0 ? "family" : new string(chars);
    }
}
