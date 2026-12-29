using Vex.Core.Shell;
using Xunit;

namespace Vex.Core.Tests;

public sealed class ShellRevealServiceTests
{
    [Fact]
    public void BuildCommand_WindowsUsesExplorerSelect()
    {
        var command = ShellRevealService.BuildCommand("D:\\笔记\\甲.md", "windows");
        Assert.Equal("explorer.exe /select,\"D:\\笔记\\甲.md\"", command);
    }

    [Fact]
    public void BuildCommand_MacosUsesOpenReveal()
    {
        var command = ShellRevealService.BuildCommand("/Users/a/甲.md", "macos");
        Assert.Equal("open -R \"/Users/a/甲.md\"", command);
    }

    [Fact]
    public void BuildCommand_LinuxOpensParentDirectoryForFiles()
    {
        var command = ShellRevealService.BuildCommand("/home/a/笔记/甲.md", "linux", isDirectory: false);
        Assert.Equal("xdg-open \"/home/a/笔记\"", command);
    }

    [Fact]
    public void BuildCommand_LinuxOpensDirectoryItself()
    {
        var command = ShellRevealService.BuildCommand("/home/a/笔记", "linux", isDirectory: true);
        Assert.Equal("xdg-open \"/home/a/笔记\"", command);
    }

    [Fact]
    public void BuildCommand_EmptyPathReturnsNull()
    {
        Assert.Null(ShellRevealService.BuildCommand(" ", "windows"));
        Assert.Null(ShellRevealService.BuildCommand("甲.md", "unknown"));
    }
}
