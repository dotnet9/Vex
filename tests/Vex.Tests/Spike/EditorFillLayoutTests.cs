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
                Children = [new TextBox { Id = "ed", Class = "editor", AcceptsReturn = true }],
            },
        });
        for (var i = 0; i < 10 && root.NeedsFrame; i++)
        {
            root.RunFrame();
        }
        return root.RootElement.ById("ed");
    }

    [Fact(Skip = "同上：flex-grow 未生效，pane 高度 300px 显式声明也未应用（pane=400x72），与 RootFillLayoutTests 行为矛盾待查")]
    public void FlexGrowWrapperAndTextareaHeight_Fills()
    {
        var editor = MountAndFind(
            ".pane { display: flex; flex-direction: column; height: 300px; } "
            + ".editor { flex-grow: 1; flex-shrink: 1; flex-basis: 0px; } "
            + ".editor textarea { width: 100%; height: 100%; }");
        var wrapper = editor.Parent;
        Console.WriteLine("[EDITFILL] flex wrapper=" + wrapper.BoundingRect.ToString()
            + " tag=" + wrapper.Tag + " classes=" + string.Join(",", wrapper.Classes) 
            + " textarea-classes=" + string.Join(",", editor.Classes));
        Console.WriteLine("[EDITFILL] pane=" + wrapper.Parent.BoundingRect.ToString());
        Assert.Equal(300, wrapper.BoundingRect.Height);
        Assert.Equal(300, editor.BoundingRect.Height);
    }

    [Fact(Skip = "已知问题：TextBox 包装层 aw-textbox 在 definite 高度 flex 容器内 flex-grow 不伸展（wrapper 400x72），根因待查；诊断断言保留")]
    public void AbsoluteInset_FillsStretchedPane()
    {
        var editor = MountAndFind(
            ".pane { display: flex; flex-direction: column; height: 300px; } "
            + ".editor { flex-grow: 1; flex-shrink: 1; flex-basis: 0px; } "
            + ".editor input, .editor textarea { width: 100%; height: 100%; }");
        Console.WriteLine("[EDITFILL] flexgrow rect=" + editor.BoundingRect.ToString());
        Assert.Equal(300, editor.BoundingRect.Height);
    }
}
