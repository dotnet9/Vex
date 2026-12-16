using System;
using System.Collections.Generic;
using System.Linq;
using AwAUI;
using AwAUI.Controls;
using AwAUI;
using AwAUI.Text.Testing;
using AwAUI.UI;
using Xunit;

namespace Vex.Tests.Spike;

[Collection("VexSequential")]
public sealed class EditorFillLayoutTests
{
    private sealed class LambdaComponent : Component
    {
        public Func<Node> Render { get; set; } = () => new Fragment();

        protected override Node Build() => Render();
    }

    private static Element MountAndFind(string css)
    {
        var pipeline = new RenderPipeline(new TestTextEngine());
        pipeline.AddStyleSheet(css, "test.css");
        pipeline.SetViewport(new Size(400, 300), 1);
        var root = new UIRoot { Pipeline = pipeline };
        root.Mount(new LambdaComponent
        {
            Render = () => new Div
            {
                Id = "pane",
                Class = "pane",
                Children = [new TextBox { Id = "ed", Class = "editor", AcceptsReturn = true }],
            },
        });
        for (var i = 0; i < 10 && root.NeedsFrame; i++)
        {
            root.RunFrame();
        }
        return root.RootElement.ById("ed");
    }

    [Fact]
    public void FlexGrowWrapperAndTextareaHeight_Fills()
    {
        var editor = MountAndFind(
            ".pane { display: flex; flex-direction: column; height: 300px; } "
            + ".editor { display: flex; flex-direction: column; flex-grow: 1; flex-shrink: 1; flex-basis: 0px; } "
            + ".editor textarea { flex-grow: 1; flex-shrink: 1; flex-basis: 0px; min-height: 0px; width: 100%; }");
        var wrapper = editor.Parent;
        Console.WriteLine("[EDITFILL] flex wrapper=" + wrapper.BoundingRect.ToString()
            + " tag=" + wrapper.Tag + " classes=" + string.Join(",", wrapper.Classes) 
            + " textarea-classes=" + string.Join(",", editor.Classes));
        Console.WriteLine("[EDITFILL] pane=" + wrapper.Parent.BoundingRect.ToString());
        Assert.Equal(300, wrapper.BoundingRect.Height);
        Assert.Equal(300, editor.BoundingRect.Height);
    }
}
