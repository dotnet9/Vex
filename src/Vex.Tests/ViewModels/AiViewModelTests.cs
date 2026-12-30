using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using AwAUI.Platform;
using Vex.Core.Ai;
using Vex.Modules.Appearance.Services;
using Vex.Modules.Workspace.Services;
using Vex.Modules.Workspace.ViewModels;
using Vex.Services;
using Vex.Tests.UiVerification;
using Xunit;

namespace Vex.Tests.ViewModels;

[Collection("VexSequential")]
public sealed class AiViewModelTests : IDisposable
{
    private readonly string _workspace;

    public AiViewModelTests()
    {
        SettingsIsolation.Begin();
        _workspace = Path.Combine(Path.GetTempPath(), "vex-ai-vm-" + Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(_workspace);
    }

    public void Dispose()
    {
        Directory.Delete(_workspace, recursive: true);
        if (File.Exists(SettingsIsolation.StorePath)) File.Delete(SettingsIsolation.StorePath);
        SettingsIsolation.Begin();
    }

    private static WorkbenchViewModel CreateVm()
    {
        var store = new DocumentStore();
        var files = new FileTreeService(store);
        return new WorkbenchViewModel(store, files, new I18nService(),
            new RecentFilesService(Path.Combine(Path.GetTempPath(), "recent-" + Guid.NewGuid().ToString("N") + ".json")),
            new AutoSaveDraftService(Path.Combine(Path.GetTempPath(), "vex-ai-vm-drafts")),
            new ThemeService(),
            new WorkspaceRootsService(files),
            new TypographyService(Path.Combine(AppContext.BaseDirectory, "Styles", "typography-themes.json")),
            new AttachmentService());
    }

    private static (WorkbenchViewModel Vm, string ProviderId) SeedActive(WorkbenchViewModel vm)
    {
        vm.Ai.AddProvider("供应商 A");
        var providerId = vm.Ai.Providers[^1].Id;
        vm.Ai.UpdateProvider(providerId, "供应商 A", "https://a.example/v1", "sk-a");
        vm.Ai.AddModel(providerId, "m-large", "demo-large");
        vm.Ai.Activate(providerId, "m-large");
        return (vm, providerId);
    }

    private sealed class ThrowingClient : IAiChatClient
    {
        private readonly Exception _error;

        public ThrowingClient(Exception error)
        {
            _error = error;
        }

        public async IAsyncEnumerable<string> StreamChatAsync(AiEndpointConfig config, IReadOnlyList<AiChatMessage> messages, [System.Runtime.CompilerServices.EnumeratorCancellation] CancellationToken cancellationToken = default)
        {
            await Task.Yield();
            _error.Data.Add("thrown", true);
            if (_error is OperationCanceledException) throw new OperationCanceledException("canceled", _error, cancellationToken);
            throw _error;
#pragma warning disable CS0162
            yield break;
#pragma warning restore CS0162
        }

        public Task<string> ChatAsync(AiEndpointConfig config, IReadOnlyList<AiChatMessage> messages, CancellationToken cancellationToken = default)
        {
            return Task.FromException<string>(_error);
        }

        public Task<AiEndpointProbeResult> ProbeAsync(AiEndpointConfig config, CancellationToken cancellationToken = default)
        {
            return Task.FromException<AiEndpointProbeResult>(_error);
        }

        public Task<IReadOnlyList<string>> ListModelsAsync(AiEndpointConfig config, CancellationToken cancellationToken = default)
        {
            return Task.FromResult<IReadOnlyList<string>>([]);
        }
    }

    [Fact]
    public void ParseIntents_SplitsEntriesTrimsWhitespaceAndSkipsMalformed()
    {
        var parsed = AiViewModel.ParseIntents(" view-read = 阅读|read ; ;broken ;=empty; bad= ; theme-dark=深色|dark ");
        Assert.Equal(2, parsed.Count);
        Assert.Equal(("view-read", "阅读|read"), parsed[0]);
        Assert.Equal(("theme-dark", "深色|dark"), parsed[1]);
        Assert.Empty(AiViewModel.ParseIntents(string.Empty));
    }

    [Fact]
    public void MatchActions_MatchesMultipleKindsInPriorityOrder()
    {
        var vm = CreateVm();
        var kinds = vm.Ai.MatchActions("切到阅读视图顺便导出").Select(action => action.Kind).ToList();
        Assert.Contains("view-read", kinds);
        Assert.Contains("export-html", kinds);
        Assert.DoesNotContain("insert-table", kinds);
    }

    [Fact]
    public void MatchActions_RefreshesPatternsWhenCultureChanges()
    {
        var vm = CreateVm();
        Assert.Contains("view-read", vm.Ai.MatchActions("转到阅读视图").Select(action => action.Kind));
        vm.I18n.Select(2);
        Assert.Contains("view-read", vm.Ai.MatchActions("switch to reading view").Select(action => action.Kind));
        Assert.DoesNotContain("view-read", vm.Ai.MatchActions("完全没有触发词").Select(action => action.Kind));
    }

    [Fact]
    public void MatchActions_ThemeVariantsCoverWhiteBrightAndNight()
    {
        var vm = CreateVm();
        Assert.Contains("theme-light", vm.Ai.MatchActions("切换白色主题").Select(action => action.Kind));
        Assert.Contains("theme-light", vm.Ai.MatchActions("亮色模式").Select(action => action.Kind));
        Assert.Contains("theme-light", vm.Ai.MatchActions("浅色").Select(action => action.Kind));
        Assert.Contains("theme-dark", vm.Ai.MatchActions("夜间模式").Select(action => action.Kind));
        Assert.Contains("theme-dark", vm.Ai.MatchActions("切深色").Select(action => action.Kind));
        Assert.DoesNotContain("theme-light", vm.Ai.MatchActions("深色主题").Select(action => action.Kind));
    }

    [Fact]
    public async Task SendAsync_AttachesIntentOpsToEntry()
    {
        var (vm, _) = SeedActive(CreateVm());
        vm.Ai.UseClient(new SequencedClient(["好"]));
        await vm.Ai.SendAsync("切换白色主题");
        Assert.Contains("theme-light", vm.Ai.Messages[^1].Ops);
    }

    [Fact]
    public void DisableActiveModel_ClearsActiveSelection()
    {
        var (vm, providerId) = SeedActive(CreateVm());
        Assert.Equal("m-large", vm.Ai.ActiveModelId);
        vm.Ai.SetModelEnabled(providerId, "m-large", false);
        Assert.Null(vm.Ai.ActiveModelId);
        Assert.False(vm.Ai.HasActiveModel());
    }

    [Fact]
    public void RemoveModelAndProvider_ClearActiveSelection()
    {
        var (vm, providerId) = SeedActive(CreateVm());
        vm.Ai.RemoveModel(providerId, "m-large");
        Assert.Null(vm.Ai.ActiveModelId);
        vm.Ai.Activate(providerId, "m-large");
        vm.Ai.RemoveProvider(providerId);
        Assert.Null(vm.Ai.ActiveProviderId);
        Assert.Null(vm.Ai.ActiveModelId);
    }

    [Fact]
    public async Task SendAsync_ErrorReply_MapsKindToFriendlyLocalizedText()
    {
        var (vm, _) = SeedActive(CreateVm());
        vm.Ai.UseClient(new ThrowingClient(new AiChatException(AiChatFailureKind.Auth, "Invalid API key")));
        await vm.Ai.SendAsync("你好");
        var last = vm.Ai.Messages[^1];
        Assert.True(last.Done);
        Assert.NotNull(last.Error);
        Assert.Contains(vm.T(Lang.AiWindow.ErrorAuth), last.Error);
        Assert.Contains("Invalid API key", last.Error);
    }

    [Fact]
    public async Task SendAsync_AppendsReplyWithAutoContextKind()
    {
        var (vm, _) = SeedActive(CreateVm());
        vm.Store.CommitContent("# 标题\n");
        var stub = new SequencedClient(["第一段", "第二段"]);
        vm.Ai.UseClient(stub);
        await vm.Ai.SendAsync("写点内容");
        Assert.Equal("第一段第二段", vm.Ai.Messages[^1].Text);
        Assert.True(vm.Ai.Messages[^1].Done);
        Assert.False(vm.Ai.IsStreaming);
        Assert.Contains("写点内容", vm.Ai.Messages[^2].Text);
        Assert.Equal("document", vm.Ai.Messages[^2].ContextKind);
    }

    private sealed class SequencedClient : IAiChatClient
    {
        private readonly string[] _chunks;

        public SequencedClient(string[] chunks)
        {
            _chunks = chunks;
        }

        public async IAsyncEnumerable<string> StreamChatAsync(AiEndpointConfig config, IReadOnlyList<AiChatMessage> messages, [System.Runtime.CompilerServices.EnumeratorCancellation] CancellationToken cancellationToken = default)
        {
            foreach (var chunk in _chunks)
            {
                await Task.Yield();
                yield return chunk;
            }
        }

        public Task<string> ChatAsync(AiEndpointConfig config, IReadOnlyList<AiChatMessage> messages, CancellationToken cancellationToken = default)
        {
            return Task.FromResult(string.Concat(_chunks));
        }

        public Task<AiEndpointProbeResult> ProbeAsync(AiEndpointConfig config, CancellationToken cancellationToken = default)
        {
            return Task.FromResult(new AiEndpointProbeResult(true, config.Model));
        }

        public Task<IReadOnlyList<string>> ListModelsAsync(AiEndpointConfig config, CancellationToken cancellationToken = default)
        {
            return Task.FromResult<IReadOnlyList<string>>([]);
        }
    }
}
