using System.Text.Json.Serialization;

namespace Vex.Core.Ai;

internal sealed record AiChatWireRequest(
    [property: JsonPropertyName("model")] string Model,
    [property: JsonPropertyName("messages")] IReadOnlyList<AiChatWireMessage> Messages,
    [property: JsonPropertyName("stream")] bool Stream,
    [property: JsonPropertyName("temperature")] double? Temperature = null);

internal sealed record AiChatWireMessage(
    [property: JsonPropertyName("role")] string Role,
    [property: JsonPropertyName("content")] string Content);

internal sealed record AiChatWireChunk(
    [property: JsonPropertyName("choices")] IReadOnlyList<AiChatWireChoice>? Choices = null);

internal sealed record AiChatWireChoice(
    [property: JsonPropertyName("delta")] AiChatWireDelta? Delta = null,
    [property: JsonPropertyName("message")] AiChatWireDelta? Message = null,
    [property: JsonPropertyName("finish_reason")] string? FinishReason = null);

internal sealed record AiChatWireDelta(
    [property: JsonPropertyName("role")] string? Role = null,
    [property: JsonPropertyName("content")] string? Content = null);

internal sealed record AiChatWireError(
    [property: JsonPropertyName("error")] AiChatWireErrorBody? Error = null);

internal sealed record AiChatWireErrorBody(
    [property: JsonPropertyName("message")] string? Message = null,
    [property: JsonPropertyName("type")] string? Type = null);
