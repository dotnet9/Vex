using System.IO.Compression;
using Vex.Cli;
using Xunit;

namespace Vex.Tests.Services;

[Collection("VexSequential")]
public sealed class ConsoleCommandsTests : IDisposable
{
    private readonly DirectoryInfo _root = Directory.CreateTempSubdirectory("vex-cli-");

    public void Dispose() => _root.Delete(true);

    [Fact]
    public void ConversionPreservesSourceAndRequiresExplicitOverwrite()
    {
        var input = Path.Combine(_root.FullName, "中文 标题.md");
        var html = Path.Combine(_root.FullName, "out", "result.html");
        var back = Path.Combine(_root.FullName, "return.md");
        File.WriteAllText(input, "# Hello");
        Assert.Equal(0, Commands.Run(["convert", input, html]));
        Assert.Contains("<h1>Hello</h1>", File.ReadAllText(html));
        Assert.Equal(0, Commands.Run(["convert", html, back]));
        Assert.Contains("# Hello", File.ReadAllText(back));
        File.WriteAllText(input, "# Other");
        Assert.Equal(1, Commands.Run(["convert", input, html]));
        Assert.Contains("Hello", File.ReadAllText(html));
        Assert.Equal(0, Commands.Run(["convert", input, html, "--force"]));
        Assert.Contains("Other", File.ReadAllText(html));
        Assert.Equal("# Other", File.ReadAllText(input));
        Assert.Equal(2, Commands.Run(["convert", input, input, "--force"]));
        Assert.Equal(1, Commands.Run(["convert", back + ".md", html, "--force"]));
        Assert.Contains("Other", File.ReadAllText(html));
    }

    [Fact]
    public void ExportsReadableWordAndPngFiles()
    {
        var input = Path.Combine(_root.FullName, "document.md");
        File.WriteAllText(input, "# Hello");
        Assert.Equal(0, Commands.Run(["convert", input, input + ".docx"]));
        using var package = ZipFile.OpenRead(input + ".docx");
        Assert.NotNull(package.GetEntry("word/document.xml"));
        Assert.Equal(0, Commands.Run(["convert", input, input + ".png"]));
        Assert.Equal(new byte[] { 137, 80, 78, 71, 13, 10, 26, 10 }, File.ReadAllBytes(input + ".png")[..8]);
        Assert.Equal(0, Commands.Run(["convert", input, input + ".pdf"]));
        Assert.StartsWith("%PDF", File.ReadAllText(input + ".pdf"));
    }

    [Fact]
    public void CreatesAndExportsWithoutOverwritingOrAcceptingAmbiguousOptions()
    {
        var input = Path.Combine(_root.FullName, "new.md");
        var output = Path.ChangeExtension(input, ".html");
        Assert.Equal(0, Commands.Run(["version"]));
        Assert.Equal(0, Commands.Run(["new", input]));
        File.WriteAllText(input, "# Test");
        Assert.Equal(1, Commands.Run(["new", input]));
        Assert.Equal("# Test", File.ReadAllText(input));
        Assert.Equal(2, Commands.Run(["export", input, "-o"]));
        Assert.Equal(2, Commands.Run(["export", input, "-f", "-o", output]));
        Assert.Equal(2, Commands.Run(["export", input, "-f", "pdf", "--format", "html"]));
        Assert.Equal(2, Commands.Run(["export", input, "--format", "pdf", "-o", output]));
        Assert.False(File.Exists(output));
        Assert.Equal(0, Commands.Run(["export", input, "-f", "HTML", "--output", output]));
        Assert.Contains("Test", File.ReadAllText(output));
        Assert.Equal(0, Commands.Run(["export", input, "--force", "-o", output]));
    }

    [Fact]
    public void RejectsUnknownCommandsAndIncompleteArguments()
    {
        Assert.Equal(0, Commands.Run(["--help"]));
        Assert.Equal(2, Commands.Run(["git", "commit", "-m", "missing paths"]));
        Assert.Equal(2, Commands.Run(["git", "log", "-5"]));
        Assert.Equal(2, Commands.Run(["convert", "a.md", "b.exe"]));
        Assert.Equal(1, Commands.Run(["git", "-C", _root.FullName, "status"]));
    }
}
