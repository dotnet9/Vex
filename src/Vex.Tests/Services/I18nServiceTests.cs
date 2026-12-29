using Vex.Services;
using System.Text.Json;
using System.Text.RegularExpressions;
using Vex.Modules.Appearance.Services;
using Xunit;

namespace Vex.Tests.Services;

[Collection("VexSequential")]
public sealed class I18nServiceTests
{
    [Fact]
    public void EveryLocaleHasNonemptyStringsAndMatchingPlaceholders()
    {
        static Dictionary<string, string> Load(string culture)
        {
            var path = Path.Combine(AppContext.BaseDirectory, "i18n", $"Vex_{culture}.json");
            Assert.True(File.Exists(path), "missing language file: " + path);
            using var json = JsonDocument.Parse(File.ReadAllText(path));
            var strings = new Dictionary<string, string>();
            void Visit(JsonElement node, string prefix)
            {
                foreach (var property in node.EnumerateObject())
                {
                    var key = prefix + property.Name;
                    if (property.Value.ValueKind == JsonValueKind.Object) Visit(property.Value, key + ".");
                    else if (property.Value.ValueKind == JsonValueKind.String)
                    {
                        var value = property.Value.GetString();
                        Assert.False(string.IsNullOrWhiteSpace(value), $"{culture} {key}");
                        strings.Add(key, value);
                    }
                }
            }
            Visit(json.RootElement, "");
            return strings;
        }

        static string[] Arguments(string value) => Regex.Matches(value, @"\{(\d+)\b")
            .Select(match => match.Groups[1].Value).Distinct().Order().ToArray();

        var service = new I18nService();
        var baseline = Load(I18nService.DefaultCulture);
        foreach (var culture in service.Cultures)
        {
            var translations = Load(culture);
            Assert.Equal(baseline.Keys.Order(), translations.Keys.Order());
            foreach (var (key, value) in translations)
                Assert.True(Arguments(baseline[key]).SequenceEqual(Arguments(value)), $"{culture} {key}");
        }
    }

    [Fact]
    public void LanguagePreferenceSurvivesReopeningSettings()
    {
        var settings = new MemorySettings();
        settings.Update(s => s with { CultureName = "unknown" });
        var service = new I18nService();
        LanguagePreferences.Apply(service, settings);
        Assert.Equal(I18nService.DefaultCulture, service.Culture);
        Assert.Equal(["简体中文", "繁體中文", "English", "日本語"], service.LanguageNames);
        foreach (var index in new[] { 1, 2, 3, 0 })
        {
            service.Select(index);
            var reopened = new I18nService();
            LanguagePreferences.Apply(reopened, settings);
            Assert.Equal(index, reopened.SelectedIndex);
            Assert.Equal(service.LanguageNames[index], reopened.DisplayName);
        }
    }

    private sealed class MemorySettings : Vex.Core.Services.IAppSettingsStore
    {
        public Vex.Core.Models.AppSettings Current { get; private set; } = new();

        public Vex.Core.Models.AppSettings Update(Func<Vex.Core.Models.AppSettings, Vex.Core.Models.AppSettings> update)
            => Current = update(Current);
    }

    [Theory]
    [InlineData("zh_TW", "zh-Hant")]
    [InlineData("zh-hk", "zh-Hant")]
    [InlineData("ja", "ja-JP")]
    [InlineData("EN-us", "en-US")]
    [InlineData(null, "zh-CN")]
    public void StoredAliasesResolveToSupportedLocales(string? stored, string expected) =>
        Assert.Equal(expected, I18nService.ResolvePreference(stored));

    [Fact]
    public void DefaultCulture_IsZhCN()
    {
        var service = new I18nService();
        Assert.Equal("zh-CN", service.Culture);
        Assert.Equal("简体中文", service.DisplayName);
    }

    [Fact]
    public void T_ReturnsKnownValueForExistingKey()
    {
        var service = new I18nService();
        Assert.Equal("打开文件夹…", service.T("Lang.FileTreeView.OpenFolder"));
    }

    [Fact]
    public void T_ReturnsKeyItselfForMissingKey()
    {
        var service = new I18nService();
        Assert.Equal("Vex.VexL.DefinitelyMissing", service.T("Vex.VexL.DefinitelyMissing"));
    }

    [Fact]
    public void T_FormatsArguments()
    {
        var service = new I18nService();
        Assert.Equal("已保存 10:05", service.T("Lang.WorkbenchViewModel.WorkbenchSavedFormat", "10:05"));
    }

    [Fact]
    public void SetCulture_SwitchesLanguageAndRaisesEvent()
    {
        var service = new I18nService();
        var changes = 0;
        service.LanguageChanged += () => changes++;
        service.SetCulture("en-US");
        Assert.Equal(1, changes);
        Assert.Equal("en-US", service.Culture);
        Assert.NotEqual("打开文件夹", service.T("Lang.FileTreeView.OpenFolder"));
    }

    [Fact]
    public void SetCulture_SameCultureDoesNotRaiseEvent()
    {
        var service = new I18nService();
        var changes = 0;
        service.LanguageChanged += () => changes++;
        service.SetCulture("zh-CN");
        Assert.Equal(0, changes);
    }

    [Fact]
    public void SetCulture_RejectsUnknownCulture()
    {
        var service = new I18nService();
        Assert.Throws<ArgumentOutOfRangeException>(() => service.SetCulture("xx-XX"));
    }
}
