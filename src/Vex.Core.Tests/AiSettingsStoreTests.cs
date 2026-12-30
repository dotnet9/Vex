using Vex.Core.Ai;
using Vex.Core.Services;
using Xunit;

namespace Vex.Core.Tests;

[Collection("VexSequential")]
public sealed class AiSettingsStoreTests : IDisposable
{
    private readonly string _storePath;

    public AiSettingsStoreTests()
    {
        _storePath = Path.Combine(Path.GetTempPath(), "vex-ai-settings-tests", Guid.NewGuid().ToString("N"), "settings.json");
        AppSettingsStore.ConfigFilePathOverride = _storePath;
    }

    public void Dispose()
    {
        AppSettingsStore.ConfigFilePathOverride = TestSettingsGuard.ProcessDefaultPath;
        var directory = Path.GetDirectoryName(_storePath)!;
        if (Directory.Exists(directory)) Directory.Delete(directory, recursive: true);
    }

    [Fact]
    public void AiProvidersBlobIsEncryptedAtRestOnWindows()
    {
        var store = new AppSettingsStore();
        store.Update(s => s with
        {
            AiProviders = AiProviderCatalog.Serialize([new AiProvider("p1", "供应商 A", "https://x/v1", "secret-key-42", [new AiModelOption("m1", "demo-large", true)])]),
            AiActiveProvider = "p1",
            AiActiveModel = "m1"
        });

        var raw = File.ReadAllText(_storePath);
        if (OperatingSystem.IsWindows())
        {
            Assert.Contains("dpapi:", raw);
            Assert.DoesNotContain("secret-key-42", raw);
        }
        Assert.Contains("p1", raw);
        Assert.Equal("p1", store.Current.AiActiveProvider);
        Assert.Equal("m1", store.Current.AiActiveModel);
        var restored = AiProviderCatalog.Deserialize(store.Current.AiProviders);
        Assert.Equal("secret-key-42", restored[0].ApiKey);
    }

    [Fact]
    public void AiCatalogRoundtripsAndResolvesActiveModel()
    {
        var providers = new[]
        {
            new AiProvider("p1", "供应商 A", "https://x/v1", "key-1", [new AiModelOption("m1", "demo-large", true), new AiModelOption("m2", "demo-small", false)]),
            new AiProvider("p2", "本地推理", "http://127.0.0.1:11434/v1", "key-2", [new AiModelOption("local-8b", "demo local 8b", true)])
        };
        var restored = AiProviderCatalog.Deserialize(AiProviderCatalog.Serialize(providers));
        Assert.Equal(2, restored.Count);
        Assert.Equal("供应商 A", restored[0].Name);
        Assert.Equal(2, restored[0].Models.Count);
        Assert.False(restored[0].Models[1].Enabled);

        var config = AiProviderCatalog.Resolve(restored, "p1", "m1", 0.5);
        Assert.NotNull(config);
        Assert.Equal("https://x/v1", config.BaseUrl);
        Assert.Equal("key-1", config.ApiKey);
        Assert.Equal("m1", config.Model);
        Assert.Equal(0.5, config.Temperature);

        Assert.Null(AiProviderCatalog.Resolve(restored, "p1", "m2"));
        Assert.Null(AiProviderCatalog.Resolve(restored, "missing", "m1"));
        Assert.Null(AiProviderCatalog.Resolve(restored, null, null));
    }
}
