namespace Vex.Modules.Workspace.ViewModels;

public static class GuideScript
{
    public static readonly string Stage0 = "# 成都，慢慢走\n\n这个周末，去成都。把脚步放慢一点，给茶香和街巷多留些时间。\n";
    public static readonly string Stage1 = "# 成都，慢慢走\n\n这个周末，去成都。先喝一碗盖碗茶，给茶香和街巷多留些时间。\n\n## 出发清单\n\n- [ ] 带上相机\n- [ ] 预订车票\n\n## 第一天行程\n\n### 人民公园\n\n坐在茶社里，喝一碗盖碗茶。\n\n### 宽窄巷子\n\n沿着青砖小巷，看看老院子。\n\n## 第二天行程\n\n### 熊猫基地\n\n早一点出发，去看大熊猫。\n\n## 锦里夜游\n\n等灯笼亮起来，再去锦里走走。\n\n### 旅途随手记\n\n记下今天最喜欢的一碗茶和一条巷子。\n";
    public static readonly string Stage1WithEnding = Stage1 + "\n沿着这条路线，慢慢走。";
    public static readonly string Route = "\n## 成都慢游路线\n\n```mermaid\nflowchart LR\n  A[人民公园] --> B[宽窄巷子]\n  B --> C[锦里夜游]\n```\n";
    public static readonly string Stage2 = Stage1WithEnding + Route;
    public static readonly string RouteEdited = Stage1WithEnding + Route.Replace("B[宽窄巷子]", "B[宽窄巷子 · 喝茶漫步]");
}
