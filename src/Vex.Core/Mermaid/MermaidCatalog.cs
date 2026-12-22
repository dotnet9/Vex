using System;
using System.Collections.Generic;
using System.Linq;

namespace Vex.Core.Mermaid;

public sealed record MermaidDiagramItem(string Key, string Label, string Group, string Source);

public static class MermaidCatalog
{
    public static IReadOnlyList<MermaidDiagramItem> Items { get; } =
    [
        new("flowchart", "流程图", "过程与行为", "flowchart LR\n  A[记录想法] --> B[梳理结构]\n  B --> C{再次阅读}\n  C -->|调整| B\n  C -->|完成| D[导出分享]"),
        new("sequence", "时序图", "过程与行为", "sequenceDiagram\n  participant W as 写作者\n  participant E as 编辑器\n  participant P as 预览\n  W->>E: 输入 Markdown\n  E->>P: 同步内容\n  P-->>W: 显示结果"),
        new("state", "状态图", "过程与行为", "stateDiagram-v2\n  [*] --> Draft\n  Draft --> Review: 提交\n  Review --> Draft: 修改\n  Review --> Published: 发布\n  Published --> [*]"),
        new("journey", "用户旅程图", "过程与行为", "journey\n  title 一次写作的旅程\n  section 构思\n    记录灵感: 5: 写作者\n    整理提纲: 4: 写作者\n  section 完成\n    撰写正文: 4: 写作者\n    校对分享: 5: 写作者, 读者"),
        new("gantt", "甘特图", "计划与演进", "gantt\n  title 写作计划\n  dateFormat YYYY-MM-DD\n  axisFormat %m/%d\n  tickInterval 1day\n  section 初稿\n    构思提纲 :done, a, 2026-10-17, 2d\n    撰写正文 :active, b, after a, 3d\n  section 发布\n    校对 :c, after b, 2d\n    发布 :milestone, after c, 0d"),
        new("timeline", "时间线", "计划与演进", "timeline\n  title 文章的成长\n  2026-10-17 : 收集灵感\n  2026-10-19 : 完成提纲\n  2026-10-22 : 写成初稿\n  2026-10-24 : 校对发布"),
        new("git", "Git 分支图", "计划与演进", "gitGraph\n  commit id: \"初稿\"\n  branch revise\n  checkout revise\n  commit id: \"补充论据\"\n  checkout main\n  merge revise\n  commit id: \"发布\""),
        new("kanban", "看板", "计划与演进", "kanban\n  todo[待办]\n    a[收集资料]\n  doing[进行中]\n    b[撰写初稿]\n  done[已完成]\n    c[整理提纲]"),
        new("class", "类图", "结构与关系", "classDiagram\n  class Document {\n    +String title\n    +String content\n    +save()\n  }\n  class Workspace {\n    +openDocument()\n  }\n  Workspace \"1\" o-- \"*\" Document : 管理"),
        new("er", "实体关系图", "结构与关系", "erDiagram\n  WORKSPACE ||--o{ DOCUMENT : contains\n  DOCUMENT ||--o{ SECTION : includes\n  DOCUMENT {\n    string title\n    string content\n  }\n  SECTION {\n    string heading\n  }"),
        new("requirement", "需求图", "结构与关系", "requirementDiagram\n  requirement local_files {\n    id: 1\n    text: Local Markdown files\n    risk: low\n    verifymethod: test\n  }\n  element editor {\n    type: application\n  }\n  editor - satisfies -> local_files"),
        new("mindmap", "思维导图", "结构与关系", "mindmap\n  root((写作))\n    构思\n      观察\n      灵感\n    整理\n      提纲\n      论据\n    表达\n      初稿\n      校对"),
        new("block", "块图", "结构与关系", "block-beta\n  columns 3\n  a[\"编辑器\"] space b[\"预览\"]\n  a --> b\n  c[\"本地 Markdown 文件\"]:3"),
        new("c4", "C4 架构图", "结构与关系", "C4Context\n  title 本地写作空间\n  Person(writer, \"写作者\", \"记录与整理想法\")\n  System(vex, \"维刻 Vex\", \"Markdown 工作区\")\n  System_Ext(files, \"本地文件\", \"Markdown 文档\")\n  Rel(writer, vex, \"写作\")\n  Rel(vex, files, \"读写\")"),
        new("architecture", "架构图", "结构与关系", "architecture-beta\n  group app(cloud)[Workspace]\n  service editor(server)[Editor] in app\n  service files(disk)[Files] in app\n  editor:R -- L:files"),
        new("packet", "数据包图", "结构与关系", "packet-beta\n  title 文档消息头\n  0-7: \"Version\"\n  8-15: \"Type\"\n  16-31: \"Length\"\n  32-63: \"Document ID\""),
        new("treeview", "目录树", "结构与关系", "treeView-beta\n    AvaloniaNotes/\n        Models/\n            Document.cs\n        ViewModels/\n            MainWindowViewModel.cs :::highlight ## 状态与命令\n        Views/\n            MainWindow.axaml\n        App.axaml\n        Program.cs\n        AvaloniaNotes.csproj"),
        new("pie", "饼图", "数据与比较", "pie showData\n  title 写作时间分配\n  \"构思\" : 25\n  \"写作\" : 50\n  \"校对\" : 25"),
        new("quadrant", "象限图", "数据与比较", "quadrantChart\n  title 选题优先级\n  x-axis Low effort --> High effort\n  y-axis Low value --> High value\n  quadrant-1 Plan\n  quadrant-2 Do first\n  quadrant-3 Later\n  quadrant-4 Reconsider\n  Note: [0.25, 0.8]\n  Essay: [0.7, 0.75]"),
        new("xy", "XY 坐标图", "数据与比较", "xychart-beta\n  title \"每周写作量\"\n  x-axis \"星期\" [\"周一\", \"周二\", \"周三\", \"周四\", \"周五\"]\n  y-axis \"字数\" 0 --> 1000\n  bar [300, 500, 450, 800, 600]\n  line [300, 500, 450, 800, 600]"),
        new("sankey", "桑基图", "数据与比较", "sankey-beta\n\nIdeas,Draft,40\nIdeas,Notes,20\nDraft,Published,30\nDraft,Revision,10"),
        new("radar", "雷达图", "数据与比较", "radar-beta\n  title \"写作自评\"\n  axis clarity[\"清晰\"], structure[\"结构\"], detail[\"细节\"], rhythm[\"节奏\"]\n  curve draft[\"初稿\"]{3, 4, 3, 2}\n  curve revised[\"修订\"]{5, 4, 4, 4}\n  max 5"),
        new("treemap", "矩形树图", "数据与比较", "treemap-beta\n  \"文章\"\n    \"构思\"\n      \"灵感\": 20\n      \"提纲\": 15\n    \"正文\"\n      \"论述\": 45\n      \"案例\": 20"),
        new("venn", "韦恩图", "数据与比较", "venn-beta\n  set A[\"C#\"]\n  set B[\"AXAML\"]\n  set C[\".NET\"]\n  union A, B[\"Avalonia 应用\"]\n  union A, C[\"服务与模型\"]"),
        new("swimlane", "泳道图", "结构与流程扩展", "swimlane-beta LR\n  subgraph 写作者\n    draft[起草初稿]\n    revise[修订润色]\n  end\n  subgraph 编辑器\n    sync[同步预览]\n  end\n  draft --> sync\n  sync -->|建议| revise"),
        new("usecase", "用例图", "结构与流程扩展", "usecase-beta\nactor Writer(\"写作者\")\nsystemBoundary Vex\n  Draft(\"起草文档\")\n  Export(\"导出分享\")\nend\nWriter --> Draft\nWriter --> Export\nExport ..> : include Draft"),
        new("zenuml", "ZenUML 时序", "结构与流程扩展", "zenuml\n  title 保存与预览\n  Writer->Vex: 编辑正文\n  Vex.render() {\n    return 渲染结果\n  }\n  Vex->Writer: 更新预览"),
        new("agentflow", "Agent 流程", "结构与流程扩展", "agentflow TB\n  topic[\"选题\"]@{ shape: input }\n  flow writer[\"写作 Agent\"]\n    outline[\"列提纲\"]@{ shape: task }\n    search[\"资料检索\"]@{ shape: tool }\n    outline --> search\n  end\n  publish[\"发布\"]@{ shape: action }\n  topic --> writer\n  writer --> publish"),
        new("ishikawa", "鱼骨图", "结构与流程扩展", "ishikawa-beta\n    文章迟迟未完成\n    时间\n        碎片时间多\n    素材\n        论据不足\n            检索太慢\n    状态\n        完美主义"),
        new("wardley", "Wardley 地图", "结构与流程扩展", "wardley-beta\ntitle 写作工具链\nanchor Writer [0.92, 0.80]\ncomponent 编辑器 [0.60, 0.55]\ncomponent 本地文件 [0.30, 0.85]\nWriter -> 编辑器\n编辑器 -> 本地文件\nevolve 编辑器 0.85"),
        new("cynefin", "Cynefin 框架", "结构与流程扩展", "cynefin-beta\n  title 写作决策\n  clear\n    \"固定栏目更新\"\n  complicated\n    \"长文结构打磨\"\n  complex\n    \"选题方向探索\"\n  chaotic\n    \"热点抢发\""),
        new("eventmodeling", "事件建模", "结构与流程扩展", "eventmodeling\n\ntf 01 ui 编辑器界面\ntf 02 cmd 保存草稿 [[SaveDraft]]\ntf 03 evt 草稿已保存 [[DraftSaved]]\n\ndata SaveDraft {\n  path: notes.md\n}\ndata DraftSaved {\n  bytes: number\n}"),
        new("grid", "网格布局", "结构与流程扩展", "---\nconfig:\n  layout: grid\n---\nflowchart TB\n  A[选题]@{ row: 1, column: 1 } --> B[写作]@{ row: 1, column: 2 }\n  B --> C[发布]@{ row: 2, column: 2 }"),
    ];

    public static IReadOnlyList<string> Groups { get; } = Items
        .Select(item => item.Group)
        .Distinct()
        .ToList();

    public static string Snippet(string key)
    {
        var item = Items.FirstOrDefault(candidate => candidate.Key == key) ?? Items[0];
        return "\n\n```mermaid\n" + LocalizedSource(item) + "\n```\n\n";
    }

    public static string LocalizedSource(MermaidDiagramItem item) =>
        Vex.Core.Lang.MermaidSource(item.Key);
}
