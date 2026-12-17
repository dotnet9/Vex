using Vex.Cli;

using Xunit;

namespace Vex.Core.Tests;

public sealed class CliLauncherTests
{
    [Theory]
    [InlineData("git")]
    [InlineData("export")]
    [InlineData("wechat")]
    [InlineData("new")]
    [InlineData("help")]
    [InlineData("--help")]
    [InlineData("version")]
    public void IsCliCommand_RecognizesKnownCommands(string command)
    {
        Assert.True(CliLauncher.IsCliCommand([command]));
    }

    [Theory]
    [InlineData("D:\\notes\\a.md")]
    [InlineData("--new-window")]
    [InlineData("--verify-ui")]
    [InlineData("")]
    public void IsCliCommand_RejectsNonCommands(string command)
    {
        Assert.False(CliLauncher.IsCliCommand([command]));
        Assert.False(CliLauncher.IsCliCommand(Array.Empty<string>()));
    }

    [Fact]
    public void ParseExport_DefaultsToHtmlWithChangedExtension()
    {
        var options = CliParser.ParseExport(["笔记.md"], out var error);
        Assert.Null(error);
        Assert.NotNull(options);
        Assert.Equal("笔记.md", options!.Input);
        Assert.Equal("html", options.Format);
        Assert.Equal("笔记.html", options.Output);
    }

    [Fact]
    public void ParseExport_UsesFormatAndOutput()
    {
        var options = CliParser.ParseExport(["-f", "pdf", "-o", "out\\a.pdf", "doc.md"], out var error);
        Assert.Null(error);
        Assert.NotNull(options);
        Assert.Equal("pdf", options!.Format);
        Assert.Equal("doc.md", options.Input);
        Assert.Equal("out\\a.pdf", options.Output);
    }

    [Fact]
    public void ParseExport_InfersFormatFromOutputExtension()
    {
        var options = CliParser.ParseExport(["doc.md", "-o", "doc.docx"], out _);
        Assert.NotNull(options);
        Assert.Equal("docx", options!.Format);
    }

    [Theory]
    [InlineData("-f", "exe")]
    public void ParseExport_RejectsUnknownFormat(params string[] args)
    {
        var options = CliParser.ParseExport(args, out var error);
        Assert.Null(options);
        Assert.False(string.IsNullOrEmpty(error));
    }

    [Fact]
    public void ParseExport_MissingInputReportsUsage()
    {
        var options = CliParser.ParseExport(["-f", "pdf"], out var error);
        Assert.Null(options);
        Assert.Contains("用法", error);
    }

    [Fact]
    public void ParseCommit_ReadsMessageAndPaths()
    {
        var options = CliParser.ParseCommit(["-m", "修正笔误", "a.md", "b.md"], out var error);
        Assert.Null(error);
        Assert.NotNull(options);
        Assert.Equal("修正笔误", options!.Message);
        Assert.Equal(["a.md", "b.md"], options.Paths);
    }

    [Fact]
    public void ParseCommit_MissingMessageReportsUsage()
    {
        var options = CliParser.ParseCommit(["a.md"], out var error);
        Assert.Null(options);
        Assert.Contains("提交说明", error);
    }

    [Fact]
    public void HelpText_ListsAllCommands()
    {
        var help = CliLauncher.HelpText();
        foreach (var keyword in new[] { "git status", "git log", "git diff", "git commit", "git push", "git pull", "git tag", "git branch", "export", "wechat", "new", "open", "version" })
        {
            Assert.Contains(keyword, help);
        }
    }

    [Fact]
    public void VersionText_ContainsAssemblyVersion()
    {
        Assert.StartsWith("Vex ", CliLauncher.VersionText());
    }
}
