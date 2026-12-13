using System.Text.Json.Serialization;

namespace Vex.Core.Services;

[JsonSourceGenerationOptions(WriteIndented = true)]
[JsonSerializable(typeof(Dictionary<string, string>))]
internal sealed partial class AppSettingsJsonContext : JsonSerializerContext;
