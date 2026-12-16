using System.Diagnostics;
using System.Text;
using StreamMark.Core.Streaming;
using Xunit;

namespace Vex.Tests.Spike;

[Collection("VexSequential")]
public sealed class StreamMarkSpikeTests
{
    private static string BuildLargeDocument(int targetChars)
    {
        var sb = new StringBuilder();
        var section = 0;
        while (sb.Length < targetChars)
        {
            section++;
            sb.AppendLine($"## 第 {section} 节：性能基准段落");
            sb.AppendLine();
            sb.AppendLine("这是一段用于性能基准的中文正文，包含标点、English words 与数字 12345 的混排内容，用于检验流式解析器在长文档上的吞吐表现。");
            sb.AppendLine();
            sb.AppendLine("- 列表项一：任务列表支持");
            sb.AppendLine("- 列表项二：状态待验证");
            sb.AppendLine();
            sb.AppendLine("| 列一 | 列二 | 列三 |");
            sb.AppendLine("| --- | --- | --- |");
            sb.AppendLine("| 数值 | 文本 | 混排 42 |");
            sb.AppendLine();
            sb.AppendLine("```csharp");
            sb.AppendLine("public static void Sample()");
            sb.AppendLine("{");
            sb.AppendLine("    Console.WriteLine(\"基准代码块\");");
            sb.AppendLine("}");
            sb.AppendLine("```");
            sb.AppendLine();
            if (section % 10 == 0)
            {
                sb.AppendLine("```mermaid");
                sb.AppendLine("flowchart LR");
                sb.AppendLine("    A[起点] --> B{判断}");
                sb.AppendLine("    B -->|是| C[终点]");
                sb.AppendLine("    B -->|否| A");
                sb.AppendLine("```");
                sb.AppendLine();
            }
            if (section % 20 == 0)
            {
                sb.AppendLine("> [!NOTE]");
                sb.AppendLine("> 这是一个提示块，用于覆盖 GitHub Alerts 解析。");
                sb.AppendLine();
            }
        }
        return sb.ToString();
    }

    [Fact]
    public void LoadNow_FiftyThousandChars_ParsesWithinBudget()
    {
        var markdown = BuildLargeDocument(50_000);
        Assert.True(markdown.Length >= 50_000);
        var document = new StreamingDocument();
        var clock = Stopwatch.StartNew();

        document.LoadNow(markdown);
        document.WhenIdle().GetAwaiter().GetResult();

        clock.Stop();
        Console.WriteLine($"[SPIKE] LoadNow {markdown.Length} chars = {clock.ElapsedMilliseconds} ms");
        Assert.True(clock.ElapsedMilliseconds < 3_000, $"解析耗时 {clock.ElapsedMilliseconds} ms 超出预算");
    }

    [Fact]
    public void AppendStreaming_FiftyThousandChars_InHundredChunks_CompletesWithinBudget()
    {
        var markdown = BuildLargeDocument(50_000);
        var document = new StreamingDocument();
        var chunkSize = Math.Max(1, markdown.Length / 100);
        var clock = Stopwatch.StartNew();

        for (var offset = 0; offset < markdown.Length; offset += chunkSize)
        {
            document.Append(markdown.Substring(offset, Math.Min(chunkSize, markdown.Length - offset)));
        }
        document.Complete();
        document.WhenIdle().GetAwaiter().GetResult();

        clock.Stop();
        Console.WriteLine($"[SPIKE] Stream 100 chunks {markdown.Length} chars = {clock.ElapsedMilliseconds} ms");
        Assert.True(clock.ElapsedMilliseconds < 5_000, $"流式耗时 {clock.ElapsedMilliseconds} ms 超出预算");
    }

    [Fact]
    public void IncrementalEdit_AfterLoad_CompletesWithinBudget()
    {
        var markdown = BuildLargeDocument(50_000);
        var document = new StreamingDocument();
        document.LoadNow(markdown);
        document.WhenIdle().GetAwaiter().GetResult();

        var edited = markdown.Insert(markdown.Length / 2, "\n\n## 插入的新章节\n\n插入正文内容。\n");
        var clock = Stopwatch.StartNew();

        document.LoadNow(edited);
        document.WhenIdle().GetAwaiter().GetResult();

        clock.Stop();
        Console.WriteLine($"[SPIKE] Reload after insert {edited.Length} chars = {clock.ElapsedMilliseconds} ms");
        Assert.True(clock.ElapsedMilliseconds < 3_000, $"重载耗时 {clock.ElapsedMilliseconds} ms 超出预算");
    }
}
