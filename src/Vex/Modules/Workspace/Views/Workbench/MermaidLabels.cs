namespace Vex.Modules.Workspace.Views.Workbench;

public static class MermaidLabels
{
    public static string GroupKey(int index) => index switch
    {
        0 => Lang.MermaidLabels.MermaidGroup0,
        1 => Lang.MermaidLabels.MermaidGroup1,
        2 => Lang.MermaidLabels.MermaidGroup2,
        3 => Lang.MermaidLabels.MermaidGroup3,
        4 => Lang.MermaidLabels.MermaidGroup4,
        _ => Lang.FormatToolbar.MenuMermaid,
    };

    public static string ItemKey(string key) => key switch
    {
        "flowchart" => Lang.MermaidLabels.MermaidFlowchart,
        "sequence" => Lang.MermaidLabels.MermaidSequence,
        "state" => Lang.MermaidLabels.MermaidState,
        "journey" => Lang.MermaidLabels.MermaidJourney,
        "gantt" => Lang.MermaidLabels.MermaidGantt,
        "timeline" => Lang.MermaidLabels.MermaidTimeline,
        "git" => Lang.MermaidLabels.MermaidGit,
        "kanban" => Lang.MermaidLabels.MermaidKanban,
        "class" => Lang.MermaidLabels.MermaidClass,
        "er" => Lang.MermaidLabels.MermaidEr,
        "requirement" => Lang.MermaidLabels.MermaidRequirement,
        "mindmap" => Lang.MermaidLabels.MermaidMindmap,
        "block" => Lang.MermaidLabels.MermaidBlock,
        "c4" => Lang.MermaidLabels.MermaidC4,
        "architecture" => Lang.MermaidLabels.MermaidArchitecture,
        "packet" => Lang.MermaidLabels.MermaidPacket,
        "treeview" => Lang.MermaidLabels.MermaidTreeView,
        "pie" => Lang.MermaidLabels.MermaidPie,
        "quadrant" => Lang.MermaidLabels.MermaidQuadrant,
        "xy" => Lang.MermaidLabels.MermaidXy,
        "sankey" => Lang.MermaidLabels.MermaidSankey,
        "radar" => Lang.MermaidLabels.MermaidRadar,
        "treemap" => Lang.MermaidLabels.MermaidTreemap,
        "venn" => Lang.MermaidLabels.MermaidVenn,
        "swimlane" => Lang.MermaidLabels.MermaidSwimlane,
        "usecase" => Lang.MermaidLabels.MermaidUseCase,
        "zenuml" => Lang.MermaidLabels.MermaidZenUml,
        "agentflow" => Lang.MermaidLabels.MermaidAgentflow,
        "ishikawa" => Lang.MermaidLabels.MermaidIshikawa,
        "wardley" => Lang.MermaidLabels.MermaidWardley,
        "cynefin" => Lang.MermaidLabels.MermaidCynefin,
        "eventmodeling" => Lang.MermaidLabels.MermaidEventModeling,
        "grid" => Lang.MermaidLabels.MermaidGrid,
        _ => Lang.FormatToolbar.MenuMermaid,
    };
}
