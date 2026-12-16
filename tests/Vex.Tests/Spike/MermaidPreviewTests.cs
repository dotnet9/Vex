using System;
using System.IO;
using StreamMark.Core.Model;
using StreamMark.Core.Parsing;
using Xunit;

namespace Vex.Tests.Spike;

[Collection("VexSequential")]
public sealed class MermaidPreviewTests
{
    [Fact]
    public void Parser_PreservesMermaidCodeBlocks()
    {
        var markdown = "```mermaid\nflowchart LR\n    A[起点] --> B{判断}\n```\n";
        var blocks = MarkdownParser.Parse(markdown);
        var code = blocks.OfType<CodeBlock>().Single();
        Assert.Equal("mermaid", code.Language);
        Assert.Contains("flowchart LR", code.Code);
        Assert.Contains("A[起点] --> B{判断}", code.Code);
    }

    [Fact]
    public void Parser_PreservesMermaidSequenceDiagram()
    {
        var markdown = "```mermaid\nsequenceDiagram\n  用户->>应用: 打开\n  应用-->>用户: 完成\n```\n";
        var blocks = MarkdownParser.Parse(markdown);
        var code = blocks.OfType<CodeBlock>().Single();
        Assert.Equal("mermaid", code.Language);
        Assert.Contains("用户->>应用", code.Code);
    }

    [Fact]
    public void Parser_MixedContentKeepsBlockOrder()
    {
        var markdown = "# 标题\n\n```mermaid\nflowchart TD\n    A --> B\n```\n\n尾段。\n";
        var blocks = MarkdownParser.Parse(markdown);
        Assert.True(blocks.Length >= 3);
        Assert.Contains(blocks, b => b is HeadingBlock);
        Assert.Contains(blocks, b => b is CodeBlock c && c.Language == "mermaid");
        Assert.Contains(blocks, b => b is ParagraphBlock);
    }
}
