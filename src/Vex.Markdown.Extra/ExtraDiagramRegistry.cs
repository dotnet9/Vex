using System.Text.RegularExpressions;

namespace CodeWF.Avalonia.Markdown.Mermaid.Extra;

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
