using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.Json;
using System.Text.Json.Serialization;

namespace Vex.Core.Services;

[JsonSerializable(typeof(string[]))]
internal partial class RecentFolderJson : JsonSerializerContext;

public sealed class RecentFolderStore
{
    public const int MaxEntries = 5;

    private readonly string _storePath;
    private readonly object _gate = new();

    public RecentFolderStore()
        : this(Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "Vex", "recent-folders.json"))
    {
    }

    public RecentFolderStore(string storePath)
    {
        _storePath = storePath;
    }

    public IReadOnlyList<string> GetRecent()
    {
        lock (_gate)
        {
            return ReadEntries();
        }
    }

    public void Record(string path)
    {
        if (string.IsNullOrWhiteSpace(path))
        {
            return;
        }
        lock (_gate)
        {
            var entries = ReadEntries();
            entries.RemoveAll(item => string.Equals(item, path, StringComparison.OrdinalIgnoreCase));
            entries.Insert(0, path);
            if (entries.Count > MaxEntries)
            {
                entries.RemoveRange(MaxEntries, entries.Count - MaxEntries);
            }
            WriteEntries(entries);
        }
    }

    public bool Remove(string path)
    {
        lock (_gate)
        {
            var entries = ReadEntries();
            if (entries.RemoveAll(item => string.Equals(item, path, StringComparison.OrdinalIgnoreCase)) == 0)
            {
                return false;
            }
            return WriteEntries(entries);
        }
    }

    public void SeedNewestFirstIfEmpty(IEnumerable<string> entries)
    {
        var seeded = entries
            .Where(item => !string.IsNullOrWhiteSpace(item))
            .Distinct(OperatingSystem.IsWindows() ? StringComparer.OrdinalIgnoreCase : StringComparer.Ordinal)
            .Take(MaxEntries)
            .ToList();
        if (seeded.Count == 0)
        {
            return;
        }
        lock (_gate)
        {
            if (ReadEntries().Count > 0)
            {
                return;
            }
            WriteEntries(seeded);
        }
    }

    private List<string> ReadEntries()
    {
        try
        {
            if (!File.Exists(_storePath))
            {
                return [];
            }
            var payload = JsonSerializer.Deserialize(File.ReadAllText(_storePath), RecentFolderJson.Default.StringArray);
            return payload?.Where(item => !string.IsNullOrWhiteSpace(item)).ToList() ?? [];
        }
        catch (Exception error) when (error is IOException or JsonException or UnauthorizedAccessException)
        {
            CodeWF.Toolkit.Logging.Logger.Warn($"[RecentFolders] {error}", error);
            return [];
        }
    }

    private bool WriteEntries(List<string> entries)
    {
        try
        {
            var directory = Path.GetDirectoryName(_storePath);
            if (!string.IsNullOrEmpty(directory))
            {
                Directory.CreateDirectory(directory);
            }
            var temporary = _storePath + "." + Guid.NewGuid().ToString("N") + ".tmp";
            try
            {
                File.WriteAllText(temporary, JsonSerializer.Serialize(entries.ToArray(), RecentFolderJson.Default.StringArray));
                File.Move(temporary, _storePath, overwrite: true);
                return true;
            }
            finally
            {
                if (File.Exists(temporary)) File.Delete(temporary);
            }
        }
        catch (Exception error) when (error is IOException or UnauthorizedAccessException)
        {
            CodeWF.Toolkit.Logging.Logger.Warn($"[RecentFolders] {error}", error);
            return false;
        }
    }
}
