using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using AwAUI;
using AwAUI.Text.Testing;
using AwAUI.UI;
using Vex.Modules.Appearance.Services;
using Vex.Modules.Workspace.Services;
using Vex.Modules.Workspace.ViewModels;
using Vex.Modules.Workspace.Views.Workbench;
using Vex.Services;
using Xunit;

namespace Vex.Tests.UiVerification;

internal static class ViewDetachmentElementExtensions
{
    public static bool HasCls(this Element element, string cls) => element.Classes.Contains(cls);

    public static List<Element> CollectByCls(this Element rootElement, string cls)
    {
        var result = new List<Element>();
        var stack = new Stack<Element>();
        stack.Push(rootElement);
        while (stack.Count > 0)
        {
            var e = stack.Pop();
            if (e.HasCls(cls)) result.Add(e);
            for (var i = e.Children.Count - 1; i >= 0; i--) stack.Push(e.Children[i]);
        }
        return result;
    }

    public static string CollectText(this Element rootElement)
    {
        var result = new List<string>();
        if (rootElement is TextNodeElement text) result.Add(text.Text);
        foreach (var child in rootElement.Children) result.Add(child.CollectText());
        return string.Concat(result);
    }
}

[Collection("VexSequential")]
public sealed class ViewDetachmentTests : IDisposable
{
    private const float ViewportWidth = 1180;
    private const float ViewportHeight = 760;
    private const string Sample = "# 分离标题\n\n第一段正文。\n";

    private readonly string _workspaceRoot;
    private readonly List<UIRoot> _roots = [];
    private readonly List<FakeDetachedWindow> _windows = [];
    private readonly WorkbenchViewModel _vm;
    private readonly UIRoot _mainRoot;
    private int _factoryCalls;

    public ViewDetachmentTests()
    {
        SettingsIsolation.Begin();
        _workspaceRoot = Path.Combine(Path.GetTempPath(), "vex-detach-ws", Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(_workspaceRoot);
        _vm = CreateViewModel();
        _vm.SetLayout("read");
        _vm.SetMarkdown(Sample);
        _mainRoot = MountMain();
        _vm.Detachment.HostFactory = request =>
        {
            _factoryCalls++;
            var window = new FakeDetachedWindow(request.Slot);
            _windows.Add(window);
            Mount(new DetachedViewWindow { Vm = _vm, Slot = request.Slot });
            return window;
        };
    }

    public void Dispose()
    {
        foreach (var root in _roots) root.Unmount();
        SettingsIsolation.End();
        TestDirectory.Delete(_workspaceRoot);
    }

    private static string[] StyleSources()
    {
        var stylesDirectory = Path.Combine(AppContext.BaseDirectory, "Styles");
        return Directory.GetFiles(stylesDirectory, "*.css");
    }

    private WorkbenchViewModel CreateViewModel() => new(
        new DocumentStore(),
        new FileTreeService(new DocumentStore()),
        new I18nService(),
        new RecentFilesService(Path.Combine(_workspaceRoot, "recent.json")),
        new AutoSaveDraftService(Path.Combine(_workspaceRoot, "Drafts")),
        new ThemeService(),
        new WorkspaceRootsService(new FileTreeService(new DocumentStore())),
        new TypographyService(Path.Combine(AppContext.BaseDirectory, "Styles", "typography-themes.json")),
        new AttachmentService());

    private UIRoot Mount(AwAUI.UI.Component content)
    {
        var pipeline = new RenderPipeline(new TestTextEngine());
        foreach (var css in StyleSources())
        {
            pipeline.AddStyleSheet(File.ReadAllText(css), Path.GetFileName(css));
        }
        pipeline.SetViewport(new Size(ViewportWidth, ViewportHeight), 1);
        var root = new UIRoot { Pipeline = pipeline };
        root.Mount(content);
        _roots.Add(root);
        PumpAll();
        return root;
    }

    private UIRoot MountMain() => Mount(new WorkbenchView { Vm = _vm });

    private void PumpAll()
    {
        foreach (var root in _roots)
        {
            for (var i = 0; i < 10 && root.NeedsFrame; i++)
            {
                root.RunFrame();
            }
        }
    }

    private UIRoot DetachedRoot => _roots[^1];

    [Fact]
    public void Detach_MovesReadingViewOutAndShowsSeparatePlaceholder()
    {
        Assert.True(_vm.DetachCurrentView());
        PumpAll();
        Assert.True(_vm.IsViewDetached);
        Assert.Equal(1, _factoryCalls);
        Assert.Single(_windows);
        Assert.Equal(ViewDetachmentService.ReadSlot, _windows[0].Slot);
        Assert.Null(_mainRoot.RootElement.CollectByCls("preview-pane").FirstOrDefault());
        Assert.NotNull(_mainRoot.RootElement.CollectByCls("view-detached").FirstOrDefault());
        Assert.Contains(_vm.T(Lang.WorkbenchView.WSSeparate), _mainRoot.RootElement.CollectByCls("view-detached").First().CollectText(), StringComparison.Ordinal);
        Assert.NotNull(DetachedRoot.RootElement.CollectByCls("preview-pane").FirstOrDefault());
        Assert.Null(DetachedRoot.RootElement.CollectByCls("preview-empty").FirstOrDefault());
        _vm.Markdown = string.Empty;
        PumpAll();
        Assert.NotNull(DetachedRoot.RootElement.CollectByCls("preview-empty").FirstOrDefault());
        _vm.Markdown = Sample;
        PumpAll();
        Assert.Null(DetachedRoot.RootElement.CollectByCls("preview-empty").FirstOrDefault());
    }

    [Fact]
    public void Detach_SharesSourceAndUndoHistoryBetweenWindows()
    {
        var mapDocument = Path.Combine(_workspaceRoot, "计划.md");
        File.WriteAllText(mapDocument, "# 计划\n\n引言。\n\n## 背景\n\n正文。\n");
        _vm.SetLayout("map");
        _vm.OpenPathAsync(mapDocument).GetAwaiter().GetResult();
        PumpAll();
        Assert.True(_vm.DetachCurrentView());
        PumpAll();
        Assert.Null(_mainRoot.RootElement.CollectByCls("map-pane").FirstOrDefault());
        var detachedScene = DetachedRoot.RootElement.CollectByCls("map-scene").FirstOrDefault();
        Assert.NotNull(detachedScene);
        Assert.Contains("背景", detachedScene.CollectText(), StringComparison.Ordinal);
        Assert.DoesNotContain("新增章节", detachedScene.CollectText(), StringComparison.Ordinal);
        _vm.Markdown = "# 计划\n\n引言。\n\n## 背景\n\n正文。\n\n## 新增章节\n\n分离后写入。\n";
        PumpAll();
        Assert.Contains("新增章节", DetachedRoot.RootElement.CollectByCls("map-scene").First().CollectText(), StringComparison.Ordinal);
        _vm.Undo();
        PumpAll();
        Assert.Equal("# 计划\n\n引言。\n\n## 背景\n\n正文。\n", _vm.Markdown);
        Assert.DoesNotContain("新增章节", DetachedRoot.RootElement.CollectByCls("map-scene").First().CollectText(), StringComparison.Ordinal);
        Assert.Contains("背景", DetachedRoot.RootElement.CollectByCls("map-scene").First().CollectText(), StringComparison.Ordinal);
    }

    [Fact]
    public void Return_RestoresReadingViewIntoMainLayout()
    {
        Assert.True(_vm.DetachCurrentView());
        PumpAll();
        Assert.Equal("read", _vm.Layout);
        Assert.True(_vm.ReturnDetachedView());
        PumpAll();
        Assert.False(_vm.IsViewDetached);
        Assert.Equal("read", _vm.Layout);
        Assert.Null(_mainRoot.RootElement.CollectByCls("view-detached").FirstOrDefault());
        Assert.NotNull(_mainRoot.RootElement.CollectByCls("preview-pane").FirstOrDefault());
        Assert.Equal(1, _factoryCalls);
        Assert.All(_windows, window => Assert.True(window.CloseCalled));
    }

    [Fact]
    public void ClosingDetachedWindowEqualsReturn()
    {
        Assert.True(_vm.DetachCurrentView());
        PumpAll();
        _windows[0].SimulateUserClose();
        PumpAll();
        Assert.False(_vm.IsViewDetached);
        Assert.False(_vm.Detachment.IsDetached(ViewDetachmentService.ReadSlot));
        Assert.Null(_mainRoot.RootElement.CollectByCls("view-detached").FirstOrDefault());
        Assert.NotNull(_mainRoot.RootElement.CollectByCls("preview-pane").FirstOrDefault());
    }

    [Fact]
    public void DetachTwiceIsIdempotentAndActivatesExistingWindow()
    {
        Assert.True(_vm.DetachCurrentView());
        PumpAll();
        Assert.True(_vm.DetachCurrentView());
        PumpAll();
        Assert.Equal(1, _factoryCalls);
        Assert.Equal(1, _windows[0].ActivateCount);
        Assert.True(_vm.IsViewDetached);
        Assert.Single(_windows);
    }

    [Fact]
    public void DetachInUnsupportedLayoutFailsWithoutSideEffects()
    {
        _vm.SetLayout("instant");
        PumpAll();
        Assert.False(_vm.DetachCurrentView());
        Assert.Equal(0, _factoryCalls);
        Assert.Empty(_windows);
        Assert.False(_vm.IsViewDetached);
        Assert.Contains(_vm.T(Lang.WorkbenchView.ErrorMessageActionFailed), _vm.StatusText, StringComparison.Ordinal);
    }

    [Fact]
    public void DetachWithoutWindowFactoryFailsGracefully()
    {
        var vm = CreateViewModel();
        vm.SetLayout("read");
        vm.SetMarkdown(Sample);
        Assert.False(vm.DetachCurrentView());
        Assert.False(vm.IsViewDetached);
        Assert.Contains(vm.T(Lang.WorkbenchView.ErrorMessageActionFailed), vm.StatusText, StringComparison.Ordinal);
    }

    [Fact]
    public void LayoutChangeWhileDetachedAutoReturnsView()
    {
        Assert.True(_vm.DetachCurrentView());
        PumpAll();
        _vm.SetLayout("source");
        PumpAll();
        Assert.False(_vm.IsViewDetached);
        Assert.False(_vm.Detachment.IsDetached(ViewDetachmentService.ReadSlot));
        Assert.True(_windows[0].CloseCalled);
        Assert.Null(_mainRoot.RootElement.CollectByCls("view-detached").FirstOrDefault());
        Assert.NotNull(_mainRoot.RootElement.CollectByCls("editor-pane").FirstOrDefault());
    }

    [Fact]
    public void DetachAndReturnMapPaneRestoresLayout()
    {
        _vm.SetLayout("map");
        PumpAll();
        Assert.True(_vm.DetachCurrentView());
        PumpAll();
        Assert.Equal(ViewDetachmentService.MapSlot, _windows[0].Slot);
        Assert.Null(_mainRoot.RootElement.CollectByCls("map-pane").FirstOrDefault());
        Assert.NotNull(DetachedRoot.RootElement.CollectByCls("map-pane").FirstOrDefault());
        Assert.True(_vm.ReturnDetachedView());
        PumpAll();
        Assert.Equal("map", _vm.Layout);
        Assert.NotNull(_mainRoot.RootElement.CollectByCls("map-pane").FirstOrDefault());
        Assert.False(_vm.IsViewDetached);
    }

    private sealed class FakeDetachedWindow : IViewDetachmentWindow
    {
        public FakeDetachedWindow(string slot)
        {
            Slot = slot;
        }

        public string Slot { get; }

        public int ActivateCount { get; private set; }

        public bool CloseCalled { get; private set; }

        public event Action? Closed;

        public void Activate() => ActivateCount++;

        public void Close()
        {
            if (CloseCalled) return;
            CloseCalled = true;
            Closed?.Invoke();
        }

        public void SimulateUserClose() => Close();
    }
}
