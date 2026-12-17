using Vex.Modules.Mcp.Services;
using Xunit;

namespace Vex.Tests.Services;

[Collection("VexSequential")]
public sealed class McpAuditServiceTests : IDisposable
{
    private readonly string _storePath;

    public McpAuditServiceTests()
    {
        _storePath = Path.Combine(Path.GetTempPath(), "vex-audit-tests", Guid.NewGuid().ToString("N"), "mcp-audit.jsonl");
    }

    public void Dispose()
    {
        try { Directory.Delete(Path.GetDirectoryName(_storePath)!, recursive: true); } catch { }
    }

    [Fact]
    public void Append_KeepsMemoryRingAtCapacity()
    {
        var service = new McpAuditService(_storePath);
        for (var i = 0; i < 130; i++)
        {
            service.Append(new McpAuditEntry(DateTime.Now, "dispatch", i, "e" + i));
        }

        var entries = service.MemoryEntries;
        Assert.Equal(100, entries.Count);
        Assert.Equal("e129", entries[^1].Detail);
        Assert.Equal("e30", entries[0].Detail);
    }

    [Fact]
    public void Append_WritesJsonlLinesToDisk()
    {
        var service = new McpAuditService(_storePath);
        service.Append(new McpAuditEntry(DateTime.Now, "dispatch", 64, "first"));
        service.Append(new McpAuditEntry(DateTime.Now, "rejected", 0, "bad token"));

        var lines = File.ReadAllLines(_storePath);
        Assert.Equal(2, lines.Length);
        Assert.Contains("\"action\":\"dispatch\"", lines[0]);
        Assert.Contains("\"action\":\"rejected\"", lines[1]);
    }

    [Fact]
    public void Append_RotatesWhenOverThreshold()
    {
        var service = new McpAuditService(_storePath);
        Directory.CreateDirectory(Path.GetDirectoryName(_storePath)!);
        File.WriteAllText(_storePath, new string('x', 1 << 20));

        service.Append(new McpAuditEntry(DateTime.Now, "dispatch", 1, "after rotation"));

        Assert.False(File.Exists(_storePath + ".1.jsonl") is false);
        Assert.Contains("after rotation", File.ReadAllText(_storePath));
        Assert.Equal((1 << 20), new FileInfo(_storePath + ".1.jsonl").Length);
    }

    [Fact]
    public void Append_SurvivesUnwritableDirectory()
    {
        var blockedRoot = Path.Combine(Path.GetTempPath(), "vex-audit-blocked-" + Guid.NewGuid().ToString("N"));
        var service = new McpAuditService(Path.Combine(blockedRoot, "nested", "audit.jsonl"));
        Directory.CreateDirectory(blockedRoot);
        File.SetAttributes(blockedRoot, FileAttributes.ReadOnly);

        try
        {
            service.Append(new McpAuditEntry(DateTime.Now, "dispatch", 1, "unwritable"));
            Assert.Single(service.MemoryEntries);
        }
        finally
        {
            File.SetAttributes(blockedRoot, FileAttributes.Normal);
            try { Directory.Delete(blockedRoot, recursive: true); } catch { }
        }
    }

    [Fact]
    public void ToJsonLine_SerializesAllFields()
    {
        var entry = new McpAuditEntry(new DateTime(2026, 12, 17, 9, 0, 0, DateTimeKind.Utc), "dispatch", 128, "hello");
        var line = entry.ToJsonLine();
        Assert.Contains("\"timestamp\":\"2026-12-17T09:00:00.0000000Z\"", line);
        Assert.Contains("\"action\":\"dispatch\"", line);
        Assert.Contains("\"requestBytes\":128", line);
        Assert.Contains("\"detail\":\"hello\"", line);
    }
}
