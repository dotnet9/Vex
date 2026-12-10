using Mermaider.Models;

using MermaidRenderOptions = Mermaider.Models.RenderOptions;

namespace CodeWF.Avalonia.Markdown.Mermaid.Extra;

/// <summary>Vex 侧家族渲染入口：PrepareMermaidSvg 在调 Mermaider 前先问这里。
/// 命中自建家族 → 永远走自渲染（Mermaider 对它们只会报 not supported）；
/// 未命中 → 返回 false 交回 Mermaider。解析失败抛 FormatException，
/// 由 PrepareMermaidSvg 的既有 catch 转「渲染失败 + 源码」回落面板。</summary>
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
