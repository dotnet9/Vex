using System.Text.Json;
using Xunit;

namespace Vex.Tests.Services;

public sealed class I18nLeakScanTests
{
    private static readonly string[] LeakedNames = ["AwAUI", "AwA.", "StreamMark"];

    private static string FindRepoRoot()
    {
        var dir = new DirectoryInfo(AppContext.BaseDirectory);
        while (dir is not null && !File.Exists(Path.Combine(dir.FullName, "Vex.slnx")))
            dir = dir.Parent;
        Assert.NotNull(dir);
        return dir!.FullName;
    }

    [Theory]
    [InlineData("Vex_zh-CN.json")]
    [InlineData("Vex_zh-Hant.json")]
    [InlineData("Vex_en-US.json")]
    [InlineData("Vex_ja-JP.json")]
    public void UserVisibleValuesDoNotContainInternalLibraryNames(string fileName)
    {
        var path = Path.Combine(FindRepoRoot(), "src", "Vex", "I18n", fileName);
        using var document = JsonDocument.Parse(File.ReadAllText(path).Replace("\uFEFF", ""));
        var offenders = CollectLeaves(document.RootElement, string.Empty);
        Assert.True(offenders.Count == 0, $"{fileName}: {string.Join("; ", offenders)}");
    }

    private static List<string> CollectLeaves(JsonElement element, string path)
    {
        var offenders = new List<string>();
        if (element.ValueKind == JsonValueKind.String)
        {
            var value = element.GetString() ?? string.Empty;
            foreach (var name in LeakedNames)
            {
                if (value.Contains(name, StringComparison.Ordinal))
                {
                    offenders.Add($"{path} contains {name}");
                }
            }

            return offenders;
        }

        if (element.ValueKind == JsonValueKind.Object)
        {
            foreach (var property in element.EnumerateObject())
            {
                offenders.AddRange(CollectLeaves(property.Value, $"{path}.{property.Name}"));
            }
        }

        return offenders;
    }
}
