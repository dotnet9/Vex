using System.Text.Json;
using System.Text.Json.Serialization;

namespace Vex.Modules.Workspace.Services;

public sealed record DocumentTemplate(string Group, string Name, string Body, TemplateMetadata Metadata, bool BuiltIn)
{
    public string Id => Group + "/" + Name;
    public string? Outline { get; init; }
    public string[] Tags => Metadata.Tags ?? [];
    public string Summary
    {
        get
        {
            if (Metadata.Description is { } description) return description;
            foreach (var line in Body.AsSpan().EnumerateLines())
            {
                var value = line.Trim();
                if (!value.IsEmpty && value[0] != '#') return value[..Math.Min(value.Length, 180)].ToString();
            }
            return string.Empty;
        }
    }
}

public sealed record TemplateMetadata(string? Standard = null, string? Description = null, string[]? Tags = null);

[JsonSerializable(typeof(Dictionary<string, TemplateMetadata>))]
[JsonSerializable(typeof(Dictionary<string, string>))]
[JsonSourceGenerationOptions(PropertyNamingPolicy = JsonKnownNamingPolicy.CamelCase, WriteIndented = true)]
internal partial class TemplateJson : JsonSerializerContext;

public sealed class DocumentTemplates(string builtinRoot, string userRoot)
{
    private static readonly StringComparer Names = StringComparer.OrdinalIgnoreCase;

    public static bool Valid(string part)
    {
        if (string.IsNullOrWhiteSpace(part) || part.Length > 128 || part.Trim() != part || part.EndsWith('.') ||
            part.AsSpan().IndexOfAny("<>:\"/\\|?*") >= 0 || part.Any(char.IsControl)) return false;
        var stem = part.Split('.')[0].TrimEnd().ToUpperInvariant();
        return stem is not ("CON" or "PRN" or "AUX" or "NUL") &&
            !(stem.Length == 4 && stem[3] is >= '1' and <= '9' && stem[..3] is "COM" or "LPT");
    }

    public DocumentTemplate[] Load()
    {
        var path = Path.Combine(builtinRoot, "outlines.json");
        var outlines = File.Exists(path)
            ? JsonSerializer.Deserialize(File.ReadAllText(path), TemplateJson.Default.DictionaryStringString) ?? throw new JsonException()
            : new Dictionary<string, string>();
        var order = outlines.Keys.Select((key, index) => (key, index)).ToDictionary(x => x.key, x => x.index);
        var builtins = Read(builtinRoot, true)
            .Select(item => item with { Outline = outlines.GetValueOrDefault(item.Id) })
            .OrderBy(item => order.GetValueOrDefault(item.Id, int.MaxValue));
        return builtins.Concat(Read(userRoot, false)).DistinctBy(item => item.Id, Names).ToArray();
    }

    private static IEnumerable<DocumentTemplate> Read(string root, bool builtin)
    {
        if (!Directory.Exists(root) || IsLink(root)) yield break;
        var meta = ReadMetadata(root);
        foreach (var dir in Directory.EnumerateDirectories(root).Order(Names).Prepend(root))
        {
            if (IsLink(dir)) continue;
            var group = dir == root ? string.Empty : Path.GetFileName(dir);
            foreach (var path in Directory.EnumerateFiles(dir, "*.md").Order(Names))
            {
                if (IsLink(path)) continue;
                var name = Path.GetFileNameWithoutExtension(path);
                yield return new DocumentTemplate(group, name, File.ReadAllText(path),
                    meta.GetValueOrDefault(group + "/" + name) ?? new TemplateMetadata(), builtin);
            }
        }
    }

    public void Save(DocumentTemplate next, DocumentTemplate? previous = null)
    {
        if (next.BuiltIn || previous?.BuiltIn == true) throw new InvalidOperationException();
        if (string.IsNullOrWhiteSpace(next.Body)) throw new ArgumentException(nameof(next.Body));
        var target = Resolve(userRoot, next);
        if (File.Exists(Resolve(builtinRoot, next))) throw new InvalidOperationException();
        var metadata = ReadMetadata(userRoot);
        var old = previous is null ? null : CheckCurrent(previous, metadata);
        var replace = Names.Equals(target, old);
        if (!replace && File.Exists(target)) throw new IOException(next.Id);
        if (previous is not null) metadata.Remove(previous.Id);
        metadata[next.Id] = next.Metadata;
        Directory.CreateDirectory(Path.GetDirectoryName(target)!);
        Commit(old, target, next.Body, metadata);
    }

    public void Delete(DocumentTemplate item)
    {
        var metadata = ReadMetadata(userRoot);
        var target = CheckCurrent(item, metadata);
        metadata.Remove(item.Id);
        Commit(target, null, null, metadata);
    }

    private void Commit(string? old, string? target, string? content, Dictionary<string, TemplateMetadata> metadata)
    {
        var backup = old is null ? null : old + "." + Guid.NewGuid().ToString("N") + ".bak";
        if (backup is not null) File.Move(old!, backup);
        var created = false;
        try
        {
            if (target is not null)
            {
                Write(target, content!, false);
                created = true;
            }
            WriteMetadata(metadata);
        }
        catch (Exception error)
        {
            CodeWF.Toolkit.Logging.Logger.Warn($"[Templates] {error}", error);
            if (created) File.Delete(target!);
            if (backup is not null) File.Move(backup, old!);
            throw;
        }
        if (backup is not null) File.Delete(backup);
    }

    private string CheckCurrent(DocumentTemplate item, Dictionary<string, TemplateMetadata> metadata)
    {
        if (item.BuiltIn) throw new InvalidOperationException();
        var path = Resolve(userRoot, item);
        var stored = metadata.GetValueOrDefault(item.Id) ?? new TemplateMetadata();
        if (stored.Standard != item.Metadata.Standard || stored.Description != item.Metadata.Description ||
            !(stored.Tags ?? []).SequenceEqual(item.Tags) ||
            !string.Equals(File.ReadAllText(path), item.Body, StringComparison.Ordinal)) throw new IOException(item.Id);
        return path;
    }

    private static bool IsLink(string path) => (File.GetAttributes(path) & FileAttributes.ReparsePoint) != 0;

    private static string Resolve(string root, DocumentTemplate template)
    {
        if (!Valid(template.Name) || (template.Group.Length > 0 && !Valid(template.Group))) throw new ArgumentException(template.Id);
        var parent = Path.Combine(root, template.Group);
        var path = Path.Combine(parent, template.Name + ".md");
        if ((Directory.Exists(root) && IsLink(root)) || (Directory.Exists(parent) && IsLink(parent)) ||
            (File.Exists(path) && IsLink(path))) throw new IOException(template.Id);
        return path;
    }

    private static Dictionary<string, TemplateMetadata> ReadMetadata(string root)
    {
        var path = Path.Combine(root, "templates.json");
        if (!File.Exists(path)) return new(Names);
        if (IsLink(path)) throw new IOException(path);
        return new(JsonSerializer.Deserialize(File.ReadAllText(path), TemplateJson.Default.DictionaryStringTemplateMetadata)
            ?? throw new JsonException(), Names);
    }

    private void WriteMetadata(Dictionary<string, TemplateMetadata> metadata)
    {
        Write(Path.Combine(userRoot, "templates.json"),
            JsonSerializer.Serialize(metadata, TemplateJson.Default.DictionaryStringTemplateMetadata), true);
    }

    private static void Write(string file, string content, bool overwrite)
    {
        var temporary = file + "." + Guid.NewGuid().ToString("N") + ".tmp";
        try
        {
            File.WriteAllText(temporary, content);
            File.Move(temporary, file, overwrite);
        }
        finally
        {
            if (File.Exists(temporary)) File.Delete(temporary);
        }
    }
}
