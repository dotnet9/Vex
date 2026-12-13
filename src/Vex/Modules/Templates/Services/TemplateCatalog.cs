using System.Text.Json;
using System.Text.Json.Serialization;

namespace Vex.Modules.Templates.Services;

public enum TemplateSaveResult
{
        Created,

        Overwritten,

        BlockedByBuiltin,

        InvalidName,
}

public sealed record TemplateMeta(
    string? Standard = null,
    string? Description = null,
    IReadOnlyList<string>? Tags = null);

[JsonSourceGenerationOptions(WriteIndented = true, PropertyNamingPolicy = JsonKnownNamingPolicy.CamelCase)]
[JsonSerializable(typeof(Dictionary<string, TemplateMeta>))]
internal sealed partial class TemplateMetaJsonContext : JsonSerializerContext;

public sealed class TemplateCatalog
{
    public const string UngroupedGroup = "我的模板";
    private const string MetaFileName = "templates.json";

    private readonly string _builtinRoot;
    private readonly Func<string?> _userDirectoryProvider;

    public TemplateCatalog(string builtinRoot, Func<string?> userDirectoryProvider)
    {
        _builtinRoot = builtinRoot;
        _userDirectoryProvider = userDirectoryProvider;
    }

        public static string ResolveBuiltinRoot()
    {
        var resources = Path.GetFullPath(Path.Combine(AppContext.BaseDirectory, "..", "Resources", "Templates"));
        return OperatingSystem.IsMacOS() && Directory.Exists(resources)
            ? resources
            : Path.Combine(AppContext.BaseDirectory, "Templates");
    }

        public static string DefaultUserDirectory { get; } = Path.Combine(
        Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "Vex", "Templates");

        public string ResolveUserDirectory()
    {
        var configured = _userDirectoryProvider();
        return string.IsNullOrWhiteSpace(configured)
            ? DefaultUserDirectory
            : configured!;
    }

        public IReadOnlyList<TemplateItem> LoadAll()
    {
        var items = new List<TemplateItem>();
        items.AddRange(LoadRoot(_builtinRoot, isBuiltin: true));
        items.AddRange(LoadRoot(ResolveUserDirectory(), isBuiltin: false));
        return items;
    }

        public IReadOnlyList<TemplateItem> LoadRoot(string root, bool isBuiltin, List<string>? errors = null)
    {
        var items = new List<TemplateItem>();
        if (string.IsNullOrWhiteSpace(root) || !Directory.Exists(root)) return items;
        var meta = LoadMeta(root);
        foreach (var folder in Directory.EnumerateDirectories(root).Order(StringComparer.Ordinal))
        {
            var group = Path.GetFileName(folder);
            foreach (var file in Directory.EnumerateFiles(folder, "*.md").Order(StringComparer.Ordinal))
            {
                AppendFile(items, meta, root, group, file, isBuiltin, errors);
            }
        }
        foreach (var file in Directory.EnumerateFiles(root, "*.md").Order(StringComparer.Ordinal))
        {
            AppendFile(items, meta, root, UngroupedGroup, file, isBuiltin, errors);
        }
        return items;
    }

    private static void AppendFile(
        List<TemplateItem> items, Dictionary<string, TemplateMeta> meta,
        string root, string group, string file, bool isBuiltin, List<string>? errors)
    {
        try
        {
            var name = Path.GetFileNameWithoutExtension(file);
            var identity = group + "/" + name;
            meta.TryGetValue(identity, out var itemMeta);
            items.Add(new TemplateItem(
                group, name,
                Standard: itemMeta?.Standard ?? string.Empty,
                Description: itemMeta?.Description ?? string.Empty,
                itemMeta?.Tags ?? [],
                File.ReadAllText(file),
                IsBuiltin: isBuiltin));
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            errors?.Add(Path.GetFileName(file) + "：" + ex.Message);
        }
    }

        public bool IsProtectedIdentity(string group, string name)
    {
        var folder = group == UngroupedGroup ? _builtinRoot : Path.Combine(_builtinRoot, group);
        return File.Exists(Path.Combine(folder, name + ".md"));
    }

        public TemplateSaveResult SaveUserTemplate(
        string group, string name, IReadOnlyList<string> tags, string body)
    {
        if (string.IsNullOrWhiteSpace(name) || name.IndexOfAny(Path.GetInvalidFileNameChars()) >= 0)
            return TemplateSaveResult.InvalidName;
        if (IsProtectedIdentity(group, name))
            return TemplateSaveResult.BlockedByBuiltin;

        var userDirectory = ResolveUserDirectory();
        Directory.CreateDirectory(userDirectory);
        var folder = group == UngroupedGroup ? userDirectory : Path.Combine(userDirectory, group);
        Directory.CreateDirectory(folder);
        var path = Path.Combine(folder, name + ".md");
        var overwritten = File.Exists(path);
        File.WriteAllText(path, body);

        var root = userDirectory;
        var meta = LoadMeta(root);
        var identity = group + "/" + name;
        if (tags.Count > 0) meta[identity] = new TemplateMeta(Tags: [.. tags]);
        else meta.Remove(identity);
        SaveMeta(root, meta);
        return overwritten ? TemplateSaveResult.Overwritten : TemplateSaveResult.Created;
    }

        public bool DeleteUserTemplate(string group, string name)
    {
        if (IsProtectedIdentity(group, name)) return false;
        var userDirectory = ResolveUserDirectory();
        var folder = group == UngroupedGroup ? userDirectory : Path.Combine(userDirectory, group);
        var path = Path.Combine(folder, name + ".md");
        if (!File.Exists(path)) return false;
        File.Delete(path);
        var meta = LoadMeta(userDirectory);
        if (meta.Remove(group + "/" + name)) SaveMeta(userDirectory, meta);
        return true;
    }

        public string GetUserTemplatePath(string group, string name)
    {
        var userDirectory = ResolveUserDirectory();
        var folder = group == UngroupedGroup ? userDirectory : Path.Combine(userDirectory, group);
        return Path.Combine(folder, name + ".md");
    }

        public Dictionary<string, TemplateMeta> LoadMeta(string root)
    {
        var path = Path.Combine(root, MetaFileName);
        try
        {
            if (!File.Exists(path)) return [];
            var json = File.ReadAllText(path);
            return JsonSerializer.Deserialize(json, TemplateMetaJsonContext.Default.DictionaryStringTemplateMeta) ?? [];
        }
        catch (Exception ex) when (ex is JsonException or IOException)
        {
            return [];
        }
    }

    private void SaveMeta(string root, Dictionary<string, TemplateMeta> meta)
    {
        Directory.CreateDirectory(root);
        File.WriteAllText(Path.Combine(root, MetaFileName), JsonSerializer.Serialize(meta, TemplateMetaJsonContext.Default.DictionaryStringTemplateMeta));
    }
}
