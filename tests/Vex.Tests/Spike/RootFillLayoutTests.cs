using System;
using System.Collections.Generic;
using System.Linq;
using AwAUI;
using AwAUI.Text.Testing;
using AwAUI.UI;
using Xunit;

namespace Vex.Tests.Spike;

internal static class RootFillExtensions
{
    public static Element ById(this Element root, string id)
    {
        var stack = new Stack<Element>();
        for (var i = root.Children.Count - 1; i >= 0; i--) stack.Push(root.Children[i]);
        while (stack.Count > 0)
        {
            var e = stack.Pop();
            if (e.Id == id) return e;
            for (var i = e.Children.Count - 1; i >= 0; i--) stack.Push(e.Children[i]);
        }
        throw new InvalidOperationException("元素不存在：" + id);
    }
}

[Collection("VexSequential")]
public sealed class RootFillLayoutTests
{
    private const string ChildrenCss =
        ".tb { height: 40px; } .frame { flex-grow: 1; flex-shrink: 1; flex-basis: 0px; min-height: 0px; } .sb { height: 28px; }";

    private const string RootBody =
        ".ws-root { display: flex; flex-direction: column; height: 100%; }";

    private sealed class LambdaComponent : Component
    {
        public Func<Node> Render { get; set; } = () => new Fragment();

        protected override Node Build() => Render();
    }

    private static UIRoot MountRoot(Size initialViewport)
    {
        var pipeline = new RenderPipeline(new TestTextEngine());
        pipeline.AddStyleSheet(RootBody + " " + ChildrenCss, "test.css");
        pipeline.SetViewport(initialViewport, 1);
        var root = new UIRoot { Pipeline = pipeline };
        root.Mount(new LambdaComponent
        {
            Render = () => new Div
            {
                Id = "ws",
                Class = "ws-root",
                Children =
                [
                    new Div { Id = "tb", Class = "tb" },
                    new Div { Id = "frame", Class = "frame" },
                    new Div { Id = "sb", Class = "sb" },
                ],
            },
        });
        for (var i = 0; i < 10 && root.NeedsFrame; i++)
        {
            root.RunFrame();
        }
        return root;
    }

    private static Element Ws(UIRoot root) => root.RootElement.ById("ws");

    private static Element Frame(UIRoot root) => root.RootElement.ById("frame");

    [Fact]
    public void ZeroViewportAtMount_ThenResize_Height100VhRecovers()
    {
        var pipeline = new RenderPipeline(new TestTextEngine());
        pipeline.AddStyleSheet(
            ".ws-root { display: flex; flex-direction: column; height: 100vh; } " + ChildrenCss,
            "test.css");
        pipeline.SetViewport(new Size(0, 0), 1);
        var root = new UIRoot { Pipeline = pipeline };
        root.Mount(new LambdaComponent
        {
            Render = () => new Div
            {
                Id = "ws",
                Class = "ws-root",
                Children =
                [
                    new Div { Id = "tb", Class = "tb" },
                    new Div { Id = "frame", Class = "frame" },
                    new Div { Id = "sb", Class = "sb" },
                ],
            },
        });
        root.RunFrame();
        pipeline.SetViewport(new Size(400, 300), 1);
        for (var i = 0; i < 10 && root.NeedsFrame; i++)
        {
            root.RunFrame();
        }
        var ws = root.RootElement.ById("ws").BoundingRect;
        Console.WriteLine($"[LAYOUT] zero-then-resize vh ws={ws.Height}");
        Assert.Equal(300, ws.Height);
        Assert.Equal(232, root.RootElement.ById("frame").BoundingRect.Height);
    }

    [Fact]
    public void CorrectViewportAtMount_Height100PercentFills()
    {
        var root = MountRoot(new Size(400, 300));
        Assert.Equal(300, Ws(root).BoundingRect.Height);
        Assert.Equal(232, Frame(root).BoundingRect.Height);
    }

    [Fact]
    public void ZeroViewportAtMount_ThenResize_Height100VhRecovers()
    {
        var pipeline = new RenderPipeline(new TestTextEngine());
        pipeline.AddStyleSheet(
            ".ws-root { display: flex; flex-direction: column; height: 100vh; } " + ChildrenCss,
            "test.css");
        pipeline.SetViewport(new Size(0, 0), 1);
        var root = new UIRoot { Pipeline = pipeline };
        root.Mount(new LambdaComponent
        {
            Render = () => new Div
            {
                Id = "ws",
                Class = "ws-root",
                Children =
                [
                    new Div { Id = "tb", Class = "tb" },
                    new Div { Id = "frame", Class = "frame" },
                    new Div { Id = "sb", Class = "sb" },
                ],
            },
        });
        root.RunFrame();
        pipeline.SetViewport(new Size(400, 300), 1);
        for (var i = 0; i < 10 && root.NeedsFrame; i++)
        {
            root.RunFrame();
        }
        var ws = root.RootElement.ById("ws").BoundingRect;
        Console.WriteLine($"[LAYOUT] zero-then-resize vh ws={ws.Height}");
        Assert.Equal(300, ws.Height);
        Assert.Equal(232, root.RootElement.ById("frame").BoundingRect.Height);
    }

    [Fact]
    public void CorrectViewportAtMount_Height100PercentFills()
    {
        var root = MountRoot(new Size(400, 300));
        Assert.Equal(300, Ws(root).BoundingRect.Height);
        Assert.Equal(232, Frame(root).BoundingRect.Height);
    }

    [Fact]
    public void ZeroViewportAtMount_ThenResize_HeightRecovers()
    {
        var root = MountRoot(new Size(0, 0));
        Assert.Equal(0, Ws(root).BoundingRect.Height);
        for (var i = 0; i < 10 && root.NeedsFrame; i++)
        {
            root.RunFrame();
        }
        Assert.Equal(300, Ws(root).BoundingRect.Height);
        Assert.Equal(232, Frame(root).BoundingRect.Height);
    }
}
