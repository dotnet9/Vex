using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using AwAUI.Text;
using Vex.Core.Fonts;

namespace Vex.Modules.Appearance.Services;

public sealed record SystemFontFamily(string Name, string EnglishName, string FilePath);

public interface ISystemFontCatalog
{
    IReadOnlyList<SystemFontFamily> GetFamilies();
}

public sealed class NullSystemFontCatalog : ISystemFontCatalog
{
    public static readonly NullSystemFontCatalog Instance = new();

    public IReadOnlyList<SystemFontFamily> GetFamilies() => [];
}

public sealed class SystemFontCatalog : ISystemFontCatalog
{
    private static readonly string[] SupportedExtensions = [".ttf", ".otf", ".ttc", ".otc"];

    private readonly Func<IReadOnlyList<string>> _filesProvider;
    private IReadOnlyList<SystemFontFamily>? _cache;

    public SystemFontCatalog(Func<IReadOnlyList<string>> filesProvider) => _filesProvider = filesProvider;

    public void Invalidate() => _cache = null;

    public IReadOnlyList<SystemFontFamily> GetFamilies()
    {
        if (_cache is { } cached) return cached;
        var families = Enumerate();
        if (families.Count == 0) return families;
        _cache = families;
        return families;
    }

    private IReadOnlyList<SystemFontFamily> Enumerate()
    {
        IReadOnlyList<string> files;
        try
        {
            files = _filesProvider();
        }
        catch (Exception error)
        {
            CodeWF.Toolkit.Logging.Logger.Warn($"[SystemFontCatalog] provider failed: {error.Message}", error);
            return [];
        }
        var byName = new Dictionary<string, SystemFontFamily>(StringComparer.OrdinalIgnoreCase);
        foreach (var file in files)
        {
            if (!IsSupported(file) || byName.Count > 4096) continue;
            try
            {
                using var stream = new FileStream(file, FileMode.Open, FileAccess.Read, FileShare.Read);
                foreach (var face in SfntFamilyNameReader.Read(stream))
                {
                    if (byName.ContainsKey(face.Name)) continue;
                    byName[face.Name] = new SystemFontFamily(face.Name, face.EnglishName, file);
                }
            }
            catch (Exception error)
            {
                CodeWF.Toolkit.Logging.Logger.Warn($"[SystemFontCatalog] skip {file}: {error.Message}", error);
            }
        }
        return [.. byName.Values.OrderBy(family => family.Name, StringComparer.CurrentCulture)];
    }

    private static bool IsSupported(string file)
    {
        var extension = Path.GetExtension(file);
        return extension.Length > 0 && SupportedExtensions.Contains(extension, StringComparer.OrdinalIgnoreCase);
    }
}

public static class SystemFontCatalogFactory
{
    private static readonly Lazy<ISystemFontCatalog> SharedInstance = new(BuildShared);

    public static ISystemFontCatalog Shared => SharedInstance.Value;

    public static ISystemFontCatalog Create(Func<IReadOnlyList<string>> filesProvider) => new SystemFontCatalog(filesProvider);

    private static ISystemFontCatalog BuildShared()
    {
        try
        {
            return new SystemFontCatalog(() => SystemFonts.Default.FontFiles);
        }
        catch (Exception error)
        {
            CodeWF.Toolkit.Logging.Logger.Warn($"[SystemFontCatalog] fallback to null: {error.Message}", error);
            return NullSystemFontCatalog.Instance;
        }
    }
}
