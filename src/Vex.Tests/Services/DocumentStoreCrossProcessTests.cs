using System.Diagnostics;
using Vex.Modules.Workspace.Services;
using Xunit;

namespace Vex.Tests.Services;

[Collection("VexSequential")]
public sealed class DocumentStoreCrossProcessTests : IDisposable
{
    private readonly string _root;
    private readonly List<Process> _processes = [];

    public DocumentStoreCrossProcessTests()
    {
        _root = Path.Combine(Path.GetTempPath(), "vex-cross-process-tests", Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(_root);
    }

    public void Dispose()
    {
        foreach (var process in _processes)
        {
            try
            {
                if (!process.HasExited)
                {
                    process.Kill(entireProcessTree: true);
                }
            }
            catch (Exception error) when (error is InvalidOperationException or ObjectDisposedException)
            {
                Console.Error.WriteLine($"[CrossProcess] {error.Message}");
            }
            process.Dispose();
        }
        TestDirectory.Delete(_root);
    }

    private string TempPath(string name) => Path.Combine(_root, name);

    private static string ProbePath => Path.Combine(AppContext.BaseDirectory, OperatingSystem.IsWindows() ? "Vex.CommitProbe.exe" : "Vex.CommitProbe");

    private Process StartProbe(string path, string content, string gateDirectory, string identity)
    {
        var start = new ProcessStartInfo
        {
            FileName = ProbePath,
            UseShellExecute = false,
        };
        start.ArgumentList.Add(path);
        start.ArgumentList.Add(content);
        start.ArgumentList.Add(gateDirectory);
        start.ArgumentList.Add(identity);
        var process = Process.Start(start);
        Assert.NotNull(process);
        _processes.Add(process!);
        return process!;
    }

    private static void WaitForGate(string gateDirectory, string name, Func<bool> condition)
    {
        var target = Path.Combine(gateDirectory, name);
        for (var i = 0; i < 3000 && !condition(); i++)
        {
            Thread.Sleep(10);
        }
        Assert.True(condition(), $"gate timeout: {target}");
    }

    private static async Task<int> ExitCodeAsync(Process process)
    {
        await process.WaitForExitAsync(new CancellationTokenSource(TimeSpan.FromSeconds(60)).Token);
        return process.ExitCode;
    }

    [Fact]
    public async Task SecondProcessCommittingAgainstStaleBaselineConflictsAndKeepsFirstWrite()
    {
        var path = TempPath("stale.md");
        await File.WriteAllTextAsync(path, "original", TestContext.Current.CancellationToken);
        var gate = TempPath("gate-stale");
        Directory.CreateDirectory(gate);
        var first = StartProbe(path, "from-first", gate, "first");
        var second = StartProbe(path, "from-second", gate, "second");
        WaitForGate(gate, "first.ready", () => File.Exists(Path.Combine(gate, "first.ready")));
        WaitForGate(gate, "second.ready", () => File.Exists(Path.Combine(gate, "second.ready")));

        await File.WriteAllTextAsync(Path.Combine(gate, "go-first"), "", TestContext.Current.CancellationToken);
        Assert.Equal(0, await ExitCodeAsync(first));
        Assert.Equal("from-first", await File.ReadAllTextAsync(path, TestContext.Current.CancellationToken));

        await File.WriteAllTextAsync(Path.Combine(gate, "go-second"), "", TestContext.Current.CancellationToken);
        Assert.Equal(30, await ExitCodeAsync(second));
        Assert.Equal("from-first", await File.ReadAllTextAsync(path, TestContext.Current.CancellationToken));
        Assert.Empty(Directory.GetFiles(_root, "*.tmp", SearchOption.AllDirectories));
    }

    [Fact]
    public async Task SimultaneousCrossProcessCommitsNeverLeavePartialFiles()
    {
        var path = TempPath("race.md");
        await File.WriteAllTextAsync(path, "original", TestContext.Current.CancellationToken);
        var gate = TempPath("gate-race");
        Directory.CreateDirectory(gate);
        var alpha = StartProbe(path, "from-alpha", gate, "alpha");
        var beta = StartProbe(path, "from-beta", gate, "beta");
        WaitForGate(gate, "alpha.ready", () => File.Exists(Path.Combine(gate, "alpha.ready")));
        WaitForGate(gate, "beta.ready", () => File.Exists(Path.Combine(gate, "beta.ready")));

        await File.WriteAllTextAsync(Path.Combine(gate, "go-alpha"), "", TestContext.Current.CancellationToken);
        await File.WriteAllTextAsync(Path.Combine(gate, "go-beta"), "", TestContext.Current.CancellationToken);
        var codes = (await Task.WhenAll(ExitCodeAsync(alpha), ExitCodeAsync(beta))).OrderBy(code => code).ToArray();
        var final = await File.ReadAllTextAsync(path, TestContext.Current.CancellationToken);
        Assert.True(codes.Contains(0), $"no probe committed, exit codes: {string.Join(",", codes)}");
        Assert.True(final is "from-alpha" or "from-beta", $"integrity violated, exit codes: {string.Join(",", codes)}");
        Assert.Empty(Directory.GetFiles(_root, "*.tmp", SearchOption.AllDirectories));
    }
}
