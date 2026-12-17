using System;
using System.Collections.Generic;
using System.IO;
using System.Text;
using System.Text.Json;

namespace Vex.Modules.Mcp.Services;

public sealed record McpAuditEntry(
    DateTime Timestamp,
    string Action,
    long RequestBytes,
    string Detail)
{
    public string ToJsonLine()
    {
        return JsonSerializer.Serialize(new
        {
            timestamp = Timestamp.ToString("O"),
            action = Action,
            requestBytes = RequestBytes,
            detail = Detail,
        });
    }
}

public sealed class McpAuditService
{
    public const int MemoryCapacity = 100;
    public const long RotationThresholdBytes = 1L << 20;

    private readonly string _storePath;
    private readonly object _gate = new();
    private readonly List<McpAuditEntry> _memory = [];

    public McpAuditService(string storePath)
    {
        _storePath = storePath;
    }

    public IReadOnlyList<McpAuditEntry> MemoryEntries
    {
        get
        {
            lock (_gate)
            {
                return _memory.ToArray();
            }
        }
    }

    public void Append(McpAuditEntry entry)
    {
        lock (_gate)
        {
            _memory.Add(entry);
            if (_memory.Count > MemoryCapacity)
            {
                _memory.RemoveRange(0, _memory.Count - MemoryCapacity);
            }
            WriteDiskLocked(entry);
        }
    }

    private void WriteDiskLocked(McpAuditEntry entry)
    {
        try
        {
            var directory = Path.GetDirectoryName(_storePath);
            if (string.IsNullOrEmpty(directory) is false)
            {
                Directory.CreateDirectory(directory);
            }
            if (File.Exists(_storePath) && new FileInfo(_storePath).Length >= RotationThresholdBytes)
            {
                var rotated = _storePath + ".1.jsonl";
                File.Move(_storePath, rotated, overwrite: true);
            }
            File.AppendAllText(_storePath, entry.ToJsonLine() + "\n", new UTF8Encoding(false));
        }
        catch (IOException)
        {
        }
        catch (UnauthorizedAccessException)
        {
        }
    }
}
