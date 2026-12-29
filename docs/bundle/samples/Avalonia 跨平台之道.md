# Avalonia 跨平台之道：从 AXAML 到原生发布

Avalonia 为 .NET 桌面应用提供声明式布局、属性绑定、模板与跨平台渲染。本文以文档工作区为例说明职责划分；目标是 Windows、macOS 和 Linux 桌面，不涉及移动端布局。

![从文档状态到 Avalonia 视图的流程](images/dotnet-avalonia-pipeline.svg)

![Avalonia 篇封面](images/avalonia-cover.svg)

## 把窗口拆成可以理解的视图

| 组件 | 负责什么 | 不应夹带的状态 |
| --- | --- | --- |
| 窗口外壳 | 标题栏、工作区与弹层组合 | Markdown 解析状态 |
| 文件面板 | 文件列表、搜索与关闭入口 | 编辑器撤销历史 |
| 文档工作区 | 视图切换与布局 | 原生控件的通用渲染算法 |
| Markdown 控件库 | 源码、即时、阅读与选择交互 | 产品菜单与文件策略 |

边界清单可以在评审时逐条过一遍：

- 视图只消费 ViewModel 暴露的状态与命令。
  - 属性：`Title`、`Markdown`、`IsModified`。
  - 命令：`OpenCommand`、`SaveCommand`、`CloseCommand`。
- 服务接口定义在 ViewModel 引用的程序集里。
  - 文件读写、设置持久化与剪贴板各一个接口。
- 控件库不引用具体应用。
  - 它只认 `DocumentViewModel` 这类抽象契约，不认“产品菜单”。

## 声明式布局与编译绑定

```xml
<UserControl xmlns="https://github.com/avaloniaui"
             xmlns:x="http://schemas.microsoft.com/winfx/2006/xaml"
             xmlns:vm="using:Demo.ViewModels"
             x:DataType="vm:DocumentViewModel">
  <Grid RowDefinitions="Auto,*" RowSpacing="8">
    <TextBlock Text="{Binding Title}" FontSize="18" />
    <TextBox Grid.Row="1" Text="{Binding Markdown, Mode=TwoWay}"
             AcceptsReturn="True" TextWrapping="Wrap" />
  </Grid>
</UserControl>
```

示例需要对应的 `DocumentViewModel`，并由宿主设置 `DataContext`。布局、模板和普通命令绑定优先放在 AXAML；业务状态留在 ViewModel。

带 `x:DataType` 的编译绑定在编译期检查属性名与类型，路径拼错时构建直接失败。三种绑定方式的适用面：

| 绑定形态 | 何时检查 | 适用场景 |
| :--- | :---: | --- |
| 编译绑定 `x:DataType` | 编译期 | 有明确 ViewModel 类型的视图 |
| 反射绑定 | 运行期 | 动态模型与原型阶段 |
| `{Binding $parent[…]}` | 运行期 | 跨层级复用模板 |

## 资源与样式的层级

同一份语义资源，按“应用 → 主题变体 → 控件”的顺序查找；`StaticResource` 在加载时解析一次，`DynamicResource` 在运行时跟随资源变化更新。

```xml
<UserControl.Resources>
  <SolidColorBrush x:Key="DocumentSurfaceBrush" Color="#1E1E28" />
  <SolidColorBrush x:Key="DocumentForegroundBrush" Color="#E6E6EF" />
</UserControl.Resources>

<Style Selector="Button.document-action">
  <Setter Property="Height" Value="30" />
  <Setter Property="Padding" Value="8,3" />
  <Setter Property="CornerRadius" Value="4" />
  <Setter Property="Background" Value="{DynamicResource DocumentSurfaceBrush}" />
  <Setter Property="Foreground" Value="{DynamicResource DocumentForegroundBrush}" />
</Style>
```

主题资源的组织原则见 [《主题设计笔记》](主题设计笔记.md)；控件视觉规范以 `design/` 原型为唯一事实源。

## 一个菜单使用标准控件即可

```xml
<TextBox.ContextMenu>
  <ContextMenu>
    <MenuItem Header="复制" Command="{Binding CopyCommand}" />
    <MenuItem Header="选择全部" Command="{Binding SelectAllCommand}" />
  </ContextMenu>
</TextBox.ContextMenu>
```

菜单要检查中文和英文的行盒、图标槽、子菜单定位、键盘导航与窗口边缘约束。不要只看菜单能否打开，还要检查每一项是否完整可读。

嵌套验收路径：

1. 打开菜单，逐项读取文字与快捷键。
   - 中文与英文各一遍。
   - 禁用态与正常态各一遍。
2. 用键盘遍历：方向键移动、Enter 执行、Escape 关闭。
3. 在窗口贴边时打开子菜单，确认不越出屏幕。

## UI 线程与异步服务

`await` 完成后，更新绑定属性的代码需要遵循应用的 UI 调度约定。文件 IO、解析与布局各有边界；不要在每一帧 `LayoutUpdated` 中遍历整棵可视树来修补数据。

```json
{
  "view": "source | instant | reading",
  "document": { "path": "notes.md", "isDirty": true },
  "services": ["documentStore", "settings", "clipboard"]
}
```

## Native AOT 不是最后一个复选框

```bash
dotnet publish Demo.csproj -c Release -r win-x64 -p:PublishAot=true
```

这条命令只是发布示例。完整验收还包括实际发布目录中的原生程序、四种语言资源、相对图片路径、图表渲染、设置持久化，以及源码与即时编辑中的选择、撤销和输入法。

发布管线的每一步都应有明确的责任人：

```mermaid
flowchart LR
  A[代码与资源] --> B[Release 构建]
  B --> C["按 RID 发布<br/>win-x64 / osx / linux"]
  C --> D[启动冒烟测试]
  D --> E[输入法与选择回归]
  E --> F[签名与归档]
```

- [ ] 窗口在不同桌面宽度下可用
- [ ] ContextMenu 和 Flyout 不越界、不截字
- [ ] 拆分窗格后所有格式命令仍可达
- [ ] win-x64 AOT 产物完成实际运行验收
- [ ] 中文输入法在即时编辑中不丢字

~~“AXAML 只是 XML，随便套 Web 经验就行”~~——布局语义、资源查找顺序与绑定时机都和 HTML/CSS 不同，套用经验前先在真实窗口里验证。

> 编译通过只说明类型对上了；跨平台的最后一公里在真实系统的字体、输入法与窗口合成器手里。

---

官方参考：[Avalonia 文档](https://docs.avaloniaui.net/)、[Native AOT](https://learn.microsoft.com/dotnet/core/deploying/native-aot/)。

## 延伸阅读

- 运行时与语言版本的约束见 [《.NET 历史与版本关系》](.NET%20历史与版本关系.md)。
- ViewModel 中使用的数据与异步写法见 [《C# 语言之美》](C%23%20语言之美.md)。
- 视觉规则与主题令牌见 [《主题设计笔记》](主题设计笔记.md)。
