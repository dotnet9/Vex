using System.IO.Pipes;
using System.Text;
using Vex.Core.Services;
using Xunit;

namespace Vex.Tests.Services;

public sealed class SingleInstanceTests : IDisposable
{
    private readonly string _originalMutexName = SingleInstance.MutexName;
    private readonly string _originalPipeName = SingleInstance.PipeName;

    public void Dispose()
    {
        SingleInstance.MutexName = _originalMutexName;
        SingleInstance.PipeName = _originalPipeName;
    }

    [Theory]
    [InlineData(ForwardVerb.Open, @"D:\docs\note.md")]
    [InlineData(ForwardVerb.Open, @"D:\我的 文档\笔记 第二版.md")]
    [InlineData(ForwardVerb.Open, @"C:\")]
    [InlineData(ForwardVerb.Open, "tab\tin\tname.md")]
    [InlineData(ForwardVerb.OpenFolder, @"D:\共享 文件夹")]
    [InlineData(ForwardVerb.NewDocument, "")]
    [InlineData(ForwardVerb.NewDocument, "--new-document")]
    public void EncodeDecodeRoundTripsCommand(ForwardVerb verb, string fullPath)
    {
        var command = new ForwardCommand(verb, fullPath);
        var encoded = SingleInstanceProtocol.Encode(command);
        Assert.DoesNotContain("\n", encoded, StringComparison.Ordinal);
        Assert.Equal(command, SingleInstanceProtocol.Decode(encoded));
    }

    [Theory]
    [InlineData("")]
    [InlineData("open")]
    [InlineData("folder")]
    [InlineData("new")]
    [InlineData("bogus\tC:\\x.md")]
    [InlineData("OPEN\tC:\\x.md")]
    public void DecodeRejectsMalformedLines(string line)
    {
        Assert.Null(SingleInstanceProtocol.Decode(line));
    }

    [Fact]
    public void ToCommandsMapsVerbMatrix()
    {
        var root = Directory.CreateTempSubdirectory("vex-single-instance-");
        try
        {
            var document = Path.Combine(root.FullName, "a.md");
            File.WriteAllText(document, "# a");
            var missing = Path.Combine(root.FullName, "missing.md");
            var folder = Path.Combine(root.FullName, "笔记");
            Directory.CreateDirectory(folder);

            Assert.Equal(
                [new ForwardCommand(ForwardVerb.NewDocument, "new")],
                SingleInstance.ToCommands(["new"]));
            Assert.Equal(
                [new ForwardCommand(ForwardVerb.NewDocument, "--new-document")],
                SingleInstance.ToCommands(["--new-document"]));
            Assert.Equal(
            [
                new ForwardCommand(ForwardVerb.Open, document),
                new ForwardCommand(ForwardVerb.Open, missing),
            ], SingleInstance.ToCommands(["open", document, missing]));
            Assert.Equal(
                [new ForwardCommand(ForwardVerb.OpenFolder, folder)],
                SingleInstance.ToCommands([folder]));
            Assert.Equal(
                [new ForwardCommand(ForwardVerb.Open, document)],
                SingleInstance.ToCommands(["--theme", "dark", document]));
            Assert.Equal(
                [new ForwardCommand(ForwardVerb.Open, document)],
                SingleInstance.ToCommands(["--new-window", document]));
            Assert.Equal(Array.Empty<ForwardCommand>(), SingleInstance.ToCommands(["--theme"]));
            Assert.Equal(Array.Empty<ForwardCommand>(), SingleInstance.ToCommands([]));
        }
        finally
        {
            TestDirectory.Delete(root);
        }
    }

    [Fact]
    public void ToCommandsResolvesRelativePathsAgainstCurrentDirectory()
    {
        var commands = SingleInstance.ToCommands(["relative-note.md"]);
        var command = Assert.Single(commands);
        Assert.Equal(ForwardVerb.Open, command.Verb);
        Assert.True(Path.IsPathRooted(command.FullPath));
        Assert.Equal(Path.GetFullPath("relative-note.md"), command.FullPath);
    }

    [Fact]
    public async Task TryAcquireBecomesPrimaryAndReceivesForwardedCommands()
    {
        SingleInstance.MutexName = $@"Local\Vex.Test.{Guid.NewGuid().ToString("N")[..12]}.Mutex";
        SingleInstance.PipeName = $"Vex.Test.{Guid.NewGuid().ToString("N")[..12]}.Pipe";
        var commands = new[]
        {
            new ForwardCommand(ForwardVerb.Open, @"D:\docs\中文 笔记.md"),
            new ForwardCommand(ForwardVerb.OpenFolder, @"D:\docs"),
            new ForwardCommand(ForwardVerb.NewDocument, "new"),
        };
        var received = new TaskCompletionSource<ForwardCommand[]>(TaskCreationOptions.RunContinuationsAsynchronously);

        Assert.True(SingleInstance.TryAcquire([], received.SetResult));
        Assert.True(SingleInstance.TryForward(commands));
        var forwarded = await received.Task.WaitAsync(TimeSpan.FromSeconds(5));
        Assert.Equal(commands, forwarded);
    }

    [Fact]
    public void TryForwardFailsWithoutRunningInstance()
    {
        SingleInstance.MutexName = $@"Local\Vex.Test.{Guid.NewGuid().ToString("N")[..12]}.Mutex";
        SingleInstance.PipeName = $"Vex.Test.{Guid.NewGuid().ToString("N")[..12]}.Pipe";
        Assert.False(SingleInstance.TryForward([new ForwardCommand(ForwardVerb.Open, @"D:\x.md")]));
    }

    [Fact]
    public async Task TryAcquireReturnsFalseWhenPrimaryAcceptsForward()
    {
        var mutexName = $@"Local\Vex.Test.{Guid.NewGuid().ToString("N")[..12]}.Mutex";
        var pipeName = $"Vex.Test.{Guid.NewGuid().ToString("N")[..12]}.Pipe";
        SingleInstance.MutexName = mutexName;
        SingleInstance.PipeName = pipeName;
        using var lifetime = new CancellationTokenSource(TimeSpan.FromSeconds(10));
        var listening = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        var acknowledged = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        var payloadEncoding = new UTF8Encoding(encoderShouldEmitUTF8Identifier: false);
        var accepted = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        var primaryTask = Task.Run(async () =>
        {
            using var server = new NamedPipeServerStream(pipeName, PipeDirection.InOut);
            listening.TrySetResult();
            await server.WaitForConnectionAsync(lifetime.Token);
            accepted.TrySetResult();
            using var reader = new StreamReader(server, payloadEncoding);
            using var writer = new StreamWriter(server, payloadEncoding) { AutoFlush = true };
            while (await reader.ReadLineAsync(lifetime.Token) is { } line)
            {
                if (string.Equals(line, SingleInstanceProtocol.EndLine, StringComparison.Ordinal)) break;
            }
            await writer.WriteLineAsync(SingleInstanceProtocol.AcknowledgementLine);
            acknowledged.TrySetResult();
        });
        await listening.Task.WaitAsync(TimeSpan.FromSeconds(5));
        using var guard = new Mutex(initiallyOwned: true, mutexName, out var createdNew);
        Assert.True(createdNew);
        var commands = new[] { new ForwardCommand(ForwardVerb.Open, @"D:\docs\a.md") };
        var callbackInvoked = false;
        var acquire = Task.Run(() => SingleInstance.TryAcquire(commands, _ => callbackInvoked = true));
        Assert.False(await acquire.WaitAsync(TimeSpan.FromSeconds(5)));
        await accepted.Task.WaitAsync(TimeSpan.FromSeconds(5));
        await acknowledged.Task.WaitAsync(TimeSpan.FromSeconds(5));
        await primaryTask.WaitAsync(TimeSpan.FromSeconds(5));
        Assert.False(callbackInvoked);
    }
}
