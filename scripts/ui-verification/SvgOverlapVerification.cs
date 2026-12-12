using Avalonia;
using Avalonia.Controls;
using Avalonia.Controls.Primitives;
using Avalonia.Headless;
using Avalonia.Input;
using Avalonia.Media.Imaging;
using Avalonia.Platform;
using Avalonia.Threading;
using Avalonia.VisualTree;
using Vex.Modules.Shell.ViewModels;
using Vex.Modules.Shell.Views;

/// <summary>
/// 两处真机反馈的回归探针（2026-12-02）：
/// 1. SVG 图片：阅读面（MarkdownImage 光栅化）与即时编辑（行内叠绘）都应显示本地 .svg，
///    此前即时编辑本地图片统一走 Bitmap.DecodeToWidth（不认 SVG）→ 恒回退显源码。
/// 2. 点击段落文字重叠：点击进编辑后编辑框应是块内唯一可见文本面（显示面隐身），
///    且编辑框宽度不得停在初帧回退值（120px 窄框换行=多层文字叠印）。
/// </summary>
internal static class SvgOverlapVerification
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
            frame?.Save(System.IO.Path.Combine(output, name + ".png"), new PngBitmapEncoderOptions());
        }
        void Check(bool value, string message)
        {
            if (!value) throw new InvalidOperationException(message);
            Console.WriteLine("PASS " + message);
        }
        var vm = (MainWindowViewModel)window.DataContext!;
        window.Width = 1440; window.Height = 948; Render();

        // ---- 素材：一张探针 SVG（渐变+文字，Skia 可解析的子集）与引用它的文档 ----
        var svgPath = System.IO.Path.Combine(output, "probe-cover.svg");
        System.IO.File.WriteAllText(svgPath, """
            <svg xmlns="http://www.w3.org/2000/svg" width="320" height="120" viewBox="0 0 320 120">
              <defs>
                <linearGradient id="g" x1="0" y1="0" x2="1" y2="1">
                  <stop offset="0" stop-color="#142D3D"/>
                  <stop offset="1" stop-color="#0F2534"/>
                </linearGradient>
              </defs>
              <rect width="320" height="120" rx="8" fill="url(#g)"/>
              <text x="160" y="72" font-size="30" fill="#7ee0c0" text-anchor="middle" font-family="sans-serif">SVG 探针</text>
            </svg>
            """);
        // 大图与替换图：钉住行高必须使用实际显示尺寸，且同一编辑块换 URL 后不能复用旧位图。
        var largePngPath = System.IO.Path.Combine(output, "probe-large.png");
        var smallPngPath = System.IO.Path.Combine(output, "probe-small.png");
        using (var bitmap = new WriteableBitmap(new PixelSize(1600, 1200), new Vector(96, 96), global::Avalonia.Platform.PixelFormat.Bgra8888))
        using (var stream = System.IO.File.Create(largePngPath)) bitmap.Save(stream);
        using (var bitmap = new WriteableBitmap(new PixelSize(320, 160), new Vector(96, 96), global::Avalonia.Platform.PixelFormat.Bgra8888))
        using (var stream = System.IO.File.Create(smallPngPath)) bitmap.Save(stream);

        var docPath = System.IO.Path.Combine(output, "svg-overlap-probe.md");
        System.IO.File.WriteAllText(docPath, """
            # SVG 与点击重叠探针

            第一段正文，点击后进入行内编辑，编辑框应成为块内唯一可见文本面。

            ![封面](probe-cover.svg)

            ![大图](probe-large.png)

            第二段正文紧随图片块之后，验证跨过图片块的常驻编辑不串位。

            ## 二级标题段落

            标题之后的正文段落，多块同时常驻编辑时显示面必须保持隐身。

            - 列表项甲
            - 列表项乙
            """);
        Pump(vm.OpenStartupDocumentAsync([docPath]));

        // ================= Part A：阅读面 SVG（MarkdownImage 光栅化管线）=================
        vm.Workbench.SelectLayout("read");
        Render(); Thread.Sleep(500); Render();
        var rendering = window.Workspace.GetVisualDescendants()
            .FirstOrDefault(c => c.GetType().Name == "MarkdownPreviewView");
        Check(rendering is not null, "Read layout host found");
        var mdImages = rendering!.GetVisualDescendants()
            .OfType<CodeWF.Avalonia.Markdown.Controls.MarkdownImage>().ToList();
        Check(mdImages.Count >= 1, "MarkdownImage control present in read layout: " + mdImages.Count);
        var loadDeadline = DateTime.UtcNow.AddSeconds(15);
        var loaded = false;
        var fallbackShown = false;
        while (DateTime.UtcNow < loadDeadline)
        {
            Render();
            var images = mdImages.SelectMany(i => i.GetVisualDescendants().OfType<Image>()).ToList();
            loaded = images.Any(img => img.Source is not null);
            fallbackShown = mdImages.SelectMany(i => i.GetVisualDescendants().OfType<Border>())
                .Any(b => b.Classes.Contains("MdImageFallback"));
            if (loaded || fallbackShown) break;
            Thread.Sleep(200);
        }
        Console.WriteLine($"read svg: loaded={loaded} fallback={fallbackShown}");
        Shot("svg-read");
        Check(loaded && !fallbackShown, "Read layout rasterizes the local SVG into an image source");

        // ================= Part B：即时编辑 SVG（行内叠绘管线）=================
        vm.Workbench.SelectLayout("instant");
        Render(); Thread.Sleep(400); Render();
        var live = window.Workspace.GetVisualDescendants()
            .FirstOrDefault(c => c.GetType().Name == "MarkdownInstantView");
        Check(live is not null, "Instant view found");
        Control[] BlockViews() => live!.GetVisualDescendants()
            .Where(c => c.GetType().Name == "MarkdownBlockView").OfType<Control>().ToArray();
        var imageBlock = BlockViews().FirstOrDefault(b => b.GetVisualDescendants().OfType<TextBox>()
            .Any(box => (box.Text ?? "").Contains("![封面]", System.StringComparison.Ordinal)));
        Check(imageBlock is not null, "Image paragraph block found");
        var imgBlock = imageBlock!;
        var imageGlyph = imgBlock.TranslatePoint(new Point(30, imgBlock.Bounds.Height / 2), window)
            ?? throw new InvalidOperationException("Image block unmapped");
        window.MouseMove(imageGlyph, RawInputModifiers.None); Render();
        window.MouseDown(imageGlyph, MouseButton.Left); Render();
        window.MouseUp(imageGlyph, MouseButton.Left); Render();
        Thread.Sleep(300); Render();
        // P1.5 同引擎排版：行内图片不再走 MarkdownInlinePresenter 叠绘，改由
        // IncrementalTextPresenter 内嵌绘制（ResolvedImage 非空 + 占位矩形存在）。
        var inlinePresenter = imgBlock.GetVisualDescendants()
            .FirstOrDefault(p => p.GetType().Name == "IncrementalTextPresenter");
        if (inlinePresenter is CodeWF.Avalonia.Markdown.Editor.Controls.Wysiwyg.IncrementalTextPresenter incremental)
        {
            var resolved = incremental.ResolvedImage;
            var rect = incremental.GetImagePlaceholderRect();
            var urlDump = incremental.ImageUrl;
            var baseDump = incremental.ImageBasePath;
            Shot("svg-instant");
            Console.WriteLine($"  P1.5 ImageUrl='{urlDump}' ImageBasePath='{baseDump}' resolved={(resolved is not null ? "ok" : "null")} rect={rect?.Width:0}x{rect?.Height:0}");
            Check(resolved is not null && rect is { Width: > 50 },
                $"Instant editor embeds the local SVG inline (url='{urlDump}' bitmap={(resolved is not null ? "ok" : "null")}, rect={rect?.Width:0}x{rect?.Height:0})");
        }
        else
        {
            // 旧路径回退兼容（MarkdownInlinePresenter 叠绘）：保留旧断言
            var legacyPresenter = imgBlock.GetVisualDescendants()
                .FirstOrDefault(p => p.GetType().Name == "MarkdownInlinePresenter");
            var overlays = legacyPresenter?.GetType()
                .GetField("_imageOverlays", System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance)?
                .GetValue(legacyPresenter) as System.Collections.IEnumerable;
            var overlayCount = overlays is { } list ? list.Cast<object>().Count() : 0;
            Shot("svg-instant");
            Check(overlayCount >= 1, "Instant editor resolves the local SVG into overlay geometry: " + overlayCount);
        }

        // ================= Part B2：大图行框与替换图片缓存 =================
        var largeBlock = BlockViews().FirstOrDefault(b => b.GetVisualDescendants().OfType<TextBox>()
            .Any(box => (box.Text ?? "").Contains("![大图]", StringComparison.Ordinal)));
        Check(largeBlock is not null, "Large inline image paragraph block found");
        var largeImageBlock = largeBlock!;
        largeImageBlock.BringIntoView();
        Render();
        var largePoint = largeImageBlock.TranslatePoint(new Point(30, largeImageBlock.Bounds.Height / 2), window)
            ?? throw new InvalidOperationException("Large image block unmapped");
        window.MouseMove(largePoint, RawInputModifiers.None);
        window.MouseDown(largePoint, MouseButton.Left);
        window.MouseUp(largePoint, MouseButton.Left);
        var largePresenter = largeImageBlock.GetVisualDescendants()
            .OfType<CodeWF.Avalonia.Markdown.Editor.Controls.Wysiwyg.IncrementalTextPresenter>().FirstOrDefault();
        var largeDeadline = DateTime.UtcNow.AddSeconds(8);
        while (DateTime.UtcNow < largeDeadline
            && (largePresenter?.ResolvedImage is null || largePresenter.GetImagePlaceholderRect() is null))
        {
            Render();
            largePresenter = largeImageBlock.GetVisualDescendants()
                .OfType<CodeWF.Avalonia.Markdown.Editor.Controls.Wysiwyg.IncrementalTextPresenter>().FirstOrDefault();
            Thread.Sleep(20);
        }
        var largeRect = largePresenter?.GetImagePlaceholderRect();
        var largeGeometryValid = largeRect is { } geometry
            && geometry.Width > 100
            && geometry.Width <= largeImageBlock.Bounds.Width + 1
            && geometry.Height < 1200
            && geometry.Top < 1;
        Check(largePresenter?.ResolvedImage?.PixelSize.Width == 1600 && largeGeometryValid,
            $"Large inline image uses constrained line metrics and overlay geometry: block={largeImageBlock.Bounds}, rect={largeRect}");

        var largeEditor = largeImageBlock.GetVisualDescendants().OfType<TextBox>()
            .First(box => (box.Text ?? "").Contains("![大图]", StringComparison.Ordinal));
        largeEditor.Text = "![替换](probe-small.png)";
        largeDeadline = DateTime.UtcNow.AddSeconds(8);
        while (DateTime.UtcNow < largeDeadline && largePresenter?.ResolvedImage?.PixelSize.Width != 320)
        {
            Render();
            largePresenter = largeImageBlock.GetVisualDescendants()
                .OfType<CodeWF.Avalonia.Markdown.Editor.Controls.Wysiwyg.IncrementalTextPresenter>().FirstOrDefault();
            Thread.Sleep(20);
        }
        Check(largePresenter?.ResolvedImage?.PixelSize.Width == 320,
            "Replacing an inline image reloads the new bitmap instead of reusing the previous image");

        // ================= Part C：点击段落不重叠（编辑框=块内唯一可见文本面）=================
        // 结构对照真机文章：段落 / 图片块 / 段落 / 标题 / 正文 / 列表。
        void ClickGlyph(Control block)
        {
            var point = block.TranslatePoint(new Point(40, block.Bounds.Height / 2), window)
                ?? throw new InvalidOperationException("Block unmapped: " + block.Bounds);
            window.MouseMove(point, RawInputModifiers.None); Render();
            window.MouseDown(point, MouseButton.Left); Render();
            window.MouseUp(point, MouseButton.Left); Render();
            Thread.Sleep(150); Render();
        }
        static System.Reflection.FieldInfo FieldOf(Control block, string name) =>
            block.GetType().GetField(name, System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance)
                ?? throw new InvalidOperationException("Field missing: " + name);
        // 断言：块处于行内编辑时，_layer 中除编辑层外的显示面全部隐身，且编辑框宽度非初帧回退窄框。
        void AssertNoOverlap(Control block, string label)
        {
            var editing = (bool)FieldOf(block, "_editing").GetValue(block)!;
            var inlineEditing = (bool?)FieldOf(block, "_inlineEditing")?.GetValue(block);
            if (!editing || inlineEditing != true) return; // 未编辑或 source-overlay 形态（frontmatter/代码覆盖，显示面可见属设计）不在此断言范围
            var layer = (Panel)FieldOf(block, "_layer").GetValue(block)!;
            var editingLayer = (Control)FieldOf(block, "_editingLayer").GetValue(block)!;
            var editor = (Control)FieldOf(block, "_editor").GetValue(block)!;
            foreach (var child in layer.Children)
            {
                if (ReferenceEquals(child, editingLayer)) continue;
                Check(child.Opacity < 0.5, $"{label}: display surface hidden while editing (opacity={child.Opacity})");
            }
            Check(editor.Bounds.Width > 300 || editor.Bounds.Width >= layer.Bounds.Width - 60,
                $"{label}: editor width not stuck at the first-frame fallback (width={editor.Bounds.Width}, layer={layer.Bounds.Width})");
        }

        var textBlocks = BlockViews()
            .Where(b => b.GetVisualDescendants().OfType<TextBox>()
                .Any(box => (box.Text ?? "").Length > 4 && !(box.Text ?? "").Contains("![", System.StringComparison.Ordinal)))
            .Where(b => b.TranslatePoint(default, window)?.Y is > 0 and < 900)
            .OrderBy(b => b.TranslatePoint(default, window)!.Value.Y)
            .ToList();
        Check(textBlocks.Count >= 4, "Enough text blocks below the title: " + textBlocks.Count);
        var paraA = textBlocks[0]!;
        var paraB = textBlocks[1]!;
        var heading = textBlocks[2]!;
        var paraC = textBlocks[3]!;

        ClickGlyph(paraA);
        Shot("overlap-click-A");
        AssertNoOverlap(paraA, "A");
        ClickGlyph(paraB);
        Shot("overlap-click-B");
        AssertNoOverlap(paraA, "A (after B click)");
        AssertNoOverlap(paraB, "B");
        ClickGlyph(heading);
        ClickGlyph(paraC);
        Shot("overlap-click-multi");
        AssertNoOverlap(paraA, "A (multi)");
        AssertNoOverlap(paraB, "B (multi)");
        AssertNoOverlap(heading, "heading (multi)");
        AssertNoOverlap(paraC, "C (multi)");

        // 跨图片块的回访（先讲基础场景：点 A 再点 B 后回 A）不复活任何显示面。
        ClickGlyph(paraA);
        Shot("overlap-click-return");
        AssertNoOverlap(paraA, "A (return)");
        AssertNoOverlap(paraB, "B (after A return)");

        // ================= Part D：真实文章复现（可选，args[2] = 文章路径）=================
        // 用真机反馈的原始素材（1920×1080 封面 SVG + 长段落）驱动同一组断言。
        var realArticle = VerificationVexApp.ProbeArticlePath;
        if (!string.IsNullOrWhiteSpace(realArticle) && System.IO.File.Exists(realArticle))
        {
            Console.WriteLine("real article: " + realArticle);
            Pump(vm.OpenPathAsync(realArticle));
            vm.Workbench.SelectLayout("instant");
            Render(); Thread.Sleep(500); Render();
            var realBlocks = BlockViews()
                .Where(b => b.GetVisualDescendants().OfType<TextBox>()
                    .Any(box => (box.Text ?? "").Length > 10 && !(box.Text ?? "").Contains("![", System.StringComparison.Ordinal)))
                .Where(b => b.TranslatePoint(default, window)?.Y is > 0 and < 860)
                .OrderBy(b => b.TranslatePoint(default, window)!.Value.Y)
                .ToList();
            Console.WriteLine("real visible text blocks: " + realBlocks.Count);
            for (var i = 0; i < Math.Min(realBlocks.Count, 3); i++)
            {
                ClickGlyph(realBlocks[i]);
                Shot("overlap-real-click-" + (i + 1));
            }
            for (var i = 0; i < Math.Min(realBlocks.Count, 3); i++)
            {
                AssertNoOverlap(realBlocks[i], "real#" + i);
            }
            // 图片块本身：SVG 修复后点击应保留叠绘（光标不在图片区间时）。
            var realImageBlock = BlockViews().FirstOrDefault(b => b.GetVisualDescendants().OfType<TextBox>()
                .Any(box => (box.Text ?? "").Contains("![封面]", System.StringComparison.Ordinal)));
            if (realImageBlock is { } found)
            {
                var visibleTop = found.TranslatePoint(default, window)?.Y ?? -1;
                Console.WriteLine($"real image block bounds={found.Bounds.Width}x{found.Bounds.Height} y={visibleTop}");
                if (visibleTop is > 0 and < 860)
                {
                    ClickGlyph(found);
                    Shot("overlap-real-image");
                }
            }
        }
        // ================= Part E：真实封面 SVG 的阅读面复现（素材覆盖：args[3]）=================
        var coverSvg = VerificationVexApp.ProbeCoverPath;
        if (!string.IsNullOrWhiteSpace(coverSvg) && System.IO.File.Exists(coverSvg))
        {
            Console.WriteLine("cover svg: " + coverSvg);
            var coverDoc = System.IO.Path.Combine(output, "cover-read-probe.md");
            // 复现真机形态：封面行与后续文字无空行（软换行）= 段内行内图片，非独立图片块。
            // 行内 PNG 作对照：区分「行内图片全线 0 尺寸」与「SVG 解码时序特有」。
            var pngPath = System.IO.Path.Combine(output, "inline-probe.png");
            using (var bitmap = new RenderTargetBitmap(new PixelSize(320, 120)))
            {
                using (var ctx = bitmap.CreateDrawingContext())
                    ctx.FillRectangle(Avalonia.Media.Brushes.SlateBlue, new Rect(0, 0, 320, 120));
                bitmap.Save(pngPath);
            }
            System.IO.File.WriteAllText(coverDoc,
                "# 封面阅读探针\n\n![封面](" + System.IO.Path.GetFileName(coverSvg) + ")\n紧跟段落文字验证行内图片渲染。\n\n![行内PNG](" + System.IO.Path.GetFileName(pngPath) + ")\n行内PNG对照段落。\n\n独立成段的对照图片：\n\n![独立](" + System.IO.Path.GetFileName(coverSvg) + ")\n");
            System.IO.File.Copy(coverSvg, System.IO.Path.Combine(output, System.IO.Path.GetFileName(coverSvg)), true);
            Pump(vm.OpenPathAsync(coverDoc));
            vm.Workbench.SelectLayout("read");
            Render(); Thread.Sleep(600); Render();
            var readNow = window.Workspace.GetVisualDescendants()
                .FirstOrDefault(c => c.GetType().Name == "MarkdownPreviewView");
            var coverImages = readNow!.GetVisualDescendants()
                .OfType<CodeWF.Avalonia.Markdown.Controls.MarkdownImage>().ToList();
            Check(coverImages.Count >= 3, "Cover MarkdownImage present (inline svg/png + standalone): " + coverImages.Count);
            var coverLoaded = false;
            var coverDeadline = DateTime.UtcNow.AddSeconds(15);
            while (DateTime.UtcNow < coverDeadline)
            {
                Render();
                var sources = coverImages.SelectMany(i => i.GetVisualDescendants().OfType<Image>())
                    .ToList();
                coverLoaded = sources.Any(img => img.Source is not null && img.Bounds.Height > 20);
                if (coverLoaded) break;
                Thread.Sleep(200);
            }
            var coverBounds = coverImages.Select(i => (H: i.Bounds.Height, W: i.Bounds.Width, Alt: i.AltText ?? "?")).ToList();
            Console.WriteLine("cover read: loaded=" + coverLoaded + " bounds=" + string.Join(",", coverBounds.Select(b => $"{b.Alt}:{b.W:0}x{b.H:0}")));
            Shot("cover-read");
            Check(coverBounds.All(b => b.H > 20),
                "All inline and standalone images render with real height: " + string.Join(",", coverBounds.Select(b => $"{b.Alt}:{b.W:0}x{b.H:0}")));
        }
        Console.WriteLine("SVG overlap verification PASS");
    }
}
