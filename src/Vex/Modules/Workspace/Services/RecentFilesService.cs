using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.Json;

namespace Vex.Modules.Workspace.Services;

public sealed class RecentFilesService
{
    private const int MaxEntries = 20;

    private readonly string _storePath;
    private readonly object _gate = new();

    public RecentFilesService(string storePath)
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

    public void Record(string filePath)
    {
        if (string.IsNullOrWhiteSpace(filePath))
        {
            return;
        }
        lock (_gate)
        {
            var entries = ReadEntries();
            entries.RemoveAll(item => string.Equals(item, filePath, StringComparison.OrdinalIgnoreCase));
            entries.Insert(0, filePath);
            if (entries.Count > MaxEntries)
            {
                entries.RemoveRange(MaxEntries, entries.Count - MaxEntries);
            }
            WriteEntries(entries);
        }
    }

    public void Remove(string filePath)
    {
        lock (_gate)
        {
            var entries = ReadEntries();
            if (entries.RemoveAll(item => string.Equals(item, filePath, StringComparison.OrdinalIgnoreCase)) > 0)
            {
                WriteEntries(entries);
            }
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
            var payload = JsonSerializer.Deserialize<string[]>(File.ReadAllText(_storePath));
            return payload?.Where(item => !string.IsNullOrWhiteSpace(item)).ToList() ?? [];
        }
        catch (IOException)
        {
            return [];
        }
        catch (JsonException)
        {
            return [];
        }
    }

    private void WriteEntries(List<string> entries)
    {
        try
        {
            var directory = Path.GetDirectoryName(_storePath);
            if (!string.IsNullOrEmpty(directory))
            {
                Directory.CreateDirectory(directory);
            }
            var temporary = _storePath + "." + Guid.NewGuid().ToString("N") + ".tmp";
            File.WriteAllText(temporary, JsonSerializer.Serialize(entries));
            File.Move(temporary, _storePath, overwrite: true);
        }
        catch (IOException)
        {
        }
    }
}
