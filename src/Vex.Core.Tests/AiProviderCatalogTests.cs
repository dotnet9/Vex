using Vex.Core.Ai;
using Xunit;

namespace Vex.Core.Tests;

public sealed class AiProviderCatalogTests
{
    private static IReadOnlyList<AiProvider> Sample()
    {
        return
        [
            new AiProvider("p1", "供应商 A", "https://a/v1", "k1", [new AiModelOption("m1", "demo-large", true)])
        ];
    }

    [Fact]
    public void AddProviderAppendsEmptyEntryWithGeneratedId()
    {
        var next = AiProviderCatalog.AddProvider(Sample(), "供应商 B");
        Assert.Equal(2, next.Count);
        Assert.Equal("供应商 B", next[1].Name);
        Assert.Empty(next[1].Models);
        Assert.NotEqual(next[0].Id, next[1].Id);
        Assert.StartsWith("prov-", next[1].Id);
    }

    [Fact]
    public void RemoveProviderKeepsOthersUntouched()
    {
        var next = AiProviderCatalog.RemoveProvider(Sample(), "p1");
        Assert.Empty(next);
    }

    [Fact]
    public void UpdateProviderChangesOnlyGivenFields()
    {
        var next = AiProviderCatalog.UpdateProvider(Sample(), "p1", "新名称", "https://new/v1", null);
        Assert.Equal("新名称", next[0].Name);
        Assert.Equal("https://new/v1", next[0].BaseUrl);
        Assert.Equal("k1", next[0].ApiKey);
        Assert.Single(next[0].Models);
    }

    [Fact]
    public void AddModelAppendsEnabledModel()
    {
        var next = AiProviderCatalog.AddModel(Sample(), "p1", "m2", "demo-small");
        Assert.Equal(2, next[0].Models.Count);
        Assert.True(next[0].Models[1].Enabled);
        Assert.Equal("demo-small", next[0].Models[1].Name);
    }

    [Fact]
    public void RemoveModelDeletesOnlyTargetRow()
    {
        var withTwo = AiProviderCatalog.AddModel(Sample(), "p1", "m2", "demo-small");
        var next = AiProviderCatalog.RemoveModel(withTwo, "p1", "m1");
        Assert.Single(next[0].Models);
        Assert.Equal("m2", next[0].Models[0].Id);
    }

    [Fact]
    public void RenameModelKeepsIdAndToggles()
    {
        var renamed = AiProviderCatalog.RenameModel(Sample(), "p1", "m1", "demo-xl");
        Assert.Equal("m1", renamed[0].Models[0].Id);
        Assert.Equal("demo-xl", renamed[0].Models[0].Name);
        var disabled = AiProviderCatalog.SetModelEnabled(renamed, "p1", "m1", false);
        Assert.False(disabled[0].Models[0].Enabled);
    }

    [Fact]
    public void ResolveRejectsIncompleteEndpoints()
    {
        var providers = new[]
        {
            new AiProvider("p1", "供应商 A", string.Empty, "k1", [new AiModelOption("m1", "demo-large", true)]),
            new AiProvider("p2", "供应商 B", "https://b/v1", string.Empty, [new AiModelOption("m1", "demo-large", true)])
        };
        Assert.Null(AiProviderCatalog.Resolve(providers, "p1", "m1"));
        Assert.Null(AiProviderCatalog.Resolve(providers, "p2", "m1"));
    }

    [Fact]
    public void AddProviderFromPresetPreFillsNameUrlAndModels()
    {
        var preset = new AiProviderPreset("deepseek", "DeepSeek", "https://api.deepseek.com", ["deepseek-chat", "deepseek-reasoner"]);
        var next = AiProviderCatalog.AddProviderFromPreset(Sample(), preset);
        Assert.Equal(2, next.Count);
        Assert.Equal("DeepSeek", next[1].Name);
        Assert.Equal("https://api.deepseek.com", next[1].BaseUrl);
        Assert.Equal(string.Empty, next[1].ApiKey);
        Assert.Equal(2, next[1].Models.Count);
        Assert.All(next[1].Models, m => Assert.True(m.Enabled));
    }

    [Fact]
    public void PresetFileParsesProvidersAndToleratesBrokenJson()
    {
        const string json = """
            {
              "providers": [
                { "id": "deepseek", "name": "DeepSeek", "baseUrl": "https://api.deepseek.com", "models": ["deepseek-chat"] },
                { "id": "blank", "name": "NoUrl", "baseUrl": "", "models": [] }
              ]
            }
            """;
        var presets = AiPresetsFile.Parse(json);
        Assert.Single(presets);
        Assert.Equal("deepseek", presets[0].Id);
        Assert.Equal("DeepSeek", presets[0].Name);
        Assert.Equal(["deepseek-chat"], presets[0].Models);
        Assert.Empty(AiPresetsFile.Parse("{broken"));
    }

    [Fact]
    public void DeserializeToleratesCorruptAndBlankBlobs()
    {
        Assert.Empty(AiProviderCatalog.Deserialize("not json {"));
        Assert.Empty(AiProviderCatalog.Deserialize(""));
        Assert.Empty(AiProviderCatalog.Deserialize(null));
    }

    [Fact]
    public void MutationsOnUnknownProviderAreNoOps()
    {
        var sample = Sample();
        Assert.Single(AiProviderCatalog.AddModel(sample, "ghost", "m", "n"));
        Assert.Single(AiProviderCatalog.RemoveModel(sample, "ghost", "m"));
        Assert.Single(AiProviderCatalog.UpdateProvider(sample, "ghost", "n", null, null));
        Assert.Single(AiProviderCatalog.RemoveProvider(sample, "ghost"));
        var untouched = AiProviderCatalog.UpdateProvider(sample, "ghost", "n", null, null)[0];
        Assert.Equal("p1", untouched.Id);
        Assert.Equal("k1", untouched.ApiKey);
        Assert.Single(untouched.Models);
    }
}
