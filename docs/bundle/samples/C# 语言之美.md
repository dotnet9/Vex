# C# 语言之美：让数据与异步工作流更清楚

C# 是语言，.NET 是运行平台与开发工具生态。这里围绕一个 Avalonia 文档工作区，观察类型、模式匹配、集合与异步如何配合。版本关系见 [.NET 历史与版本关系](.NET%20历史与版本关系.md)。

![C# 语言篇封面](images/csharp-cover.svg)

## 用 record 表达不可变数据

```csharp
public sealed record DocumentInfo(string Path, string Title, bool IsDirty);

var document = new DocumentInfo("notes.md", "架构笔记", false);
var edited = document with { IsDirty = true };
Console.WriteLine($"{edited.Title}: {edited.IsDirty}");
```

`with` 表达式创建新值，原对象保持原样。适合快照、配置和状态比较；它不自动解决深层集合的可变性。

编译器为 positional record 生成的成员包括：

1. 每个位置参数对应的公有属性（`init` 访问器）。
2. 值相等语义：`Equals`、`GetHashCode` 与 `==`/`!=` 运算符。
3. `ToString` 的格式化输出，打印每个属性名与值。
   - 集合表达式要求 C# 12 或更新版本。
   - `sealed record` 进一步禁止派生，让相等判断更可预测。

> record 的相等是“逐属性、逐字段”的值相等。嵌套的 `List<T>` 成员仍按引用比较——不可变模型要把集合成员也换成不可变结构。

## 模式匹配让分支贴近含义

```csharp
static string Describe(DocumentInfo document) => document switch
{
    { IsDirty: true } => $"{document.Title} · 未保存",
    { Title.Length: 0 } => "未命名文档",
    _ => document.Title
};
```

把状态判断放在可测试的函数或 ViewModel 中，AXAML 只消费结果，不负责推断业务状态。

模式可以继续组合，关系模式与逻辑模式（C# 9 引入）让互斥条件读起来接近需求原文：

```csharp
static string Level(int percent) => percent switch
{
    < 0    => throw new ArgumentOutOfRangeException(nameof(percent)),
    0      => "空",
    <= 25  => "低",
    < 75   => "中",
    >= 75  => "高",
    int.MaxValue => "越界"
};
```

`switch` 表达式要求穷尽所有分支；漏掉情况时编译器直接报错，而不是等运行时才发现。

## 集合表达式与 LINQ

```csharp
DocumentInfo[] files =
[
    new("guide.md", "Avalonia 入门", false),
    new("draft.md", ".NET 方案", true),
    new("notes.md", "C# 记录", true)
];

var titles = files.Where(file => file.IsDirty)
                 .OrderBy(file => file.Title, StringComparer.Ordinal)
                 .Select(file => file.Title)
                 .ToArray();
```

集合表达式要求 C# 12 或更新版本。LINQ 的延迟执行有助于组合查询；需要稳定快照时再调用 `ToArray()`。

两种风格的取舍：

| 写法 | 优势 | 注意点 |
| :--- | :--- | :---: |
| 查询语法 `from … select` | 表达数据流意图 | 复杂聚合仍需方法语法 |
| 方法语法 `Where/Select` | 组合与重用更自由 | 链式过长时拆分局部变量 |

## 空值处理的三层防线

1. **类型层**：启用可空标注，让引用类型的可空性进入签名。

   ```xml
   <PropertyGroup>
     <Nullable>enable</Nullable>
   </PropertyGroup>
   ```

2. **表达式层**：`?.` 空条件访问与 `??=` 空合并赋值，压缩防御代码。
3. **模式层**：`is not null` 之外的属性模式 `{ Path.Length: > 0 }` 一并校验内容。

```csharp
if (document is { IsDirty: false } clean)
{
    return clean.Title;
}
```

~~在每个方法开头手写 `if (x == null) throw ...`~~ 已经不是默认动作；参数校验交给明确的守卫或源生成的 `ArgumentNullException.ThrowIfNull`。

## 字符串的三个实用形态

```csharp
const string app = "Vex";
const string banner = $"{app} · 文档工作区";

var raw = """
          { "id": 1, "path": "notes.md" }
          """;
```

- 常量插值字符串（C# 10）：占位符本身是常量时，结果仍可作 `const`。
- 原始字符串字面量（C# 11）：`"""` 包裹，JSON 与正则不再被转义淹没。
- 插值中的格式说明符照常可用：`$"{value:F2}"`。

## 异步加载与取消

```csharp
public static async Task<string> LoadPreviewAsync(
    string path, CancellationToken cancellationToken)
{
    var markdown = await File.ReadAllTextAsync(path, cancellationToken);
    cancellationToken.ThrowIfCancellationRequested();
    return markdown;
}
```

文件切换时应取消过期请求，并检查返回结果是否仍属于当前文档。`async` 不等于启动后台线程；IO 等待与 CPU 密集计算需要分别安排。

一个可复用的判断流程：

```mermaid
flowchart TD
  A[用户切换文档] --> B{有未完成任务?}
  B -->|是| C[取消旧 CancellationToken]
  B -->|否| D[直接读取]
  C --> D
  D --> E{结果仍属于当前文档?}
  E -->|是| F[提交到 ViewModel]
  E -->|否| G[丢弃结果]
```

## 泛型约束记录真正需要的能力

```csharp
static T FirstOrDefault<T>(IReadOnlyList<T> items, T fallback) =>
    items.Count == 0 ? fallback : items[0];
```

没有需要的能力就不额外添加约束。Nullable 标注、参数验证与清楚的返回约定，比把所有异常都吞掉更有用。

C# 13 之后，约束体系还能表达两种新形态（需要运行时配合的特性必须配套新 TFM）：

- `where T : allows ref struct`：允许 `ref struct` 作为类型实参。
- `where T : IAdditionOperators<T,T,T>`：泛型数学所需的静态抽象接口成员。

## 异常与日志的边界

> catch 必须留下可诊断的痕迹，静默吞异常等于把故障推迟到最难排查的时刻。

```csharp
try
{
    await SaveAsync(document, cancellationToken);
}
catch (IOException exception)
{
    logger.LogError(exception, "保存失败：{Path}", document.Path);
    throw;
}
```

## 小结与练习

- [x] 用值对象保存文档元数据
- [x] 用模式匹配表达互斥状态
- [x] 为异步加载接入取消令牌
- [ ] 为取消、空列表和重复标题补测试
- [ ] 把字符串样例迁移到原始字符串字面量

> 当一个抽象让调用者更难理解输入与结果时，先考虑删掉它。

---

官方参考：[C# 文档](https://learn.microsoft.com/dotnet/csharp/)、[C# 版本历史](https://learn.microsoft.com/dotnet/csharp/whats-new/csharp-version-history)。

## 延伸阅读

- 语言版本与 TFM 的绑定关系见 [《.NET 历史与版本关系》](.NET%20历史与版本关系.md)。
- 界面层如何消费这些类型见 [《Avalonia 跨平台之道》](Avalonia%20跨平台之道.md)。
- 技术方案的写作组织见 [《排版与写作》](排版与写作.md)。
