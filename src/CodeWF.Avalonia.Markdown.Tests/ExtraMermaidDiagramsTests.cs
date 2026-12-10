using CodeWF.Avalonia.Markdown.Mermaid;
using CodeWF.Avalonia.Markdown.Mermaid.Extra;

using Mermaider.Models;

using MermaidRenderOptions = Mermaider.Models.RenderOptions;

using Xunit;

namespace CodeWF.Avalonia.Markdown.Tests;

/// <summary>Vex 侧补齐的 9 个 Mermaid 家族：头部识别、渲染输出、管线接入与失败回落。</summary>
public sealed class ExtraMermaidDiagramsTests
{
    private static MermaidRenderOptions Options() => new()
    {
        Bg = "#FFFFFF",
        Fg = "#27272A",
        Accent = "#3B82F6",
        Style = DiagramStyle.Quiet,
        Transparent = true,
    };

    private static string Render(string source)
    {
        Assert.True(ExtraDiagramRegistry.TryMatch(source, out _), $"header not detected: {source.Split('\n')[0]}");
        Assert.True(ExtraDiagramRenderer.TryRender(source, Options(), out var svg), $"not routed to extra renderer");
        Assert.False(string.IsNullOrEmpty(svg), "extra renderer returned empty svg");
        var flat = MermaidBlockRenderer.InlineCssVariables(svg!, Options());
        Assert.DoesNotContain("var(--", flat);
        return flat;
    }

    [Theory]
    [InlineData("swimlane-beta LR\n  subgraph A\n    x[1]\n  end")]
    [InlineData("usecase-beta\nactor U\nU --> Login")]
    [InlineData("zenuml\nAlice->John: Hello")]
    [InlineData("agentflow TB\n  a[\"A\"]@{ shape: task }\n  b[\"B\"]@{ shape: tool }\n  a --> b")]
    [InlineData("ishikawa-beta\n    问题\n    类别\n        原因")]
    [InlineData("wardley-beta\ncomponent Tea [0.63, 0.81]")]
    [InlineData("cynefin-beta\n  clear\n    \"Restart service\"")]
    [InlineData("eventmodeling\n\ntf 01 ui CartUI\ntf 02 cmd AddItem")]
    [InlineData("---\nconfig:\n  layout: grid\n---\nflowchart TB\n  A@{ row: 1, column: 1 } --> B@{ row: 1, column: 2 }")]
    public void Registry_MatchesNineExtraFamilies(string source)
        => Assert.True(ExtraDiagramRegistry.TryMatch(source, out _));

    [Theory]
    [InlineData("flowchart LR\n  A --> B")]
    [InlineData("sequenceDiagram\n  A->>B: hi")]
    [InlineData("stateDiagram-v2\n  [*] --> A")]
    public void Registry_LeavesMermaiderFamiliesAlone(string source)
        => Assert.False(ExtraDiagramRegistry.TryMatch(source, out _));

    [Fact]
    public void Ishikawa_RendersSpineCategoriesAndCauses()
    {
        var svg = Render("""
            ishikawa-beta
                Blurry Photo
                Process
                    Out of focus
                    Shutter speed too slow
                User
                    Shaky hands
                        Cold weather
            """);
        Assert.Contains("Blurry Photo", svg);
        Assert.Contains("Process", svg);
        Assert.Contains("Out of focus", svg);
        Assert.Contains("Cold weather", svg);
        Assert.Contains("<svg", svg);
    }

    [Fact]
    public void Cynefin_RendersFourDomainsCenterAndEdges()
    {
        var svg = Render("""
            cynefin-beta
              title Incident Response
              complex
                "Investigate root cause"
              complicated
                "Expert review needed"
              clear
                "Restart service"
              chaotic
                "Page on-call immediately"
              confusion
                "Unknown failure mode"
              complex --> complicated : "Pattern identified"
            """);
        Assert.Contains("Complex", svg);
        Assert.Contains("Chaotic", svg);
        Assert.Contains("Confusion", svg);
        Assert.Contains("Pattern identified", svg);
        Assert.Contains("Investigate root cause", svg);
    }

    [Fact]
    public void Wardley_RendersComponentsAnchorsEvolutionAndNotes()
    {
        var svg = Render("""
            wardley-beta
            title Tea Shop Value Chain
            anchor Business [0.95, 0.63]
            component Cup of Tea [0.79, 0.61]
            component Kettle [0.43, 0.35] (buy)
            Business -> Cup of Tea
            Cup of Tea -> Kettle
            evolve Kettle 0.62
            note "Standardising power allows Kettles to evolve faster" [0.30, 0.49]
            """);
        Assert.Contains("Tea Shop Value Chain", svg);
        Assert.Contains("Genesis", svg);
        Assert.Contains("Cup of Tea", svg);
        Assert.Contains("Standardising power", svg);
    }

    [Fact]
    public void EventModeling_RendersColumnsDataCardsAndReadArrows()
    {
        var svg = Render("""
            eventmodeling

            tf 01 ui CartUI
            tf 02 cmd AddItem [[AddItem01]]
            tf 03 evt ItemAdded [[ItemAdded]]
            tf 04 rmo CartItems ->> 03

            data AddItem01 {
              description: 'john'
              price: 20.4
            }
            """);
        Assert.Contains("CartUI", svg);
        Assert.Contains("AddItem", svg);
        Assert.Contains("description: john", svg);
        Assert.Contains("ItemAdded", svg);
    }

    [Fact]
    public void EventModeling_ResetFrameSplitsColumns()
    {
        var svg = Render("eventmodeling\n\nrf 01 evt CartCreated\ntf 02 ui CartUI");
        Assert.Contains("reset", svg);
        Assert.Contains("CartCreated", svg);
    }

    [Fact]
    public void GridFlowchart_PlacesNodesByRowColumnWithGaps()
    {
        var svg = Render("""
            ---
            config:
              layout: grid
              grid:
                columnGap: 60
                placements:
                  Draft: { row: 1, column: 1 }
                  Review: { row: 1, column: 2 }
                  Published: { row: 2, column: 2 }
            ---
            flowchart TB
              Draft --> Review
              Review --> Published
              Review -->|changes| Draft
              Published --> Next
            """);
        Assert.Contains("Draft", svg);
        Assert.Contains("Review", svg);
        Assert.Contains("Published", svg);
        Assert.Contains("changes", svg);
    }

    [Fact]
    public void Swimlane_RoutesNodesIntoLanesWithShapes()
    {
        var svg = Render("""
            swimlane-beta LR
              subgraph Customer
                Browse[Browse catalogue]
              end
              subgraph Store
                decide{Ready?}
                reserve[Reserve stock]
              end
              Browse --> decide
              decide -->|Yes| reserve
            """);
        Assert.Contains("Customer", svg);
        Assert.Contains("Store", svg);
        Assert.Contains("Ready?", svg);
        Assert.Contains("Yes", svg);
    }

    [Fact]
    public void UseCase_RendersActorsBoundariesIncludeExtend()
    {
        var svg = Render("""
            usecase-beta
            direction LR
            actor Customer("Customer")
            systemBoundary Storefront
              Browse("Browse catalogue")
              Checkout("Checkout")
            end
            Customer --> Browse
            Checkout ..> : include Browse
            Admin --|> Customer
            """);
        Assert.Contains("Customer", svg);
        Assert.Contains("Storefront", svg);
        Assert.Contains("«include»", svg);
        Assert.Contains("Browse catalogue", svg);
    }

    [Fact]
    public void AgentFlow_RendersShapesFlowsAndCrossFlowEdges()
    {
        var svg = Render("""
            agentflow TB
              brief["Release brief"]@{ shape: input }
              flow writer["Drafting Agent"]
                draft["Draft the notes"]@{ shape: task }
                lookup["changelog_search"]@{ shape: tool }
                draft --> lookup
              end
              ok["Accurate?"]@{ shape: decision }
              publish["Publish"]@{ shape: action }
              brief --> writer
              ok --x publish
            """);
        Assert.Contains("Release brief", svg);
        Assert.Contains("Drafting Agent", svg);
        Assert.Contains("changelog_search", svg);
    }

    [Fact]
    public void ZenUml_RendersMessagesCallsFragmentsAndReturns()
    {
        var svg = Render("""
            zenuml
                title Demo
                Alice->John: Hello John, how are you?
                John->Alice: Great!
                A.method() {
                  if(is_sick) {
                    B.nested()
                  } else {
                    C.other()
                  }
                }
                @return
                A->John: result
            """);
        Assert.Contains("Demo", svg);
        Assert.Contains("Hello John, how are you?", svg);
        Assert.Contains("A.method()", svg);
        Assert.Contains("is_sick", svg);
        Assert.Contains("else", svg);
    }

    [Fact]
    public void Pipeline_PreparesSvgForAllNineFamilies()
    {
        var samples = new[]
        {
            "ishikawa-beta\n    问题\n    方法\n        慢",
            "cynefin-beta\n  clear\n    \"Restart\"",
            "wardley-beta\ncomponent A [0.5, 0.5]",
            "eventmodeling\n\ntf 01 ui UI\ntf 02 evt E",
            "---\nconfig:\n  layout: grid\n---\nflowchart TB\n  A@{ row: 1, column: 1 } --> B@{ row: 1, column: 2 }",
            "swimlane LR\n  subgraph L\n    a[x]\n  end",
            "usecase\nactor U\nU --> Login",
            "agentflow LR\n  a[\"A\"] --> b[\"B\"]",
            "zenuml\nA->B: hi",
        };
        foreach (var sample in samples)
        {
            var svg = MermaidBlockRenderer.PrepareMermaidSvg(sample, Options());
            Assert.True(svg is not null, $"pipeline returned null for: {sample.Split('\n')[0]}");
            Assert.DoesNotContain("var(--", svg);
        }
    }

    [Fact]
    public void Pipeline_MalformedExtraDiagramFallsBackToNull()
    {
        // ishikawa 无内容行 → 解析失败 → 管线回落 null（错误面板显示源码）。
        var svg = MermaidBlockRenderer.PrepareMermaidSvg("ishikawa-beta", Options());
        Assert.Null(svg);
    }

    [Fact]
    public void Palette_DataTypesProvideAtLeastFiveDistinctColors()
    {
        var palette = ExtraPalette.From(Options());
        Assert.True(palette.DataTypes.Length >= 5);
        Assert.Equal(palette.DataTypes.Length, palette.DataTypes.Distinct().Count());
    }
}
