using System;
using System.IO;
using System.Linq;
using System.Reflection;
using AwA.Arc;
using AwAUI;
using AwAUI.Text.Testing;
using AwAUI.UI;
using StreamMark.AwAUI;
using StreamMark.AwAUI.Themes;
using Vex.Tests.UiVerification;
using Xunit;

namespace Vex.Tests.Spike;

[Collection("VexSequential")]
public sealed class MarkdownControlSpikeTests : IDisposable
{
    private const string Sample = "# 排版尖峰\n\n段落正文，用于热更与选择探针。[链接](https://example.com)\n";

    private readonly string _root;

    public MarkdownControlSpikeTests()
    {
        _root = Path.Combine(Path.GetTempPath(), "vex-markdown-spike", Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(_root);
    }

    public void Dispose()
    {
        try
        {
            Directory.Delete(_root, recursive: true);
        }
        catch (Exception error)
        {
            Console.Error.WriteLine($"[MarkdownControlSpike] {error.Message}");
        }
    }

    private static (UIRoot Root, Markdown Markdown) MountMarkdown(string text, float fontSize)
    {
        var renderPipeline = new RenderPipeline(new TestTextEngine());
        var stylesDirectory = Path.Combine(AppContext.BaseDirectory, "Styles");
        foreach (var css in Directory.GetFiles(stylesDirectory, "*.css"))
        {
            renderPipeline.AddStyleSheet(File.ReadAllText(css), Path.GetFileName(css));
        }
        renderPipeline.SetViewport(new Size(1180, 760), 1);
        var root = new UIRoot { Pipeline = renderPipeline };
        using var documentPipeline = new Vex.Modules.Workspace.Services.DocumentMarkdownPipeline();
        var markdown = new Markdown { Text = text, FontSize = fontSize, Services = documentPipeline.Services };
        root.Mount(markdown);
        PumpAll(root);
        return (root, markdown);
    }

    private static void PumpAll(UIRoot root)
    {
        for (var i = 0; i < 12; i++)
        {
            root.RunFrame();
        }
    }

    private static string DumpTree(UIRoot root)
    {
        var lines = new System.Collections.Generic.List<string>();
        void Walk(Element element, int depth)
        {
            var attrs = string.Join(";", element.Attributes.Select(pair => pair.Key + "=" + pair.Value));
            lines.Add($"{new string(' ', depth * 2)}<{element.Tag} class=\"{element.GetAttribute("class")}\" style=\"{element.GetAttribute("style")}\" attrs=[{attrs}] text=\"{element.TextContent}\" rect={element.BoundingRect.Height:0.0}>");
            foreach (var child in element.Children)
            {
                Walk(child, depth + 1);
            }
        }
        Walk(root.RootElement, 0);
        return string.Join("\n", lines);
    }

    [Fact]
    public void Spike_MarkdownParameterHotReload()
    {
        var (root, markdown) = MountMarkdown(Sample, 16);
        var viewBefore = markdown.View;
        Assert.NotNull(viewBefore);
        var elementBefore = root.RootElement.Children[0];
        var heightBefore = elementBefore.BoundingRect.Height;
        var dumpBefore = DumpTree(root);

        markdown.Text = "# 换掉的标题\n\n完全不同的正文内容。";
        markdown.FontSize = 24;
        var darkTheme = StreamMarkTheme.Dark with { LinkForeground = AwAUI.Color.Parse("#ff0000") };
        markdown.View!.Theme = darkTheme;
        PumpAll(root);

        var elementAfter = root.RootElement.Children[0];
        var heightAfter = elementBefore.BoundingRect.Height;
        var dumpAfter = DumpTree(root);

        Console.WriteLine("[SPIKE1] identity same: " + ReferenceEquals(elementBefore, elementAfter));
        Console.WriteLine("[SPIKE1] height " + heightBefore.ToString("0.0") + " -> " + heightAfter.ToString("0.0"));
        Console.WriteLine("[SPIKE1] tree identical: " + (dumpBefore == dumpAfter));
        Console.WriteLine("[SPIKE1] view identity: " + ReferenceEquals(viewBefore, markdown.View));
        Console.WriteLine("[SPIKE1] tree before:\n" + dumpBefore);

        Assert.True(ReferenceEquals(elementBefore, elementAfter), "参数变更引发重挂");
        Assert.Equal(heightBefore, heightAfter, 0.5f);
        Assert.Equal(dumpBefore, dumpAfter);
    }

    [Fact]
    public void Spike_SelectionSurfaceAndCleanup()
    {
        var (root, markdown) = MountMarkdown(Sample, 16);
        var view = markdown.View;
        Assert.NotNull(view);

        Console.WriteLine("[SPIKE2] View type: " + view!.GetType().FullName);
        Console.WriteLine("[SPIKE2] Selection type: " + view.Selection?.GetType().FullName);
        foreach (var type in new[] { view.Selection?.GetType(), view.SelectionController?.GetType() })
        {
            if (type is null) continue;
            foreach (var member in type.GetMembers(BindingFlags.Public | BindingFlags.Instance))
            {
                if (member.MemberType is MemberTypes.Property or MemberTypes.Method)
                {
                    Console.WriteLine("[SPIKE2]   " + type.Name + "." + member.Name);
                }
            }
        }

        Vex.Services.MarkdownSelectionInterop.EndStalePress(view, null);
        Console.WriteLine("[SPIKE2] EndStalePress survived without press");
        PumpAll(root);
    }

    [Fact]
    public void Spike_RuntimeStylesheetInjection()
    {
        var renderPipeline = new RenderPipeline(new TestTextEngine());
        renderPipeline.AddStyleSheet(".typo-probe { font-size: 12px; }", "spike-base.css");
        var root = new UIRoot { Pipeline = renderPipeline };
        root.Mount(new StyleProbe());
        PumpAll(root);
        var probe = root.RootElement.ByClass("typo-probe");
        var heightBefore = probe.BoundingRect.Height;

        renderPipeline.AddStyleSheet(".typo-probe { font-size: 30px; }", "spike-inject.css");
        PumpAll(root);
        var heightAfter = probe.BoundingRect.Height;

        Console.WriteLine("[SPIKE3] height " + heightBefore.ToString("0.0") + " -> " + heightAfter.ToString("0.0"));
        Assert.True(heightAfter > heightBefore + 5, "运行时 AddStyleSheet 未触发生效");
    }

    private sealed class StyleProbe : Component
    {
        protected override Node Build()
        {
            return new Div
            {
                Class = "typo-probe",
                Children = [new Text("探针正文")],
            };
        }
    }
}
