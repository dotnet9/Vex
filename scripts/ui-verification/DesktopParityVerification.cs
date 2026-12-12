using System.Linq;
using System.Diagnostics;
using Avalonia;
using Avalonia.Animation;
using Avalonia.Controls;
using Avalonia.Headless;
using Avalonia.Threading;
using Avalonia.VisualTree;
using Vex.Core.Messaging;
using Vex.Core.Models;
using Vex.Core.Motion;
using Vex.Core.Services;
using Vex.Modules.Shell.Services;
using Vex.Modules.Shell.ViewModels;
using Vex.Modules.Shell.Views;

internal static class DesktopParityVerification
{
    public static void Run(VerificationVexApp app, MainWindow window, string output)
    {
        var vm = (MainWindowViewModel)window.DataContext!;
        var layout = vm.Layout;
        var outline = app.Resolve<ShellOutlineViewModel>();
        // 大纲面板下沉后：筛选/可见行走 MarkdownOutlinePanel，主窗里挂的是单例 VM 的当前面板。
        var outlinePanel = window.GetVisualDescendants().OfType<CodeWF.Avalonia.Markdown.Controls.MarkdownOutlinePanel>().Single();
        void Check(bool value, string message)
        {
            if (!value) throw new InvalidOperationException(message);
            Console.WriteLine("PASS " + message);
        }
        void Render()
        {
            Dispatcher.UIThread.RunJobs(); window.UpdateLayout();
            Dispatcher.UIThread.RunJobs();
            LayoutSettle.Run(); window.UpdateLayout();
        }
        window.Width = 1280; window.Height = 820; Render();
        Check(window.GetVisualDescendants().OfType<ShellFilesView>().Count() == 1, "Left file navigation resolves once");
        var files = window.Workspace.FindControl<Border>("SidebarGuideTarget")!;
        var right = window.Workspace.FindControl<Border>("OutlineGuideTarget")!;
        Check(!layout.IsOutlineVisible, "New workspace keeps the auxiliary outline closed by default");
        layout.ShowOutline(); Render();
        Check(window.GetVisualDescendants().OfType<ShellOutlineView>().Count() == 1, "Right outline resolves once");
        Check(files.Bounds.Width >= 200 && right.Bounds.Width >= 180, "Both independent sidebars are visible");
        var fileX = files.TranslatePoint(default, window)!.Value.X;
        Check(right.TranslatePoint(default, window)!.Value.X > fileX + 500, "Outline sits to the right of the document");
        window.CaptureRenderedFrame()?.Save(Path.Combine(output, "desktop-wide.png"));
        window.Width = 800; window.Height = 480; Render();
        // 窄窗自动收起（悬浮形态 11-20 退役后的兜底）：列归零不出窗，用户宽度不被覆盖。
        Check(layout.IsOutlineAutoCollapsed && layout.OutlineWidth >= 280
            && right.Bounds.Width == 0 && layout.OutlineColumnWidth.Value == 0,
            "Narrow window auto-collapses the outline column without overwriting the preference");
        layout.ToggleOutline(); Render();
        Check(!layout.ShowOutlineSidebar,
            "Manual toggle closes the outline in the narrow window");
        layout.ToggleOutline(); Render();
        Check(layout.ShowOutlineSidebar,
            "Toggling again reopens the outline in the narrow window");
        window.Width = 1280; Render(); layout.ShowOutline(); Render();
        layout.OutlineWidth = 280; Render();
        Check(Math.Abs(right.Bounds.Width - 280) < 1 && app.Resolve<IAppSettingsStore>().Current.OutlineWidth == 280, "Outline resizing persists independently");
        layout.IsFocusMode = true; Render();
        Check(!layout.ShowOutlineSidebar && !layout.ShowSidebar, "Focus hides both navigation panes");
        layout.IsFocusMode = false; Render();
        Check(layout.ShowOutlineSidebar && layout.ShowSidebar, "Focus exit restores both navigation panes");
        layout.IsPresentationMode = true; Render();
        Check(!layout.ShowOutlineSidebar, "Presentation hides the outline without changing preference");
        layout.IsPresentationMode = false;
        outline.ApplyOutlineItemsChanged(new OutlineItemsChangedCommand([
            new(1, "第一章", 1, 0), new(3, "细节", 4, 0), new(3, "补充", 7, 0), new(2, "第二节", 10, 0), new(1, "下一章", 12, 0)]));
        Check(string.Join(',', outline.OutlineItems.Select(item => item.Number)) == "1,1.0.1,1.0.2,1.1,2", "Heading numbers preserve all source heading levels");
        // 大纲筛选与折叠已下沉到库 MarkdownOutlinePanel：驱动面板 ApplyFilter / 行的 IsExpanded，
        // 持久化仍经 VM 订阅的 ExpandedChanged 落盘（新的 VM+面板实例读设置还原折叠态）。
        outlinePanel.ApplyFilter("细节");
        Render();
        Render();
        Check(outlinePanel.VisibleRows.Count == 2 && outlinePanel.VisibleRows[0].Line == 1 && outlinePanel.VisibleRows[1].Line == 4,
            "Outline filter keeps the match and its parent chain (library semantics) got=" + string.Join("|", outlinePanel.VisibleRows.Select(r => r.Line + ":" + r.Title)));
        outlinePanel.ApplyFilter(string.Empty);
        Render();
        Check(outlinePanel.VisibleRows.Count == 5, "Clearing heading filter restores the outline");
        outline.OutlineItems[0].IsExpanded = false;
        Check(outlinePanel.VisibleRows.Count == 2, "Collapsing a section hides all descendants including skipped levels");
        outlinePanel.ApplyFilter("细节"); Render();
        Check(outlinePanel.VisibleRows.Count == 2 && outlinePanel.VisibleRows[0].Line == 1 && outlinePanel.VisibleRows[1].Line == 4,
            "Search reveals the match with its parent chain even under a collapsed section");
        outlinePanel.ApplyFilter(string.Empty); Render();
        Check(outlinePanel.VisibleRows.Count == 2, "Clearing search preserves the collapsed section");
        var restoredOutline = new ShellOutlineViewModel(app.Resolve<IShellStatusPublisher>(),
            app.Resolve<ShellWindowLayoutViewModel>(), app.Resolve<IAppSettingsStore>(), app.Resolve<IWorkspaceDocumentState>());
        var restoredPanel = new CodeWF.Avalonia.Markdown.Controls.MarkdownOutlinePanel();
        restoredOutline.AttachPanel(restoredPanel);
        restoredOutline.ApplyOutlineItemsChanged(new OutlineItemsChangedCommand([
            new(1, "第一章", 3, 0), new(3, "细节", 6, 0), new(3, "补充", 9, 0), new(2, "第二节", 12, 0), new(1, "下一章", 14, 0)]));
        Check(restoredPanel.VisibleRows.Count == 2, "New outline instance restores collapse after source lines shift got=" + string.Join("|", restoredPanel.VisibleRows.Select(r => r.Line + ":" + r.Title + (r.IsExpanded ? "+" : "-"))));
        var filesView = window.GetVisualDescendants().OfType<ShellFilesView>().Single();
        var productionFiles = filesView.DataContext;
        using var navigation = new ShellFilesViewModel(app.Resolve<IAppSettingsStore>());
        filesView.DataContext = navigation;
        var root = Path.Combine(output, "navigation");
        var documents = new[] {
            new DocumentFile(Path.Combine(root, "folder", "alpha.md"), "alpha.md", "folder", "", "first"),
            new DocumentFile(Path.Combine(root, "zeta.md"), "zeta.md", "navigation", "", "second") };
        navigation.ApplyDocumentFilesChanged(new DocumentFilesChangedCommand(documents, workspaceRootPath: root)); Render();
        Check(navigation.CanCollapseAll && navigation.DocumentFileNodes[0].IsExpanded
            && navigation.DocumentFileNodes[0].Children.Where(node => node.IsFolder).All(node => !node.IsExpanded),
            "New file workspace expands only its root");
        Check(navigation.CanCollapseAll, "Expanded folders enable collapse action");
        navigation.CollapseAll(); Render();
        Check(!navigation.CanCollapseAll && !navigation.DocumentFileNodes[0].IsExpanded, "Collapse updates actual tree expansion state");
        navigation.ApplyDocumentFilesChanged(new DocumentFilesChangedCommand(documents, workspaceRootPath: root));
        Check(!navigation.DocumentFileNodes[0].IsExpanded, "Folder refresh preserves the manually collapsed root state");
        using var restoredNavigation = new ShellFilesViewModel(app.Resolve<IAppSettingsStore>());
        restoredNavigation.ApplyDocumentFilesChanged(new DocumentFilesChangedCommand(documents, workspaceRootPath: root));
        Check(restoredNavigation.DocumentFileNodes[0].IsExpanded, "New file navigation starts with the root expanded despite old collapse settings");
        navigation.ToggleListView(); Render();
        Check(navigation.IsListView && navigation.FlatDocumentFileNodes.Count == 2, "List view flattens nested files");
        Check(navigation.FlatDocumentFileNodes.First(n => n.Name == "alpha.md").FolderTag == "folder"
            && navigation.FlatDocumentFileNodes.First(n => n.Name == "zeta.md").FolderTag == "",
            "List rows carry a relative folder tag for nested files and none for root files");
        var fileList = filesView.FindControl<ListBox>("FileList")!;
        var listRows = fileList.GetVisualDescendants().OfType<ListBoxItem>().ToArray();
        TextBlock? NameOf(ListBoxItem row) => row.GetVisualDescendants().OfType<TextBlock>().FirstOrDefault(t => t.Classes.Contains("file-list-name"));
        TextBlock? TagOf(ListBoxItem row) => row.GetVisualDescendants().OfType<TextBlock>().FirstOrDefault(t => t.Classes.Contains("file-folder-tag"));
        var alphaRow = listRows.FirstOrDefault(r => NameOf(r)?.Text == "alpha.md");
        var zetaRow = listRows.FirstOrDefault(r => NameOf(r)?.Text == "zeta.md");
        Check(listRows.Length == 2 && listRows.All(r => Math.Abs(r.Bounds.Height - 28) < 1)
            && alphaRow is not null && zetaRow is not null
            && TagOf(alphaRow) is { IsVisible: true, Text: "folder" } && TagOf(zetaRow) is { IsVisible: false },
            "List rows are 28px single lines; only the nested file shows its folder tag");
        navigation.SelectedListDocumentFileNode = navigation.FlatDocumentFileNodes.First(n => n.Name == "alpha.md"); Render();
        var selectedRow = fileList.GetVisualDescendants().OfType<ListBoxItem>().First(i => i.IsSelected);
        var rowPresenter = selectedRow.GetVisualDescendants().OfType<Avalonia.Controls.Presenters.ContentPresenter>().First(c => c.Name == "PART_ContentPresenter");
        Application.Current!.TryGetResource("VexAccentSoftBrush", window.ActualThemeVariant, out var accentSoftResource);
        Check(rowPresenter.Background is Avalonia.Media.ISolidColorBrush rowBg
            && accentSoftResource is Avalonia.Media.ISolidColorBrush accentSoft && rowBg.Color == accentSoft.Color
            && Math.Abs(rowPresenter.Bounds.Width - selectedRow.Bounds.Width) < 1,
            "Selected list row paints a full-bleed accent-soft background");
        var selectionMarker = selectedRow.GetVisualDescendants().OfType<Border>()
            .Single(border => border.Classes.Contains("file-selection-marker"));
        Check(selectionMarker.IsVisible && Math.Abs(selectionMarker.Bounds.Width - 3) < .1
              && Math.Abs(selectionMarker.Bounds.Height - 20) < .1
              && Math.Abs(selectionMarker.TranslatePoint(default, selectedRow)!.Value.X) < .1
              && listRows.Where(row => !row.IsSelected).All(row => !row.GetVisualDescendants().OfType<Border>()
                  .Single(border => border.Classes.Contains("file-selection-marker")).IsVisible),
            "Only the selected file row shows the prototype 3x20 left accent marker");
        navigation.SetSortKey("natural-desc");
        var sortDeadline = DateTime.UtcNow.AddSeconds(5);
        while (DateTime.UtcNow < sortDeadline
            && navigation.FlatDocumentFileNodes.Count > 0 && navigation.FlatDocumentFileNodes[0].Name != "zeta.md")
        {
            Render();
        }
        Check(navigation.FlatDocumentFileNodes.Count > 0 && navigation.FlatDocumentFileNodes[0].Name == "zeta.md", "Sort applies to flattened file list: got [" + string.Join(", ", navigation.FlatDocumentFileNodes.Select(n => n.Name)) + "]");
        navigation.FilterText = "first";
        Check(navigation.FlatDocumentFileNodes.Count == 0, "File search follows the prototype and only matches names");
        navigation.FilterText = "alpha";
        Check(navigation.FlatDocumentFileNodes.Count == 1 && navigation.FlatDocumentFileNodes[0].Name == "alpha.md", "File search keeps matching filenames and their ancestors");
        navigation.ClearFilter();
        // 搜索焦点单环（原型 .sidebar-search:focus-within）：聚焦内层输入 → 主框换 accent 实边、
        // 3px accent 18% 柔光环淡入、悬停混边淡出；失焦反向淡回 control-border。
        var searchShell = filesView.GetVisualDescendants().OfType<Grid>().First(g => g.Classes.Contains("search-shell"));
        var searchFrame = searchShell.FindControl<Border>("FileSearchBox")!;
        var searchGlow = searchShell.GetVisualDescendants().OfType<Border>().First(b => b.Classes.Contains("search-glow"));
        var searchHover = searchShell.GetVisualDescendants().OfType<Border>().First(b => b.Classes.Contains("search-hover"));
        Application.Current!.TryGetResource("VexAccentBrush", window.ActualThemeVariant, out var accentResource);
        // 原型 .sidebar-search 边框 = var(--field-border, var(--control-border))：field 是主色、control 仅回退，
        // 断言参照应取 VexFieldBorderBrush（与实现样式同源）。
        Application.Current!.TryGetResource("VexFieldBorderBrush", window.ActualThemeVariant, out var controlBorderResource);
        var accentRef = (Avalonia.Media.ISolidColorBrush)accentResource!;
        var idleRef = (Avalonia.Media.ISolidColorBrush)controlBorderResource!;
        var searchText = searchFrame.GetVisualDescendants().OfType<TextBox>().First();
        var sortButton = filesView.FindControl<Button>("SortFolderButton")!;
        // 过渡形状（原型 transition:border-color/box-shadow var(--vex-fast)）：无头采不到逐帧插值，
        // 按仓库惯例读回 Transition<T> 的属性名与档位时长，再推渲染时钟量终态。
        static (string Property, int Ms)[] Shape(Transitions? transitions) => transitions is null ? [] :
            transitions.Select(transition => transition switch
            {
                Transition<double> wide => (wide.Property?.Name ?? string.Empty, wide.Duration.Milliseconds),
                BrushTransition brush => (brush.Property?.Name ?? string.Empty, brush.Duration.Milliseconds),
                _ => (transition.GetType().Name, 0),
            }).ToArray();
        bool Settle(Func<bool> done)
        {
            var deadline = Stopwatch.GetTimestamp() + Stopwatch.Frequency / 2;
            while (Stopwatch.GetTimestamp() < deadline)
            {
                Thread.Sleep(8);
                Dispatcher.UIThread.RunJobs(); window.UpdateLayout();
                AvaloniaHeadlessPlatform.ForceRenderTimerTick();
                Dispatcher.UIThread.RunJobs();
                if (done()) return true;
            }
            return false;
        }
        var motionBefore = vm.Layout.MotionMode;
        vm.Layout.MotionMode = MotionModes.Full; Render();
        var fastMs = ((TimeSpan)Application.Current!.Resources["MotionDurationFast"]!).Milliseconds;
        Check(fastMs == 140
            && Shape(searchFrame.Transitions).SequenceEqual(new[] { ("BorderBrush", fastMs) })
            && Shape(searchGlow.Transitions).SequenceEqual(new[] { ("Opacity", fastMs) })
            && Shape(searchHover.Transitions).SequenceEqual(new[] { ("Opacity", fastMs) }),
            "Search shell fades its border, glow ring and hover tint over the prototype 140ms fast tier");
        Check(Settle(() => searchGlow.Opacity == 0 && searchHover.Opacity == 0)
            && searchFrame.CornerRadius == (CornerRadius)Application.Current!.FindResource("VexDensityCornerRadiusPill")!
            && searchFrame.BorderBrush is Avalonia.Media.ISolidColorBrush idleBorder && idleBorder.Color == idleRef.Color,
            "Idle search box is a density pill on the field border with no glow or hover tint");
        searchText.Focus();
        var focused = Settle(() => searchGlow.Opacity == 1 && searchHover.Opacity == 0);
        Render();
        window.CaptureRenderedFrame()?.Save(Path.Combine(output, "desktop-search-focus.png"));
        Check(focused
            && searchFrame.BorderBrush is Avalonia.Media.ISolidColorBrush focusBorder && focusBorder.Color == accentRef.Color
            && searchGlow.BorderThickness == new Thickness(3) && searchGlow.Margin == new Thickness(-3)
            && searchGlow.BorderBrush is Avalonia.Media.ISolidColorBrush glowBrush
            && glowBrush.Color == accentRef.Color && Math.Abs(glowBrush.Opacity - 0.18) < 0.001,
            "Focused search box paints a single accent border plus a 3px accent-18% outset glow ring");
        sortButton.Focus();
        var restored = Settle(() => searchGlow.Opacity == 0 && searchHover.Opacity == 0);
        Check(restored
            && searchFrame.BorderBrush is Avalonia.Media.ISolidColorBrush restoredBorder && restoredBorder.Color == idleRef.Color,
            "Leaving the search box fades the glow ring out and restores the idle control-border");
        // 关闭动效档（原型 --vex-motion:0）：时长归零，焦点环一拍落位，不再等淡入。
        vm.Layout.MotionMode = MotionModes.Off; Render();
        Check(Shape(searchGlow.Transitions).Single().Ms == 0 && Shape(searchFrame.Transitions).Single().Ms == 0,
            "Disabling motion zeroes the search shell transition durations");
        searchText.Focus(); Render();
        Check(searchGlow.Opacity == 1, "With motion off the focus ring lands on the first frame");
        sortButton.Focus();
        vm.Layout.MotionMode = motionBefore; Render();
        // 面板头（原型 Vex.html:101 .panel-head>.panel-title「文件列表」）：通栏一行、12/14/9 内距、
        // 600 字重、--fs-caption 字号，标题落在搜索框之上。大纲栏没有这一行——workspace-chrome.js:11
        // 删掉了「文档辅助」标题栏，内容直接顶格。
        var localizer = app.Resolve<IAppLocalizer>();
        var outlineView = window.GetVisualDescendants().OfType<ShellOutlineView>().Single();
        var filesHead = filesView.GetVisualDescendants().OfType<TextBlock>().First(t => t.Classes.Contains("panel-title"));
        var filesHeadContainer = filesHead.GetVisualAncestors().OfType<Border>().FirstOrDefault(border => border.Classes.Contains("panel-head"));
        Check(filesHead.Text == localizer.Get(Vex.VexL.SidebarFilesList)
            && filesHead.FontSize == (double)Application.Current!.FindResource("VexDensityFontSizeCaption")!
            && filesHead.FontWeight == Avalonia.Media.FontWeight.SemiBold
            && filesHeadContainer?.Padding == new Thickness(12, 0, 12, 0)
            && filesHeadContainer.Height == 36
            && filesHead.TranslatePoint(default, filesView)!.Value.Y < searchShell.TranslatePoint(default, filesView)!.Value.Y,
            "Files panel head titles the pane above the search box at the prototype 36px row and 12px side inset");
        // 大纲侧搜索壳已随「大纲 UI 下沉库 MarkdownOutlinePanel」退役；筛选输入的密度联动由库
        // MarkdownOutlinePanelTests 覆盖。这里只保留头部 chrome 与文件侧搜索输入的密度跟随断言。
        var outlineHead = outlineView.GetVisualDescendants().OfType<TextBlock>().FirstOrDefault(t => t.Classes.Contains("panel-title"));
        var outlineHeadContainer = outlineHead?.GetVisualAncestors().OfType<Border>().FirstOrDefault(border => border.Classes.Contains("panel-head"));
        Check(outlineHead?.Text == localizer.Get(Vex.VexL.SidebarOutline)
            && outlineHead.FontSize == (double)Application.Current!.FindResource("VexDensityFontSizeCaption")!
            && outlineHead.FontWeight == Avalonia.Media.FontWeight.SemiBold
            && outlineHeadContainer?.Padding == new Thickness(12, 0, 12, 0)
            && outlineHeadContainer.Height == 36,
            "Structure panel titles the pane with the same 36px chrome row (search pill retired into the library panel)");
        // 原型 --fs-caption（density.css:2-4）：面板标题与文件侧搜索输入随界面密度走 11/12/12，不写死 12。
        var densityBefore = vm.Appearance.SelectedDensity;
        foreach (var density in new[] { "compact", "normal", "relaxed" })
        {
            vm.Appearance.SelectedDensity = density; Render();
            var caption = density switch { "compact" => 11d, "relaxed" => 13d, _ => 12d };
            Check((double)Application.Current!.FindResource("VexDensityFontSizeCaption")! == caption
                && filesHead.FontSize == caption
                && searchText.FontSize == caption,
                $"Panel title and the files search input follow the caption tier at {density}: {caption}");
        }
        vm.Appearance.SelectedDensity = densityBefore; Render();
        vm.Appearance.SelectedDensity = densityBefore; Render();
        navigation.SelectDocumentFileForContextMenu(navigation.DocumentFileNodes.First(node => node.IsFolder));
        Check(navigation.HasPathCommandTarget && !navigation.HasDocumentFileCommandTarget, "Folder context supports path actions without file mutation actions");
        var launch = ShellProcessLauncher.CreateStartInfo(Path.Combine(root, "a b.md"));
        Check(launch.ArgumentList[^1] == Path.Combine(root, "a b.md"), "New-window launch passes paths as a single argument");
        layout.IsOutlineVisible = true; Render();
        Check(layout.ShowOutlineSidebar && new ShellWindowLayoutViewModel(app.Resolve<IAppSettingsStore>(), app.Resolve<IShellStatusPublisher>()).IsOutlineVisible,
            "The outline sidebar is a single panel without tabs and its visibility persists");
        Render(); window.CaptureRenderedFrame()?.Save(Path.Combine(output, "desktop-outline.png"));
        filesView.DataContext = productionFiles;
    }
}
