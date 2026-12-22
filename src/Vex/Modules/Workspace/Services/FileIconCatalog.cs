using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.Json;

namespace Vex.Modules.Workspace.Services;

/// <summary>
/// Material Icon Theme 矢量文件图标目录（内嵌 Vex.FileIconTheme.json 资源）。
/// 按文件名精确 → 多级扩展名 → 文件夹（展开/收起/根目录变体）匹配，返回 SVG 标记；
/// 无命中时回退主题内建的通用文件/文件夹图标，恒非空。明暗主题使用主题自带的 light 变体。
/// </summary>
public sealed class FileIconCatalog
{
    private static readonly string[] Sections =
        ["fileNames", "fileExtensions", "folderNames", "folderNamesExpanded"];

    private readonly Dictionary<string, string> _icons = new(StringComparer.Ordinal);
    private readonly Dictionary<string, string> _defaults = new(StringComparer.Ordinal);
    private readonly Dictionary<string, Dictionary<string, string>> _maps = new(StringComparer.Ordinal);
    private readonly Dictionary<string, Dictionary<string, string>> _lightMaps = new(StringComparer.Ordinal);

    private FileIconCatalog(JsonElement root)
    {
        if (root.TryGetProperty("icons", out var icons) && icons.ValueKind == JsonValueKind.Object)
        {
            foreach (var icon in icons.EnumerateObject())
            {
                if (icon.Value.ValueKind == JsonValueKind.String)
                {
                    _icons[icon.Name] = icon.Value.GetString() ?? string.Empty;
                }
            }
        }
        if (root.TryGetProperty("defaults", out var defaults) && defaults.ValueKind == JsonValueKind.Object)
        {
            foreach (var entry in defaults.EnumerateObject())
            {
                if (entry.Value.ValueKind == JsonValueKind.String)
                {
                    _defaults[entry.Name] = entry.Value.GetString() ?? string.Empty;
                }
            }
        }
        if (root.TryGetProperty("maps", out var mapsRoot))
        {
            ReadMaps(mapsRoot, _maps);
        }
        else
        {
            ReadMaps(root, _maps);
        }
        if (root.TryGetProperty("light", out var light))
        {
            ReadMaps(light, _lightMaps);
        }
    }

    public static FileIconCatalog Load()
    {
        var name = typeof(FileIconCatalog).Assembly.GetManifestResourceNames()
            .FirstOrDefault(candidate => candidate.EndsWith("FileIconTheme.json", StringComparison.Ordinal))
            ?? throw new FileNotFoundException("Vex.FileIconTheme.json");
        using var stream = typeof(FileIconCatalog).Assembly.GetManifestResourceStream(name)
            ?? throw new FileNotFoundException(name);
        var document = JsonDocument.Parse(stream);
        return new FileIconCatalog(document.RootElement);
    }

    /// <summary>返回匹配的 SVG 标记；无命中时按通用文件/文件夹图标回退，恒非空。</summary>
    public string ResolveSvg(string name, bool isFolder, bool expanded = false, bool light = false, bool isRoot = false)
    {
        var id = ResolveIconId(name, isFolder, expanded, light, isRoot);
        lock (_icons)
        {
            if (_icons.TryGetValue(id, out var svg) && svg.Length > 0) return svg;
            var fallbackId = _defaults.GetValueOrDefault(isFolder ? (expanded ? "folderExpanded" : "folder") : "file", isFolder ? "folder" : "file");
            return _icons.GetValueOrDefault(fallbackId, string.Empty);
        }
    }

    private string ResolveIconId(string name, bool isFolder, bool expanded, bool light, bool isRoot)
    {
        if (isFolder)
        {
            if (isRoot)
            {
                var rootId = Find("rootFolderNames", name, light)
                    ?? Find(expanded ? "folderNamesExpanded" : "folderNames", name, light);
                if (rootId is not null) return rootId;
                return _defaults.GetValueOrDefault(expanded ? "rootFolderExpanded" : "rootFolder", "folder-root");
            }
            var folderId = Find(expanded ? "folderNamesExpanded" : "folderNames", name, light);
            if (folderId is not null) return folderId;
            return _defaults.GetValueOrDefault(expanded ? "folderExpanded" : "folder", "folder");
        }
        var fileId = Find("fileNames", name, light);
        if (fileId is not null) return fileId;
        for (var dot = name.IndexOf('.'); dot >= 0; dot = name.IndexOf('.', dot + 1))
        {
            var extensionId = Find("fileExtensions", name[(dot + 1)..], light);
            if (extensionId is not null) return extensionId;
        }
        return _defaults.GetValueOrDefault("file", "file");
    }

    private string? Find(string section, string key, bool light)
    {
        if (light && _lightMaps.TryGetValue(section, out var lightMap) && lightMap.TryGetValue(key, out var lightId)) return lightId;
        return _maps.TryGetValue(section, out var map) && map.TryGetValue(key, out var id) ? id : null;
    }

    private static void ReadMaps(JsonElement root, Dictionary<string, Dictionary<string, string>> maps)
    {
        if (root.ValueKind != JsonValueKind.Object) return;
        foreach (var section in Sections)
        {
            if (!root.TryGetProperty(section, out var values) || values.ValueKind != JsonValueKind.Object) continue;
            var map = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
            foreach (var value in values.EnumerateObject())
            {
                if (value.Value.ValueKind == JsonValueKind.String && value.Value.GetString() is { Length: > 0 } id)
                {
                    map[value.Name] = id;
                }
            }
            if (map.Count > 0) maps[section] = map;
        }
    }
}
