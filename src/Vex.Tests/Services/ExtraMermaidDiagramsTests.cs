using System;
using System.Linq;
using AwAUI;
using Mermaider.Models;
using StreamMark.AwAUI.Extensions;
using StreamMark.Mermaid;
using Vex.ExtraDiagrams;
using Xunit;
using RenderOptions = Mermaider.Models.RenderOptions;

namespace Vex.Tests.Services;

[Collection("VexSequential")]
public sealed class ExtraMermaidDiagramsTests
{
    private static RenderOptions Options() => new()
    {
        Bg = "#FFFFFF",
        Fg = "#27272A",
        Accent = "#3B82F6",
        Style = DiagramStyle.Quiet,
        Transparent = true,
    };

    private static string RenderExtra(string source)
    {
        Assert.True(ExtraDiagramRenderer.TryRender(source, Options(), out var svg),
            "not routed to extra renderer: " + source.Split('\n')[0]);
        Assert.False(string.IsNullOrEmpty(svg), "extra renderer returned empty svg");
        var flat = MermaidDiagramRenderer.ResolveSvg(svg!);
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
    public void TryRender_RoutesNineExtraFamilies(string source)
    {
        Assert.NotEmpty(RenderExtra(source));
    }

    [Theory]
    [InlineData("flowchart LR\n  A --> B")]
    [InlineData("sequenceDiagram\n  A->>B: hi")]
    [InlineData("stateDiagram-v2\n  [*] --> A")]
    public void TryRender_LeavesMermaiderFamiliesAlone(string source)
    {
        Assert.False(ExtraDiagramRenderer.TryRender(source, Options(), out _));
    }

    [Fact]
    public void Swimlane_RoutesNodesIntoLanesWithShapes()
    {
        var svg = RenderExtra("""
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
        Assert.Contains("<svg", svg);
    }

    [Fact]
    public void UseCase_RendersActorsBoundariesIncludeExtend()
    {
        var svg = RenderExtra("""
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
    public void ZenUml_RendersMessagesCallsFragmentsAndReturns()
    {
        var svg = RenderExtra("""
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
    }

    [Fact]
    public void Ishikawa_RendersSpineCategoriesAndCauses()
    {
        var svg = RenderExtra("""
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
        Assert.Contains("Cold weather", svg);
    }

    [Fact]
    public void Wardley_Cynefin_EventModeling_Grid_RenderContent()
    {
        Assert.Contains("Cup of Tea", RenderExtra("""
            wardley-beta
            title Tea Shop Value Chain
            anchor Business [0.95, 0.63]
            component Cup of Tea [0.79, 0.61]
            component Kettle [0.43, 0.35] (buy)
            Business -> Cup of Tea
            Cup of Tea -> Kettle
            evolve Kettle 0.62
            """));
        Assert.Contains("Pattern identified", RenderExtra("""
            cynefin-beta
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
            """));
        Assert.Contains("description: john", RenderExtra("""
            eventmodeling

            tf 01 ui CartUI
            tf 02 cmd AddItem [[AddItem01]]
            tf 03 evt ItemAdded [[ItemAdded]]
            tf 04 rmo CartItems ->> 03

            data AddItem01 {
              description: 'john'
              price: 20.4
            }
            """));
        Assert.Contains("Review", RenderExtra("""
            ---
            config:
              layout: grid
              grid:
                columnGap: 60
                placements:
                  Draft: { row: 1, column: 1 }
                  Review: { row: 1, column: 2 }
            ---
            flowchart TB
              Draft --> Review
              Review -->|changes| Draft
            """));
    }

    [Fact]
    public void AgentFlow_RendersShapesFlowsAndCrossFlowEdges()
    {
        var svg = RenderExtra("""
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
    public void MermaidDiagramRenderer_PreparesSvgForAllNineFamilies()
    {
        var renderer = new Vex.Modules.Workspace.Services.VexMermaidDiagramRenderer();
        var context = new DiagramRenderContext(false,
            AwAUI.Color.Parse("#27272A"), AwAUI.Color.Parse("#FFFFFF"), AwAUI.Color.Parse("#24766B"), null, 14);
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
            using var result = renderer.Render(sample, context);
            var svg = Vex.Modules.Workspace.Services.VexMermaidDiagramRenderer.ExtractSvg(result);
            Assert.True(result is not null && svg is not null, "pipeline returned null for: " + sample.Split('\n')[0]);
            Assert.DoesNotContain("var(--", svg!);
            Assert.True(result!.Size.Width > 0 && result.Size.Height > 0);
        }
    }

    [Fact]
    public void MermaidDiagramRenderer_MermaiderFamilyStillRenders()
    {
        var renderer = new Vex.Modules.Workspace.Services.VexMermaidDiagramRenderer();
        var context = new DiagramRenderContext(false,
            AwAUI.Color.Parse("#27272A"), AwAUI.Color.Parse("#FFFFFF"), AwAUI.Color.Parse("#24766B"), null, 14);
        using var result = renderer.Render("flowchart LR\n  A --> B", context);
        Assert.NotNull(result);
        Assert.True(result!.Size.Width > 0);
    }

    [Fact]
    public void MermaidDiagramRenderer_MalformedExtraDiagramReturnsNull()
    {
        var renderer = new Vex.Modules.Workspace.Services.VexMermaidDiagramRenderer();
        var context = new DiagramRenderContext(false,
            AwAUI.Color.Parse("#27272A"), AwAUI.Color.Parse("#FFFFFF"), AwAUI.Color.Parse("#24766B"), null, 14);
        using var result = renderer.Render("ishikawa-beta", context);
        Assert.Null(result);
    }
}
