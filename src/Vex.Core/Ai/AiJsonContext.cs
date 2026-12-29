using System.Text.Json.Serialization;

namespace Vex.Core.Ai;

[JsonSourceGenerationOptions(DefaultIgnoreCondition = JsonIgnoreCondition.WhenWritingNull)]
[JsonSerializable(typeof(AiChatWireRequest))]
[JsonSerializable(typeof(AiChatWireChunk))]
[JsonSerializable(typeof(AiChatWireError))]
[JsonSerializable(typeof(List<AiProvider>))]
internal sealed partial class AiJsonContext : JsonSerializerContext;
