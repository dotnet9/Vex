using Avalonia;
using Avalonia.Controls;
using Avalonia.Controls.Primitives;
using Avalonia.Headless;
using Avalonia.Input;
using Avalonia.Threading;
using Avalonia.VisualTree;
using CodeWF.Avalonia.Markdown.Controls;
using Vex.Modules.Shell.ViewModels;
using Vex.Modules.Shell.Views;
using Vex.Modules.Workspace.ViewModels;

internal static class ReadingPointerVerification
{
    public static void Run(MainWindow window, string output, bool menus = true)
    {
        var vm = (MainWindowViewModel)window.DataContext!;
        window.Width = 1280; window.Height = 820;
        vm.Workbench.SelectLayout("read");
        const string diagramMarkdown = "# Pointer verification\n\nVex - 写下想法，看见脉络。\n\n```mermaid\nflowchart LR\n A[Start] --> B[End]\n```\n\nAfter diagram.\n";
        vm.Markdown = diagramMarkdown;
        var viewer = window.Workspace.FindControl<Control>("PreviewGuideTarget")!
            .FindControl<MarkdownViewer>("PreviewMarkdownViewer")!;
        void Render() { Dispatcher.UIThread.RunJobs(); window.UpdateLayout(); AvaloniaHeadlessPlatform.ForceRenderTimerTick(); Dispatcher.UIThread.RunJobs(); }
        void Check([System.Diagnostics.CodeAnalysis.DoesNotReturnIf(false)] bool value, string message)
        {
            if (!value) throw new InvalidOperationException(message);
            Console.WriteLine("PASS " + message);
        }
        Render();

        // 阅读视口交互优先于已排队的编辑器光标跟随：长文档中先排入一个指向文首的
        // 跟随请求，再在当前可见段落点击/拖选；请求不得在指针手势之后把阅读页拉走。
        var longReadingDocument = string.Join("\n\n", Enumerable.Range(1, 90)
            .Select(index => $"第 {index} 段阅读内容，用于验证点击与文本选择不会触发程序化滚动。"));
        var previewView = window.Workspace.FindControl<Vex.Modules.Workspace.Views.MarkdownPreviewView>("PreviewGuideTarget")!;
        var previewVm = (MarkdownPreviewViewModel)previewView.DataContext!;
        var readingScroll = viewer.GetVisualAncestors().OfType<ScrollViewer>().First();
        vm.Markdown = longReadingDocument;
        var documentDeadline = DateTime.UtcNow.AddSeconds(12);
        while (viewer.CurrentModel.Source != longReadingDocument && DateTime.UtcNow < documentDeadline)
        {
            Render();
            Thread.Sleep(5);
        }
        Render();
        Check(viewer.CurrentModel.Source == longReadingDocument && readingScroll.Extent.Height > readingScroll.Viewport.Height * 2,
            "Reading pointer stability fixture realizes a genuinely scrollable long document");
        readingScroll.Offset = new Vector(0, Math.Min(720, readingScroll.Extent.Height - readingScroll.Viewport.Height));
        Render();
        Control? clickTarget = null;
        var targetDeadline = DateTime.UtcNow.AddSeconds(8);
        while (clickTarget is null && DateTime.UtcNow < targetDeadline)
        {
            Render();
            clickTarget = viewer.GetVisualDescendants().OfType<Control>()
                .Where(control => control is SelectableTextBlock
                    or CodeWF.Avalonia.Markdown.Rendering.MarkdownTextSegmentView)
                .FirstOrDefault(control => control.Bounds.Width > 8 && control.Bounds.Height > 8
                    && control.TranslatePoint(default, readingScroll) is { } origin
                    && origin.Y >= 8 && origin.Y + control.Bounds.Height <= readingScroll.Viewport.Height - 8);
            if (clickTarget is null) Thread.Sleep(10);
        }
        Check(clickTarget is not null, "Reading pointer stability fixture has a paragraph inside the viewport");
        var clickPoint = clickTarget!.TranslatePoint(
            new Point(Math.Min(24, clickTarget.Bounds.Width / 2), Math.Min(10, clickTarget.Bounds.Height / 2)), window)!.Value;
        var offsetBeforeGesture = readingScroll.Offset.Y;
        // 两次值变化排入最后一次「回文首」跟随；紧接着的鼠标按下应作废该后台请求。
        previewVm.PreviewSourceLine = 2;
        previewVm.PreviewSourceLine = 1;
        window.MouseMove(clickPoint, RawInputModifiers.None);
        Check(Math.Abs(readingScroll.Offset.Y - offsetBeforeGesture) < .5,
            "Moving over reading text cancels pending caret-follow scrolling before the click");
        window.MouseDown(clickPoint, MouseButton.Left, RawInputModifiers.LeftMouseButton);
        window.MouseUp(clickPoint, MouseButton.Left, RawInputModifiers.LeftMouseButton);
        Render();
        Check(Math.Abs(readingScroll.Offset.Y - offsetBeforeGesture) < .5,
            "Clicking a reading paragraph cancels stale caret-follow scrolling");
        offsetBeforeGesture = readingScroll.Offset.Y;
        window.MouseMove(clickPoint, RawInputModifiers.None);
        window.MouseDown(clickPoint, MouseButton.Left, RawInputModifiers.LeftMouseButton);
        window.MouseMove(clickPoint + new Vector(48, 0), RawInputModifiers.LeftMouseButton);
        window.MouseUp(clickPoint + new Vector(48, 0), MouseButton.Left, RawInputModifiers.LeftMouseButton);
        Render();
        Check(viewer.HasSelection, "Dragging across a reading paragraph creates a real text selection");
        Check(Math.Abs(readingScroll.Offset.Y - offsetBeforeGesture) < .5,
            "Selecting reading text does not move the reading viewport");
        for (var settle = 0; settle < 5; settle++)
        {
            Render();
            Thread.Sleep(10);
        }
        Check(Math.Abs(readingScroll.Offset.Y - offsetBeforeGesture) < .5,
            "Reading selection remains anchored after deferred layout and pointer work settles");
        // 阅读视图按产品约定不提供右键菜单：避免误触整篇复制覆盖剪贴板。
        // 正文段落使用自绘 MarkdownTextSegmentView，不应再按 SelectableTextBlock 查找。
        const string menuMarkdown = "Vex - Reading menu verification paragraph.";
        vm.Markdown = menuMarkdown;
        documentDeadline = DateTime.UtcNow.AddSeconds(12);
        while (viewer.CurrentModel.Source != menuMarkdown && DateTime.UtcNow < documentDeadline)
        {
            Render();
            Thread.Sleep(5);
        }
        readingScroll = viewer.GetVisualAncestors().OfType<ScrollViewer>().First();
        readingScroll.Offset = default;
        Render();

        if (menus)
        foreach (var scaling in new[] { 1d, 1.25, 1.5, 2 })
        foreach (var theme in new[] { "light", "dark" })
        foreach (var culture in new[] { "zh-CN", "en-US", "ja-JP", "zh-Hant" })
        {
            window.SetRenderScaling(scaling);
            vm.Appearance.SelectThemeByKey(theme);
            vm.Appearance.SelectLanguageByCulture(culture);
            Render();

            var segment = viewer.GetVisualDescendants()
                .OfType<CodeWF.Avalonia.Markdown.Rendering.MarkdownTextSegmentView>()
                .FirstOrDefault(item => item.PlainText.Contains("Reading menu verification", StringComparison.Ordinal));
            Check(segment is not null, $"Reading paragraph remains realized after {scaling}/{theme}/{culture}");
            Check(!viewer.IsDefaultContextMenuEnabled && viewer.ContextMenu is null && segment!.ContextMenu is null,
                $"Reading view has no default right-click menu: {scaling}/{theme}/{culture}");

            var point = segment!.TranslatePoint(new Point(30, 10), window)!.Value;
            var offsetBeforeRightClick = readingScroll.Offset.Y;
            window.MouseMove(point);
            window.MouseDown(point, MouseButton.Right);
            window.MouseUp(point, MouseButton.Right);
            for (var settle = 0; settle < 3; settle++)
            {
                Render();
                Thread.Sleep(10);
            }
            Check(viewer.ContextMenu is null && segment.ContextMenu is null
                  && !viewer.GetVisualDescendants().OfType<ContextMenu>().Any(menu => menu.IsOpen),
                $"Right-click leaves reading view menu-free: {scaling}/{theme}/{culture}");
            Check(Math.Abs(readingScroll.Offset.Y - offsetBeforeRightClick) < .5,
                $"Right-click does not shift the reading viewport: {scaling}/{theme}/{culture}");
        }

        window.SetRenderScaling(1);
        vm.Appearance.SelectLanguageByCulture("zh-CN");
        // 前面的阅读菜单测试切换成了独立纯文本夹具；图表交互必须重新装回原始 Mermaid 文档，
        // 否则后面的图表探针会在无图文档里等待一个永远不会出现的 Image。
        vm.Markdown = diagramMarkdown;
        documentDeadline = DateTime.UtcNow.AddSeconds(12);
        while (viewer.CurrentModel.Source != diagramMarkdown && DateTime.UtcNow < documentDeadline)
        {
            Render();
            Thread.Sleep(5);
        }
        Check(viewer.CurrentModel.Source == diagramMarkdown, "Restoring the diagram fixture realizes the original Mermaid document");
        // 阅读页签已收敛为纯浏览（点图不出源码框）：图表编辑回归整体迁到源码+预览对照布局，
        // 预览仍是同一个 PreviewGuideTarget 实例，只是该形态下编辑包装保持启用。
        vm.Workbench.SelectLayout("source-render"); Render();
        var deadline = DateTime.UtcNow.AddSeconds(12);
        Image? image;
        do
        {
            Render();
            image = viewer.GetVisualDescendants().OfType<Border>().FirstOrDefault(b => b.Classes.Contains("MdMermaid"))?
                .GetVisualDescendants().OfType<Image>().FirstOrDefault(i => i.Source is not null);
            if (image is not null) break;
            Thread.Sleep(10);
        } while (DateTime.UtcNow < deadline);
        Check(image is not null, "Mermaid renders before pointer interaction");
        var diagramPoint = image!.TranslatePoint(new Point(image.Bounds.Width / 2, image.Bounds.Height / 2), window)!.Value;
        window.MouseMove(diagramPoint);
        window.MouseDown(diagramPoint, MouseButton.Left); window.MouseUp(diagramPoint, MouseButton.Left); Render();
        Check(!viewer.HasSelection, "Clicking a diagram leaves no phantom text selection");
        Check(vm.Markdown.Contains("A[Start] --> B[End]"), "Diagram click preserves source");
        var diagram = image.GetVisualAncestors().OfType<Border>().First(b => b.Classes.Contains("MdMermaid"));
        var sourceCard = diagram.GetVisualDescendants().OfType<Border>().Single(b => b.Classes.Contains("diagram-source"));
        var editor = sourceCard.GetVisualDescendants().OfType<TextBox>().Single();
        Check(sourceCard.IsVisible && editor.Text == "flowchart LR\n A[Start] --> B[End]" && editor.IsKeyboardFocusWithin,
            "One diagram click immediately focuses its complete editable source");
        Check(!diagram.GetVisualDescendants().OfType<Button>().Any(b => Equals(b.Content, "编辑"))
            && !diagram.GetVisualDescendants().OfType<TextBlock>().Any(b => (b.Text ?? "").Contains("Ctrl+Enter")),
            "Diagram editing has no extra Edit button or bottom instruction text");
        var previewCard = diagram.GetVisualDescendants().OfType<Border>().Single(b => b.Classes.Contains("MdMermaidPreview"));
        var sourceOrigin = sourceCard.TranslatePoint(default, diagram)!.Value;
        var previewOrigin = previewCard.TranslatePoint(default, diagram)!.Value;
        Check(sourceCard.Bounds.Height > 0 && previewOrigin.Y >= sourceOrigin.Y + sourceCard.Bounds.Height - .5,
            "Diagram source occupies its own row above the preview");
        Check(editor.VerticalContentAlignment == global::Avalonia.Layout.VerticalAlignment.Top
            && Math.Abs(previewCard.Bounds.Width - sourceCard.Bounds.Width) < 2,
            $"Source starts at the top and the preview card fills the same content width: align={editor.VerticalContentAlignment}, preview={previewCard.Bounds}, source={sourceCard.Bounds}");
        window.CaptureRenderedFrame()?.Save(Path.Combine(output, "diagram-source-open.png"));
        var badge = diagram.GetVisualDescendants().OfType<Button>().Single(b => Equals(b.Content, "mermaid"));
        void Click(Control control)
        {
            control.BringIntoView(); Render();
            var point = control.TranslatePoint(new Point(control.Bounds.Width / 2, control.Bounds.Height / 2), window)!.Value;
            window.MouseMove(point);
            window.MouseDown(point, MouseButton.Left);
            window.MouseUp(point, MouseButton.Left); Render();
        }
        Click(editor);
        Check(sourceCard.IsVisible && editor.IsKeyboardFocusWithin, "Clicking editable source keeps it open and focused");
        Click(badge);
        Check(sourceCard.IsVisible && editor.IsKeyboardFocusWithin, "Clicking the same diagram badge retains the active edit");
        editor.RaiseEvent(new KeyEventArgs { RoutedEvent = InputElement.KeyDownEvent, Key = Key.Escape }); Render();
        Check(!editor.IsEffectivelyVisible, "Escape returns from diagram editing to the preview");
        Click(badge);
        editor.SelectAll(); window.KeyTextInput("flowchart LR\n A[Start] --> C[Updated]"); Render();
        Check(editor.Text!.Contains("C[Updated]"), "Direct source editor accepts keyboard text input");
        var afterText = viewer.GetVisualDescendants().OfType<Control>()
            .Single(control => control switch
            {
                SelectableTextBlock selectable => (selectable.Inlines?.Text ?? selectable.Text) == "After diagram.",
                CodeWF.Avalonia.Markdown.Rendering.MarkdownTextSegmentView segment => segment.PlainText == "After diagram.",
                _ => false
            });
        Click(afterText);
        var commitDeadline = DateTime.UtcNow.AddSeconds(10);
        while (viewer.CurrentModel.Source != vm.Markdown && DateTime.UtcNow < commitDeadline) { Render(); Thread.Sleep(10); }
        Check(vm.Markdown.Contains("C[Updated]") && !viewer.GetVisualDescendants().OfType<TextBox>().Any(t => t.IsEffectivelyVisible),
            "Clicking another paragraph commits the diagram and automatically hides the source");
        vm.Workbench.UndoDocument(); Render();
        Check(vm.Markdown.Contains("A[Start] --> B[End]"), "One undo restores the diagram before the edit");
        vm.Workbench.RedoDocument(); Render();
        Check(vm.Markdown.Contains("C[Updated]"), "One redo restores the diagram edit");
        void WaitDocument()
        {
            var until = DateTime.UtcNow.AddSeconds(12);
            do { Render(); Thread.Sleep(10); } while (viewer.CurrentModel.Source != vm.Markdown && DateTime.UtcNow < until);
            Check(viewer.CurrentModel.Source == vm.Markdown, "Diagram fixture finishes rendering the current document");
        }
        Image CurrentImage()
        {
            var until = DateTime.UtcNow.AddSeconds(12);
            do
            {
                Render();
                var current = viewer.GetVisualDescendants().OfType<Border>().Where(b => b.Classes.Contains("MdMermaid"))
                    .SelectMany(b => b.GetVisualDescendants().OfType<Image>()).FirstOrDefault(i => i.Source is not null);
                if (current is not null) return current;
                Thread.Sleep(10);
            } while (DateTime.UtcNow < until);
            throw new TimeoutException("Mermaid image did not render.");
        }
        WaitDocument();
        vm.Markdown = "# Inserted ahead\n\n" + vm.Markdown; WaitDocument();
        Click(CurrentImage());
        var rebasedEditor = viewer.GetVisualDescendants().OfType<TextBox>().Single(t => t.IsEffectivelyVisible);
        Check(rebasedEditor.Text!.Contains("C[Updated]"), "Reopening after preceding text changes uses the current source model");
        rebasedEditor.SelectAll(); window.KeyTextInput("flowchart LR\n A --> SAVED"); Render();
        CodeWF.Avalonia.Markdown.Mermaid.MermaidEditing.CommitPendingEdits(viewer); WaitDocument();
        Check(vm.Markdown.StartsWith("# Inserted ahead") && vm.Markdown.Contains("A --> SAVED"),
            "Saving with focus in diagram source commits at its rebased document offset");
        var unchanged = vm.Markdown;
        Click(CurrentImage());
        CodeWF.Avalonia.Markdown.Mermaid.MermaidEditing.CommitPendingEdits(viewer); Render();
        Check(vm.Markdown == unchanged, "Opening and closing unchanged source leaves document text untouched");
        Click(CurrentImage());
        var oldEditor = viewer.GetVisualDescendants().OfType<TextBox>().Single(t => t.IsEffectivelyVisible);
        oldEditor.Text = "flowchart LR\n STALE --> OLD";
        vm.Markdown = "# A different document\n\nThis must never be replaced by an old diagram edit.";
        WaitDocument();
        CodeWF.Avalonia.Markdown.Mermaid.MermaidEditing.CommitPendingEdits(viewer); Render();
        Check(vm.Markdown.StartsWith("# A different document") && !vm.Markdown.Contains("STALE"),
            "An outdated diagram editor cannot overwrite a newly loaded document");
        vm.Markdown = "```mermaid\nflowchart LR\nONE --> FIRST\n```\n\n```mermaid\nflowchart LR\nTWO --> SECOND\n```\n";
        WaitDocument();
        var pairDeadline = DateTime.UtcNow.AddSeconds(12);
        Image[] pair;
        do
        {
            Render();
            pair = viewer.GetVisualDescendants().OfType<Image>().Where(i => i.Source is not null).ToArray();
            if (pair.Length == 2) break;
            Thread.Sleep(10);
        } while (DateTime.UtcNow < pairDeadline);
        Check(pair.Length == 2, "Two neighboring diagrams render for continuous editing");
        Click(pair[0]);
        var firstEditor = viewer.GetVisualDescendants().OfType<TextBox>().Single(t => t.IsEffectivelyVisible);
        firstEditor.SelectAll(); window.KeyTextInput("flowchart LR\nONE --> CHANGED"); Render();
        Click(pair[1]);
        pairDeadline = DateTime.UtcNow.AddSeconds(12);
        TextBox? secondEditor;
        do
        {
            Render();
            secondEditor = viewer.GetVisualDescendants().OfType<TextBox>().SingleOrDefault(t => t.IsEffectivelyVisible);
            if (secondEditor is not null && secondEditor.Text!.Contains("TWO --> SECOND")) break;
            Thread.Sleep(10);
        } while (DateTime.UtcNow < pairDeadline);
        Check(vm.Markdown.Contains("ONE --> CHANGED") && secondEditor?.Text?.Contains("TWO --> SECOND") == true,
            "One click on another diagram commits the first and directly edits the second");
        secondEditor!.SelectAll(); window.KeyTextInput("flowchart LR\nTWO --> FINAL"); Render();
        CodeWF.Avalonia.Markdown.Mermaid.MermaidEditing.CommitPendingEdits(viewer); WaitDocument();
        Check(vm.Markdown.Contains("ONE --> CHANGED") && vm.Markdown.Contains("TWO --> FINAL"),
            "Continuous diagram editing preserves both committed source changes");
        var keyboardBadge = viewer.GetVisualDescendants().OfType<Button>().Last(b => Equals(b.Content, "mermaid"));
        keyboardBadge.Focus(); Render();
        window.KeyPress(Key.Space, RawInputModifiers.None, PhysicalKey.Space, null);
        window.KeyRelease(Key.Space, RawInputModifiers.None, PhysicalKey.Space, null); Render();
        Check(viewer.GetVisualDescendants().OfType<TextBox>().Single(t => t.IsEffectivelyVisible).Text!.Contains("TWO --> FINAL"),
            "Keyboard Space still opens and focuses the current diagram source");
        window.KeyPress(Key.Escape, RawInputModifiers.None, PhysicalKey.Escape, null);
        window.KeyRelease(Key.Escape, RawInputModifiers.None, PhysicalKey.Escape, null); Render();
        Check(!viewer.GetVisualDescendants().OfType<TextBox>().Any(t => t.IsEffectivelyVisible),
            "Keyboard Escape commits and hides the active diagram source");
        foreach (var theme in new[] { "light", "dark" })
        {
            const string firstSource = "flowchart LR\n FIRST --> ONE";
            const string lastSource = "flowchart LR\n LAST --> TWO";
            var document = "```mermaid\n" + firstSource + "\n```\n\n"
                + string.Join("\n\n", Enumerable.Range(0, 160).Select(i => "Paragraph " + i + " separates the two diagrams."))
                + "\n\n```mermaid\n" + lastSource + "\n```\n";
            vm.Appearance.SelectThemeByKey(theme);
            vm.Markdown = document;
            var scrollHost = viewer.GetVisualAncestors().OfType<ScrollViewer>().First();
            Image? lastImage = null;
            var limit = DateTime.UtcNow.AddSeconds(15);
            do
            {
                Render(); scrollHost.ScrollToEnd(); Render();
                lastImage = viewer.GetVisualDescendants().OfType<Border>().Where(b => b.Classes.Contains("MdMermaid"))
                    .SelectMany(b => b.GetVisualDescendants().OfType<Image>()).LastOrDefault(i => i.Source is not null);
                if (viewer.CurrentModel?.Source == document && lastImage is not null
                    && lastImage.TranslatePoint(default, scrollHost) is { } position && position.Y >= 0
                    && position.Y + lastImage.Bounds.Height <= scrollHost.Bounds.Height) break;
                Thread.Sleep(10);
            } while (DateTime.UtcNow < limit);
            Check(lastImage is not null && viewer.CurrentModel?.Source == document, "Long document renders its tail diagram: " + theme);
            var blocks = viewer.GetVisualDescendants().OfType<WindowedStackPanel>().First();
            Check(blocks.IsVirtualizing, "Diagram regression runs with block virtualization: " + theme);
            Console.WriteLine($"DIAGRAM VIRTUAL {theme}: firstRealized={blocks.GetRealizedItem(0) is not null}, realized={blocks.RealizedItemCount}/{blocks.ItemCount}");
            Click(lastImage!);
            var tail = lastImage!.GetVisualAncestors().OfType<Border>().First(b => b.Classes.Contains("MdMermaid"));
            var tailSource = tail.GetVisualDescendants().OfType<Border>().Single(b => b.Classes.Contains("diagram-source"));
            var tailEditor = tailSource.GetVisualDescendants().OfType<TextBox>().Single();
            Check(tailSource.IsVisible && tailEditor.Text == lastSource && tailEditor.IsKeyboardFocusWithin,
                "A diagram after virtualized blocks immediately edits its own source: " + theme);
            window.CaptureRenderedFrame()?.Save(Path.Combine(output, $"diagram-source-tail-{theme}.png"));
            tailEditor.SelectAll(); window.KeyTextInput("flowchart LR\n LAST --> EDITED"); Render();
            var before = scrollHost.Offset.Y;
            // 点 viewer 外、窗体内的已处理工具条区域，不能依赖 viewer 的冒泡事件。
            var toolbar = window.GetVisualDescendants().OfType<Button>().First(b => b.IsEffectivelyVisible
                && !b.GetVisualAncestors().Contains(viewer) && b.Name == "EditorModeButton");
            var outside = toolbar.TranslatePoint(new Point(toolbar.Bounds.Width / 2, toolbar.Bounds.Height / 2), window)!.Value;
            window.MouseMove(outside); window.MouseDown(outside, MouseButton.Left); window.MouseUp(outside, MouseButton.Left);
            limit = DateTime.UtcNow.AddSeconds(10);
            while (DateTime.UtcNow < limit)
            {
                Render();
                if (viewer.CurrentModel.Source == vm.Markdown && vm.Markdown?.Contains("LAST --> EDITED") == true) break;
                Thread.Sleep(10);
            }
            for (var settle = 0; settle < 25; settle++) { Render(); Thread.Sleep(10); }
            Check(vm.Markdown?.Contains(firstSource) == true && vm.Markdown?.Contains("LAST --> EDITED") == true,
                "Only the virtualized tail fence is committed: " + theme);
            Check(!viewer.GetVisualDescendants().OfType<TextBox>().Any(t => t.IsEffectivelyVisible), "Outside toolbar click hides the source: " + theme);
            Check(scrollHost.Offset.Y > 1000 && scrollHost.Offset.Y > before - 600,
                "Editing deep in the document preserves its viewport instead of jumping to the start: " + theme);
            vm.Workbench.ToggleLayouts(); Render();
        }
        MermaidSourceLayoutVerification.Run(window, output);
        if (menus) ContextMenuLayoutVerification.Run(window, output);
    }
}
