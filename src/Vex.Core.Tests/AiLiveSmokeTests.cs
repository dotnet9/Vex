using System.Text.Json;
using Vex.Core.Ai;
using Xunit;

namespace Vex.Core.Tests;

public sealed class AiLiveSmokeTests
{
    [Fact]
    public async Task LiveProvidersAnswerWhenKeysFilePresent()
    {
        var keysPath = Environment.GetEnvironmentVariable("VEX_AI_KEYS_FILE");
        if (string.IsNullOrWhiteSpace(keysPath) || !File.Exists(keysPath))
        {
            Assert.Skip("Set VEX_AI_KEYS_FILE to a json file with provider keys to run the live smoke.");
            return;
        }
        using var document = JsonDocument.Parse(File.ReadAllText(keysPath));
        var cases = new List<(string Name, AiEndpointConfig Config)>();
        var deepseek = ReadKey(document, "deepseek");
        if (!string.IsNullOrWhiteSpace(deepseek))
            cases.Add(("deepseek", new AiEndpointConfig("https://api.deepseek.com", deepseek, "deepseek-chat", 0.3)));
        var glm = ReadKey(document, "glm");
        if (!string.IsNullOrWhiteSpace(glm))
            cases.Add(("glm", new AiEndpointConfig("https://open.bigmodel.cn/api/paas/v4", glm, "glm-4-flash", 0.3)));
        Assert.NotEmpty(cases);

        using var client = new OpenAiCompatibleChatClient();
        foreach (var (name, config) in cases)
        {
            var probe = await client.ProbeAsync(config);
            if (!probe.Ok) probe = await client.ProbeAsync(config);
            Assert.True(probe.Ok, $"{name} probe failed: {probe.Detail}");
            var answer = await client.ChatAsync(config, [new AiChatMessage("user", "只回复两个字：收到")]);
            Assert.False(string.IsNullOrWhiteSpace(answer), $"{name} returned an empty answer");
        }
    }

    private static string? ReadKey(JsonDocument document, string name)
    {
        return document.RootElement.TryGetProperty(name, out var value) ? value.GetString() : null;
    }
}
