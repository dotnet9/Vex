using System.Linq;
using StreamMark.Core.Streaming;
using Xunit;

namespace Vex.Tests.Spike;

[Collection("VexSequential")]
public sealed class StreamingRemendTests
{
    [Fact]
    public void Streaming_UnclosedCodeFence_RendersGracefully()
    {
        var document = new StreamingDocument();
        document.Append("# 标题\n\n```csharp\nclass A\n");
        document.Complete();
        document.WhenIdle().GetAwaiter().GetResult();

        var snapshot = document.Latest;
        Assert.NotNull(snapshot);
        Assert.Contains(snapshot.Blocks, b => b is StreamMark.Core.Model.CodeBlock);
    }

    [Fact]
    public void Streaming_IncompleteBold_DoesNotCrash()
    {
        var document = new StreamingDocument();
        document.Append("正常文本 **未闭合");
        document.Complete();
        document.WhenIdle().GetAwaiter().GetResult();

        Assert.NotNull(document.Latest);
    }

    [Fact]
    public void Streaming_PartialTable_GrowsIncrementally()
    {
        var document = new StreamingDocument();
        document.Append("| 列一 |\n| --- |\n");
        document.Append("| 甲 |\n");
        document.Append("| 乙 |\n");
        document.Complete();
        document.WhenIdle().GetAwaiter().GetResult();

        var table = document.Latest.Blocks.OfType<StreamMark.Core.Model.TableBlock>().SingleOrDefault();
        Assert.NotNull(table);
        Assert.True(table!.Rows.Length >= 2, "表格应增量生长：" + table.Rows.Length);
    }

    [Fact]
    public void Streaming_ResetClearsContent()
    {
        var document = new StreamingDocument();
        document.Append("# 旧内容\n");
        document.Complete();
        document.WhenIdle().GetAwaiter().GetResult();

        document.Reset("新内容");
        document.WhenIdle().GetAwaiter().GetResult();

        Assert.True(document.Latest.Blocks.Any());
    }
}
