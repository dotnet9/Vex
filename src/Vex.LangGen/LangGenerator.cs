using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using System.Text.Json;
using Microsoft.CodeAnalysis;

namespace Vex.LangGen;

[Generator]
public sealed class LangGenerator : ISourceGenerator
{
    public void Initialize(GeneratorInitializationContext context)
    {
    }

    public void Execute(GeneratorExecutionContext context)
    {
        foreach (var file in context.AdditionalFiles)
        {
            var fileName = Path.GetFileName(file.Path);
            var separator = fileName.LastIndexOf('_');
            if (separator <= 0 || !fileName.EndsWith("_zh-CN.json", StringComparison.Ordinal)) continue;
            var project = fileName.Substring(0, separator);
            var text = file.GetText(context.CancellationToken)?.ToString();
            if (text is null) continue;
            Emit(context, project, text, Path.GetFileNameWithoutExtension(file.Path));
        }
    }

    private static void Emit(GeneratorExecutionContext context, string project, string text, string hintName)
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
            if (!root.TryGetProperty("Vex", out var ns))
            {
                Report(context, hintName, "VEXLANG002", $"Missing Vex namespace root in {hintName}.");
                return;
            }
            var buffer = new StringBuilder();
            buffer.Append("namespace ").Append(project).Append("\n{\n");
            foreach (var node in ns.EnumerateObject())
            {
                if (node.Value.ValueKind != JsonValueKind.Object) continue;
                if (string.Equals(node.Name, "VexL", StringComparison.Ordinal)
                    && node.Value.EnumerateObject().All(leaf => leaf.Value.ValueKind == JsonValueKind.String))
                {
                    EmitFlatClass(buffer, node, project + ".VexL");
                }
            }
            var suffix = project.Substring(project.LastIndexOf('.') + 1);
            if (ns.TryGetProperty(suffix, out var tree))
            {
                var objects = tree.EnumerateObject().Where(candidate => candidate.Value.ValueKind == JsonValueKind.Object).ToList();
                if (objects.Count > 0)
                {
                    buffer.Append("    public static partial class L\n    {\n")
                        .Append("        public const string Prefix = \"").Append(project).Append(".\";\n");
                    foreach (var node in objects)
                    {
                        EmitNode(buffer, node, project + "." + node.Name, "        ");
                    }
                    buffer.Append("    }\n");
                }
            }
            buffer.Append("}\n");
            context.AddSource(hintName + ".g.cs", buffer.ToString());
        }
    }

    private static void EmitFlatClass(StringBuilder buffer, JsonProperty node, string keyPrefix)
    {
        buffer.Append("    public static partial class ").Append(node.Name).Append("\n    {\n");
        foreach (var leaf in node.Value.EnumerateObject())
        {
            if (leaf.Value.ValueKind != JsonValueKind.String) continue;
            buffer.Append("        public const string ").Append(leaf.Name)
                .Append(" = \"").Append(keyPrefix).Append('.').Append(leaf.Name).Append("\";\n");
        }
        buffer.Append("    }\n");
    }

    private static void EmitNode(StringBuilder buffer, JsonProperty node, string keyPrefix, string indent)
    {
        buffer.Append(indent).Append("public static class ").Append(node.Name).Append('\n')
            .Append(indent).Append("{\n");
        foreach (var leaf in node.Value.EnumerateObject())
        {
            if (leaf.Value.ValueKind != JsonValueKind.String) continue;
            buffer.Append(indent).Append("    public const string ").Append(leaf.Name)
                .Append(" = \"").Append(keyPrefix).Append('.').Append(leaf.Name).Append("\";\n");
        }
        foreach (var child in node.Value.EnumerateObject())
        {
            if (child.Value.ValueKind == JsonValueKind.Object)
            {
                EmitNode(buffer, child, keyPrefix + "." + child.Name, indent + "    ");
            }
        }
        buffer.Append(indent).Append("}\n");
    }

    private static void Report(GeneratorExecutionContext context, string hintName, string id, string message)
    {
        context.ReportDiagnostic(Diagnostic.Create(
            new DiagnosticDescriptor(id, "Language resource error", message, "Vex.LangGen",
                DiagnosticSeverity.Error, isEnabledByDefault: true), Location.None));
    }
}
