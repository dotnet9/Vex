using Vex.Core.Services;

using Xunit;

namespace Vex.Core.Tests;

public sealed class ExternalEditorDetectorTests
{
    [Theory]
    [InlineData("\"d:\\Users\\Administrator\\AppData\\Local\\Programs\\Microsoft VS Code\\Code.exe\" --open-url -- \"%1\"",
        "d:\\Users\\Administrator\\AppData\\Local\\Programs\\Microsoft VS Code\\Code.exe")]
    [InlineData("\"D:\\Users\\Administrator\\AppData\\Local\\Programs\\Trae CN\\Trae CN.exe\" \"--open-url\" \"--\" \"%1\"",
        "D:\\Users\\Administrator\\AppData\\Local\\Programs\\Trae CN\\Trae CN.exe")]
    [InlineData("C:\\Program Files\\Editor\\app.exe /open \"%1\"", "C:\\Program Files\\Editor\\app.exe")]
    [InlineData("\"C:\\dir with space\\tool.exe\"", "C:\\dir with space\\tool.exe")]
    public void TryParseCommandExe_ExtractsFirstExecutableToken(string command, string expected)
    {
        Assert.True(ExternalEditorDetector.TryParseCommandExe(command, out var executable));
        Assert.Equal(expected, executable);
    }

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("   ")]
    [InlineData("\"%1\"")]
    [InlineData("--open-url \"%1\"")]
    [InlineData("notanexecutable")]
    public void TryParseCommandExe_RejectsInvalidInput(string? command)
    {
        Assert.False(ExternalEditorDetector.TryParseCommandExe(command, out _));
    }

    [Theory]
    [InlineData("d:\\Users\\Administrator\\AppData\\Local\\Programs\\Microsoft VS Code\\Code.exe",
        "d:\\Users\\Administrator\\AppData\\Local\\Programs\\Microsoft VS Code\\Code.exe")]
    [InlineData("C:\\Tools\\idea64.exe,0", "C:\\Tools\\idea64.exe")]
    [InlineData("\"D:\\bin\\pycharm64.exe\",-525", "D:\\bin\\pycharm64.exe")]
    [InlineData("\"C:\\Program Files\\Rider\\rider64.exe\"", "C:\\Program Files\\Rider\\rider64.exe")]
    public void TryParseDisplayIcon_ExtractsExecutablePath(string displayIcon, string expected)
    {
        Assert.True(ExternalEditorDetector.TryParseDisplayIcon(displayIcon, out var executable));
        Assert.Equal(expected, executable);
    }

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData(",0")]
    [InlineData("%SystemRoot%\\system32\\imageres.dll,-10")]
    public void TryParseDisplayIcon_RejectsInvalidInput(string? displayIcon)
    {
        Assert.False(ExternalEditorDetector.TryParseDisplayIcon(displayIcon, out _));
    }
}
