using AwAUI.Headless;
using AwAUI.Platform;
using Vex.Modules.Appearance.Services;
using Vex.Modules.Workspace.Services;
using Vex.Modules.Workspace.ViewModels;
using Vex.Services;
using Xunit;

namespace Vex.Tests.ViewModels;

[Collection("VexSequential")]
public sealed class MenuCatalogRefreshTests : IDisposable
{
    private readonly string _root;
    private readonly RecentFilesService _recentFiles;
    private readonly List<WorkbenchViewModel> _sessions = [];

    public MenuCatalogRefreshTests()
    {
        _root = Path.Combine(Path.GetTempPath(), "vex-menu-refresh-tests", Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(_root);
        _recentFiles = new RecentFilesService(Path.Combine(_root, "recent.json"));
    }

    public void Dispose()
    {
        foreach (var vm in _sessions) vm.StopWatching();
        TestDirectory.Delete(_root);
    }

    private static NativeMenuSource PureSource(WritingPreferences writing, IReadOnlyList<string> recentPaths,
        List<string>? opened = null, List<string>? commands = null) => new(
        key => key,
        writing,
        recentPaths,
        path => opened?.Add(path),
        command => commands?.Add(command),
        () => Task.CompletedTask,
        () => Task.CompletedTask);

    private WorkbenchViewModel CreateViewModel(I18nService? i18n = null)
    {
        var vm = new WorkbenchViewModel(
            new DocumentStore(),
            new FileTreeService(new DocumentStore()),
            i18n ?? new I18nService(),
            _recentFiles,
            new AutoSaveDraftService(Path.Combine(_root, "Drafts")),
            new ThemeService(),
            new WorkspaceRootsService(new FileTreeService(new DocumentStore())),
            new TypographyService(Path.Combine(AppContext.BaseDirectory, "Styles", "typography-themes.json")),
            new AttachmentService());
        _sessions.Add(vm);
        return vm;
    }

    private NativeMenuRefresher Attach(WorkbenchViewModel vm, List<string>? opened = null, Action<Action>? post = null, TimeSpan? debounce = null)
    {
        var refresher = new NativeMenuRefresher(vm, path => opened?.Add(path), debounce ?? TimeSpan.Zero, post);
        refresher.Attach();
        return refresher;
    }

    private static void Click(NativeMenuItem item) => item.RaiseClick();

    [Fact]
    public void BuildMenu_ItemsReflectSnapshot()
    {
        var recent = new[] { Path.Combine(_root, "笔记.md"), Path.Combine(_root, "草稿.md") };
        var writing = new WritingPreferences { LineNumbers = true, ShowCount = false, ShowWatermark = true };
        var opened = new List<string>();
        var commands = new List<string>();
        var catalog = MenuCatalog.BuildMenu(PureSource(writing, recent, opened, commands));

        Assert.True(catalog.LineNumbers.IsChecked);
        Assert.False(catalog.WordCount.IsChecked);
        Assert.True(catalog.Watermark.IsChecked);
        Assert.Equal(Lang.TitleBar.ShowLineNumbers, catalog.LineNumbers.Text);
        Assert.Equal(6, catalog.Menu.Items.Count);

        var recentItems = catalog.Recent.Submenu!.Items;
        Assert.Equal(4, recentItems.Count);
        Assert.Equal(WorkbenchViewModel.RecentLabel(recent[0], recent), recentItems[0].Text);
        Assert.Equal(WorkbenchViewModel.RecentLabel(recent[1], recent), recentItems[1].Text);
        Assert.True(recentItems[2].IsSeparator);
        Assert.Equal(Lang.TitleBar.ClearRecent, recentItems[3].Text);

        Click(recentItems[1]);
        Assert.Equal([recent[1]], opened);
        Click(recentItems[3]);
        Assert.Equal(["file.clear-recent"], commands);
    }

    [Fact]
    public void BuildMenu_EmptyRecent_ShowsDisabledPlaceholder()
    {
        var catalog = MenuCatalog.BuildMenu(PureSource(new WritingPreferences(), []));
        var item = Assert.Single(catalog.Recent.Submenu!.Items);
        Assert.Equal(Lang.TitleBar.RecentNoFiles, item.Text);
        Assert.False(item.IsEnabled);
    }

    [Fact]
    public void BuildMenu_TogglesRouteCommands()
    {
        var commands = new List<string>();
        var catalog = MenuCatalog.BuildMenu(PureSource(new WritingPreferences(), [], commands: commands));
        Click(catalog.WordCount);
        Assert.Equal(["view.word-count"], commands);
    }

    [Fact]
    public void ConfigureWriting_RefreshesCheckStateInPlace()
    {
        var vm = CreateViewModel();
        var refresher = Attach(vm, post: action => action());
        var menu = refresher.Attach();
        var menuBar = new HeadlessMenuBar { Menu = menu };
        var changed = 0;
        menu.Changed += () => changed++;
        var viewMenu = menu.Items.OfType<NativeMenuItem>().First(item => item.Text == vm.T(Lang.WorkbenchViewModel.MenuView));
        var watermark = viewMenu.Submenu!.Items.First(item => item.Text == vm.T(Lang.TitleBar.MenuWatermark));

        vm.ConfigureWriting(vm.Writing with { ShowWatermark = true });
        Assert.True(watermark.IsChecked);
        Assert.Equal(1, changed);
        Assert.Equal(1, refresher.AppliedRefreshes);
        Assert.Equal(1, menuBar.MenuSetCount);

        vm.ConfigureWriting(vm.Writing with { ShowWatermark = false });
        Assert.False(watermark.IsChecked);
        Assert.Equal(2, refresher.AppliedRefreshes);

        vm.SetStatus("菜单刷新探针");
        Assert.Equal(2, refresher.AppliedRefreshes);
        Assert.Equal(2, changed);
        Assert.Equal(1, menuBar.MenuSetCount);
    }

    [Fact]
    public void RecentFiles_UpdateAfterRecordAndClear()
    {
        var vm = CreateViewModel();
        var refresher = Attach(vm, post: action => action());
        var menu = refresher.Attach();
        var recentSubmenu = FindRecentSubmenu(menu, vm);

        var first = Path.Combine(_root, "一.md");
        _recentFiles.Record(first);
        vm.SetStatus("记录一");
        Assert.Equal(3, recentSubmenu.Items.Count);
        Assert.Equal(WorkbenchViewModel.RecentLabel(first, [first]), recentSubmenu.Items[0].Text);

        var second = Path.Combine(_root, "二.md");
        _recentFiles.Record(second);
        vm.SetStatus("记录二");
        Assert.Equal(4, recentSubmenu.Items.Count);
        Assert.Equal(WorkbenchViewModel.RecentLabel(second, [second, first]), recentSubmenu.Items[0].Text);
        Assert.True(recentSubmenu.Items[2].IsSeparator);
        Assert.Equal(vm.T(Lang.TitleBar.ClearRecent), recentSubmenu.Items[3].Text);

        vm.ClearRecent();
        var placeholder = Assert.Single(recentSubmenu.Items);
        Assert.Equal(vm.T(Lang.TitleBar.RecentNoFiles), placeholder.Text);
        Assert.False(placeholder.IsEnabled);
        Assert.Equal(3, refresher.AppliedRefreshes);
    }

    [Fact]
    public void Debounce_CoalescesSignalsIntoSingleRefresh()
    {
        var vm = CreateViewModel();
        var deferred = new List<Action>();
        var refresher = Attach(vm, post: action => deferred.Add(action));

        vm.ConfigureWriting(vm.Writing with { LineNumbers = false });
        vm.SetStatus("一");
        vm.SetStatus("二");
        vm.SetStatus("三");
        Assert.Single(deferred);
        Assert.Equal(0, refresher.AppliedRefreshes);

        deferred[0]();
        Assert.Equal(1, refresher.AppliedRefreshes);
        Assert.False(vm.Writing.LineNumbers);
        refresher.Detach();
    }

    [Fact]
    public async Task Debounce_DefaultTimerAppliesOnce()
    {
        var vm = CreateViewModel();
        var refresher = Attach(vm, debounce: TimeSpan.FromMilliseconds(25));
        var menu = refresher.Attach();
        var applied = new TaskCompletionSource();
        menu.Changed += () => applied.TrySetResult();

        vm.ConfigureWriting(vm.Writing with { LineNumbers = false });
        vm.ConfigureWriting(vm.Writing with { LineNumbers = true });
        vm.ConfigureWriting(vm.Writing with { ShowWatermark = true });
        vm.SetStatus("去抖");

        var finished = await Task.WhenAny(applied.Task, Task.Delay(5000));
        Assert.True(ReferenceEquals(applied.Task, finished));
        Assert.Equal(1, refresher.AppliedRefreshes);
        Assert.True(vm.Writing.ShowWatermark);
        refresher.Detach();
    }

    [Fact]
    public void LanguageChange_RebuildsMenuInPlace()
    {
        var i18n = new I18nService();
        var vm = CreateViewModel(i18n);
        var refresher = Attach(vm, post: action => action());
        var menu = refresher.Attach();
        var menuBar = new HeadlessMenuBar { Menu = menu };
        var fileBefore = vm.T(Lang.WorkbenchViewModel.MenuFile);

        i18n.SetCulture("en-US");

        Assert.NotEqual(fileBefore, vm.T(Lang.WorkbenchViewModel.MenuFile));
        Assert.Same(menu, refresher.Attach());
        Assert.Contains(menu.Items.OfType<NativeMenuItem>(), item => item.Text == vm.T(Lang.WorkbenchViewModel.MenuFile));
        Assert.DoesNotContain(menu.Items.OfType<NativeMenuItem>(), item => item.Text == fileBefore);
        Assert.Equal(1, refresher.AppliedRefreshes);
        Assert.Equal(1, menuBar.MenuSetCount);
        refresher.Detach();
    }

    private static NativeMenu FindRecentSubmenu(NativeMenu menu, WorkbenchViewModel vm)
    {
        var fileMenu = menu.Items.OfType<NativeMenuItem>().First(item => item.Text == vm.T(Lang.WorkbenchViewModel.MenuFile));
        var openRecent = fileMenu.Submenu!.Items.First(item => item.Text == vm.T(Lang.TitleBar.OpenRecent));
        return openRecent.Submenu!;
    }
}
