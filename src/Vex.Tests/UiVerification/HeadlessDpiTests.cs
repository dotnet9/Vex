using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using AwAUI;
using AwAUI.Text.Testing;
using AwAUI.UI;
using Xunit;

namespace Vex.Tests.UiVerification;

internal static class DpiExtensions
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
public sealed class HeadlessDpiTests
{
    private static Element MountAt(float scale, float width, float height)
    {
        var pipeline = new RenderPipeline(new TestTextEngine());
        pipeline.AddStyleSheet(".panel { width: 200px; height: 100px; }", "test.css");
        pipeline.SetViewport(new Size(width, height), scale);
        var root = new UIRoot { Pipeline = pipeline };
        root.Mount(new LambdaComponent
        {
            Render = () => new Div { Id = "panel", Class = "panel" },
        });
        for (var i = 0; i < 10 && root.NeedsFrame; i++)
        {
            root.RunFrame();
        }
        return root.RootElement.ById("panel");
    }

    private sealed class LambdaComponent : Component
    {
        public Func<Node> Render { get; set; } = () => new Fragment();

        protected override Node Build() => Render();
    }


    [Fact]
    public void ScaleOne_KeepsLogicalPixels()
    {
        var panel = MountAt(1, 400, 300);
        Assert.Equal(200, panel.BoundingRect.Width);
        Assert.Equal(100, panel.BoundingRect.Height);
    }

    [Fact]
    public void ScaleTwo_LayoutStaysLogicalSize()
    {
        var panel = MountAt(2, 400, 300);
        Assert.Equal(200, panel.BoundingRect.Width);
        Assert.Equal(100, panel.BoundingRect.Height);
    }

    [Fact]
    public void ScaleSwitch_DoesNotShiftLogicalLayout()
    {
        var atOne = MountAt(1, 400, 300).BoundingRect;
        var atTwo = MountAt(2, 400, 300).BoundingRect;
        Assert.Equal(atOne.Width, atTwo.Width);
        Assert.Equal(atOne.Height, atTwo.Height);
    }
}
