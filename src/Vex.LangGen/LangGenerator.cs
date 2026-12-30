using System;
using System.Collections.Generic;
using System.IO;
using System.Text;
using System.Text.Json;
using Microsoft.CodeAnalysis;

namespace Vex.LangGen;

[Generator]
public sealed class LangGenerator : IIncrementalGenerator
{
    private static readonly DiagnosticDescriptor MissingLangNode = new(
        "VEXLANG002", "Invalid language resource",
        "Missing 'Lang' node under '{0}' in '{1}'", "Vex.LangGen",
        Microsoft.CodeAnalysis.DiagnosticSeverity.Error, isEnabledByDefault: true);

    public void Initialize(IncrementalGeneratorInitializationContext context)
    {
        var sources = context.AdditionalTextsProvider
            .Where(static file => file.Path.EndsWith("_zh-CN.json", StringComparison.Ordinal))
            .Select(static (file, token) => new LangSource(file.Path, file.GetText(token)?.ToString() ?? string.Empty));

        context.RegisterSourceOutput(sources, static (context, source) =>
            Emit(context, ProjectName(source.Path), source.Text, Path.GetFileNameWithoutExtension(source.Path)));
    }

    internal sealed record LangSource(string Path, string Text);

    private static string ProjectName(string path)
    {
        var fileName = Path.GetFileName(path);
        var separator = fileName.LastIndexOf('_');
        return separator <= 0 ? string.Empty : fileName.Substring(0, separator);
    }

    private static void Emit(SourceProductionContext context, string project, string text, string hintName)
    {
        JsonDocument document;
        try
        {
            document = JsonDocument.Parse(text);
        }
        catch (JsonException error)
        {
            Report(context, hintName, "VEXLANG001", $"Invalid language json: {error.Message}");
            return;
        }
        using (document)
        {
            var root = document.RootElement;
            if (!root.TryGetProperty("Lang", out var tree))
            {
                Report(context, hintName, "VEXLANG002", $"Missing 'Lang' node under '{project}' in {hintName}.");
                return;
            }
            var prefix = "Lang.";
            var buffer = new StringBuilder();
            buffer.Append("namespace ").Append(project).Append("\n{\n");
            buffer.Append("    public static partial class Lang\n    {\n");
            buffer.Append("        public const string Prefix = \"").Append(prefix).Append("\";\n");
            foreach (var section in tree.EnumerateObject())
            {
                if (section.Value.ValueKind != JsonValueKind.Object) continue;
                buffer.Append("        public static class ").Append(section.Name).Append("\n        {\n");
                EmitLeaves(buffer, section.Value, prefix + section.Name, "            ");
                buffer.Append("        }\n");
            }
            buffer.Append("    }\n}");
            context.AddSource(hintName + ".g.cs", buffer.ToString());
        }
    }

    private static void EmitLeaves(StringBuilder buffer, JsonElement element, string keyPrefix, string indent)
    {
        foreach (var property in element.EnumerateObject())
        {
            if (property.Value.ValueKind == JsonValueKind.String)
            {
                buffer.Append(indent).Append("public const string ").Append(property.Name)
                    .Append(" = \"").Append(keyPrefix).Append('.').Append(property.Name).Append("\";\n");
            }
            else if (property.Value.ValueKind == JsonValueKind.Object)
            {
                buffer.Append(indent).Append("public static class ").Append(property.Name).Append("\n")
                    .Append(indent).Append("{\n");
                EmitLeaves(buffer, property.Value, keyPrefix + "." + property.Name, indent + "    ");
                buffer.Append(indent).Append("}\n");
            }
        }
    }

    private static void Report(SourceProductionContext context, string hintName, string id, string message)
    {
        context.ReportDiagnostic(Diagnostic.Create(
            new DiagnosticDescriptor(id, "Language resource error", message, "Vex.LangGen",
                Microsoft.CodeAnalysis.DiagnosticSeverity.Error, isEnabledByDefault: true), Location.None));
    }
}
