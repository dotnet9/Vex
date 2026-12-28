using AwAUI;
using AwAUI.Headless;
using AwAUI.Imaging;
using AwAUI.Platform;
using AwAUI.Render;
using AwAUI.Text;
using AwAUI.Themes.Fluent;
using AwAUI.UI;
using Vex.Modules.Appearance.Services;
using Vex.Modules.Workspace.Services;
using Vex.Modules.Workspace.ViewModels;
using Vex.Modules.Workspace.Views.Workbench;
using Vex.Services;
using Xunit;

namespace Vex.Tests.UiVerification;

[Collection("VexSequential")]
public sealed class GitWorkspaceFlowTests
{
    private sealed class Preview(WorkbenchViewModel vm) : Application
    {
        public override void OnFrameworkInitializationCompleted()
        {
            ((SingleViewApplicationLifetime)Lifetime!).MainView = new WorkbenchView { Vm = vm };
        }
    }

    [Fact]
    public void GitMenuIsAlwaysVisibleAndGatesRepositoryActionsByState()
    {
        var directory = Directory.CreateTempSubdirectory("vex-git-menu-");
        var store = new DocumentStore();
        var files = new FileTreeService(store);
        var vm = new WorkbenchViewModel(store, files, new I18nService(),
            new RecentFilesService(Path.Combine(directory.FullName, "recent.json")),
            new AutoSaveDraftService(Path.Combine(directory.FullName, "drafts")),
            new ThemeService(), new WorkspaceRootsService(files),
            new TypographyService(Path.Combine(AppContext.BaseDirectory, "Styles", "typography-themes.json")),
            new AttachmentService());
        try
        {
            AwA.Arc.ArcTheme.Register();
            var platform = new HeadlessPlatform { DefaultScale = 1 };
            var window = (HeadlessWindow)platform.CreateWindow(new WindowOptions { Size = new Size(1180, 760) });
            using var renderer = new SoftwareRenderBackend();
            var clock = new ManualUIClock();
            var fonts = new FontCollection { SystemFonts = SystemFonts.Default };
            var diagnostics = new List<string>();
            UIRoot? root = null;
            var lifetime = new SingleViewApplicationLifetime(window, platform, renderer, new DefaultTextEngine(fonts))
            {
                HostConfiguring = host =>
                {
                    root = host.Root;
                    root.Clock = clock;
                    root.Diagnostic += d =>
                    {
                        if (d.Severity == DiagnosticSeverity.Error) diagnostics.Add(d.ToString());
                    };
                    host.UseFluentTheme();
                    AwA.Arc.ArcTheme.Attach(host.Root);
                }
            };
            using var session = lifetime.Attach(new Preview(vm), []);
            Assert.NotNull(root);
            void Frame()
            {
                for (var i = 0; i < 8; i++)
                {
                    clock.Advance(platform.FrameInterval);
                    platform.RunFrame();
                }
                Assert.Empty(diagnostics);
            }

            void Click(string selector, int index = 0)
            {
                var box = root.RootElement.CollectByClass(selector)[index].GetBoundingClientRect();
                var point = new Point(box.X + box.Width / 2, box.Y + box.Height / 2);
                window.SendPointer(new RawPointerEvent(RawPointerEventType.Down, PointerType.Mouse, 1, point, PointerButtons.Left, PointerButtons.Left, KeyModifiers.None, TimeSpan.Zero));
                window.SendPointer(new RawPointerEvent(RawPointerEventType.Up, PointerType.Mouse, 1, point, PointerButtons.Left, PointerButtons.None, KeyModifiers.None, TimeSpan.Zero));
                Frame();
            }

            string? Disabled(string selector) => root.RootElement.CollectByClass(selector)[0].GetAttribute("aria-disabled");

            Frame();
            Assert.False(vm.IsGitVisible);
            Click("top-git");
            Assert.Single(root.RootElement.CollectByClass("git-flyout"));
            Assert.Equal("true", Disabled("top-pull"));
            Assert.Equal("true", Disabled("top-fetch"));
            Assert.Equal("true", Disabled("top-tag"));
            Assert.Equal("true", Disabled("top-init"));
            Assert.Equal("true", Disabled("top-remote"));
            Click("menu-dismiss");
            Frame();
            Assert.Empty(root.RootElement.CollectByClass("git-flyout"));
            vm.ToggleGit();
            Frame();
            Assert.True(vm.IsGitVisible);
            Assert.Equal("changes", vm.Git.Tab);

            var folder = directory.CreateSubdirectory("菜单样例").FullName;
            var file = Path.Combine(folder, "文档.md");
            File.WriteAllText(file, "正文");
            platform.HeadlessStorageProvider.EnqueueOpenFolder(HeadlessStorageFolder.FromTempPath(folder));
            Click("git-open-folder");
            Frame();
            Assert.Equal(folder, vm.Git.Folder);
            Assert.False(vm.Git.HasRepo);
            Click("rail-item", 1);
            Frame();
            Assert.False(vm.IsGitVisible);
            Click("top-git");
            Assert.Single(root.RootElement.CollectByClass("git-flyout"));
            Assert.Equal("true", Disabled("top-pull"));
            Assert.Equal("false", Disabled("top-init"));
            Assert.Equal("false", Disabled("top-remote"));
            Click("top-remote");
            Frame();
            Assert.True(vm.IsGitVisible);
            Assert.NotNull(root.RootElement.ByClass("remote-save"));
            window.TypeKey(PhysicalKey.Escape);
            Frame();
            Assert.Empty(root.RootElement.CollectByClass("remote-save"));
        }
        finally
        {
            DeleteTree(directory);
        }
    }

    [Fact]
    public void ChangeContextMenuAddsFileToGitignoreOnce()
    {
        var directory = Directory.CreateTempSubdirectory("vex-git-ignore-");
        var store = new DocumentStore();
        var files = new FileTreeService(store);
        var vm = new WorkbenchViewModel(store, files, new I18nService(),
            new RecentFilesService(Path.Combine(directory.FullName, "recent.json")),
            new AutoSaveDraftService(Path.Combine(directory.FullName, "drafts")),
            new ThemeService(), new WorkspaceRootsService(files),
            new TypographyService(Path.Combine(AppContext.BaseDirectory, "Styles", "typography-themes.json")),
            new AttachmentService());
        try
        {
            AwA.Arc.ArcTheme.Register();
            var platform = new HeadlessPlatform { DefaultScale = 1 };
            var window = (HeadlessWindow)platform.CreateWindow(new WindowOptions { Size = new Size(1180, 760) });
            using var renderer = new SoftwareRenderBackend();
            var clock = new ManualUIClock();
            var fonts = new FontCollection { SystemFonts = SystemFonts.Default };
            var diagnostics = new List<string>();
            UIRoot? root = null;
            var lifetime = new SingleViewApplicationLifetime(window, platform, renderer, new DefaultTextEngine(fonts))
            {
                HostConfiguring = host =>
                {
                    root = host.Root;
                    root.Clock = clock;
                    root.Diagnostic += d =>
                    {
                        if (d.Severity == DiagnosticSeverity.Error) diagnostics.Add(d.ToString());
                    };
                    host.UseFluentTheme();
                    AwA.Arc.ArcTheme.Attach(host.Root);
                }
            };
            using var session = lifetime.Attach(new Preview(vm), []);
            Assert.NotNull(root);
            void Frame()
            {
                for (var i = 0; i < 8; i++)
                {
                    clock.Advance(platform.FrameInterval);
                    platform.RunFrame();
                }
                Assert.Empty(diagnostics);
            }

            void Click(string selector, int index = 0)
            {
                var box = root.RootElement.CollectByClass(selector)[index].GetBoundingClientRect();
                var point = new Point(box.X + box.Width / 2, box.Y + box.Height / 2);
                window.SendPointer(new RawPointerEvent(RawPointerEventType.Down, PointerType.Mouse, 1, point, PointerButtons.Left, PointerButtons.Left, KeyModifiers.None, TimeSpan.Zero));
                window.SendPointer(new RawPointerEvent(RawPointerEventType.Up, PointerType.Mouse, 1, point, PointerButtons.Left, PointerButtons.None, KeyModifiers.None, TimeSpan.Zero));
                Frame();
            }

            Frame();
            var folder = directory.CreateSubdirectory("忽略样例").FullName;
            var file = Path.Combine(folder, "文档.md");
            File.WriteAllText(file, "正文");
            File.WriteAllText(Path.Combine(folder, "已跟踪.md"), "旧文");
            platform.HeadlessStorageProvider.EnqueueOpenFolder(HeadlessStorageFolder.FromTempPath(folder));
            vm.ToggleGit();
            Frame();
            Click("git-open-folder");
            Frame();
            Assert.Equal(folder, vm.Git.Folder);
            Click("git-init-btn");
            Frame();
            Assert.True(vm.Git.HasRepo);
            Assert.Contains(vm.Git.FilteredChanges, row => row.Path == "文档.md");
            var changeRows = root.RootElement.CollectByClass("change-item");
            var target = changeRows.First(row => row.TextContent.Contains("文档.md")).GetBoundingClientRect();
            var rowPoint = new Point(target.X + target.Width / 2, target.Y + target.Height / 2);
            window.SendPointer(new RawPointerEvent(RawPointerEventType.Down, PointerType.Mouse, 1, rowPoint, PointerButtons.Right, PointerButtons.Right, KeyModifiers.None, TimeSpan.Zero));
            window.SendPointer(new RawPointerEvent(RawPointerEventType.Up, PointerType.Mouse, 1, rowPoint, PointerButtons.Right, PointerButtons.None, KeyModifiers.None, TimeSpan.Zero));
            Frame();
            var menuLabel = vm.T(Lang.GitPane.GitAddToGitignore);
            var items = root.RootElement.CollectByClass("menu-item");
            Assert.Contains(items, item => item.TextContent == menuLabel);
            var ignore = items.First(item => item.TextContent == menuLabel).GetBoundingClientRect();
            var ignorePoint = new Point(ignore.X + ignore.Width / 2, ignore.Y + ignore.Height / 2);
            window.SendPointer(new RawPointerEvent(RawPointerEventType.Down, PointerType.Mouse, 1, ignorePoint, PointerButtons.Left, PointerButtons.Left, KeyModifiers.None, TimeSpan.Zero));
            window.SendPointer(new RawPointerEvent(RawPointerEventType.Up, PointerType.Mouse, 1, ignorePoint, PointerButtons.Left, PointerButtons.None, KeyModifiers.None, TimeSpan.Zero));
            Frame();
            var gitignore = File.ReadAllText(Path.Combine(folder, ".gitignore"));
            Assert.Contains("文档.md", gitignore);
            Assert.DoesNotContain(vm.Git.FilteredChanges, change => change.Path == "文档.md");
            Assert.Equal(vm.T(Lang.GitPane.GitIgnoredToastFormat, "文档.md"), vm.StatusText);
            Assert.Null(vm.Git.AddToGitignore("文档.md"));
            Assert.Single(File.ReadAllLines(Path.Combine(folder, ".gitignore")), line => line == "文档.md");
            Assert.Empty(root.RootElement.CollectByClass("git-context-menu"));
        }
        finally
        {
            vm.Git.Close();
            vm.StopWatching();
            DeleteTree(directory);
        }
    }

    [Fact]
    public void RailNavigationKeepsGitInsideTheFrameAndPreservesTheDocument()
    {
        var directory = Directory.CreateTempSubdirectory("vex-git-flow-");
        var store = new DocumentStore();
        var files = new FileTreeService(store);
        var vm = new WorkbenchViewModel(store, files, new I18nService(),
            new RecentFilesService(Path.Combine(directory.FullName, "recent.json")),
            new AutoSaveDraftService(Path.Combine(directory.FullName, "drafts")),
            new ThemeService(), new WorkspaceRootsService(files),
            new TypographyService(Path.Combine(AppContext.BaseDirectory, "Styles", "typography-themes.json")),
            new AttachmentService());
        try
        {
            AwA.Arc.ArcTheme.Register();
            var platform = new HeadlessPlatform { DefaultScale = 1 };
            var window = (HeadlessWindow)platform.CreateWindow(new WindowOptions { Size = new Size(1180, 760) });
            using var renderer = new SoftwareRenderBackend();
            var clock = new ManualUIClock();
            var fonts = new FontCollection { SystemFonts = SystemFonts.Default };
            var diagnostics = new List<string>();
            UIRoot? root = null;
            var lifetime = new SingleViewApplicationLifetime(window, platform, renderer, new DefaultTextEngine(fonts))
            {
                HostConfiguring = host =>
                {
                    root = host.Root;
                    root.Clock = clock;
                    root.Diagnostic += d =>
                    {
                        if (d.Severity == DiagnosticSeverity.Error) diagnostics.Add(d.ToString());
                    };
                    host.UseFluentTheme();
                    AwA.Arc.ArcTheme.Attach(host.Root);
                }
            };
            using var session = lifetime.Attach(new Preview(vm), []);
            Assert.NotNull(root);
            void Frame(string? name = null)
            {
                for (var i = 0; i < 8; i++)
                {
                    clock.Advance(platform.FrameInterval);
                    platform.RunFrame();
                }
                Assert.Empty(diagnostics);
                if (name is not null && Environment.GetEnvironmentVariable("VEX_INTERACTION_OUTPUT") is { Length: > 0 } output)
                {
                    Directory.CreateDirectory(output);
                    PngCodec.Save(window.Framebuffer!, Path.Combine(output, name + ".png"));
                }
            }

            void Click(string selector, int index = 0)
            {
                var box = root.RootElement.CollectByClass(selector)[index].GetBoundingClientRect();
                var point = new Point(box.X + box.Width / 2, box.Y + box.Height / 2);
                window.SendPointer(new RawPointerEvent(RawPointerEventType.Down, PointerType.Mouse, 1, point, PointerButtons.Left, PointerButtons.Left, KeyModifiers.None, TimeSpan.Zero));
                window.SendPointer(new RawPointerEvent(RawPointerEventType.Up, PointerType.Mouse, 1, point, PointerButtons.Left, PointerButtons.None, KeyModifiers.None, TimeSpan.Zero));
                Frame();
            }

            void CheckBounds()
            {
                var rail = root.RootElement.ByClass("nav-rail").GetBoundingClientRect();
                var frame = root.RootElement.ByClass("ws-frame").GetBoundingClientRect();
                var git = root.RootElement.ByClass("git-workspace").GetBoundingClientRect();
                Assert.Equal(57, rail.Right);
                Assert.Equal(rail.Right, git.X);
                Assert.Equal(frame.Y, git.Y);
                Assert.Equal(frame.Right, git.Right);
                Assert.Equal(frame.Bottom, git.Bottom);
                Assert.Empty(root.RootElement.CollectByClass("main-column"));
            }

            vm.SetMarkdown("# 尚未保存");
            Frame();
            Click("rail-item", 1);
            Frame("14-git-no-folder");
            CheckBounds();
            Assert.Empty(root.RootElement.CollectByClass("git-init-btn"));
            Click("git-open-folder");
            Assert.Null(vm.Git.Folder);
            Assert.False(vm.Git.Initialize());
            var folder = directory.CreateSubdirectory("写作项目").FullName;
            var file = Path.Combine(folder, "文档.md");
            File.WriteAllText(file, "正文");
            platform.HeadlessStorageProvider.EnqueueOpenFolder(HeadlessStorageFolder.FromTempPath(folder));
            Click("git-open-folder");
            Frame("15-git-plain");
            Assert.Equal(folder, vm.Git.Folder);
            Assert.False(vm.Git.HasRepo);
            Click("git-add-remote");
            Frame("git-remote");
            Click("git-address");
            window.TypeKey(PhysicalKey.KeyN, KeyModifiers.Control);
            window.TypeKey(PhysicalKey.F1);
            Frame();
            Assert.Empty(root.RootElement.CollectByClass("guard-cancel"));
            Assert.Empty(root.RootElement.CollectByClass("palette-root"));
            window.TypeKey(PhysicalKey.Escape);
            Frame();
            Assert.Empty(root.RootElement.CollectByClass("remote-cancel"));
            Click("git-add-remote");
            Click("remote-save");
            Assert.NotNull(root.RootElement.ByClass("dlg-error"));
            Click("remote-cancel");
            Assert.False(Directory.Exists(Path.Combine(folder, ".git")));
            Click("git-init-btn");
            Frame("16-git-repository");
            Assert.True(vm.Git.HasRepo);
            Assert.Equal("写作项目", vm.Git.RepoName);
            Assert.Equal("main", vm.Git.Branch);
            CheckBounds();
            Assert.Single(root.RootElement.CollectByClass("git-row"));
            Click("git-row");
            Frame("17-git-diff");
            Assert.Equal("文档.md", vm.Git.SelectedChangePath);
            Click("git-tab", 1);
            Frame("git-history");
            Assert.Equal("history", vm.Git.Tab);
            Click("rail-item");
            Assert.False(vm.IsGitVisible);
            Assert.Equal("# 尚未保存", vm.Markdown);
            Assert.True(vm.IsDirty);
            Assert.True(vm.CanUndo);
            using (var repository = new LibGit2Sharp.Repository(folder))
            {
                repository.Config.Set("user.name", "Vex");
                repository.Config.Set("user.email", "test@vex.local");
            }
            using (var git = new Vex.Git.GitService(folder))
                git.CommitPaths([file], "初始版本");
            File.AppendAllText(file, "\n新增内容");
            File.WriteAllText(Path.Combine(folder, "草稿.md"), "草稿");
            Click("rail-item", 1);
            Assert.True(vm.Git.HasRepo);
            CheckBounds();
            Click("top-git");
            Frame("git-main-menu");
            Click("top-tag");
            Frame("git-tag-dialog");
            Assert.Single(root.RootElement.CollectByClass("tag-name"));
            window.TypeKey(PhysicalKey.Escape);
            Frame();
            Click("git-branch");
            Assert.Single(root.RootElement.CollectByClass("git-chooser"));
            window.TypeKey(PhysicalKey.Escape);
            Frame();
            Click("git-open-repos");
            Frame("git-repos");
            Assert.Single(root.RootElement.CollectByClass("git-chooser"));
            window.TypeKey(PhysicalKey.Escape);
            Frame();
            Click("git-branch");
            Frame("git-branches");
            Click("git-new-branch");
            Click("git-branch-name");
            window.SendText("review");
            Frame();
            Click("branch-confirm");
            Assert.Equal("review", vm.Git.Branch);
            Click("git-branch");
            Click("git-branch-query");
            window.SendText("main");
            Frame();
            Assert.Single(root.RootElement.CollectByClass("git-checkout"));
            Click("git-checkout");
            Assert.Equal("main", vm.Git.Branch);
            Click("git-branch");
            Click("git-delete-branch");
            Frame("git-delete-review");
            Click("branch-confirm");
            Assert.Single(vm.Git.LocalBranches());
            Click("git-filter-input");
            window.SendText("草稿");
            Frame("git-filtered");
            Assert.Single(vm.Git.FilteredChanges);
            Assert.Equal("草稿.md", vm.Git.FilteredChanges[0].Path);
            Click("change-item");
            var selectedDiff = vm.Git.CurrentDiff;
            Assert.NotNull(selectedDiff);
            Click("git-tab", 1);
            Click("commit-item");
            Frame("18-git-history");
            Assert.Equal("文档.md", vm.Git.SelectedCommitFilePath);
            Assert.Single(root.RootElement.CollectByClass("git-diff"));
            Assert.NotNull(vm.Git.CurrentDiff);
            Click("git-tab");
            Assert.Equal("草稿.md", vm.Git.SelectedChangePath);
            Assert.Equal(selectedDiff.Hunks.Count, vm.Git.CurrentDiff?.Hunks.Count);
            var picture = Path.Combine(folder, "image.png");
            using (var git = new Vex.Git.GitService(folder))
            {
                using var pixels = new AwAUI.Graphics.Bitmap(new PixelSize(120, 80), AwAUI.Graphics.PixelFormat.Rgba8888);
                void Paint(byte red, byte blue)
                {
                    for (var y = 0; y < pixels.Height; y++)
                    {
                        var row = pixels.GetRow(y);
                        for (var x = 0; x < pixels.Width; x++)
                        {
                            row[x * 4] = red;
                            row[x * 4 + 1] = 80;
                            row[x * 4 + 2] = blue;
                            row[x * 4 + 3] = 255;
                        }
                    }
                    PngCodec.Save(pixels, picture);
                }
                Paint(200, 40);
                git.CommitPaths([picture], "picture");
                git.CreateTag("v1.0");
                Paint(20, 140);
                using var diff = GitImageComparison.Load(folder, "image.png", null);
                Assert.False(diff.Identical);
                Assert.Equal(new byte[] { 180, 0, 100, 255 }, diff.Difference!.GetRow(0)[..4].ToArray());
            }
            vm.Git.Refresh();
            vm.Git.SelectChange("image.png");
            Frame("git-image-split");
            Assert.Equal(4, root.RootElement.CollectByClass("git-image-mode").Count);
            Click("git-image-mode", 1);
            Frame("git-image-swipe");
            var stage = root.RootElement.ByClass("git-image-stage").GetBoundingClientRect();
            byte[] Sample(float x, float y) => window.Framebuffer!.GetRow((int)(stage.Y + y))
                .Slice((int)(stage.X + x) * 4, 4).ToArray();
            var before = new byte[] { 200, 80, 40, 255 };
            var after = new byte[] { 20, 80, 140, 255 };
            var art = root.RootElement.CollectByClass("git-art")[0].GetBoundingClientRect();
            var midX = stage.Width / 2;
            var midY = stage.Height / 2;
            var delta = Math.Min(art.Width, art.Height) / 4;
            Assert.Equal(before, Sample(midX - delta, midY - delta));
            Assert.Equal(before, Sample(midX - delta, midY + delta));
            Assert.Equal(after, Sample(midX + delta, midY + delta));
            var slider = root.RootElement.ByClass("git-image-slider").GetBoundingClientRect();
            void Slide(float fraction)
            {
                var position = new Point(slider.Left + slider.Width * fraction, slider.Top + slider.Height / 2);
                window.SendPointer(new RawPointerEvent(RawPointerEventType.Down, PointerType.Mouse, 1, position, PointerButtons.Left, PointerButtons.Left, KeyModifiers.None, TimeSpan.Zero));
                window.SendPointer(new RawPointerEvent(RawPointerEventType.Up, PointerType.Mouse, 1, position, PointerButtons.Left, PointerButtons.None, KeyModifiers.None, TimeSpan.Zero));
                Frame();
            }
            Slide(0.25f);
            Assert.Equal(after, Sample(midX, midY));
            Slide(0.75f);
            Assert.Equal(before, Sample(midX, midY));
            Click("git-image-mode", 2);
            Frame("git-image-onion");
            Click("git-image-mode", 3);
            Frame("git-image-difference");
            Assert.Empty(root.RootElement.CollectByClass("git-image-slider"));
            Click("git-tab", 1);
            Click("commit-item");
            Frame("git-image-history");
            Assert.Contains("v1.0", root.RootElement.ByClass("git-commit-head").ByClass("git-tag").TextContent);
            void CheckSingleImage(string label)
            {
                Assert.Equal("image.png", vm.Git.SelectedCommitFilePath);
                Assert.Equal("image.png", root.RootElement.ByClass("git-diff-col").ByClass("git-file-path").TextContent);
                Assert.Contains(label, root.RootElement.ByClass("git-image-diff").TextContent);
                Assert.Empty(root.RootElement.CollectByClass("git-image-mode"));
                Assert.Empty(root.RootElement.CollectByClass("git-image-slider"));
                var columns = root.RootElement.ByClass("git-image-cols").GetBoundingClientRect();
                var art = Assert.Single(root.RootElement.CollectByClass("git-art")).GetBoundingClientRect();
                Assert.True(art.Width > columns.Width * .85);
                Assert.InRange(Math.Abs(art.X + art.Width / 2 - columns.X - columns.Width / 2), 0, 1);
            }
            CheckSingleImage("新增图片");
            File.Delete(picture);
            using (var git = new Vex.Git.GitService(folder))
            {
                git.CommitPaths([picture], "delete picture");
            }
            vm.Git.Refresh();
            Frame();
            Click("commit-item");
            Frame("git-image-deleted");
            CheckSingleImage("已删除图片");
            window.Resize(new Size(900, 600), 1);
            Frame("git-compact");
            CheckSingleImage("已删除图片");
            Assert.Empty(root.RootElement.ByClass("git-commit-head").CollectByClass("git-tag"));
            var preview = root.RootElement.ByClass("git-diff-col").GetBoundingClientRect();
            var columns = root.RootElement.ByClass("git-right-cols").GetBoundingClientRect();
            Assert.True(preview.Width >= columns.Width / 2 - 9);
            Assert.Equal(columns.Right, preview.Right);
            CheckBounds();
            var clip = Path.Combine(folder, "clip.mp4");
            File.WriteAllBytes(clip, [0, 0, 1, 10, 2]);
            vm.Git.Refresh();
            Click("git-tab");
            vm.Git.SelectChange("clip.mp4");
            Frame("git-binary-worktree");
            Assert.Contains("二进制文件", root.RootElement.ByClass("git-unavailable").TextContent);
            using (var git = new Vex.Git.GitService(folder))
            {
                git.CommitPaths([clip], "add clip");
            }
            vm.Git.Refresh();
            Frame();
            Click("git-tab", 1);
            Click("commit-item");
            Frame("git-binary-history");
            Assert.Equal("clip.mp4", vm.Git.SelectedCommitFilePath);
            Assert.Equal("clip.mp4", root.RootElement.ByClass("git-diff-col").ByClass("git-file-path").TextContent);
            Assert.Contains("二进制文件", root.RootElement.ByClass("git-unavailable").TextContent);
            Assert.Empty(root.RootElement.CollectByClass("git-art"));
            Click("git-sync");
            Click("git-address");
            window.SendText("https://example.invalid/team/project.git");
            Frame();
            Click("remote-save");
            Assert.NotNull(vm.Git.RemoteLabel);
            Assert.Empty(root.RootElement.CollectByClass("remote-save"));
            Click("rail-item");
            Assert.False(vm.IsGitVisible);
            Assert.Equal("# 尚未保存", vm.Markdown);
        }
        finally
        {
            vm.Git.Close();
            vm.StopWatching();
            foreach (var file in directory.EnumerateFiles("*", SearchOption.AllDirectories))
                if (file.IsReadOnly) file.IsReadOnly = false;
            DeleteTree(directory);
        }
    }

    private static void DeleteTree(DirectoryInfo directory)
    {
        for (var attempt = 0; ; attempt++)
        {
            try
            {
                directory.Delete(true);
                return;
            }
            catch (IOException) when (attempt < 10)
            {
                System.Threading.Thread.Sleep(200);
            }
        }
    }
}
