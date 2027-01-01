using System.Text.RegularExpressions;
using Vex.Core.Services;
using Xunit;

namespace Vex.Core.Tests;

public sealed class CrashDumpTests : IDisposable
{
    private readonly string _root;

    public CrashDumpTests()
    {
        _root = Path.Combine(Path.GetTempPath(), "vex-crash-tests", Guid.NewGuid().ToString("N"));
    }

    public void Dispose()
    {
        if (Directory.Exists(_root)) Directory.Delete(_root, recursive: true);
    }

    private static DateTimeOffset Tick(int minutes) =>
        new DateTimeOffset(2026, 6, 1, 12, 0, 0, TimeSpan.Zero).AddMinutes(minutes);

    [Fact]
    public void WriteCreatesFileNamedWithUtcTimestampAndProcessId()
    {
        var writer = new CrashDumpWriter(_root, clock: () => Tick(0), processId: () => 4321);
        var dump = writer.Write("terminating", new InvalidOperationException("boom"), isTerminating: true);
        Assert.NotNull(dump);
        Assert.Equal(Path.Combine(_root, "crash-20260601-120000-000-pid4321.log"), dump.FilePath);
        Assert.True(File.Exists(dump.FilePath));
        Assert.Matches(@"^crash-\d{8}-\d{6}-\d{3}-pid\d+\.log$", Path.GetFileName(dump.FilePath));
    }

    [Fact]
    public void ContentContainsUtcTimeVersionOsAndExceptionToString()
    {
        var writer = new CrashDumpWriter(_root, clock: () => Tick(5), processId: () => 77);
        Exception failure;
        try
        {
            throw new InvalidOperationException("boom");
        }
        catch (InvalidOperationException caught)
        {
            failure = caught;
        }
        var dump = writer.Write("background", failure, isTerminating: false);
        Assert.NotNull(dump);
        var content = File.ReadAllText(dump.FilePath);
        Assert.Contains("time-utc: 2026-06-01T12:05:00.000Z", content);
        Assert.Contains("channel: background", content);
        Assert.Contains("terminating: false", content);
        Assert.Matches(@"(?m)^version: \d+(\.\d+){1,3}\r?$", content);
        Assert.Matches(@"(?m)^process-id: \d+\r?$", content);
        Assert.Matches(@"(?m)^os: .+$", content);
        Assert.Contains("InvalidOperationException: boom", content);
        Assert.Contains("CrashDumpTests", content);
    }

    [Fact]
    public void ContentWithoutExceptionNamesNonExceptionFailure()
    {
        var writer = new CrashDumpWriter(_root, clock: () => Tick(0));
        var dump = writer.Write("background", null);
        Assert.NotNull(dump);
        Assert.Contains("unknown non-exception failure", File.ReadAllText(dump.FilePath));
    }

    [Fact]
    public void WriteReturnsNullWithoutThrowingWhenRootIsUnusable()
    {
        var filePath = Path.Combine(_root, "not-a-directory");
        Directory.CreateDirectory(Path.GetDirectoryName(filePath)!);
        File.WriteAllText(filePath, "occupied");
        var writer = new CrashDumpWriter(filePath, clock: () => Tick(0));
        var dump = writer.Write("terminating", new InvalidOperationException("boom"));
        Assert.Null(dump);
    }

    [Fact]
    public void PruneKeepsMostRecentDumpsOnly()
    {
        var stamp = 0;
        var writer = new CrashDumpWriter(_root, clock: () => Tick(stamp), processId: () => 4321);
        var names = new List<string>();
        for (var index = 0; index < CrashDumpWriter.MaxDumps + 3; index++)
        {
            stamp = index;
            var dump = writer.Write("background", new InvalidOperationException("boom " + index));
            Assert.NotNull(dump);
            names.Add(Path.GetFileName(dump.FilePath));
        }
        var remaining = Directory.GetFiles(_root, "crash-*.log").Select(Path.GetFileName).Order().ToList();
        Assert.Equal(CrashDumpWriter.MaxDumps, remaining.Count);
        Assert.DoesNotContain(names[0], remaining);
        Assert.DoesNotContain(names[1], remaining);
        Assert.DoesNotContain(names[2], remaining);
        Assert.Contains(names[^1], remaining);
    }

    [Fact]
    public void InstallWritesDumpAndRaisesDumpWritten()
    {
        CrashLog.ResetForTests();
        var dumps = new List<CrashDumpRecord>();
        CrashLog.DumpWritten += dumps.Add;
        try
        {
            CrashLog.Install(_root);
            var dump = CrashLog.Write("unobserved-task", new InvalidOperationException("task failure"));
            Assert.NotNull(dump);
            Assert.True(File.Exists(dump.FilePath));
            Assert.Single(dumps);
            Assert.Equal(dump.FilePath, dumps.Single().FilePath);
            Assert.Equal("unobserved-task", dumps.Single().Channel);
        }
        finally
        {
            CrashLog.DumpWritten -= dumps.Add;
            CrashLog.ResetForTests();
        }
    }

    [Fact]
    public void DefaultRootUsesDataRootCrashSubdirectory()
    {
        var separator = Path.DirectorySeparatorChar.ToString();
        Assert.EndsWith(separator + "crash", CrashDumpWriter.DefaultRoot(), StringComparison.Ordinal);
        Assert.EndsWith(separator + "crash", CrashLog.Directory, StringComparison.Ordinal);
        Assert.StartsWith(VexData.Root, CrashDumpWriter.DefaultRoot(), StringComparison.Ordinal);
        Assert.StartsWith(VexData.Root, CrashLog.Directory, StringComparison.Ordinal);
    }
}
