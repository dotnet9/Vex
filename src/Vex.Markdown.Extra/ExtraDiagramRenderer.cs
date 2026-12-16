using Mermaider.Models;

using MermaidRenderOptions = Mermaider.Models.RenderOptions;

namespace CodeWF.Avalonia.Markdown.Mermaid.Extra;

internal static class ExtraDiagramRenderer
{
    public static bool TryRender(string source, MermaidRenderOptions options, out string? svg)
    {
        svg = null;
        if (!ExtraDiagramRegistry.TryMatch(source, out var kind)) return false;

        svg = kind switch
        {
            ExtraDiagramKind.Ishikawa => IshikawaDiagram.Render(source, options),
            ExtraDiagramKind.Cynefin => CynefinDiagram.Render(source, options),
            ExtraDiagramKind.Wardley => WardleyDiagram.Render(source, options),
            ExtraDiagramKind.EventModeling => EventModelingDiagram.Render(source, options),
            ExtraDiagramKind.GridFlowchart => GridFlowchartDiagram.Render(source, options),
            ExtraDiagramKind.Swimlane => SwimlaneDiagram.Render(source, options),
            ExtraDiagramKind.UseCase => UseCaseDiagram.Render(source, options),
            ExtraDiagramKind.AgentFlow => AgentFlowDiagram.Render(source, options),
            ExtraDiagramKind.ZenUml => ZenUmlDiagram.Render(source, options),
            _ => null,
        };
        return true;
    }
}
