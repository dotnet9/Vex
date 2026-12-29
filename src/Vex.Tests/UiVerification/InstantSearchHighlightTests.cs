using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using AwAUI;
using AwAUI.Text.Testing;
using AwAUI.UI;
using Vex.Modules.Appearance.Services;
using Vex.Modules.Workspace.Services;
using Vex.Modules.Workspace.ViewModels;
using Vex.Modules.Workspace.Views.Workbench;
using Vex.Services;
using Xunit;

namespace Vex.Tests.UiVerification;

[Collection("VexSequential")]
public sealed class InstantSearchHighlightTests : IDisposable
{
    private const string Sample =
        "# Alpha release\n\nplain alpha paragraph with alpha inside\n";

    private readonly string _workspaceRoot;

    public InstantSearchHighlightTests()
    {
        _workspaceRoot = Path.Combine(Path.GetTempPath(), "vex-instant-search", Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(_workspaceRoot);
    }

    public void Dispose()
    {
        try
        {
            Directory.Delete(_workspaceRoot, recursive: true);
        }
        catch (Exception error)
        {
            Console.Error.WriteLine($"[InstantSearchHighlightTests] {error}");
        }
    }

    private (UIRoot Root, WorkbenchViewModel Vm) MountWorkbench()
    {
        var pipeline = new RenderPipeline(new TestTextEngine());
        var stylesDirectory = Path.Combine(AppContext.BaseDirectory, "Styles");
        foreach (var css in Directory.GetFiles(stylesDirectory, "*.css"))
        {
            pipeline.AddStyleSheet(File.ReadAllText(css), Path.GetFileName(css));
        }
        pipeline.SetViewport(new Size(1180, 760), 1);
        var root = new UIRoot { Pipeline = pipeline };

        var store = new DocumentStore();
        var files = new FileTreeService(store);
        var vm = new WorkbenchViewModel(
            store,
            files,
            new I18nService(),
            new RecentFilesService(Path.Combine(_workspaceRoot, "recent.json")),
            new AutoSaveDraftService(Path.Combine(_workspaceRoot, "drafts")),
            new ThemeService(),
            new WorkspaceRootsService(files),
            new TypographyService(Path.Combine(stylesDirectory, "typography-themes.json")),
            new AttachmentService());
        vm.ThemeService.Set("light");

        root.Mount(new WorkbenchView { Vm = vm });
        vm.SetLayout("instant");
        PumpAll(root);
        return (root, vm);
    }

    private static void PumpAll(UIRoot root)
    {
        for (var i = 0; i < 10; i++)
        {
            root.RunFrame();
        }
    }

    private static Element? OwnerBlock(Element root, Element span, string blockClass)
    {
        for (var current = span; current is not null; current = current.Parent)
        {
            if (current.Classes.Contains(blockClass)) return current;
        }
        return null;
    }

    [Fact]
    public void WithoutQuery_PlainBlocksRenderWithoutHitSpans()
    {
        var (root, vm) = MountWorkbench();
        vm.SetMarkdown(Sample);
        PumpAll(root);

        Assert.Empty(root.RootElement.CollectByClass("instant-hit"));
        Assert.Single(root.RootElement.CollectByClass("heading-label"));
        Assert.Single(root.RootElement.CollectByClass("plain-paragraph"));
    }

    [Fact]
    public void WithQuery_PlainBlocksSplitIntoHitSpansPerMatch()
    {
        var (root, vm) = MountWorkbench();
        vm.SetMarkdown(Sample);
        PumpAll(root);
        vm.OpenFind(false);
        vm.UpdateFindQuery("alpha");
        PumpAll(root);

        var spans = root.RootElement.CollectByClass("instant-hit");
        Assert.Equal(3, spans.Count);
        Assert.Single(root.RootElement.CollectByClass("instant-hit-current"));

        var current = root.RootElement.CollectByClass("instant-hit-current")[0];
        var headingBlock = OwnerBlock(root.RootElement, current, "instant-heading");
        Assert.NotNull(headingBlock);
        Assert.Equal("true", headingBlock!.GetAttribute("data-located"));
    }

    [Fact]
    public void StepFind_MovesCurrentEmphasisAcrossBlocks()
    {
        var (root, vm) = MountWorkbench();
        vm.SetMarkdown(Sample);
        PumpAll(root);
        vm.OpenFind(false);
        vm.UpdateFindQuery("alpha");
        PumpAll(root);
        vm.StepFind(false);
        PumpAll(root);

        var spans = root.RootElement.CollectByClass("instant-hit");
        Assert.Equal(3, spans.Count);
        var current = Assert.Single(root.RootElement.CollectByClass("instant-hit-current"));
        var paragraphBlock = OwnerBlock(root.RootElement, current, "plain-paragraph");
        Assert.NotNull(paragraphBlock);
        Assert.Null(OwnerBlock(root.RootElement, current, "instant-heading"));
        Assert.Equal("true", paragraphBlock!.GetAttribute("data-located"));
    }

    [Fact]
    public void CloseFind_RemovesHitSpansAndRestoresPlainText()
    {
        var (root, vm) = MountWorkbench();
        vm.SetMarkdown(Sample);
        PumpAll(root);
        vm.OpenFind(false);
        vm.UpdateFindQuery("alpha");
        PumpAll(root);
        Assert.NotEmpty(root.RootElement.CollectByClass("instant-hit"));
        vm.CloseFind();
        PumpAll(root);

        Assert.Empty(root.RootElement.CollectByClass("instant-hit"));
        Assert.Single(root.RootElement.CollectByClass("heading-label"));
        Assert.Single(root.RootElement.CollectByClass("plain-paragraph"));
    }

    [Fact]
    public void RichInlineBlocks_KeepBlockLevelLocationWithoutHitSpans()
    {
        const string document = "rich **alpha** block with alpha inside\n";
        var (root, vm) = MountWorkbench();
        vm.SetMarkdown(document);
        PumpAll(root);
        vm.OpenFind(false);
        vm.UpdateFindQuery("alpha");
        PumpAll(root);

        Assert.Empty(root.RootElement.CollectByClass("instant-hit"));
        var located = root.RootElement.CollectByClass("instant-block")
            .Where(item => item.GetAttribute("data-located") == "true")
            .ToList();
        Assert.Single(located);
    }
}
