using System.Diagnostics;

using Xunit;

namespace Vex.Git.Tests;

/// <summary>
/// git textconv 外部转换：.gitattributes 映射 + .git/config 驱动解析、外部命令优先、
/// 失败回落内置提取、-diff 显式禁用。依赖系统 git 的用例在缺失环境时跳过。
/// </summary>
public sealed class TextConvResolverTests : IDisposable
{
    private readonly TestRepository _repo = new();

    private static string EchoCommand => OperatingSystem.IsWindows() ? "cmd /c echo" : "echo";

    private static bool GitAvailable()
    {
        try
        {
            using var process = Process.Start(new ProcessStartInfo("git", "--version")
            {
                RedirectStandardOutput = true,
                RedirectStandardError = true,
                UseShellExecute = false,
                CreateNoWindow = true,
            });
            if (process is null) return false;
            process.StandardOutput.ReadToEnd();
            return process.WaitForExit(3000) && process.ExitCode == 0;
        }
        catch
        {
            return false;
        }
    }

    [Fact]
    public void Resolve_NoGitAttributes_NoCommand()
    {
        var resolution = TextConvResolver.Resolve(_repo.Root, "sample.docx");

        Assert.False(resolution.HasCommand);
        Assert.False(resolution.Disabled);
    }

    [Fact]
    public void Resolve_ExtensionMapping_ResolvesCommand()
    {
        if (!GitAvailable()) Assert.Skip("系统 git 不可用");
        _repo.SetGitAttributes("*.docx diff=fancyword\n");
        _repo.SetTextConvDriver("fancyword", EchoCommand + " EXTERNAL-CONV");

        var resolution = TextConvResolver.Resolve(_repo.Root, "sample.docx");

        Assert.True(resolution.HasCommand);
        Assert.False(resolution.Disabled);
    }

    [Fact]
    public void TryConvert_RunsExternalCommand()
    {
        var output = TextConvResolver.TryConvert(EchoCommand + " EXTERNAL-CONV", new MemoryStream([1, 2, 3]));

        Assert.NotNull(output);
        Assert.Contains("EXTERNAL-CONV", output);
    }

    [Fact]
    public void TextDiff_TextConvTakesPriorityOverBuiltin()
    {
        if (!GitAvailable()) Assert.Skip("系统 git 不可用");
        _repo.SetGitAttributes("*.txt diff=marker\n");
        _repo.SetTextConvDriver("marker", EchoCommand + " EXTERNAL-CONV");
        _repo.Write("note.txt", "真实内容一"u8.ToArray());
        _repo.CommitAll();
        _repo.Write("note.txt", "真实内容二"u8.ToArray());

        var diff = _repo.Service.TextDiff("note.txt");

        Assert.NotNull(diff);
        var rows = TextConvRows(diff);
        // 外部命令输出替换了真实文本内容（每次调用临时文件路径不同，两侧产出 +/- 行），证明走了 textconv
        Assert.Contains(rows, r => r.Text.Contains("EXTERNAL-CONV"));
        Assert.DoesNotContain(rows, r => r.Text.Contains("真实内容"));
    }

    [Fact]
    public void TextDiff_BrokenTextConv_FallsBackToBuiltin()
    {
        _repo.SetGitAttributes("*.txt diff=broken\n");
        _repo.SetTextConvDriver("broken", "vex-missing-textconv-command-xyz");
        _repo.Write("note.txt", "真实内容一"u8.ToArray());
        _repo.CommitAll();
        _repo.Write("note.txt", "真实内容二"u8.ToArray());

        var diff = _repo.Service.TextDiff("note.txt");

        Assert.NotNull(diff);
        var rows = TextConvRows(diff);
        Assert.Contains(('-', "真实内容一"), rows);
        Assert.Contains(('+', "真实内容二"), rows);
    }

    [Fact]
    public void TextDiff_DisabledAttribute_TreatedAsBinary()
    {
        _repo.SetGitAttributes("*.docx -diff\n");
        _repo.Write("sample.docx", TestDocumentFactory.Docx((null, "不应提取")));
        _repo.CommitAll();
        _repo.Write("sample.docx", TestDocumentFactory.Docx((null, "仍然不应提取")));

        Assert.Null(_repo.Service.TextDiff("sample.docx"));
    }

    [Fact]
    public void Resolve_ComplexPatternIgnored_FallsBackToBuiltin()
    {
        if (!GitAvailable()) Assert.Skip("系统 git 不可用");
        _repo.SetGitAttributes("docs/**/*.docx diff=fancyword\n"); // 复杂 glob：解析器忽略
        _repo.SetTextConvDriver("fancyword", EchoCommand + " EXTERNAL-CONV");

        var resolution = TextConvResolver.Resolve(_repo.Root, "docs/a.docx");

        Assert.False(resolution.HasCommand);
        Assert.False(resolution.Disabled);
    }

    private static List<(char Kind, string Text)> TextConvRows(TextDiff diff) =>
        [.. diff.Hunks.SelectMany(h => h.Lines).Select(l => (l.Kind, l.Text))];

    public void Dispose() => _repo.Dispose();
}
