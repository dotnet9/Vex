using System.Text.RegularExpressions;
using Xunit;

namespace Vex.Tests.Services;

public sealed class TokenLockstepTests
{
    private static string FindRepoRoot()
    {
        var dir = new DirectoryInfo(AppContext.BaseDirectory);
        while (dir is not null && !File.Exists(Path.Combine(dir.FullName, "Vex.slnx")))
            dir = dir.Parent;
        Assert.NotNull(dir);
        return dir!.FullName;
    }

    private static string Read(params string[] parts) =>
        File.ReadAllText(Path.Combine([FindRepoRoot(), .. parts])).Replace("\uFEFF", "");

    private static string Token(string css, string name)
    {
        var match = Regex.Match(css, @"--" + name + @":([^;]+);");
        Assert.True(match.Success, "--" + name + " missing");
        return match.Groups[1].Value.Trim();
    }

    [Fact]
    public void UiFontMatchesPrototypeEffectiveStack()
    {
        var app = Read("src", "Vex", "Styles", "tokens.css");
        var refinement = Read("design", "assets", "workbench", "refinement.css");
        Assert.Equal(Normalize(Token(refinement, "font")), Normalize(Token(app, "font")));
    }

    [Fact]
    public void MonoFontMatchesPrototypeStack()
    {
        var app = Read("src", "Vex", "Styles", "tokens.css");
        var theme = Read("design", "assets", "workbench", "theme.css");
        var match = Regex.Match(theme, @"\.mono\s*\{[^}]*font-family:\s*([^;]+);");
        Assert.True(match.Success, "prototype .mono stack missing");
        Assert.Equal(Normalize(match.Groups[1].Value.Trim()), Normalize(Token(app, "mono")));
    }

    [Fact]
    public void SerifFontMatchesPrototypeStack()
    {
        var app = Read("src", "Vex", "Styles", "tokens.css");
        var proto = Read("design", "assets", "prototype", "tokens.css");
        Assert.Equal(Normalize(Token(proto, "serif")), Normalize(Token(app, "serif")));
    }

    [Fact]
    public void ReadingChannelUsesPrototypeFamilies()
    {
        var source = Read("src", "Vex", "Modules", "Appearance", "Services", "TypographyService.cs");
        Assert.Contains(@"""Microsoft YaHei UI"", ""Segoe UI"", ""PingFang SC"", ""Noto Sans CJK SC"", ""sans-serif""", source);
        Assert.Contains(@"""Noto Serif SC"", ""Songti SC"", ""SimSun"", ""serif""", source);
        Assert.Contains(@"""Cascadia Code"", ""Cascadia Mono"", ""Consolas"", ""monospace""", source);
        Assert.DoesNotContain("Georgia", Read("src", "Vex", "Modules", "Workspace", "Views", "Workbench", "PreviewPane.awaui"));
    }

    private static string Normalize(string stack) =>
        Regex.Replace(stack.Replace("'", "\""), @"\s+", "").TrimEnd(',');
}
