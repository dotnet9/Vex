using System.Linq;
using Vex.Core.Mermaid;
using Xunit;

namespace Vex.Core.Tests;

public sealed class MermaidCatalogTests
{
    [Fact]
    public void Items_HasThirtyThreeDiagrams()
    {
        Assert.Equal(33, MermaidCatalog.Items.Count);
    }

    [Fact]
    public void Items_HaveUniqueKeys()
    {
        var keys = MermaidCatalog.Items.Select(item => item.Key).ToList();
        Assert.Equal(keys.Count, keys.Distinct().Count());
    }

    [Fact]
    public void Groups_MatchPrototypeOrdering()
    {
        Assert.Equal(
            ["过程与行为", "计划与演进", "结构与关系", "数据与比较", "结构与流程扩展"],
            MermaidCatalog.Groups);
    }

    [Fact]
    public void Snippet_WrapsSourceInMermaidFence()
    {
        var snippet = MermaidCatalog.Snippet("flowchart");
        Assert.StartsWith("\n\n```mermaid\n", snippet, StringComparison.Ordinal);
        Assert.EndsWith("\n```\n\n", snippet, StringComparison.Ordinal);
        Assert.Contains("flowchart LR", snippet);
    }

    [Fact]
    public void Snippet_UnknownKeyFallsBackToFirst()
    {
        var snippet = MermaidCatalog.Snippet("不存在");
        Assert.Contains(MermaidCatalog.Items[0].Source, snippet);
    }
}
