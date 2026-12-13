using Avalonia;
using Avalonia.Controls;
using Avalonia.Controls.Primitives;
using Avalonia.Headless;
using Avalonia.Input;
using Avalonia.Threading;
using Avalonia.VisualTree;
using Vex.Core.Messaging;
using Vex.Core.Models;
using Vex.Modules.Shell.ViewModels;
using Vex.Modules.Shell.Views;

internal static class FixRegressionVerification
{
    public static void Run(VerificationVexApp app, MainWindow window, string output)
    {
        void Render() { Dispatcher.UIThread.RunJobs(); window.UpdateLayout(); Dispatcher.UIThread.RunJobs(); }
        void Pump(Task task)
        {
            var deadline = DateTime.UtcNow.AddSeconds(30);
            while (!task.IsCompleted && DateTime.UtcNow < deadline) { Render(); Thread.Sleep(10); }
            task.GetAwaiter().GetResult(); Render();
        }
        void Shot(string name)
        {
            using var frame = window.CaptureRenderedFrame();
            frame?.Save(System.IO.Path.Combine(output, name + ".png"), new Avalonia.Media.Imaging.PngBitmapEncoderOptions());
        }
        void Check(bool value, string message)
        {
            if (!value) throw new InvalidOperationException(message);
            Console.WriteLine("PASS " + message);
        }
        var vm = (MainWindowViewModel)window.DataContext!;
        window.Width = 1440; window.Height = 948; Render();
        
        var ruleButton = window.GetVisualDescendants().OfType<Button>()
            .FirstOrDefault(b => b.Name == "FormatHorizontalRule");
        Check(ruleButton is not null, "Toolbar horizontal-rule button found");
        var tipText = CodeWF.Avalonia.Controls.Helpers.ToolTipHelper.GetText(ruleButton!);
        Console.WriteLine("tooltip text: " + tipText);
        Check(tipText is { } tip && tip.Length > 0 && !tip.Contains("MarkdownL.") && !tip.Contains("VexL."),
            "Tooltip resolves to localized text, not raw key");

        
        var galleryButton = window.GetVisualDescendants().OfType<Button>()
            .FirstOrDefault(b => b.Name == "FormatMermaidGallery");
        Check(galleryButton is not null, "Gallery button found");
        if (galleryButton!.Flyout is not Flyout flyout) throw new InvalidOperationException("Gallery flyout missing");
        flyout.ShowAt(galleryButton);
        Render();
        var deadline = DateTime.UtcNow.AddSeconds(25);
        int filled = 0, total = 0;
        while (DateTime.UtcNow < deadline)
        {
            Render();
            var images = flyout.Content is Visual root
                ? root.GetVisualDescendants().OfType<Image>().ToList()
                : [];
            total = images.Count;
            filled = images.Count(i => i.Source is Avalonia.Svg.Skia.SvgImage);
            if (total >= 4 && filled >= total && filled > 0) break;
            Thread.Sleep(250);
        }
        Console.WriteLine($"gallery thumbs: {filled}/{total} filled");
        
        var tabs = flyout.Content is Visual tabRoot
            ? tabRoot.GetVisualDescendants().OfType<TabItem>().ToList()
            : [];
        int VisibleCards(Visual? root) => root?.GetVisualDescendants()
            .OfType<Button>().Count(b => b.Classes.Contains("dg-card") && b.IsVisible) ?? 0;
        var cards0 = VisibleCards(flyout.Content as Visual);
        Console.WriteLine($"gallery tabs: {tabs.Count}, visible cards (group0): {cards0}");
        Shot("gallery-group0");
        
        
        void WaitVisibleThumbs()
        {
            var waitDeadline = DateTime.UtcNow.AddSeconds(10);
            while (DateTime.UtcNow < waitDeadline)
            {
                var imgs = (flyout.Content as Visual)?.GetVisualDescendants().OfType<Image>().ToList() ?? [];
                if (imgs.Count > 0 && imgs.All(i => i.Source is Avalonia.Svg.Skia.SvgImage)) break;
                Render(); Thread.Sleep(100);
            }
            Render();
        }
        tabs.ElementAtOrDefault(2)!.IsSelected = true;
        WaitVisibleThumbs();
        {
            var imgs = (flyout.Content as Visual)?.GetVisualDescendants().OfType<Image>().ToList() ?? [];
            Console.WriteLine($"group2 thumbs after wait: {imgs.Count(i => i.Source is Avalonia.Svg.Skia.SvgImage)}/{imgs.Count}");
        }
        var cards2 = VisibleCards(flyout.Content as Visual);
        Console.WriteLine("visible cards (group2): " + cards2);
        var bigThumb = (flyout.Content as Visual)?.GetVisualDescendants()
            .OfType<Border>()
            .FirstOrDefault(b => b.Classes.Contains("dg-thumb"));
        Console.WriteLine($"thumb size: {bigThumb?.Bounds.Width}x{bigThumb?.Bounds.Height}");
        Shot("gallery-thumbs");
        
        tabs[1].IsSelected = true;
        WaitVisibleThumbs();
        Shot("gallery-group1");
        Check(filled >= 4 && filled == total, "Visible group thumbnails rendered: " + filled + "/" + total);
        Check(tabs.Count == 4, "Gallery group tabs present: " + tabs.Count);
        Check(cards0 == 4, "Group 0 shows 4 cards: " + cards0);
        Check(cards2 == 9, "Group 2 shows 9 cards after switch (treeview moved to group 2): " + cards2);
        Check(bigThumb is { Bounds.Width: >= 260, Bounds.Height: >= 110 }, "Thumbnails enlarged to at least 260x110");
        flyout.Hide();
        Render();

        
        var probeDoc = System.IO.Path.Combine(output, "instant-enter-probe.md");
        System.IO.File.WriteAllText(probeDoc, "# 探针标题\n\n第一段内容，光标在末尾回车应拆块。\n");
        Pump(vm.OpenStartupDocumentAsync([probeDoc]));
        vm.Workbench.SelectLayout("instant");
        Render(); Thread.Sleep(300); Render();
        var live = window.Workspace.GetVisualDescendants()
            .FirstOrDefault(control => control.GetType().Name == "MarkdownInstantView");
        Check(live is not null, "Instant view found");
        var blocks = live!.GetVisualDescendants()
            .Where(control => control.GetType().Name == "MarkdownBlockView").OfType<Control>().ToList();
        Console.WriteLine("block views: " + blocks.Count);
        Check(blocks.Count >= 2, "Paragraph block views found: " + blocks.Count);
        var paragraph = blocks.OrderByDescending(b => b.Bounds.Width * b.Bounds.Height).Last();
        var center = paragraph.TranslatePoint(new Point(paragraph.Bounds.Width / 2, paragraph.Bounds.Height / 2), window)
            ?? throw new InvalidOperationException("Block center unmapped");
        
        window.MouseMove(center, RawInputModifiers.None); Render();
        window.MouseDown(center, MouseButton.Left); Render();
        window.MouseUp(center, MouseButton.Left); Render();
        Thread.Sleep(200); Render();
        var editor = paragraph.GetVisualDescendants().OfType<TextBox>().FirstOrDefault();
        Console.WriteLine("editor state: visible=" + editor?.IsVisible + " focused=" + editor?.IsFocused + " text=" + (editor?.Text ?? "null"));
        Check(editor is { IsVisible: true }, "Click enters block editing");
        window.KeyPress(Key.End, RawInputModifiers.None, PhysicalKey.End, null); Render();
        
        editor!.CaretIndex = (editor.Text ?? string.Empty).Length;
        var textBefore = editor.Text ?? string.Empty;
        Console.WriteLine("editor text: " + textBefore);
        
        var counts = new List<int> { blocks.Count };
        for (var attempt = 0; attempt < 3; attempt++)
        {
            editor.RaiseEvent(new KeyEventArgs { RoutedEvent = InputElement.KeyDownEvent, Key = Key.Enter, Source = editor });
            Render(); Thread.Sleep(300); Render();
            var viewsNow = live!.GetVisualDescendants()
                .Where(control => control.GetType().Name == "MarkdownBlockView").OfType<Control>().ToList();
            counts.Add(viewsNow.Count);
            Console.WriteLine($"enter #{attempt + 1}: blocks={viewsNow.Count}");
            Check(viewsNow.Count == blocks.Count + attempt + 1,
                $"Enter #{attempt + 1} appends a new empty paragraph: {viewsNow.Count}");
        }
        Shot("instant-enter");
        Check(counts[^1] > counts[0], "Consecutive enters append empty paragraphs: " + string.Join(" -> ", counts));
        
        
        
        var textBlocks = live!.GetVisualDescendants()
            .Where(control => control.GetType().Name == "MarkdownBlockView").OfType<Control>().ToList();
        var withText = textBlocks.Where(b => b.GetVisualDescendants().OfType<TextBox>()
            .FirstOrDefault()?.Text is { Length: > 0 }).ToList();
        var firstText = withText.OrderByDescending(b => b.Bounds.Width * b.Bounds.Height).First();
        var nextText = withText.Where(b => !ReferenceEquals(b, firstText))
            .Select(b => (Block: b, Y: b.TranslatePoint(default, window)?.Y ?? double.MinValue))
            .Where(t => t.Y is > 0 && t.Y < window.ClientSize.Height - 40)
            .OrderBy(t => t.Y).First().Block;
        Point GlyphPointOf(Control c) => c.TranslatePoint(new Point(40, c.Bounds.Height / 2), window)
            ?? throw new InvalidOperationException("Block unmapped");
        void RealClick(Control target)
        {
            var point = GlyphPointOf(target);
            window.MouseMove(point, RawInputModifiers.None); Render();
            window.MouseDown(point, MouseButton.Left); Render();
            window.MouseUp(point, MouseButton.Left); Render();
            Thread.Sleep(150); Render();
        }
        TextBox EditorOf(Control c) => c.GetVisualDescendants().OfType<TextBox>().First();
        RealClick(firstText);
        Check(EditorOf(firstText).IsFocused, "Real click on glyphs focuses first text block editor");
        var textSnapshot = vm.Workbench.LiveEditor!.Text;
        RealClick(nextText);
        var nextEditor = EditorOf(nextText);
        Check(nextEditor.IsFocused, "Real click on glyphs focuses second text block");
        Check(nextEditor.CaretIndex is > 0 and < 8, "Caret lands at glyph hit position, not block start: " + nextEditor.CaretIndex);
        Check(EditorOf(firstText).IsVisible, "First block stays in edit form after blur (no render flip)");
        RealClick(firstText);
        Check(EditorOf(firstText).IsFocused, "Click back reuses persistent editing state");
        Check(nextEditor.IsVisible, "Second block also stays in edit form");
        Check(vm.Workbench.LiveEditor!.Text == textSnapshot, "No content loss across focus round-trip");
        
        var imagePath = System.IO.Path.Combine(output, "inline-probe.png");
        using (var bitmap = new Avalonia.Media.Imaging.RenderTargetBitmap(new Avalonia.PixelSize(96, 48)))
        {
            using (var ctx = bitmap.CreateDrawingContext())
                ctx.FillRectangle(Avalonia.Media.Brushes.SlateBlue, new Rect(0, 0, 96, 48));
            bitmap.Save(imagePath);
        }
        vm.Markdown = "行内图片段落 ![示例图](inline-probe.png) 尾文字";
        Render(); Thread.Sleep(400); Render();
        Shot("inline-image-render");
        var imageBlock = live!.GetVisualDescendants()
            .Where(c => c.GetType().Name == "MarkdownBlockView").OfType<Control>()
            .FirstOrDefault(b => b.GetVisualDescendants().OfType<TextBox>()
                .Any(box => (box.Text ?? "").Contains("![", StringComparison.Ordinal)));
        Check(imageBlock is not null, "Inline-image paragraph block found");
        var imgBlock = imageBlock!;
        var imageGlyph = imgBlock.TranslatePoint(new Point(20, imgBlock.Bounds.Height / 2), window)
            ?? throw new InvalidOperationException("Image block unmapped");
        window.MouseMove(imageGlyph, RawInputModifiers.None); Render();
        window.MouseDown(imageGlyph, MouseButton.Left); Render();
        window.MouseUp(imageGlyph, MouseButton.Left); Render();
        Thread.Sleep(200); Render();
        var inlineFlag = imgBlock.GetType()
            .GetField("_inlineEditing", System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance)?
            .GetValue(imgBlock);
        Check(inlineFlag as bool? == true, "Image paragraph enters inline single-surface editing (not source overlay)");
        
        
        var incrementalPresenter = imgBlock.GetVisualDescendants()
            .FirstOrDefault(p => p.GetType().Name == "IncrementalTextPresenter");
        var imageResolved = incrementalPresenter?.GetType().GetProperty("ResolvedImage")?.GetValue(incrementalPresenter);
        Check(imageResolved is not null, "Inline image embedded by same-engine presenter");
        Shot("inline-image");
        
        var imgEditor = imgBlock.GetVisualDescendants()
            .OfType<TextBox>().First(box => (box.Text ?? "").Contains("![", StringComparison.Ordinal));
        imgEditor.CaretIndex = 8;
        Render(); Thread.Sleep(200); Render();
        Shot("inline-image-revealed");
        
        vm.Markdown = "质能方程 $E=mc^2$ 是物理学基石";
        Render(); Thread.Sleep(400); Render();
        var mathBlock = live!.GetVisualDescendants()
            .Where(c => c.GetType().Name == "MarkdownBlockView").OfType<Control>()
            .FirstOrDefault(b => b.GetVisualDescendants().OfType<TextBox>()
                .Any(box => (box.Text ?? "").Contains('$')));
        Check(mathBlock is not null, "Inline-math paragraph block found");
        var mBlock = mathBlock!;
        var mathGlyph = mBlock.TranslatePoint(new Point(20, mBlock.Bounds.Height / 2), window)
            ?? throw new InvalidOperationException("Math block unmapped");
        window.MouseMove(mathGlyph, RawInputModifiers.None); Render();
        window.MouseDown(mathGlyph, MouseButton.Left); Render();
        window.MouseUp(mathGlyph, MouseButton.Left); Render();
        Thread.Sleep(200); Render();
        
        
        var mathEditorVisible = mBlock.GetVisualDescendants().OfType<TextBox>()
            .Any(box => box.IsEffectivelyVisible && (box.Text ?? "").Contains('$'));
        Check(mathEditorVisible, "Inline math stays editable with visible $ syntax (same-engine presenter)");
        Shot("inline-math");
        
        vm.Markdown = "> 第一行引用\n> 第二行引用\n\n后续段落";
        Render(); Thread.Sleep(400); Render();
        var quoteLine = live!.GetVisualDescendants()
            .Where(c => c.GetType().Name == "MarkdownBlockView").OfType<Control>()
            .FirstOrDefault(b => b.GetVisualDescendants().OfType<TextBox>()
                .Any(box => (box.Text ?? "").Contains("第二行", StringComparison.Ordinal)));
        Check(quoteLine is not null, "Quote second-line block found");
        int MdQuoteCount() => live!.GetVisualDescendants()
            .OfType<Border>().Count(border => border.Classes.Contains("MdQuote"));
        int BlockCount() => live!.GetVisualDescendants().Count(c => c.GetType().Name == "MarkdownBlockView");
        var beforeQuote = (MdQuoteCount(), BlockCount());
        var quoteEditor = quoteLine!.GetVisualDescendants().OfType<TextBox>()
            .First(box => (box.Text ?? "").Contains("第二行", StringComparison.Ordinal));
        quoteEditor.CaretIndex = quoteEditor.Text?.Length ?? 0;
        quoteEditor.RaiseEvent(new KeyEventArgs { RoutedEvent = InputElement.KeyDownEvent, Key = Key.Enter, Source = quoteEditor });
        Render(); Thread.Sleep(300); Render();
        var afterQuote = (MdQuoteCount(), BlockCount());
        Check(afterQuote.Item1 == beforeQuote.Item1 && afterQuote.Item2 == beforeQuote.Item2 + 1,
            $"Enter in quote continues same group (host {beforeQuote.Item1}->{afterQuote.Item1}, blocks {beforeQuote.Item2}->{afterQuote.Item2})");
        Shot("quote-continue");
        var instantEditor = vm.Workbench.LiveEditor!;
        instantEditor.SetText(string.Empty);
        instantEditor.EnableAutoPair = false;
        instantEditor.FocusBlock(0); Render();
        window.KeyTextInput(">"); Render();
        Check(MdQuoteCount() == 0, "Bare quote marker stays in the paragraph");
        window.KeyTextInput(" "); Render();
        Check(MdQuoteCount() == 1 && instantEditor.Text.TrimEnd() == ">"
            && window.FocusManager?.GetFocusedElement() is TextBox { Text.Length: 0, CaretIndex: 0 },
            "Quote marker plus space opens an empty quote independently of auto-pair");
        window.KeyTextInput("引用正文"); Render();
        Check(instantEditor.Text.TrimEnd() == "> 引用正文" && instantEditor.Selection.Start == "> 引用正文".Length,
            "Typing continues inside the quote, with a source-relative caret");
        instantEditor.SetText("> "); Render();
        Check(MdQuoteCount() == 1 && instantEditor.Text == "> ", "Empty quote round-trips through SetText");
        
        instantEditor.SetText(string.Empty); Render();
        instantEditor.FocusBlock(0); Render();
        window.KeyTextInput("#"); Render();
        window.KeyTextInput(" "); Render();
        window.KeyTextInput("标题正文"); Render();
        Check(vm.Markdown.Contains("# 标题正文"),
            "Hash+space promotes to heading with the marker absorbed: " + vm.Markdown.Replace("\n", "\\n"));
        Check(window.FocusManager?.GetFocusedElement() is TextBox { Text: "标题正文" },
            "Caret continues inside the promoted heading");
        vm.EditorActions.Undo(); Render();
        instantEditor.SetText(string.Empty); Render();
        instantEditor.FocusBlock(0); Render();
        window.KeyTextInput("-"); Render();
        window.KeyTextInput(" "); Render();
        window.KeyTextInput("待办项"); Render();
        Check(vm.Markdown.Contains("- 待办项"),
            "Dash+space promotes to unordered list item");
        vm.EditorActions.Undo(); Render();
        instantEditor.SetText(string.Empty); Render();
        instantEditor.FocusBlock(0); Render();
        window.KeyTextInput("2"); Render();
        window.KeyTextInput("."); Render();
        window.KeyTextInput(" "); Render();
        window.KeyTextInput("第二步"); Render();
        Check(vm.Markdown.Contains("2. 第二步"),
            "Ordered marker carries the typed number");
        
        
        vm.Markdown = "- 第一项\n- 第二项"; Render();
        var listBlocks = live!.GetVisualDescendants()
            .Where(c => c.GetType().Name == "MarkdownBlockView").OfType<Control>().ToList();
        var markerByBlock = new System.Collections.Generic.Dictionary<Control, TextBlock>();
        foreach (var block in listBlocks)
        {
            var marker = block.GetVisualAncestors().OfType<Panel>().SelectMany(p => p.Children)
                .OfType<TextBlock>().FirstOrDefault(t => t.Text is "• " or "1. " or "2. ");
            if (marker is not null) markerByBlock[block] = marker;
        }
        Check(markerByBlock.Count == 2, "Both list items expose their rendered markers: " + markerByBlock.Count);
        var listBlock = listBlocks.OrderBy(b => b.TranslatePoint(default, window)?.Y ?? double.MinValue)
            .LastOrDefault(b => b.TranslatePoint(default, window)?.Y is > 0 and < 900)
            ?? throw new InvalidOperationException("Second list block not found");
        var listPoint = listBlock.TranslatePoint(new Point(30, listBlock.Bounds.Height / 2), window)
            ?? throw new InvalidOperationException("List block unmapped");
        window.MouseMove(listPoint, RawInputModifiers.None); Render();
        window.MouseDown(listPoint, MouseButton.Left); Render();
        window.MouseUp(listPoint, MouseButton.Left); Render();
        Thread.Sleep(200); Render();
        
        Check(markerByBlock[listBlock].IsVisible,
            "Focused list item keeps its rendered marker (effect-mode editing)");
        var otherMarker = markerByBlock.First(kv => !ReferenceEquals(kv.Key, listBlock)).Value;
        Check(otherMarker.IsVisible, "Unfocused list item also keeps its rendered marker");

        
        
        vm.Markdown = string.Empty;
        Render(); Thread.Sleep(300); Render();
        var realKeyLive = window.Workspace.GetVisualDescendants()
            .FirstOrDefault(control => control.GetType().Name == "MarkdownInstantView");
        int RealBlocks() => realKeyLive!.GetVisualDescendants()
            .Count(c => c.GetType().Name == "MarkdownBlockView");
        window.KeyPress(Key.Enter, RawInputModifiers.None, PhysicalKey.Enter, null);
        window.KeyRelease(Key.Enter, RawInputModifiers.None, PhysicalKey.Enter, null);
        Render(); Thread.Sleep(300); Render();
        Check(RealBlocks() == 2, "Real keyboard Enter on untouched blank document splits into two paragraphs");
        vm.Markdown = string.Empty; Render();

        
        
        vm.Workbench.SelectLayout("source"); Render();
        vm.Markdown = string.Empty; Render();
        vm.Workbench.SelectLayout("instant"); Render();
        window.KeyPress(Key.Enter, RawInputModifiers.None, PhysicalKey.Enter, null);
        window.KeyRelease(Key.Enter, RawInputModifiers.None, PhysicalKey.Enter, null);
        Render(); Thread.Sleep(300); Render();
        Check(RealBlocks() == 2, "Real keyboard Enter after layout switch (source->instant) splits into two paragraphs");
        vm.Markdown = string.Empty; Render();

        
        
        
        var imeEditor = realKeyLive!.GetVisualDescendants().OfType<TextBox>()
            .FirstOrDefault(box => box.IsEffectivelyVisible);
        Check(imeEditor is not null, "IME probe finds the caret editor");
        imeEditor!.Focus();
        imeEditor.RaiseEvent(new KeyEventArgs
        {
            RoutedEvent = InputElement.KeyDownEvent,
            Key = Key.ImeProcessed,
            PhysicalKey = PhysicalKey.Enter,
            Source = imeEditor
        });
        Render(); Thread.Sleep(300); Render();
        var imeAfter = realKeyLive!.GetVisualDescendants()
            .Count(c => c.GetType().Name == "MarkdownBlockView");
        Check(imeAfter == 2, "ImeProcessed Enter (PhysicalKey=Enter) splits a paragraph like a plain Enter");

        
        
        var filesHost = window.Workspace.GetVisualDescendants()
            .FirstOrDefault(view => view.DataContext is Vex.Modules.Shell.ViewModels.ShellFilesViewModel);
        Check(filesHost is not null, "Files view host found");
        var filesVm = (Vex.Modules.Shell.ViewModels.ShellFilesViewModel)filesHost!.DataContext!;

        DocumentFileNode? FindNodeBySuffix(System.Collections.ObjectModel.ObservableCollection<DocumentFileNode> nodes, string suffix)
        {
            foreach (var node in nodes)
            {
                if (node.DocumentFile?.Path.EndsWith(suffix, StringComparison.Ordinal) == true) return node;
                if (node.DocumentFile is null && node.Path.EndsWith(suffix, StringComparison.Ordinal)) return node;
                var child = FindNodeBySuffix(node.Children, suffix);
                if (child is not null) return child;
            }
            return null;
        }
        var dump = string.Join(" | ", EnumerateNodePaths(filesVm.DocumentFileNodes).Take(8));
        Console.WriteLine("  tree dump: " + dump);
        var renamedTarget = FindNodeBySuffix(filesVm.DocumentFileNodes, "instant-enter-probe.md");
        Check(renamedTarget is { DocumentFile: not null }, "Rename target node exists in the workspace tree");

        static System.Collections.Generic.IEnumerable<string> EnumerateNodePaths(
            System.Collections.ObjectModel.ObservableCollection<DocumentFileNode> nodes)
        {
            foreach (var node in nodes)
            {
                yield return node.DocumentFile?.Path ?? node.Path + "/";
                foreach (var path in EnumerateNodePaths(node.Children)) yield return path;
            }
        }
        var oldPath = renamedTarget!.DocumentFile!.Path;
        var newName = "重命名后.md";
        var newPath = System.IO.Path.Combine(System.IO.Path.GetDirectoryName(oldPath)!, newName);
        var newFile = new DocumentFile(newPath, newName, renamedTarget.DocumentFile.FolderName,
            renamedTarget.DocumentFile.ModifiedText, renamedTarget.DocumentFile.Preview,
            renamedTarget.DocumentFile.ModifiedTime, renamedTarget.DocumentFile.CreatedTime);

        var snapshotFiles = new System.Collections.Generic.List<DocumentFile>();
        void CollectFiles(System.Collections.ObjectModel.ObservableCollection<DocumentFileNode> nodes)
        {
            foreach (var node in nodes)
            {
                if (node.DocumentFile is { } file && !string.Equals(file.Path, oldPath, StringComparison.OrdinalIgnoreCase))
                    snapshotFiles.Add(file);
                else if (node.DocumentFile is not null)
                    snapshotFiles.Add(newFile);
                CollectFiles(node.Children);
            }
        }
        CollectFiles(filesVm.DocumentFileNodes);

        filesVm.ApplyDocumentFilesChanged(new DocumentFilesChangedCommand(
            snapshotFiles, newFile, workspaceRootPath: null, renamedFrom: oldPath));
        Render(); Thread.Sleep(200); Render();

        Check(FindNodeBySuffix(filesVm.DocumentFileNodes, newName) is not null,
            "Renamed node appears in the tree with the new name");
        Check(FindNodeBySuffix(filesVm.DocumentFileNodes, "instant-enter-probe.md") is null,
            "Old-named node is gone from the tree");
        Console.WriteLine("Fix regression verification PASS");
    }
}
