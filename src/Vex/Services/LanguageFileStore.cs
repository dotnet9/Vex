using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using System.Text.Json;

namespace Vex.Services;

public sealed class LangNode
{
    public string Name { get; set; } = string.Empty;
    public string? Value { get; set; }
    public List<LangNode> Children { get; } = new();
    public bool IsLeaf => Value is not null;
}

public sealed class LanguageDocument
{
    public string Project { get; init; } = string.Empty;
    public string Culture { get; init; } = string.Empty;
    public string Language { get; set; } = string.Empty;
    public string Description { get; set; } = string.Empty;
    public LangNode Root { get; init; } = new();
    public string FileName { get; init; } = string.Empty;
}

public sealed class LanguageFileStore
{
    public static readonly string[] BuiltInCultures = ["zh-CN", "zh-Hant", "en-US", "ja-JP"];

    private readonly Dictionary<string, Dictionary<string, LanguageDocument>> _documents =
        new(StringComparer.Ordinal);

    private readonly HashSet<(string Project, string Culture)> _dirty = new();

    public LanguageFileStore(string rootFolder)
    {
        RootFolder = rootFolder;
        Load();
    }

    public string RootFolder { get; }

    public IReadOnlyList<string> Projects { get; private set; } = Array.Empty<string>();

    public IReadOnlyList<string> Cultures { get; private set; } = Array.Empty<string>();

    public bool IsBuiltin(string culture) => BuiltInCultures.Contains(culture);

    public void Load()
    {
        _documents.Clear();
        _dirty.Clear();
        if (Directory.Exists(RootFolder))
        {
            foreach (var file in Directory.GetFiles(RootFolder, "*.json"))
            {
                var name = Path.GetFileNameWithoutExtension(file);
                var separator = name.LastIndexOf('_');
                if (separator <= 0 || separator == name.Length - 1) continue;
                try
                {
                    var document = Parse(name[..separator], name[(separator + 1)..], file);
                    if (document is null) continue;
                    if (!_documents.TryGetValue(document.Project, out var byCulture))
                    {
                        byCulture = new Dictionary<string, LanguageDocument>(StringComparer.Ordinal);
                        _documents[document.Project] = byCulture;
                    }
                    byCulture[document.Culture] = document;
                }
                catch (JsonException)
                {
                }
            }
        }
        Projects = _documents.Keys.OrderBy(name => name, StringComparer.Ordinal).ToArray();
        var customs = _documents.Values.SelectMany(byCulture => byCulture.Keys)
            .Distinct().Where(culture => !BuiltInCultures.Contains(culture))
            .OrderBy(culture => culture, StringComparer.Ordinal);
        Cultures = BuiltInCultures.Where(culture => _documents.Values.Any(byCulture => byCulture.ContainsKey(culture)))
            .Concat(customs).ToArray();
    }

    public IReadOnlyList<string> Keys(string project)
    {
        var byCulture = _documents.GetValueOrDefault(project);
        var template = byCulture?.GetValueOrDefault(BuiltInCultures[0])
            ?? byCulture?.Values.FirstOrDefault();
        if (template is null) return Array.Empty<string>();
        var start = template.Root.Children.FirstOrDefault(child => child.Name == "Lang");
        if (start is null) return Array.Empty<string>();
        var keys = new List<string>();
        CollectKeys(start, "Lang", keys);
        return keys;
    }

    public string? GetValue(string project, string culture, string key)
    {
        var node = FindNode(_documents.GetValueOrDefault(project)?.GetValueOrDefault(culture)?.Root, key);
        return node?.Value;
    }

    public bool SetValue(string project, string culture, string key, string value)
    {
        var node = FindNode(_documents.GetValueOrDefault(project)?.GetValueOrDefault(culture)?.Root, key);
        if (node is null) return false;
        node.Value = value;
        _dirty.Add((project, culture));
        return true;
    }

    public bool IsDirty(string project, string culture) => _dirty.Contains((project, culture));

    public void Save(string project, string culture)
    {
        var document = _documents.GetValueOrDefault(project)?.GetValueOrDefault(culture)
            ?? throw new InvalidOperationException($"Missing language document {project}/{culture}.");
        var path = PathOf(project, culture);
        Directory.CreateDirectory(Path.GetDirectoryName(path)!);
        File.WriteAllText(path, Serialize(document), new UTF8Encoding(false));
        _dirty.Remove((project, culture));
    }

    public void CreateLanguage(string culture, string displayName)
    {
        if (string.IsNullOrWhiteSpace(culture)) throw new ArgumentException("Culture name is empty.", nameof(culture));
        foreach (var project in Projects)
        {
            var template = _documents.GetValueOrDefault(project)?.GetValueOrDefault(BuiltInCultures[0])
                ?? _documents.GetValueOrDefault(project)?.Values.FirstOrDefault();
            if (template is null) continue;
            var root = CloneEmpty(template.Root);
            _documents[project][culture] = new LanguageDocument
            {
                Project = project,
                Culture = culture,
                Language = string.IsNullOrWhiteSpace(displayName) ? culture : displayName,
                Description = project + " language resources for " + culture + ".",
                Root = root,
                FileName = project + "_" + culture + ".json",
            };
            Save(project, culture);
        }
        Cultures = _documents.Values.SelectMany(byCulture => byCulture.Keys)
            .Distinct().OrderBy(name => name, StringComparer.Ordinal).ToArray();
    }

    public void DeleteLanguage(string culture)
    {
        foreach (var project in Projects)
        {
            var path = PathOf(project, culture);
            if (File.Exists(path)) File.Delete(path);
            _documents.GetValueOrDefault(project)?.Remove(culture);
        }
        Cultures = _documents.Values.SelectMany(byCulture => byCulture.Keys)
            .Distinct().OrderBy(name => name, StringComparer.Ordinal).ToArray();
    }

    private string PathOf(string project, string culture) =>
        Path.Combine(RootFolder, project + "_" + culture + ".json");

    private static LanguageDocument? Parse(string project, string culture, string file)
    {
        using var document = JsonDocument.Parse(File.ReadAllText(file));
        var root = document.RootElement;
        if (!root.TryGetProperty("cultureName", out var cultureElement)) return null;
        if (!root.TryGetProperty("language", out var languageElement)) return null;
        if (!root.TryGetProperty("description", out var descriptionElement)) return null;
        if (!root.TryGetProperty("Lang", out _)) return null;
        return new LanguageDocument
        {
            Project = project,
            Culture = culture,
            Language = languageElement.GetString() ?? string.Empty,
            Description = descriptionElement.GetString() ?? string.Empty,
            Root = ParseNode(root),
            FileName = Path.GetFileName(file),
        };
    }

    private static LangNode ParseNode(JsonElement element)
    {
        var node = new LangNode();
        if (element.ValueKind == JsonValueKind.Object)
        {
            foreach (var property in element.EnumerateObject())
            {
                var child = ParseNode(property.Value);
                child.Name = property.Name;
                node.Children.Add(child);
            }
        }
        else
        {
            node.Value = element.ValueKind == JsonValueKind.String ? element.GetString() ?? string.Empty : element.ToString();
        }
        return node;
    }

    private static LangNode CloneEmpty(LangNode source)
    {
        var clone = new LangNode { Name = source.Name, Value = source.IsLeaf ? string.Empty : null };
        foreach (var child in source.Children) clone.Children.Add(CloneEmpty(child));
        return clone;
    }

    private static void CollectKeys(LangNode node, string prefix, List<string> keys)
    {
        foreach (var child in node.Children)
        {
            var path = prefix.Length == 0 ? child.Name : prefix + "." + child.Name;
            if (child.IsLeaf && child.Children.Count == 0) keys.Add(path);
            else CollectKeys(child, path, keys);
        }
    }

    private static LangNode? FindNode(LangNode? root, string key)
    {
        if (root is null) return null;
        var parts = key.Split('.');
        var current = root;
        foreach (var part in parts)
        {
            current = current.Children.FirstOrDefault(child => child.Name == part);
            if (current is null) return null;
        }
        return current;
    }

    private static string Serialize(LanguageDocument document)
    {
        using var stream = new MemoryStream();
        using (var writer = new Utf8JsonWriter(stream, new JsonWriterOptions { Indented = true }))
        {
            writer.WriteStartObject();
            writer.WriteString("cultureName", document.Culture);
            writer.WriteString("language", document.Language);
            writer.WriteString("description", document.Description);
            foreach (var child in document.Root.Children)
            {
                if (child.Name is "cultureName" or "language" or "description") continue;
                WriteNode(writer, child);
            }
            writer.WriteEndObject();
        }
        return Encoding.UTF8.GetString(stream.ToArray()) + "\n";
    }

    private static void WriteNode(Utf8JsonWriter writer, LangNode node)
    {
        if (node.IsLeaf)
        {
            writer.WriteString(node.Name, node.Value);
            return;
        }
        writer.WriteStartObject(node.Name);
        foreach (var child in node.Children) WriteNode(writer, child);
        writer.WriteEndObject();
    }
}
