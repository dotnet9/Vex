using System.Diagnostics;
using System.Text.Json;
using Vex.Core.Mcp;
using Vex.Modules.Appearance.Services;
using Vex.Modules.Mcp.Services;
using Vex.Modules.Workspace.Services;
using Vex.Modules.Workspace.ViewModels;
using Vex.Services;
using Xunit;

namespace Vex.Tests.Services;

[Collection("VexSequential")]
public sealed class WorkbenchGitToolTests : IDisposable
{
    private readonly string _root;
    private readonly string _repo;
    private readonly string _origin;

    public WorkbenchGitToolTests()
    {
        _root = Path.Combine(Path.GetTempPath(), "vex-git-tool-tests", Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(_root);
        _origin = Path.Combine(_root, "origin.git");
        _repo = Path.Combine(_root, "work");
        Directory.CreateDirectory(_repo);
        Run("init", "-q", "--bare", _origin);
        Run("-C", _repo, "init", "-q", "-b", "main");
        Run("-C", _repo, "config", "user.email", "test@example.com");
        Run("-C", _repo, "config", "user.name", "Test");
        Run("-C", _repo, "remote", "add", "origin", _origin);
        File.WriteAllText(Path.Combine(_repo, "笔记.md"), "# 初稿\n");
        Run("-C", _repo, "add", ".");
        Run("-C", _repo, "commit", "-q", "-m", "init");
        Run("-C", _repo, "push", "-q", "-u", "origin", "main");
    }

    public void Dispose()
    {
        TestDirectory.Delete(_root);
    }

    private static void Run(params string[] args)
    {
        var startInfo = new ProcessStartInfo("git")
        {
            RedirectStandardOutput = true,
            RedirectStandardError = true,
            UseShellExecute = false,
            CreateNoWindow = true,
        };
        foreach (var argument in args)
        {
            startInfo.ArgumentList.Add(argument);
        }
        using var process = Process.Start(startInfo)!;
        process.WaitForExit(15000);
        if (process.ExitCode != 0)
        {
            throw new InvalidOperationException("git " + string.Join(' ', args) + " failed: " + process.StandardError.ReadToEnd());
        }
    }

    private static string GitOutput(params string[] args)
    {
        var startInfo = new ProcessStartInfo("git")
        {
            RedirectStandardOutput = true,
            RedirectStandardError = true,
            UseShellExecute = false,
            CreateNoWindow = true,
        };
        foreach (var argument in args)
        {
            startInfo.ArgumentList.Add(argument);
        }
        using var process = Process.Start(startInfo)!;
        process.WaitForExit(15000);
        return process.ExitCode == 0 ? process.StandardOutput.ReadToEnd().Trim() : string.Empty;
    }

    private WorkbenchViewModel CreateViewModel()
    {
        return new WorkbenchViewModel(
            new DocumentStore(),
            new FileTreeService(new DocumentStore()),
            new I18nService(),
            new RecentFilesService(Path.Combine(_root, "recent.json")),
            new AutoSaveDraftService(Path.Combine(_root, "Drafts")),
            new ThemeService(),
            new WorkspaceRootsService(new FileTreeService(new DocumentStore())),
            new TypographyService(Path.Combine(AppContext.BaseDirectory, "Styles", "typography-themes.json")),
            new AttachmentService());
    }

    private static string Call(WorkbenchViewModel vm, string name, string argumentsJson)
    {
        var registry = new McpToolRegistry();
        new WorkbenchTools(vm).RegisterAll(registry);
        var protocol = new McpProtocol(registry);
        return protocol.Dispatch(
            "{\"jsonrpc\":\"2.0\",\"id\":1,\"method\":\"tools/call\",\"params\":{\"name\":\"" + name +
            "\",\"arguments\":" + argumentsJson + "}}") ?? string.Empty;
    }

    private static JsonElement PayloadOf(string response)
    {
        var responseDoc = JsonDocument.Parse(response);
        var content = responseDoc.RootElement.GetProperty("result").GetProperty("content")[0].GetProperty("text").GetString();
        return JsonDocument.Parse(content!).RootElement;
    }

    private static JsonElement ResultOf(string response)
    {
        return JsonDocument.Parse(response).RootElement.GetProperty("result");
    }

    [Fact]
    public void GitStatusReportsRepoBranchAndChanges()
    {
        var vm = CreateViewModel();
        try
        {
            vm.Git.Open(_repo);
            File.WriteAllText(Path.Combine(_repo, "笔记.md"), "# 改动\n");
            File.WriteAllText(Path.Combine(_repo, "新增.md"), "新文件\n");

            var payload = PayloadOf(Call(vm, "vex_git_status", "{}"));
            Assert.True(payload.GetProperty("hasRepo").GetBoolean());
            Assert.Equal("main", payload.GetProperty("branch").GetString());
            var changes = payload.GetProperty("changes");
            var paths = changes.EnumerateArray().Select(row => row.GetProperty("path").GetString() ?? "").ToArray();
            Assert.Contains(paths, path => path.EndsWith("笔记.md", StringComparison.Ordinal));
            Assert.Contains(paths, path => path.EndsWith("新增.md", StringComparison.Ordinal));
        }
        finally { vm.Git.Close(); }
    }

    [Fact]
    public void GitCommitCreatesCommitWithSummaryAndDescription()
    {
        var vm = CreateViewModel();
        try
        {
            vm.Git.Open(_repo);
            File.WriteAllText(Path.Combine(_repo, "笔记.md"), "# 改动\n");
            vm.Git.Refresh();
            vm.Git.SetAllChecked(true);

            var missing = ResultOf(Call(vm, "vex_git_commit", "{}"));
            Assert.True(missing.GetProperty("isError").GetBoolean());

            var payload = PayloadOf(Call(vm, "vex_git_commit",
                "{\"summary\":\"mcp 提交摘要\",\"description\":\"mcp 提交正文\"}"));
            Assert.True(payload.GetProperty("committed").GetBoolean());
            var message = GitOutput("-C", _repo, "log", "-1", "--format=%B");
            Assert.Contains("mcp 提交摘要", message);
            Assert.Contains("mcp 提交正文", message);
        }
        finally { vm.Git.Close(); }
    }

    [Fact]
    public void GitTagCreatesTagOnCurrentCommit()
    {
        var vm = CreateViewModel();
        try
        {
            vm.Git.Open(_repo);

            var payload = PayloadOf(Call(vm, "vex_git_tag", "{\"name\":\"v1.0.0\"}"));
            Assert.True(payload.GetProperty("created").GetBoolean());
            Assert.Contains("v1.0.0", GitOutput("-C", _repo, "tag"));

            var missing = ResultOf(Call(vm, "vex_git_tag", "{\"name\":\" \"}"));
            Assert.True(missing.GetProperty("isError").GetBoolean());
        }
        finally { vm.Git.Close(); }
    }

    [Fact]
    public async Task GitPushSendsBranchToOrigin()
    {
        var vm = CreateViewModel();
        try
        {
            vm.Git.Open(_repo);
            File.WriteAllText(Path.Combine(_repo, "笔记.md"), "# 推送前改动\n");
            vm.Git.Refresh();
            vm.Git.SetAllChecked(true);
            Assert.True(PayloadOf(Call(vm, "vex_git_commit", "{\"summary\":\"待推送\"}"))
                .GetProperty("committed").GetBoolean());

            var payload = PayloadOf(Call(vm, "vex_git_push", "{}"));
            Assert.True(payload.GetProperty("pushed").GetBoolean());
            Assert.Equal(GitOutput("-C", _repo, "rev-parse", "HEAD"), GitOutput("-C", _origin, "rev-parse", "main"));
        }
        finally { vm.Git.Close(); }
    }

    [Fact]
    public async Task GitPullFastForwardsFromOrigin()
    {
        var vm = CreateViewModel();
        try
        {
            vm.Git.Open(_repo);
            File.WriteAllText(Path.Combine(_repo, "远端.md"), "远端新内容\n");
            vm.Git.Refresh();
            vm.Git.SetAllChecked(true);
            Assert.True(PayloadOf(Call(vm, "vex_git_commit", "{\"summary\":\"远端提交\"}"))
                .GetProperty("committed").GetBoolean());
            Run("-C", _repo, "push", "-q", "origin", "main");
            var remoteTip = GitOutput("-C", _repo, "rev-parse", "HEAD");

            Run("-C", _repo, "reset", "-q", "--hard", "HEAD~1");
            Assert.NotEqual(remoteTip, GitOutput("-C", _repo, "rev-parse", "HEAD"));

            var payload = PayloadOf(Call(vm, "vex_git_pull", "{}"));
            Assert.True(payload.GetProperty("pulled").GetBoolean());
            Assert.Equal(remoteTip, GitOutput("-C", _repo, "rev-parse", "HEAD"));
        }
        finally { vm.Git.Close(); }
    }

    [Fact]
    public void GitToolsRefuseWorkWithoutRepository()
    {
        var vm = CreateViewModel();
        try
        {
            Assert.False(PayloadOf(Call(vm, "vex_git_status", "{}")).GetProperty("hasRepo").GetBoolean());
            Assert.True(ResultOf(Call(vm, "vex_git_commit", "{\"summary\":\"x\"}")).GetProperty("isError").GetBoolean());
            Assert.True(ResultOf(Call(vm, "vex_git_tag", "{\"name\":\"t\"}")).GetProperty("isError").GetBoolean());
        }
        finally { vm.Git.Close(); }
    }
}
