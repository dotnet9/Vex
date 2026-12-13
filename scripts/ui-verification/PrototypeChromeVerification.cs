using Avalonia;
using Avalonia.LogicalTree;
using Avalonia.Controls;
using Avalonia.Controls.Primitives;
using Avalonia.Headless;
using Avalonia.Input;
using Avalonia.Media;
using Avalonia.Threading;
using Avalonia.VisualTree;
using Vex.Core.Messaging;
using Vex.Core.Models;
using Vex.Core.Services;
using Vex.Modules.Shell.ViewModels;
using Vex.Modules.Shell.Views;

internal static class PrototypeChromeVerification
{
    
    private static string FirstDifference(string before, string after)
    {
        var index = 0;
        while (index < before.Length && index < after.Length && before[index] == after[index]) index++;
        return index >= before.Length && index >= after.Length ? "equal"
            : $"{index} ({before[Math.Min(index, before.Length - 1)]}->{after[Math.Min(index, after.Length - 1)]})";
    }
    private static string Preview(string text) => "\"" + text.Replace("\n", "\\n").Replace("\r", "\\r")[..Math.Min(48, text.Length)] + "\"";
    public static void Run(VerificationVexApp app, MainWindow window, string output)
    {
        var vm = (MainWindowViewModel)window.DataContext!;
        var documentState = app.Resolve<IWorkspaceDocumentState>();
        void Render() { Dispatcher.UIThread.RunJobs(); window.UpdateLayout(); Dispatcher.UIThread.RunJobs(); }
        void Check(bool value, string message) { if (!value) throw new InvalidOperationException(message); Console.WriteLine("PASS " + message); }
        Check(!vm.Layout.IsOutlineVisible, "Auxiliary panel starts closed for a new workspace");
        app.Resolve<IWorkspaceDocumentState>().UpdateDocument("# 在文字之间，理清思路\n\n一篇文章，从一个想法开始。这里保留完整的原文。\n\n## 写作，让想法有迹可循\n\n先记下观察，再整理线索。\n\n> 好的工具，让注意力回到内容本身。\n\n| API | 说明 |\n| --- | --- |\n| Read | 读取文档 |", null);
        
        
        CodeWF.Toolkit.EventBus.EventBus.Default.Publish(new MarkdownTextChangedCommand(
            documentState.Markdown, 1, 1, documentState.Markdown.Count(c => c == '\n') + 1));
        Dispatcher.UIThread.RunJobs();
        var fileMenu = window.FindControl<ShellTitleMenuView>("TitleMenuView")!.FileMenuTarget;
        Check(!fileMenu.Items.OfType<MenuItem>().Any(m => m.Header?.ToString() == app.Resolve<IAppLocalizer>().Get(Vex.VexL.MenuProperties) || m.Header?.ToString() == app.Resolve<IAppLocalizer>().Get(Vex.VexL.WordCount)),
            "The retired properties action is absent from the file menu");
        Check(!app.Resolve<ShellKeyboardShortcutViewModel>().HandleKeyDown(Key.Enter, KeyModifiers.Alt),
            "Alt+Enter no longer opens a retired properties dialog");
        var original = vm.Markdown; var history = vm.Workbench.History.Capture();
        var layoutButton = window.Workspace.FindControl<Button>("EditorModeButton")!;
        var formats = window.Workspace.FindControl<ShellEditorOptionsView>("EditorOptions")!;
        foreach (var size in new[] { new Size(800,480), new Size(1024,768), new Size(1440,1000) })
        {
            window.Width = size.Width; window.Height = size.Height; Render();
            foreach (var layout in WorkbenchLayoutOption.All)
            {
                vm.Workbench.SelectLayout(layout.Id); Render();
                Check(vm.Workbench.LayoutName == layout.Name && vm.Markdown == original, "Current layout and document stay synchronized: " + size.Width + "/" + layout.Id);
            }
            vm.Workbench.SelectLayout("instant"); Render();
            
            
            vm.Layout.IsSidebarVisible = true; LayoutSettle.Run(); Render();
            var statusChrome = window.Workspace.FindControl<ShellDocumentToolsView>("DocumentTools")!;
            var statusRow = statusChrome.GetVisualDescendants().OfType<StackPanel>().First(b => b.Classes.Contains("document-tools"));
            var wordCount = statusChrome.FindControl<TextBlock>("DocumentWordCount")!;
            var tabRow = window.Workspace.FindControl<Border>("WorkspaceTabRow")!;
            var sourceSegment = window.Workspace.FindControl<ToggleButton>("SourceSegment")!;
            var readSegment = window.Workspace.FindControl<ToggleButton>("ReadSegment")!;
            var mapSegment = window.Workspace.FindControl<ToggleButton>("MapSegment")!;
            Check(window.FontFamily.FamilyNames.PrimaryFamilyName == "Microsoft YaHei UI"
                && sourceSegment.GetVisualDescendants().OfType<TextBlock>().Single().FontFamily.FamilyNames.PrimaryFamilyName == "Microsoft YaHei UI",
                "Window and tab text consume the actual Semi default font resource instead of the theme Inter fallback");
            var documentColumn = window.Workspace.FindControl<Grid>("DocumentColumn")!;
            var tabRowOrigin = tabRow.TranslatePoint(default, documentColumn)!.Value;
            Check(Math.Abs(tabRow.Bounds.Width - documentColumn.Bounds.Width) < 1 && Math.Abs(tabRowOrigin.X) < 1 && Math.Abs(tabRowOrigin.Y) < 1
                && tabRow.Bounds.Height == 36 && tabRow.BorderThickness == new Thickness(0, 0, 0, 1),
                $"View tabs ride a 36px chrome row that spans the document column at {size.Width}: tabrow={tabRow.Bounds} origin={tabRowOrigin} column={documentColumn.Bounds}");
            var statusBottom = statusChrome.TranslatePoint(new Point(0, statusChrome.Bounds.Height), window)!.Value.Y;
            var statusRight = statusChrome.TranslatePoint(new Point(statusChrome.Bounds.Width, 0), window)!.Value.X;
            Check(Math.Abs(window.ClientSize.Height - statusBottom - 8) <= 1
                && Math.Abs(window.ClientSize.Width - statusRight - 12) <= 1
                && statusChrome.Bounds.Width < documentColumn.Bounds.Width
                && wordCount.Bounds.Height == 20 && wordCount.Parent is Border { IsHitTestVisible: false },
                $"Document tools float 12px from the right and 8px from the bottom at {size.Width}: box={statusChrome.Bounds} bottom={statusBottom} right={statusRight}");
            
            
            Check(new[] { sourceSegment, readSegment, mapSegment }.All(t => Math.Abs(t.Bounds.Height - 35) < 1
                    && t.Padding == new Thickness(10, 0) && t.FontSize == 12 && t.Classes.Contains("tab-item")),
                $"View tabs are 35px with 10px side padding and 12px labels at {size.Width}: {string.Join(" ", new[] { sourceSegment, readSegment, mapSegment }.Select(t => $"{t.Name}={t.Bounds.Width:0.#}x{t.Bounds.Height:0.#}"))}");
            foreach (var tab in new[] { sourceSegment, readSegment, mapSegment })
            {
                var icon = tab.GetVisualDescendants().OfType<Avalonia.Controls.Shapes.Path>().Single();
                var frame = tab.GetVisualDescendants().OfType<Viewbox>().Single();
                Check(icon.Stretch == Stretch.None && icon.Bounds.Size == new Size(24, 24)
                    && frame.Bounds.Size == new Size(14, 14),
                    "View tab icon retains its SVG viewbox and 14px footprint: " + tab.Name);
            }
            Check(sourceSegment.IsChecked == true && !readSegment.IsChecked.GetValueOrDefault() && !mapSegment.IsChecked.GetValueOrDefault(),
                "Instant editing activates the shared edit tab");
            vm.Workbench.SelectLayout("source"); Render();
            sourceSegment.Command!.Execute(null); Render();
            var sourceUnderline = sourceSegment.GetVisualDescendants().OfType<Border>().First(b => b.Name == "Underline");
            Check(vm.Workbench.WorkspaceLayout == "source" && sourceSegment.IsChecked == true
                && readSegment.IsChecked != true && mapSegment.IsChecked != true
                && sourceUnderline.IsVisible && Math.Abs(sourceUnderline.Bounds.Height - 2) < 1,
                "Source tab selects the pure source view and wears the 2px underline");
            
            var underlineColor = (sourceUnderline.Background as SolidColorBrush)?.Color;
            var tabColor = (sourceSegment.Foreground as SolidColorBrush)?.Color;
            Color? Token(string key) => Application.Current!.TryGetResource(key, window.ActualThemeVariant, out var brush)
                ? (brush as ISolidColorBrush)?.Color : null;
            var tabFace = sourceSegment.GetVisualDescendants().OfType<Avalonia.Controls.Presenters.ContentPresenter>().Single(c => c.Name == "PART_ContentPresenter");
            Check(underlineColor == Token("VexAccentBrush") && tabColor == Token("VexValueBrush")
                && (tabFace.Background as ISolidColorBrush)?.Color == Token("VexAccentSoftBrush")
                && Math.Abs(sourceUnderline.Bounds.Bottom - sourceSegment.Bounds.Bottom) < 1
                && Math.Abs(sourceUnderline.Bounds.Left - sourceSegment.Bounds.Left - 8) < 1
                && Math.Abs(sourceSegment.Bounds.Right - sourceUnderline.Bounds.Right - 8) < 1,
                $"Selected tab uses a selected surface, normal ink and a 2px accent underline inset 8/8: underline={underlineColor} text={tabColor} box={sourceUnderline.Bounds}");
            mapSegment.Command!.Execute(null); Render();
            Check(vm.Workbench.WorkspaceLayout == "map" && mapSegment.IsChecked == true && !sourceSegment.IsChecked.GetValueOrDefault(), "Map tab selects the mind map view");
            readSegment.Command!.Execute(null); Render();
            Check(vm.Workbench.WorkspaceLayout == "read" && readSegment.IsChecked == true, "Read tab selects the reading view");
            vm.Workbench.SelectLayout("instant"); Render();
            var formatting = formats.FindControl<Ursa.Controls.ToolBar>("FormattingToolbar")!;
            var origin = formatting.TranslatePoint(default, formats);
            Check(origin is not null && origin.Value.X >= 0 && formatting.Bounds.Width <= formats.Bounds.Width,
                $"Formatting toolbar stays inside the document at {size.Width}: origin={origin?.ToString() ?? "null"} toolbar={formatting.Bounds} host={formats.Bounds}");
            if (size.Width == 1440)
            {
                
                
                var keys = formatting.GetLogicalChildren().OfType<Button>().Where(b => b.Classes.Contains("wb-format")).ToArray();
                var separators = formatting.GetLogicalChildren().OfType<Avalonia.Controls.Separator>().Concat(
                    formatting.GetLogicalChildren().OfType<Control>().Where(c => c.Classes.Contains("wb-formatbar-sep"))).ToList();
                var gaps = keys.Zip(keys.Skip(1), (left, right) =>
                    right.TranslatePoint(default, formatting)!.Value.X - left.TranslatePoint(default, formatting)!.Value.X).ToArray();
                
                Check(keys.Length == 22 && keys.All(key => key.Bounds.Size == new Size(28, 28))
                        && gaps.All(gap => Math.Abs(gap - 32) < .01 || Math.Abs(gap - 43) < .01 || Math.Abs(gap - 54) < .01 || Math.Abs(gap - 120) < .01),
                    "All twenty-two formatting keys keep the key grid (32 key / 43 sep / 54 combo+sep / 120 combo span): count=" + keys.Length
                    + " gaps=" + string.Join(",", gaps));
                Check(keys.SelectMany(key => key.GetVisualDescendants().OfType<TextBlock>())
                        .Where(text => text.Classes.Contains("span-glyph")).All(text => text.LineHeight == 13 && text.Bounds.Height >= 13),
                    "Inline-style glyphs use a full 13px line box instead of clipping to one pixel");
            }
            
            
            
            var rail = window.Workspace.Navigation.FindControl<Border>("NavRail")!;
            var railFiles = window.Workspace.Navigation.FindControl<ToggleButton>("RailFilesToggle")!;
            var railGit = window.Workspace.Navigation.FindControl<ToggleButton>("RailGitToggle")!;
            var railSettings = window.Workspace.Navigation.FindControl<Button>("RailSettingsButton")!;
            var titleSidebarToggle = window.FindControl<ToggleButton>("TitlebarSidebarToggle")!;
            var titleOutlineToggle = window.FindControl<ToggleButton>("TitlebarOutlineToggle")!;
            void CheckRail()
            {
                Check(rail.Bounds.Width == 56 && rail.IsVisible
                    && railFiles.Bounds.Size == new Size(44, 48) && railGit.Bounds.Size == new Size(44, 48)
                    && railFiles.IsChecked == !vm.IsGitMode && railGit.IsChecked == vm.IsGitMode
                    && railSettings.TranslatePoint(default, rail)!.Value.Y > railGit.TranslatePoint(default, rail)!.Value.Y
                    && titleSidebarToggle.IsVisible == !vm.IsGitMode && titleOutlineToggle.IsVisible == !vm.IsGitMode,
                    $"Nav rail is a 56px chrome column with files/git dual mode at {size.Width}: files={railFiles.IsChecked}/{!vm.IsGitMode} git={railGit.IsChecked}/{vm.IsGitMode}");
            }
            CheckRail();
            foreach (var entry in new Button[] { railFiles, railGit, railSettings })
            {
                var icon = entry.GetVisualDescendants().OfType<Avalonia.Controls.Shapes.Path>().Single();
                var frame = entry.GetVisualDescendants().OfType<Viewbox>().Single();
                Check(icon.Stretch == Stretch.None && icon.Bounds.Size == new Size(24, 24)
                    && frame.Bounds.Size == new Size(18, 18),
                    "Rail icon retains its SVG viewbox and 18px footprint: " + entry.Name);
            }
            
            foreach (var entry in new ToggleButton[] { titleSidebarToggle, titleOutlineToggle })
            {
                var icons = entry.GetVisualDescendants().OfType<Avalonia.Controls.Shapes.Path>().ToArray();
                
                
                Check(icons.Length == 2 && icons.All(icon => icon.Stretch == Stretch.None)
                    && icons.Any(icon => icon.Bounds.Size == new Size(16, 16))
                    && entry.GetVisualDescendants().OfType<Viewbox>().Where(f => f.IsVisible).All(frame => frame.Bounds.Size == new Size(16, 16)),
                    "Titlebar toggles carry collapse/expand icon pairs at 16px: " + entry.Name);
            }
            Check(Equals(railFiles.GetVisualDescendants().OfType<TextBlock>().Single().Foreground,
                    railFiles.GetVisualDescendants().OfType<Avalonia.Controls.Shapes.Path>().Single().Stroke),
                "Selected rail icon and label share the accent ink");
            Check(railSettings.Command is not null && railGit.Command is not null,
                "Rail settings and git entries route to commands");
            
            void Settle() { LayoutSettle.Run(); Render(); }
            vm.Layout.IsOutlineVisible = true; Settle();
            CheckRail();
            titleOutlineToggle.Command!.Execute(null); Settle();
            Check(!vm.Layout.IsOutlineVisible, "Titlebar outline toggle collapses the outline pane");
            CheckRail();
            titleOutlineToggle.Command!.Execute(null); Settle();
            Check(vm.Layout.IsOutlineVisible, "Titlebar outline toggle expands the outline pane again");
            CheckRail();
            var filesPane = window.GetVisualDescendants().OfType<ShellFilesView>().Single();
            var outlinePane = window.GetVisualDescendants().OfType<ShellOutlineView>().Single();
            var filesHead = filesPane.GetVisualDescendants().OfType<Border>().Single(b => b.Classes.Contains("panel-head"));
            var outlineHead = outlinePane.GetVisualDescendants().OfType<Border>().Single(b => b.Classes.Contains("panel-head"));
            Check(filesHead.Bounds.Height == 36 && outlineHead.Bounds.Height == 36
                && Math.Abs(filesHead.TranslatePoint(default, window)!.Value.Y - tabRow.TranslatePoint(default, window)!.Value.Y) < 1
                && Math.Abs(outlineHead.TranslatePoint(default, window)!.Value.Y - tabRow.TranslatePoint(default, window)!.Value.Y) < 1,
                "Sidebar headings follow the docked tab row");
            var outlineSurface = window.Workspace.FindControl<Border>("OutlineGuideTarget")!;
            var outlineOrigin = outlineSurface.TranslatePoint(default, window)!.Value;
            
            
            if (vm.Layout.IsOutlineAutoCollapsed)
            {
                Check(outlineOrigin.X >= 0 && outlineOrigin.X + outlineSurface.Bounds.Width <= window.ClientSize.Width
                    && outlineSurface.Bounds.Width == 0 && vm.Layout.OutlineColumnWidth.Value == 0,
                    "Narrow windows auto-collapse the outline column and keep it inside the window");
            }
            else
            {
                Check(outlineOrigin.X >= 0 && outlineOrigin.X + outlineSurface.Bounds.Width <= window.ClientSize.Width
                    && outlineSurface.Bounds.Width == vm.Layout.OutlineWidth
                    && vm.Layout.OutlineColumnWidth.Value == vm.Layout.OutlineWidth,
                    $"Outline remains inside the desktop window as a reserved layout column " +
                    $"(origin={outlineOrigin.X:0.0}, surfaceW={outlineSurface.Bounds.Width:0.0}, " +
                    $"clientW={window.ClientSize.Width}, outlineW={vm.Layout.OutlineWidth}, " +
                    $"columnW={vm.Layout.OutlineColumnWidth.Value:0.0}, animators={Vex.Core.Motion.WidthAnimator.RunningCount})");
            }
            
            
            {
                var pane = filesPane;
                var search = pane.GetVisualDescendants().OfType<Grid>().Single(g => g.Classes.Contains("search-shell"));
                Check(search.Bounds.Height == 28, "Sidebar searches are 28px inside the toolbar row");
                var searchIcon = pane.GetVisualDescendants().OfType<Viewbox>().Single(icon => icon.Name?.EndsWith("SearchIcon") == true);
                var close = pane.GetVisualDescendants().OfType<Button>().Single(button => button.Classes.Contains("panel-close"));
                var clear = pane.GetVisualDescendants().OfType<Button>().Single(button => button.Name?.StartsWith("Clear") == true);
                foreach (var (icon, expectedSize) in new[]
                {
                    (searchIcon, 13d),
                    ((Viewbox)close.Content!, 14d),
                    ((Viewbox)clear.Content!, 13d)
                })
                {
                    var canvas = (Canvas)icon.Child!;
                    var path = canvas.Children.OfType<global::Avalonia.Controls.Shapes.Path>().Single();
                    Check(icon.Bounds.Size == new Size(expectedSize, expectedSize)
                        && canvas.Width == 24 && canvas.Height == 24
                        && path.Width == 24 && path.Height == 24 && path.Stretch == Stretch.None
                        && path.StrokeThickness == 1.7,
                        "Sidebar icons preserve the prototype's 24px SVG coordinates: " + pane.GetType().Name + "/" + expectedSize);
                }
            }
            
            filesPane.FindControl<Button>("CloseFilesButton")!.RaiseEvent(new Avalonia.Interactivity.RoutedEventArgs(Button.ClickEvent)); Settle();
            Check(!vm.Layout.IsSidebarVisible && titleSidebarToggle.IsFocused, "Closing files restores focus to the titlebar toggle");
            titleSidebarToggle.Command!.Execute(null); Settle();
            Check(vm.Layout.ShowSidebar, "Titlebar toggle reopens the files sidebar");
            
            
            var outlineClose = outlinePane.FindControl<Button>("CloseOutlineButton")!;
            Check(outlineClose.Command is not null && outlineClose.Command.CanExecute(null),
                "Outline close button carries an executable toggle command");
            outlineClose.Command!.Execute(null); Settle();
            vm.Layout.IsOutlineVisible = false; Settle();
            window.CaptureRenderedFrame()?.Save(Path.Combine(output, "workspace-" + size.Width + ".png"));
            var tabsBeforeGallery = window.Workspace.FindControl<Border>("WorkspaceTabRow")!;
            var tabsOrigin = tabsBeforeGallery.TranslatePoint(default, window)!.Value;
            vm.Workbench.ShowLayouts = true; Render();
            var gallery = window.Workspace.FindControl<WorkspaceLayoutGallery>("LayoutGallery")!;
            Check(tabsBeforeGallery.TranslatePoint(default, window)!.Value == tabsOrigin
                && Math.Abs(gallery.TranslatePoint(default, window)!.Value.Y - (tabsOrigin.Y + 42)) < 1,
                "Layout gallery floats six pixels below the tabs without moving document chrome");
            var choices = gallery.GetVisualDescendants().OfType<Button>().Where(b => b.Tag is string id && WorkbenchLayoutOption.All.Any(o => o.Id == id)).ToArray();
            Check(choices.Length == 8 && gallery.Bounds.Height <= window.ClientSize.Height - 120, "All eight layouts fit the available panel at " + size.Width);
            choices[0].Focus(); window.KeyPress(Key.Right, RawInputModifiers.None, PhysicalKey.ArrowRight, null); Render();
            Check(vm.Workbench.WorkspaceLayout == "instant", "Browsing layouts does not apply a choice");
            window.KeyPress(Key.Escape, RawInputModifiers.None, PhysicalKey.Escape, null); Render();
            Check(!vm.Workbench.ShowLayouts && layoutButton.IsFocused, "Escape closes layout panel and returns focus");
        }
        
        
        window.Width = 1440; window.Height = 1000; Render();
        var filesView = window.GetVisualDescendants().OfType<ShellFilesView>().Single();
        var filesVm = (ShellFilesViewModel)filesView.DataContext!;
        var filterBox = filesView.FindControl<Border>("FileSearchBox")!;
        Console.WriteLine("DIAG filesView=" + filesView.Bounds.Size + " showSidebar=" + vm.Layout.ShowSidebar + " colW=" + vm.Layout.SidebarColumnWidth + " gitMode=" + vm.IsGitMode);
        var sortFolder = filesView.FindControl<Button>("SortFolderButton")!;
        var footer = sortFolder.GetVisualAncestors().OfType<Border>().First();
        var footerTools = footer.GetVisualDescendants().OfType<Control>()
            .Where(c => (c is Button || c is ToggleButton) && c.Classes.Contains("files-tool")).ToArray();
        var viewToggle = footerTools.OfType<ToggleButton>().Single();
        var moreButton = footerTools.First(c => c is not ToggleButton);
        var footerBottom = footer.TranslatePoint(new Point(0, footer.Bounds.Height), filesView)!.Value.Y;
        var folderRight = sortFolder.TranslatePoint(new Point(sortFolder.Bounds.Width, 0), footer)!.Value.X;
        var moreLeft = moreButton.TranslatePoint(default, footer)!.Value.X;
        var toggleRight = viewToggle.TranslatePoint(new Point(viewToggle.Bounds.Width, 0), footer)!.Value.X;
        Check(sortFolder.Classes.Contains("files-folder") && footerTools.Length == 2
            && footer.BorderThickness == new Thickness(0, 1, 0, 0) && Math.Abs(footer.Bounds.Height - 40) < 1
            && Math.Abs(footerBottom - filesView.Bounds.Height) < 1
            && sortFolder.Bounds.Width > 60 && Math.Abs(folderRight + 2 - moreLeft) < 1
            && Math.Abs(viewToggle.Bounds.Width - 26) < 1 && Math.Abs(viewToggle.Bounds.Height - 26) < 1
            && Math.Abs(toggleRight - (footer.Bounds.Width - 10)) < 1
            && viewToggle.IsChecked == filesVm.IsTreeView,
            $"Files footer flex-fills the folder button and right-aligns two 26px tools: footer={footer.Bounds.Size} folder={sortFolder.Bounds.Width:0.#} toggleRight={toggleRight:0.#} tree={filesVm.IsTreeView}");
        viewToggle.Command!.Execute(null); Render();
        Check(!filesVm.IsTreeView && viewToggle.IsChecked == false, "Footer toggle switches to the flat file list");
        viewToggle.Command!.Execute(null); Render();
        Check(filesVm.IsTreeView && viewToggle.IsChecked == true, "Footer toggle switches back to the tree");
        var fileTree = filesView.GetVisualDescendants().OfType<TreeView>().First();
        var filterBottom = filterBox.TranslatePoint(new Point(0, filterBox.Bounds.Height), filesView)!.Value.Y;
        Check(fileTree.TranslatePoint(default, filesView)!.Value.Y >= filterBottom - 1,
            "The list starts below the filter instead of above it");
        vm.FindBar.ShowFindPanel(); Render();
        var findStrip = window.GetVisualDescendants().OfType<ShellFindBarView>().Single().FindControl<Border>("FindStrip")!;
        var viewColumn = window.Workspace.FindControl<Grid>("DocumentColumn")!;
        var tabRowBand = window.Workspace.FindControl<Border>("WorkspaceTabRow")!;
        var stripOrigin = findStrip.TranslatePoint(default, viewColumn)!.Value;
        
        
        Check(findStrip.Classes.Contains("workspace-block") && findStrip.CornerRadius.TopLeft == 0
            && findStrip.BorderThickness == new Thickness(0, 0, 0, 1)
            && Math.Abs(findStrip.Bounds.Width - viewColumn.Bounds.Width) < 1
            && Math.Abs(stripOrigin.X) < 1 && Math.Abs(stripOrigin.Y) < 1,
            $"Find strip is the flush chrome band on top of the document column: origin={stripOrigin} size={findStrip.Bounds.Size} column={viewColumn.Bounds.Width:0.#} radius={findStrip.CornerRadius.TopLeft} border={findStrip.BorderThickness}");
        
        
        
        var findInputs = findStrip.GetVisualDescendants().OfType<TextBox>().Where(t => t.IsEffectivelyVisible).ToArray();
        var findShells = findStrip.GetVisualDescendants().OfType<Grid>().Where(g => g.Classes.Contains("search-shell") && g.IsEffectivelyVisible).ToArray();
        var findActions = findStrip.GetVisualDescendants().OfType<Button>().Where(b => b.Classes.Contains("find-action") && b.IsVisible).ToArray();
        var findToggles = findStrip.GetVisualDescendants().OfType<ToggleButton>().Where(t => t.Classes.Contains("opt-toggle") && t.IsVisible).ToArray();
        var findClose = findStrip.GetVisualDescendants().OfType<Button>().Single(b => b.Classes.Contains("find-close"));
        Check(Math.Abs(findStrip.Bounds.Height - 45) < 1 && findShells.Length == findInputs.Length && findInputs.Length > 0
            && findShells.All(s => Math.Abs(s.Bounds.Height - 29.6) < 1 && Math.Abs(s.Bounds.Width - 220) < 1.5)
            && findInputs.All(t => t.Bounds.Height >= 17.6 && t.Bounds.Height <= 20.6)
            && findActions.Length >= 2 && findActions.All(b => b.Bounds.Height == 28)
            && findToggles.Length == 3 && findToggles.All(t => t.Bounds.Height == 28 && t.Bounds.Width >= 30)
            && findClose.Bounds.Width == 30 && findClose.Bounds.Height == 30,
            $"Find strip keeps the prototype's 45px band: strip={findStrip.Bounds.Height:0.#}, shells={string.Join(",", findShells.Select(s => $"{s.Bounds.Width:0.#}x{s.Bounds.Height:0.#}"))}, inputs={string.Join(",", findInputs.Select(t => t.Bounds.Height.ToString("0.#")))}, actions={string.Join(",", findActions.Select(b => b.Bounds.Height.ToString("0.#")))}, close={findClose.Bounds.Size}");
        Check(Math.Abs(tabRowBand.TranslatePoint(default, viewColumn)!.Value.Y - (stripOrigin.Y + findStrip.Bounds.Height)) < 1,
            $"The tab row follows the find band with no gap: strip bottom={(stripOrigin.Y + findStrip.Bounds.Height):0.#}, row top={tabRowBand.TranslatePoint(default, viewColumn)!.Value.Y:0.#}");
        
        var stripText = findStrip.GetVisualDescendants().OfType<Control>().Where(c => c.IsVisible)
            .Select(c => (c as ContentControl)?.Content?.ToString() ?? (c as TextBlock)?.Text ?? string.Empty)
            .Where(text => text.Length > 0).ToArray();
        Check(!stripText.Any(text => text.Contains("Vex.VexL.", StringComparison.Ordinal)),
            "Every visible find-strip caption is localized: " + string.Join("/", stripText));
        
        var prevButton = findStrip.FindControl<Button>("FindPrevButton")!;
        var nextButton = findStrip.FindControl<Button>("FindNextButton")!;
        Check(prevButton.IsVisible && nextButton.IsVisible && prevButton.Bounds.Right <= nextButton.Bounds.Left
            && findActions.All(a => a.Bounds.Right <= findClose.Bounds.Right),
            $"Find strip keeps the prototype's order with three option toggles and the close button last: prev={prevButton.Bounds.X:0.#}, next={nextButton.Bounds.X:0.#}, toggles={findToggles.Length}");
        
        
        
        var wideSize = (window.Width, window.Height);
        window.Width = 800; window.Height = 480; Render();
        void CheckNarrowStripFits(string mode)
        {
            var right = findStrip.GetVisualDescendants().OfType<Control>()
                .Where(control => control.IsEffectivelyVisible && (control is Button || control is ToggleButton || control is TextBox))
                .Select(control => control.TranslatePoint(new Point(control.Bounds.Width, 0), findStrip)!.Value.X)
                .DefaultIfEmpty(0).Max();
            Check(right <= findStrip.Bounds.Width - 11 && Math.Abs(findStrip.Bounds.Height - 45) < 1,
                $"Find strip keeps every control inside the block at 800px ({mode}): right={right:0.#}, strip={findStrip.Bounds.Width:0.#}x{findStrip.Bounds.Height:0.#}");
        }
        CheckNarrowStripFits("find");
        vm.FindBar.ShowReplacePanel(); Render();
        CheckNarrowStripFits("replace");
        vm.FindBar.ShowFindPanel(); Render();
        window.Width = wideSize.Width; window.Height = wideSize.Height; Render();
        window.CaptureRenderedFrame()?.Save(Path.Combine(output, "find-strip.png"));
        vm.FindBar.CloseFindPanel(); Render();
        Check(Math.Abs(tabRowBand.TranslatePoint(default, viewColumn)!.Value.Y - stripOrigin.Y) < 1,
            "Closing the find bar returns the tab row to the column top");
        
        
        var historyBeforeFind = vm.Workbench.History.Capture();
        
        
        
        var contentBeforeFind = documentState.Markdown;
        EditorSearchCommand? sent = null;
        CodeWF.Toolkit.EventBus.EventBus.Default.Subscribe<EditorSearchCommand>(command => sent = command);
        vm.FindBar.ShowFindPanel(); Render();
        vm.FindBar.SearchText = "想法";
        Thread.Sleep(260); Render(); 
        var findInput = findStrip.GetVisualDescendants().OfType<TextBox>().First(t => t.Name == "FindTextBox");
        findInput.Focus();
        
        var findShell = findInput.GetVisualAncestors().OfType<Grid>().First(g => g.Classes.Contains("search-shell"));
        var findGlow = findShell.GetVisualDescendants().OfType<Border>().First(b => b.Classes.Contains("search-glow"));
        var findFrame = findShell.GetVisualDescendants().OfType<Border>().First(b => b.Classes.Contains("search-frame"));
        var glowDeadline = System.Diagnostics.Stopwatch.GetTimestamp() + System.Diagnostics.Stopwatch.Frequency / 2;
        while (findGlow.Opacity < 1 && System.Diagnostics.Stopwatch.GetTimestamp() < glowDeadline)
        {
            Thread.Sleep(8);
            Dispatcher.UIThread.RunJobs(); window.UpdateLayout();
            AvaloniaHeadlessPlatform.ForceRenderTimerTick();
            Dispatcher.UIThread.RunJobs();
        }
        Application.Current!.TryGetResource("VexAccentBrush", window.ActualThemeVariant, out var findAccentResource);
        Check(findGlow.Opacity == 1 && findInput.FontSize == 11 && findGlow.BorderThickness == new Thickness(3)
            && findFrame.BorderBrush is Avalonia.Media.ISolidColorBrush findFocusBorder
            && findFocusBorder.Color == ((Avalonia.Media.ISolidColorBrush)findAccentResource!).Color,
            "Find input shares the sidebar focus recipe: 11px text, accent border and a 3px glow ring");
        sent = null;
        window.KeyPress(Key.Enter, RawInputModifiers.None, PhysicalKey.Enter, null); Render();
        var firstMatch = vm.FindBar.CurrentMatch;
        Check(sent?.Action == EditorSearchAction.FindNext, "Enter publishes a forward find");
        window.KeyPress(Key.Enter, RawInputModifiers.None, PhysicalKey.Enter, null); Render();
        Check(sent?.Action == EditorSearchAction.FindNext && vm.FindBar.CurrentMatch != firstMatch,
            $"Two forward steps land on two different matches: {firstMatch} then {vm.FindBar.CurrentMatch}");
        sent = null;
        window.KeyPress(Key.Enter, RawInputModifiers.Shift, PhysicalKey.Enter, null); Render();
        Check(sent?.Action == EditorSearchAction.FindPrev, "Shift+Enter publishes a backward find");
        Check(vm.FindBar.CurrentMatch == firstMatch,
            $"Stepping back returns to the match the forward step left: expected {firstMatch}, got {vm.FindBar.CurrentMatch}");
        
        Check(findInput.IsFocused, "Enter keeps the caret in the find box instead of the editor");
        sent = null;
        var prevPoint = prevButton.TranslatePoint(new Point(prevButton.Bounds.Width / 2, prevButton.Bounds.Height / 2), window)!.Value;
        window.MouseDown(prevPoint, MouseButton.Left); window.MouseUp(prevPoint, MouseButton.Left); Render();
        Check(sent?.Action == EditorSearchAction.FindPrev && vm.FindBar.CurrentMatch != firstMatch,
            $"The previous-match button drives the same backward find: {vm.FindBar.CurrentMatch}");
        vm.FindBar.IsRegex = true; vm.FindBar.IsWholeWord = true; Render();
        Check(findToggles.Count(t => t.IsChecked == true) == 2, "The three option toggles bind both ways to the search flags");
        
        var historyAfterFind = vm.Workbench.History.Capture();
        Check(documentState.Markdown == contentBeforeFind
            && historyAfterFind.Undo.SequenceEqual(historyBeforeFind.Undo)
            && historyAfterFind.Current == historyBeforeFind.Current
            && historyAfterFind.Redo.SequenceEqual(historyBeforeFind.Redo),
            $"Stepping through matches leaves the document and undo history untouched: markdown {contentBeforeFind.Length}->{documentState.Markdown.Length} at {FirstDifference(contentBeforeFind, documentState.Markdown)} "
            + $"[{Preview(contentBeforeFind)} vs {Preview(documentState.Markdown)}], "
            + $"undo {historyBeforeFind.Undo.Length}->{historyAfterFind.Undo.Length}, redo {historyBeforeFind.Redo.Length}->{historyAfterFind.Redo.Length}, "
            + $"current {historyBeforeFind.Current.Length}->{historyAfterFind.Current.Length}");
        vm.FindBar.IsRegex = false; vm.FindBar.IsWholeWord = false; vm.FindBar.SearchText = string.Empty;
        vm.FindBar.CloseFindPanel(); Render();
        
        var pins = vm.Workbench.Preferences;
        var editorOptions = window.Workspace.FindControl<ShellEditorOptionsView>("EditorOptions")!;
        var editOptionsBorder = editorOptions.GetVisualDescendants().OfType<Border>().First(b => b.Classes.Contains("edit-options"));
        Check(editOptionsBorder.Classes.Contains("pinned") && Grid.GetRow(editorOptions) == 0
            && editorOptions.GetVisualAncestors().OfType<Border>().Any(b => b.Classes.Contains("workspace-block")),
            "Pinned editor toolbar docks as the editing block's own first row");
        pins.PinEditorToolbar = false; Render();
        Check(!editOptionsBorder.Classes.Contains("pinned") && Grid.GetRow(editorOptions) == 1,
            "Unpinned editor toolbar floats over the content without taking a row");
        pins.PinEditorToolbar = true; Render();
        vm.Workbench.SelectLayout("source-render"); Render();
        var readingHeader = window.WorkspaceViews.ReadingHeader;
        var pinToggle = window.WorkspaceViews.ReadingPin!;
        var mapBar = window.Workspace.FindControl<Vex.Modules.Workspace.Views.MarkdownMindMapHost>("MindMapGuideTarget")!.FindControl<Border>("MapEditingToolbar")!;
        Check(pinToggle.IsChecked == true && pinToggle.GetVisualDescendants().OfType<Viewbox>().First(v => v.Classes.Contains("pin-on")).IsVisible,
            "Pin button shows the pinned icon by default");
        pins.PinReadingToolbar = false; pins.PinMapToolbar = false; Render();
        Check(Grid.GetRow(readingHeader) == 1 && readingHeader.Classes.Contains("floating"), "Unpinned reading header floats above content");
        Check(Grid.GetRow(mapBar) == 1 && mapBar.Classes.Contains("floating"), "Unpinned map toolbar floats above content");
        Check(pinToggle.GetVisualDescendants().OfType<Viewbox>().First(v => v.Classes.Contains("pin-off")).IsVisible,
            "Unpinned pin button swaps to the tilted icon");
        Check(app.Resolve<IAppSettingsStore>().Current.PinReadingToolbar == false && app.Resolve<IAppSettingsStore>().Current.PinMapToolbar == false,
            "Pin states persist to settings");
        pins.PinReadingToolbar = true; pins.PinMapToolbar = true; Render();
        Check(Grid.GetRow(readingHeader) == 0 && !readingHeader.Classes.Contains("floating") && Grid.GetRow(mapBar) == 0 && !mapBar.Classes.Contains("floating"),
            "Re-pinning docks both toolbars back into the layout");
        
        vm.Workbench.StartPresentation(); Render();
        var deckDock = window.PresentationControls.FindControl<Vex.Controls.VexZoomDock>("PresentationDeckDock")!;
        Check(Math.Abs(deckDock.Minimum - 1) < .001 && Math.Abs(deckDock.Maximum - 2.5) < .001 && Math.Abs(deckDock.Step - .1) < .001,
            "Deck dock keeps the reading range 1.0 to 2.5 in tenth steps");
        var initialZoom = vm.Workbench.PresentationZoom;
        var initialPage = vm.Workbench.PresentationIndex;
        var zoomSlider = deckDock.GetVisualDescendants().OfType<Slider>().Single();
        var zoomThumb = zoomSlider.GetVisualDescendants().OfType<Thumb>().Single();
        Check(zoomThumb.Bounds.Size == new Size(15, 15) && zoomThumb.BorderThickness == default
            && zoomThumb.Background == zoomSlider.Foreground,
            "Zoom dock uses the prototype solid 15px thumb through the standard Slider template");
        zoomSlider.Focus(); window.KeyPress(Key.Right, RawInputModifiers.None, PhysicalKey.ArrowRight, null); Render();
        window.KeyRelease(Key.Right, RawInputModifiers.None, PhysicalKey.ArrowRight, null);
        Check(Math.Abs(vm.Workbench.PresentationZoom - initialZoom - .1) < .001
            && vm.Workbench.PresentationIndex == initialPage,
            "The zoom slider retains its keyboard step and binding without turning the presentation page");
        deckDock.Value = 2.5; Render();
        Check(Math.Abs(vm.Workbench.PresentationZoom - 2.5) < 0.001 && vm.Workbench.PresentationZoomText == "250%", "Deck dock raises presentation zoom to 250 percent");
        deckDock.Value = 1; Render();
        var deckReset = deckDock.GetVisualDescendants().OfType<Button>().First(b => b.Name == "PART_Reset");
        var deckResetPoint = deckReset.TranslatePoint(new Point(deckReset.Bounds.Width / 2, deckReset.Bounds.Height / 2), window)!.Value;
        window.MouseDown(deckResetPoint, MouseButton.Left); window.MouseUp(deckResetPoint, MouseButton.Left); Render();
        Check(vm.Workbench.PresentationZoom == initialZoom, "Deck dock reset returns to the presentation's initial zoom");
        deckDock.Value = 1; deckReset.Focus();
        window.KeyPress(Key.Space, RawInputModifiers.None, PhysicalKey.Space, null);
        window.KeyRelease(Key.Space, RawInputModifiers.None, PhysicalKey.Space, null); Render();
        Check(vm.Workbench.PresentationZoom == initialZoom && vm.Workbench.PresentationIndex == initialPage,
            "Space activates the focused zoom reset button without turning the page");
        vm.Workbench.ShowPresentationMap(); Render();
        Check(Math.Abs(deckDock.Minimum - .15) < .001 && Math.Abs(deckDock.Maximum - 3) < .001 && Math.Abs(deckDock.Step - .05) < .001,
            "Deck dock swaps to the map range 0.15 to 3 in twentieth steps");
        deckDock.Value = 1; zoomSlider.Focus();
        window.KeyPress(Key.Right, RawInputModifiers.None, PhysicalKey.ArrowRight, null);
        window.KeyRelease(Key.Right, RawInputModifiers.None, PhysicalKey.ArrowRight, null); Render();
        Check(Math.Abs(deckDock.Value - 1.05) < .001,
            "Map zoom uses its own five-percent keyboard step");
        window.KeyPress(Key.Escape, RawInputModifiers.None, PhysicalKey.Escape, null);
        window.KeyRelease(Key.Escape, RawInputModifiers.None, PhysicalKey.Escape, null); Render();
        Check(!vm.Workbench.IsPresenting, "Escape still exits presentation while the slider has focus");
        Check(app.Resolve<IAppSettingsStore>().Current.PresentationScale == initialZoom, "Presentation zoom persists the restored initial scale");
        vm.Workbench.SelectLayout("instant"); Render();
        
        var customKey = vm.Appearance.RegisterCustomPalette("", "陶土暖纸", "验证用配色",
            "#FFFFFF", "#F5F1EA", "#26201A", "#B4642D", "#12100E", "#1C1917", "#E8E1D8", "#D8973C");
        Check(customKey.StartsWith("user:") && vm.Appearance.PaletteOptions.Count == 10 && vm.Appearance.SelectedPalette!.Key == customKey,
            "Custom palette registers, joins the catalog and becomes selected");
        Check((app.Resolve<IAppSettingsStore>().Current.CustomPalettes ?? "").Contains(customKey), "Custom palette persists to settings");
        Check(vm.Appearance.RemoveCustomPalette(customKey) && vm.Appearance.PaletteOptions.Count == 9 && vm.Appearance.SelectedPalette!.Key == "indigo",
            "Removing the custom palette falls back to the default palette");
        
        var mapHost = window.Workspace.FindControl<Vex.Modules.Workspace.Views.MarkdownMindMapHost>("MindMapGuideTarget")!;
        var map = mapHost.FindControl<CodeWF.Avalonia.MindView.Controls.MarkdownMindMapView>("Map")!;
        vm.Workbench.SelectLayout("map"); Render();
        var beforeCount = map.RealizedNodeCount;
        foreach (var layout in ShellWorkbenchViewModel.MindMapLayoutKeys)
        {
            vm.Workbench.MindMapLayout = layout; Render();
            var bounds = map.RealizedNodeCount;
            Check(bounds >= beforeCount - 1, "Layout switch keeps nodes realized: " + layout);
        }
        Check(vm.Workbench.MindMapLayout == "fishbone", "Last layout stays selected");
        foreach (var style in ShellWorkbenchViewModel.MindMapStyleKeys)
        {
            vm.Workbench.MindMapStyle = style; Render();
        }
        Check(app.Resolve<IAppSettingsStore>().Current.MindMapLayout == "fishbone" && app.Resolve<IAppSettingsStore>().Current.MindMapStyle == "mono",
            "Map layout and style persist to settings");
        vm.Workbench.MindMapLayout = "right"; vm.Workbench.MindMapStyle = "quiet"; Render();
        
        vm.Workbench.SelectLayout("read"); Render();
        var preview = window.Workspace.FindControl<Vex.Modules.Workspace.Views.MarkdownPreviewView>("PreviewGuideTarget")!;
        var previewScroll = preview.GetVisualDescendants().OfType<ScrollViewer>().FirstOrDefault();
        if (previewScroll is not null) { previewScroll.Offset = new Vector(0, previewScroll.Extent.Height); Render(); previewScroll.Offset = new Vector(0, previewScroll.Extent.Height); Render(); }
        var tableContainer = window.GetVisualDescendants().OfType<Border>().FirstOrDefault(b => b.Classes.Contains("MdTableContainer"));
        Check(tableContainer is not null, "Reading view renders table containers");
        var tableBlock = tableContainer!.GetVisualAncestors().OfType<CodeWF.Avalonia.Markdown.Controls.MarkdownTableBlock>().FirstOrDefault();
        Check(tableBlock is not null, "Table toolbar and content share one registered document block");
        var extracted = tableBlock!.Data.Rows;
        Check(extracted.Count >= 2 && extracted[0][0] == "API", "Table tools receive structured model cells");
        Check(Vex.Modules.Workspace.Views.TableTools.ToMarkdown(extracted).StartsWith("| API | 说明 |"), "Table tools rebuild markdown");
        Check(Vex.Modules.Workspace.Views.TableTools.ToCsv(extracted).Contains("Read,读取文档"), "Table tools build csv");
        previewScroll!.Offset = default; Render();
        
        var surface = window.Workspace.FindControl<Grid>("ViewSurface")!;
        var columnSplit = surface.GetVisualChildren().OfType<GridSplitter>().Single(split => split.ResizeDirection == GridResizeDirection.Columns);
        var rowSplit = surface.GetVisualChildren().OfType<GridSplitter>().Single(split => split.ResizeDirection == GridResizeDirection.Rows);
        Check(Avalonia.Automation.AutomationProperties.GetName(columnSplit) == "调整左右视图宽度"
            && Avalonia.Automation.AutomationProperties.GetName(rowSplit) == "调整上下视图高度",
            "View split handles carry the prototype resize labels");
        Border Block(string pane) => window.Workspace.FindControl<Control>(pane)!
            .GetVisualAncestors().OfType<Border>().First(block => block.Classes.Contains("workspace-block"));
        vm.Workbench.SelectLayout("source-render"); Render();
        Check(!surface.UseLayoutRounding && surface.ColumnDefinitions[1].ActualWidth == 0
            && Math.Abs(surface.ColumnDefinitions[0].ActualWidth - surface.Bounds.Width * vm.Layout.SplitRatio("source-render:h")) < .01
            && columnSplit.Bounds.Width >= 6, 
            $"Split panes retain fractional widths without a visible gap and keep a full resize hit area " +
            $"(surfaceW={surface.Bounds.Width:0.0}, col0={surface.ColumnDefinitions[0].ActualWidth:0.0}, " +
            $"expected0={surface.Bounds.Width * vm.Layout.SplitRatio("source-render:h"):0.0}, " +
            $"splitW={columnSplit.Bounds.Width:0.0}, autoCollapse={vm.Layout.IsOutlineAutoCollapsed})");
        columnSplit.Focus();
        window.KeyPress(Key.Right, RawInputModifiers.None, PhysicalKey.ArrowRight, null); Render();
        Check(Math.Abs(vm.Layout.SplitRatio("source-render:h") - .55) < .001, "Right arrow widens the left view by one 5% step");
        window.KeyPress(Key.Home, RawInputModifiers.None, PhysicalKey.Home, null); Render();
        window.KeyPress(Key.End, RawInputModifiers.None, PhysicalKey.End, null); Render();
        Check(Math.Abs(vm.Layout.SplitRatio("source-render:h") - ShellWindowLayoutViewModel.SplitRatioMax) < .001, "End clamps the split at the 80% ceiling");
        var keyboardSplit = Block("EditorGuideTarget").Bounds.Width
            / (Block("EditorGuideTarget").Bounds.Width + Block("PreviewGuideTarget").Bounds.Width);
        Check(Math.Abs(keyboardSplit - .8) < .02, $"Keyboard resize reaches the block geometry: ratio={keyboardSplit:0.###}");
        Check((app.Resolve<IAppSettingsStore>().Current.ViewSplitRatios ?? "").Contains("source-render:h=0.8"),
            "Keyboard resize persists the ratio per layout preset");
        var splitSettings = (MemorySettings)app.Resolve<IAppSettingsStore>();
        var splitWrites = splitSettings.UpdateCount;
        var handlePoint = columnSplit.TranslatePoint(new Point(columnSplit.Bounds.Width / 2, columnSplit.Bounds.Height / 2), window)!.Value;
        var dropPoint = surface.TranslatePoint(new Point(surface.Bounds.Width * .35, surface.Bounds.Height / 2), window)!.Value;
        window.MouseDown(handlePoint, MouseButton.Left);
        for (var step = 1; step <= 5; step++)
        {
            window.MouseMove(handlePoint + (dropPoint - handlePoint) * step / 5, RawInputModifiers.LeftMouseButton); Render();
        }
        Check(splitSettings.UpdateCount == splitWrites, "Dragging the view split writes no settings while the pointer moves");
        window.MouseUp(dropPoint, MouseButton.Left); Render();
        Check(Math.Abs(vm.Layout.SplitRatio("source-render:h") - .35) < .03
            && splitSettings.UpdateCount == splitWrites + 1,
            $"Dropping the handle persists one final ratio: {vm.Layout.SplitRatio("source-render:h"):0.###}");
        var dragSplit = Block("EditorGuideTarget").Bounds.Width
            / (Block("EditorGuideTarget").Bounds.Width + Block("PreviewGuideTarget").Bounds.Width);
        Check(Math.Abs(dragSplit - vm.Layout.SplitRatio("source-render:h")) < .02,
            $"Block widths follow the dragged ratio: blocks={dragSplit:0.###} stored={vm.Layout.SplitRatio("source-render:h"):0.###}");
        vm.Workbench.SelectLayout("read"); Render();
        vm.Workbench.SelectLayout("source-render"); Render();
        Check(Math.Abs(vm.Layout.SplitRatio("source-render:h") - .35) < .03
            && Math.Abs(Block("EditorGuideTarget").Bounds.Width / (Block("EditorGuideTarget").Bounds.Width + Block("PreviewGuideTarget").Bounds.Width) - .35) < .03,
            "Leaving and returning to the preset restores its own split ratio");
        vm.Workbench.SelectLayout("three"); Render();
        Check(rowSplit.IsVisible && columnSplit.IsVisible, "Three-pane layout shows both split handles");
        rowSplit.Focus();
        window.KeyPress(Key.Down, RawInputModifiers.None, PhysicalKey.ArrowDown, null); Render();
        var mapBlock = Block("MindMapGuideTarget").Bounds.Height;
        var topBlock = Block("EditorGuideTarget").Bounds.Height;
        Check(Math.Abs(vm.Layout.SplitRatio("three:v") - .55) < .001 && Math.Abs(topBlock / (topBlock + mapBlock) - .55) < .02
            && Math.Abs(vm.Layout.SplitRatio("source-render:h") - .35) < .03,
            $"Vertical split is a separate ratio from the horizontal one: v={vm.Layout.SplitRatio("three:v")} h={vm.Layout.SplitRatio("source-render:h")} blocks={topBlock:0}x{mapBlock:0}");
        vm.Workbench.SelectLayout("instant"); Render();
        Check(!columnSplit.IsVisible && !rowSplit.IsVisible, "A single view hides both split handles");
        
        var typeKey = vm.Appearance.RegisterCustomTypography("", "暖纸手记", "#B4642D", "#D8973C", "#8A5A2B", "#C89A6B", "serif", 2.1, "tint");
        Check(typeKey.StartsWith("user:") && vm.Appearance.TypographyOptions.Count == 14, "Custom typography joins the catalog");
        vm.Appearance.SelectedTypography = vm.Appearance.TypographyOptions.First(option => option.Key == typeKey); Render();
        Check((app.Resolve<IAppSettingsStore>().Current.CustomTypographies ?? "").Contains(typeKey), "Custom typography persists to settings");
        
        var customType = CodeWF.Avalonia.Markdown.Themes.ArticleTypographyResolver.Find(typeKey)!;
        Check(vm.Appearance.HeadingDecoration(typeKey) == "tint"
                && customType.Headings[1].Tint > 0 && customType.Headings[1].Radius == 4 && customType.Headings[1].Border == "0,0,0,0",
            $"H2 decoration reaches the heading style and reads back as the tier name: tint={customType.Headings[1].Tint}, radius={customType.Headings[1].Radius}");
        Check((app.Resolve<IAppSettingsStore>().Current.CustomTypographies ?? "").Contains("|tint"), "H2 decoration tier is persisted with the record");
        var typedAgain = vm.Appearance.RegisterCustomTypography(typeKey, "暖纸手记", "#B4642D", "#D8973C", "#8A5A2B", "#C89A6B", "sans", 1.9, "underline");
        Check(typedAgain == typeKey && vm.Appearance.TypographyOptions.Count == 14
                && CodeWF.Avalonia.Markdown.Themes.ArticleTypographyResolver.Find(typeKey)!.Headings[1].Border == "0,0,0,2",
            "Re-registering the same key edits that typography instead of adding a second one");
        Check(vm.Appearance.RemoveCustomTypography(typeKey) && vm.Appearance.TypographyOptions.Count == 13 && vm.Appearance.SelectedTypography!.Key == "Simple",
            "Removing the custom typography falls back to Simple");
        
        var htmlMarkdown = Vex.Modules.Workspace.Services.MarkdownImportService.ConvertHtml("<h1>导入标题</h1><p>导入段落文本</p>");
        Check(htmlMarkdown.Contains("# 导入标题") && htmlMarkdown.Contains("导入段落文本"), "HTML import converts headings and paragraphs");
        var docxBuffer = new MemoryStream();
        using (var zip = new System.IO.Compression.ZipArchive(docxBuffer, System.IO.Compression.ZipArchiveMode.Create, true))
        using (var entry = zip.CreateEntry("word/document.xml").Open())
        {
            var xml = "<?xml version=\"1.0\"?><w:document xmlns:w=\"http://schemas.openxmlformats.org/wordprocessingml/2006/main\">"
                + "<w:p><w:pPr><w:pStyle w:val=\"Heading1\"/></w:pPr><w:r><w:t>导入标题</w:t></w:r></w:p>"
                + "<w:p><w:r><w:t>正文段落</w:t></w:r></w:p></w:document>";
            var bytes = System.Text.Encoding.UTF8.GetBytes(xml);
            entry.Write(bytes, 0, bytes.Length);
        }
        var docxMarkdown = Vex.Modules.Workspace.Services.MarkdownImportService.ConvertDocx(docxBuffer.ToArray());
        Check(docxMarkdown.Contains("# 导入标题") && docxMarkdown.Contains("正文段落"), "Word import reads headings and text");
        foreach (var culture in vm.Appearance.LanguageOptions)
        {
            vm.Appearance.SelectedLanguage = culture; Render();
            foreach (var entry in window.Workspace.Navigation.GetVisualDescendants().OfType<Button>()
                .Where(button => button.Classes.Contains("rail-item")))
            {
                var label = entry.GetVisualDescendants().OfType<TextBlock>().Single();
                var origin = label.TranslatePoint(default, entry)!.Value;
                var natural = new TextBlock { Text = label.Text, FontFamily = label.FontFamily,
                    FontSize = label.FontSize, FontWeight = label.FontWeight };
                natural.Measure(Size.Infinity);
                Check(label.TextLayout.Height <= label.Bounds.Height + .5
                    && natural.DesiredSize.Height <= label.Bounds.Height + .5
                    && label.TextLayout.WidthIncludingTrailingWhitespace <= label.Bounds.Width + .5
                    && origin.Y >= 0 && origin.Y + label.Bounds.Height <= entry.Bounds.Height + .5,
                    $"Navigation label has a complete line box: {culture.CultureName}/{label.Text}, font={label.FontSize}, bounds={label.Bounds.Size}, natural={natural.DesiredSize}, origin={origin}, entry={entry.Bounds.Size}");
            }
            foreach (var name in new[] { "FileMenuItem", "ViewMenuItem", "HelpMenuItem" })
            {
                var item = window.FindControl<ShellTitleMenuView>("TitleMenuView")!.FindControl<MenuItem>(name)!;
                item.IsSubMenuOpen = true; Render();
                var popup = item.GetVisualDescendants().OfType<Popup>().FirstOrDefault();
                
                
                Check(popup?.Child is { Bounds.Width: > 100 and < 500 }, "Title menu popup has content-driven width: " + culture.CultureName + "/" + name + " got=" + (popup?.Child as Control)?.Bounds);
                item.IsSubMenuOpen = false; Render();
            }
        }
        Check(vm.Markdown == original && vm.Workbench.History.Capture().Undo.SequenceEqual(history.Undo), "Layout and language changes preserve text and undo history");
        
        
        var previewViewModel = (Vex.Modules.Workspace.ViewModels.MarkdownPreviewViewModel)preview.DataContext!;
        int RenderedBlocks(string className) => preview.GetVisualDescendants().OfType<Border>().Count(b => b.Classes.Contains(className));
        vm.Workbench.SelectLayout("instant"); Render();
        Check(previewViewModel.Markdown == documentState.Markdown && RenderedBlocks("MdTableContainer") == 1,
            "Reading pane keeps the full document while hidden in the instant view");
        vm.Workbench.StartPresentation(); Render();
        Check(previewViewModel.Markdown.Length < documentState.Markdown.Length && vm.Workbench.IsPresenting,
            "Presentation swaps the pane to a single section");
        vm.Workbench.NextPresentation(); Render();
        vm.Workbench.StopPresentation(); Render();
        Check(!vm.Workbench.IsPresenting && !vm.Workbench.IsPreviewVisible, "Exiting the presentation hides the section pane again");
        Check(previewViewModel.Markdown == documentState.Markdown,
            "Exiting the presentation restores the whole document even while the pane stays hidden");
        vm.Workbench.SelectLayout("read"); Render();
        Check(RenderedBlocks("MdTableContainer") == 1 && RenderedBlocks("MdHeadingBorder") >= 2,
            "Reading view after the presentation renders the tail blocks, not the last section");
        NarrowWindowThreeViewCollapse(app, window, vm, Render, Check);
    }

        private static void NarrowWindowThreeViewCollapse(VerificationVexApp app, MainWindow window, MainWindowViewModel vm,
        Action Render, Action<bool, string> Check)
    {
        var localizer = app.Resolve<Vex.Core.Services.IAppLocalizer>();
        var settings = app.Resolve<Vex.Core.Services.IAppSettingsStore>();
        var toastText = localizer.Get(Vex.VexL.ToastFileNavCollapsed);
        var sidebarBefore = vm.Layout.IsSidebarVisible;
        var sizeBefore = (window.Width, window.Height);
        var persistedBefore = settings.Current.IsSidebarVisible;

        vm.Layout.IsSidebarVisible = true; Render();
        window.Width = 1200; window.Height = 800; Render();
        vm.Workbench.SelectLayout("three"); Render(); LayoutSettle.Run(); Render();
        var toastHost = window.GetVisualDescendants().OfType<ContentControl>()
            .FirstOrDefault(c => (c.Content as string)?.Contains(toastText) == true
                || c.GetVisualDescendants().OfType<TextBlock>().Any(t => t.Text?.Contains(toastText) == true));
        Check(!vm.Layout.IsSidebarVisible, "Entering the three-view layout below 1250px collapses the file navigation (prototype workspace.js)");
        Check(toastHost is not null, "The collapse tells the user how to get the navigation back");
        
        app.Resolve<Vex.Modules.Shell.Services.IShellToastPublisher>().Publish(toastText);
        Render();
        Avalonia.Headless.AvaloniaHeadlessPlatform.ForceRenderTimerTick();
        Dispatcher.UIThread.RunJobs();
        window.UpdateLayout();
        var toastCard = window.GetVisualDescendants().OfType<Ursa.Controls.ToastCard>().LastOrDefault();
        if (toastCard is null) throw new InvalidOperationException("The published toast did not materialize as a visible card.");
        Check(true, "The published toast materializes as a visible card");
        var itemsPanel = toastCard.GetVisualAncestors().OfType<Avalonia.Controls.ReversibleStackPanel>().FirstOrDefault();
        var toastHostControl = toastCard.GetVisualAncestors().OfType<Ursa.Controls.WindowToastManager>().FirstOrDefault();
        if (toastHostControl is null || itemsPanel is null)
            throw new InvalidOperationException("The toast is not hosted by the window's own toast layer.");
        Check(true, "The toast is hosted by the window's own toast layer");
        var panelOrigin = itemsPanel.TranslatePoint(default, window) ?? default;
        var panelGapBelow = window.Bounds.Height - (panelOrigin.Y + itemsPanel.Bounds.Height);
        var panelGapRight = window.Bounds.Width - (panelOrigin.X + itemsPanel.Bounds.Width);
        Check(itemsPanel.Bounds.Height > 0,
            "The toast band keeps its own row height inside the layer (headless never lays out the card body itself)");
        Check(panelGapBelow >= 58 && panelGapBelow <= 70,
            "The toast sits above the status bar and the floating dock (prototype .proto-toast-wrap: bottom 64px)");
        Check(Math.Abs(panelOrigin.X - panelGapRight) <= 2 && panelOrigin.X >= 15
              && toastCard.Bounds.Width <= window.Bounds.Width - 32 + 1,
            "The toast column is centred and keeps the prototype's 16px side insets (.proto-toast-wrap: max-width calc(100% - 32px))");
        Check(itemsPanel.Orientation == Avalonia.Layout.Orientation.Vertical && itemsPanel.Spacing == 8,
            "Toasts stack top-down with the prototype's 8px gap (.proto-toast-wrap: flex column, gap 8px)");
        var textHosts = toastCard.GetSelfAndVisualDescendants().OfType<TextBlock>()
            .Where(t => t.Text?.Contains(toastText) == true).ToList();
        Check(textHosts.Count > 0 && textHosts.All(t => t.TextWrapping == Avalonia.Media.TextWrapping.Wrap
                                                   && t.TextAlignment == Avalonia.Media.TextAlignment.Center),
            "A long toast wraps onto more lines and stays centred (prototype .proto-toast: white-space normal, text-align center)");
        Check(settings.Current.IsSidebarVisible == true,
            "The automatic collapse is a layout concession, not a preference: the saved sidebar choice stays untouched");
        window.Width = 1440; Render();
        
        vm.Layout.IsSidebarVisible = true; LayoutSettle.Run(); Render();
        vm.Workbench.SelectLayout("instant"); vm.Workbench.SelectLayout("three"); Render();
        Check(vm.Layout.IsSidebarVisible, "A window wide enough for the three views keeps the file navigation open");
        window.Width = 1200; Render();
        vm.Workbench.SelectLayout("instant"); vm.Workbench.SelectLayout("source"); Render();
        Check(vm.Layout.IsSidebarVisible, "Layouts other than the three-view one never collapse the navigation on a narrow window");

        vm.Layout.IsSidebarVisible = sidebarBefore;
        settings.Update(s => s with { IsSidebarVisible = persistedBefore });
        (window.Width, window.Height) = sizeBefore; Render();
    }
}
