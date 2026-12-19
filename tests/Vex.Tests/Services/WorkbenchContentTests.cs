using Vex.Modules.Appearance.Services;
using Vex.Modules.Workspace.Services;
using Xunit;

namespace Vex.Tests.Services;

[Collection("VexSequential")]
public sealed class WorkbenchContentTests
{
    [Fact]
    public void TableExportPreservesUnicodeQuotesAndEscapesSpreadsheetFormulas()
    {
        var table = DocumentTable.TryParse("| 城市 | 备注 |\r\n|---|---|\r\n| 成都 | =SUM(1,2) |\r\n| 武汉 | a,\"b\" |");
        Assert.NotNull(table);
        Assert.Equal("\"城市\",\"备注\"\r\n\"成都\",\"'=SUM(1,2)\"\r\n\"武汉\",\"a,\"\"b\"\"\"", table.ToCsv());
        var bold = DocumentTable.TryParse("| **标题** |\n|---|\n| 文本 |");
        Assert.NotNull(bold);
        Assert.Equal("**标题**", bold!.Rows[0][0]);
        Assert.Equal("标题", bold.Plain![0][0]);
        Assert.Contains("**标题**", DocumentTableOperations.Serialize(bold));
        Assert.Contains("\"**标题**\"", bold.ToCsv());
        Assert.Equal("**标题**", DocumentTable.TryParse(DocumentTableOperations.Serialize(bold))!.Rows[0][0]);
    }

    [Fact]
    public void SourcePositionRoundTripsCrLfAndSurrogatePairs()
    {
        const string text = "城市🌿\r\n# 成都\n";
        foreach (var offset in new[] { 0, 2, 4, 6, 9, text.Length })
        {
            var position = SourceCoordinates.Position(text, offset);
            Assert.Equal(offset, SourceCoordinates.Offset(text, position.Line, position.Column));
        }
    }

    [Fact]
    public void SystemThemeAndCustomPaletteSurviveSettingsReload()
    {
        var theme = new ThemeService();
        theme.Set("system");
        theme.SetSystemDark(true);
        Assert.True(theme.IsDark);
        theme.SetSystemDark(false);
        Assert.False(theme.IsDark);
        var colors = new PaletteColors("#ffffff", "#eeeeee", "#000000", "#333399");
        var custom = new CustomPalette(Guid.NewGuid().ToString("N"), "测试", colors, colors);
        Assert.False(theme.SavePalette(custom with { Light = colors with { Accent = "red;--fg:black" } }));
        Assert.True(theme.SavePalette(custom));
        var json = System.Text.Json.JsonSerializer.Serialize(new AppSettings { Palette = theme.Palette, CustomPalettes = theme.CustomPalettes });
        var restored = System.Text.Json.JsonSerializer.Deserialize<AppSettings>(json)!;
        var other = new ThemeService();
        other.RestorePalettes(restored.CustomPalettes);
        other.SetPalette(restored.Palette);
        Assert.Equal(custom, other.CurrentCustom);
        other.RemoveCustom(custom.Key);
        Assert.Null(other.CurrentCustom);
    }
}
