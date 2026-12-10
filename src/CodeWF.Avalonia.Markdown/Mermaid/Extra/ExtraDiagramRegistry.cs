using System.Text.RegularExpressions;

namespace CodeWF.Avalonia.Markdown.Mermaid.Extra;

/// <summary>Vex 侧自渲染的 Mermaid 家族：Mermaider（0.19.0）未覆盖且上游无排期的 9 类。
/// 覆盖口径与 Mermaid 官方文档侧栏对齐（33 类全集）；渲染输出与 Mermaider 同一套
/// CSS 变量词汇，经 MermaidBlockRenderer 既有管线内联色值后进 Skia。</summary>
internal enum ExtraDiagramKind
{
    Swimlane,
    UseCase,
    ZenUml,
    AgentFlow,
    Ishikawa,
    Wardley,
    Cynefin,
    EventModeling,

    /// <summary>grid 不是独立图型：config.layout=grid + 节点 @{row,column} 的 flowchart
    /// 走网格布局；state/class/er 等其余图型声明 grid 时仍交 Mermaider（非网格排布的降级）。</summary>
    GridFlowchart,
}

internal static class ExtraDiagramRegistry
{
    private static readonly Regex FrontMatter = new(
        @"\A---\s*\r?\n(.*?)\r?\n---\s*(\r?\n|$)", RegexOptions.Compiled | RegexOptions.Singleline);

    private static readonly Regex GridLayoutDeclaration = new(
        @"^\s*layout:\s*grid\s*$", RegexOptions.Compiled | RegexOptions.Multiline);

    private static readonly (Regex Header, ExtraDiagramKind Kind)[] Headers =
    [
        (new(@"^\s*swimlane(?:-beta)?\b", RegexOptions.Compiled), ExtraDiagramKind.Swimlane),
        (new(@"^\s*usecase(?:-beta)?\b", RegexOptions.Compiled), ExtraDiagramKind.UseCase),
        (new(@"^\s*zenuml\b", RegexOptions.Compiled | RegexOptions.IgnoreCase), ExtraDiagramKind.ZenUml),
        (new(@"^\s*agentflow(?:-beta)?\b", RegexOptions.Compiled), ExtraDiagramKind.AgentFlow),
        (new(@"^\s*ishikawa(?:-beta)?\b", RegexOptions.Compiled), ExtraDiagramKind.Ishikawa),
        (new(@"^\s*wardley(?:-beta)?\b", RegexOptions.Compiled), ExtraDiagramKind.Wardley),
        (new(@"^\s*cynefin(?:-beta)?\b", RegexOptions.Compiled), ExtraDiagramKind.Cynefin),
        (new(@"^\s*event-?modeling\b", RegexOptions.Compiled | RegexOptions.IgnoreCase), ExtraDiagramKind.EventModeling),
    ];

    /// <summary>识别 Vex 侧家族：剥掉 config front-matter 后按首行头部判断。
    /// flowchart/graph 只有在 front-matter 声明 layout: grid 时才接管网格布局，其余仍交 Mermaider。</summary>
    public static bool TryMatch(string source, out ExtraDiagramKind kind)
    {
        kind = default;
        if (string.IsNullOrWhiteSpace(source)) return false;

        var body = source;
        var hasFrontMatter = false;
        var frontMatter = FrontMatter.Match(source);
        if (frontMatter.Success)
        {
            body = source[frontMatter.Length..];
            hasFrontMatter = true;
        }

        foreach (var (header, family) in Headers)
        {
            if (header.IsMatch(body))
            {
                kind = family;
                return true;
            }
        }

        if (hasFrontMatter && GridLayoutDeclaration.IsMatch(source)
            && Regex.IsMatch(body, @"^\s*(?:flowchart|graph)\b", RegexOptions.Compiled))
        {
            kind = ExtraDiagramKind.GridFlowchart;
            return true;
        }

        return false;
    }
}
