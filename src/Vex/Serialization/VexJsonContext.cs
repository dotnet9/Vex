using System.Collections.Generic;
using System.Text.Json.Serialization;
using Vex.Modules.Appearance.Services;
using Vex.Modules.Workspace.Services;

namespace Vex.Serialization;

[JsonSourceGenerationOptions(WriteIndented = true)]
[JsonSerializable(typeof(DraftPayload))]
[JsonSerializable(typeof(List<TypographyThemeDto>))]
[JsonSerializable(typeof(Dictionary<string, string>))]
public sealed partial class VexJsonContext : JsonSerializerContext;
