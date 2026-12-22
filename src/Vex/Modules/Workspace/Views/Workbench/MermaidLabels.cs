namespace Vex.Modules.Workspace.Views.Workbench;

public static class MermaidLabels
{
    public static string GroupKey(int index) => index switch
    {
        0 => VexL.MermaidGroup0,
        1 => VexL.MermaidGroup1,
        2 => VexL.MermaidGroup2,
        3 => VexL.MermaidGroup3,
        4 => VexL.MermaidGroup4,
        _ => VexL.MenuMermaid,
    };

    public static string ItemKey(string key) => key switch
    {
        "flowchart" => VexL.MermaidFlowchart,
        "sequence" => VexL.MermaidSequence,
        "state" => VexL.MermaidState,
        "journey" => VexL.MermaidJourney,
        "gantt" => VexL.MermaidGantt,
        "timeline" => VexL.MermaidTimeline,
        "git" => VexL.MermaidGit,
        "kanban" => VexL.MermaidKanban,
        "class" => VexL.MermaidClass,
        "er" => VexL.MermaidEr,
        "requirement" => VexL.MermaidRequirement,
        "mindmap" => VexL.MermaidMindmap,
        "block" => VexL.MermaidBlock,
        "c4" => VexL.MermaidC4,
        "architecture" => VexL.MermaidArchitecture,
        "packet" => VexL.MermaidPacket,
        "treeview" => VexL.MermaidTreeView,
        "pie" => VexL.MermaidPie,
        "quadrant" => VexL.MermaidQuadrant,
        "xy" => VexL.MermaidXy,
        "sankey" => VexL.MermaidSankey,
        "radar" => VexL.MermaidRadar,
        "treemap" => VexL.MermaidTreemap,
        "venn" => VexL.MermaidVenn,
        "swimlane" => VexL.MermaidSwimlane,
        "usecase" => VexL.MermaidUseCase,
        "zenuml" => VexL.MermaidZenUml,
        "agentflow" => VexL.MermaidAgentflow,
        "ishikawa" => VexL.MermaidIshikawa,
        "wardley" => VexL.MermaidWardley,
        "cynefin" => VexL.MermaidCynefin,
        "eventmodeling" => VexL.MermaidEventModeling,
        "grid" => VexL.MermaidGrid,
        _ => VexL.MenuMermaid,
    };
}
