using System.Diagnostics;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Controls.Primitives;
using Avalonia.Headless;
using Avalonia.Input;
using Avalonia.Layout;
using Avalonia.Media;
using Avalonia.Threading;
using Avalonia.VisualTree;
using SixLabors.ImageSharp.PixelFormats;
using SixLabors.ImageSharp.Processing;
using Vex.Modules.Shell.ViewModels;
using Vex.Modules.Shell.Views;
using Vex.Modules.Workspace.Views;



namespace UiVerification;

internal static class ScrollDragGifRecorder
{
    private const int StepsPerDirection = 12;

    public static void Run(MainWindow window, MainWindowViewModel vm, string output, string path)
    {
        void Check(bool condition, string message)
        {
            if (!condition) throw new InvalidOperationException(message);
            Console.WriteLine("PASS " + message);
        }
        void Frame()
        {
            Dispatcher.UIThread.RunJobs();
            window.UpdateLayout();
            AvaloniaHeadlessPlatform.ForceRenderTimerTick();
        }
        bool WaitReady(Func<bool> ready, string stage)
        {
            var deadline = Stopwatch.StartNew();
            do
            {
                Frame();
                if (ready()) return true;
                if (deadline.Elapsed.TotalSeconds > 120) return false;
                Thread.Sleep(5);
            } while (true);
        }

        if (!File.Exists(path)) throw new FileNotFoundException("Pass a large Markdown document as the third argument.", path);

        
        window.Width = 1280;
        window.Height = 860;
        vm.Appearance.SelectThemeByKey("light");

        var preview = window.Workspace.FindControl<MarkdownPreviewView>("PreviewGuideTarget")!;
        var viewer = preview.FindControl<CodeWF.Avalonia.Markdown.Controls.MarkdownViewer>("PreviewMarkdownViewer")!;

        Frame();
        Check(vm.OpenPathAsync(path) is { } openTask && WaitReady(() => openTask.IsCompleted, "open"), "Sample document opens");
        vm.Workbench.SelectLayout("read"); Frame();

        var panel = viewer.GetVisualDescendants().OfType<CodeWF.Avalonia.Markdown.Controls.WindowedStackPanel>().Single();
        var scroll = preview.FindControl<ScrollViewer>("PreviewScrollViewer")!;
        Check(WaitReady(
                () => viewer.CurrentModel.Source == vm.Markdown && scroll.Extent.Height > scroll.Viewport.Height * 2
                    && ViewportCovered(panel, scroll),
                "first viewport"),
            "First viewport fully covered before dragging");
        Check(panel.IsVirtualizing && panel.RealizedItemCount < panel.ItemCount,
            $"Reading pane is virtualizing on the sample: {panel.RealizedItemCount}/{panel.ItemCount}");

        
        var badgeText = new TextBlock
        {
            Foreground = Brushes.White,
            FontSize = 13,
            FontWeight = FontWeight.SemiBold,
        };
        var badge = new Border
        {
            Background = new SolidColorBrush(Color.Parse("#D91F2328")),
            CornerRadius = new CornerRadius(6),
            Padding = new Thickness(10, 5),
            HorizontalAlignment = HorizontalAlignment.Right,
            VerticalAlignment = VerticalAlignment.Top,
            Margin = new Thickness(0, 12, 26, 0),
            IsHitTestVisible = false,
            Child = badgeText,
        };
        if (preview.Content is Grid rootGrid)
        {
            Grid.SetRow(badge, 1);
            rootGrid.Children.Add(badge);
        }
        else
        {
            throw new InvalidOperationException("阅读窗格根不是 Grid，读数角标无处安放");
        }

        void UpdateBadge()
        {
            var maximum = Math.Max(1, scroll.Extent.Height - scroll.Viewport.Height);
            var percent = Math.Clamp(scroll.Offset.Y / maximum * 100, 0, 100);
            badgeText.Text = $"已物化 {panel.RealizedItemCount} / {panel.ItemCount} 块 · 位置 {percent:F0}%";
        }

        
        var scrollOrigin = scroll.TranslatePoint(default, window)!.Value;
        var viewerOrigin = viewer.TranslatePoint(default, window)!.Value;
        var crop = new PixelRect(
            (int)Math.Floor(Math.Max(scrollOrigin.X, viewerOrigin.X - 16)),
            (int)Math.Floor(scrollOrigin.Y),
            (int)Math.Ceiling(scrollOrigin.X + scroll.Bounds.Width - Math.Max(scrollOrigin.X, viewerOrigin.X - 16)),
            (int)Math.Ceiling(scroll.Bounds.Height));

        var folder = Path.Combine(output, "record-scroll", "frames");
        Directory.CreateDirectory(folder);
        foreach (var stale in Directory.EnumerateFiles(folder, "*.png"))
        {
            File.Delete(stale);
        }

        var frames = new List<string>();
        var realizedTrail = new List<int>();
        void Capture()
        {
            UpdateBadge();
            Frame();
            using var bitmap = window.CaptureRenderedFrame() ?? throw new InvalidOperationException("演示帧缺失");
            using var png = new MemoryStream();
            bitmap.Save(png);
            png.Position = 0;
            using var image = SixLabors.ImageSharp.Image.Load<Rgba32>(png);
            
            var scaleX = (double)bitmap.PixelSize.Width / window.Bounds.Width;
            var scaleY = (double)bitmap.PixelSize.Height / window.Bounds.Height;
            var pixelLeft = (int)Math.Floor(crop.X * scaleX);
            var pixelTop = (int)Math.Floor(crop.Y * scaleY);
            var pixelCrop = new SixLabors.ImageSharp.Rectangle(
                pixelLeft, pixelTop,
                Math.Min((int)Math.Floor(crop.Width * scaleX), image.Width - pixelLeft),
                Math.Min((int)Math.Floor(crop.Height * scaleY), image.Height - pixelTop));
            image.Mutate(ctx => ctx.Crop(pixelCrop));
            var file = Path.Combine(folder, $"{frames.Count:D3}.png");
            using var fileStream = File.Create(file);
            image.Save(fileStream, new SixLabors.ImageSharp.Formats.Png.PngEncoder());
            frames.Add(file);
            realizedTrail.Add(panel.RealizedItemCount);
        }

        void Idle(int framesToHold)
        {
            for (var i = 0; i < framesToHold; i++)
            {
                Frame();
                Capture();
            }
        }

        var bar = scroll.GetVisualDescendants().OfType<ScrollBar>()
            .First(b => b.Orientation == Orientation.Vertical && b.IsEffectivelyVisible);
        var thumb = bar.GetVisualDescendants().OfType<Thumb>().First();
        scroll.Offset = default; Frame();
        Idle(3);

        
        
        var firstPassHeights = Enumerable.Range(0, panel.ItemCount).Select(panel.GetItemHeight).ToArray();
        var extentTrail = new List<double>();
        var offsetTrail = new List<double>();
        Point ThumbCenter() => thumb.TranslatePoint(new Point(thumb.Bounds.Width / 2, thumb.Bounds.Height / 2), window)!.Value;
        void DragStep(Point to)
        {
            window.MouseMove(to, RawInputModifiers.LeftMouseButton);
            Capture();
            extentTrail.Add(scroll.Extent.Height);
            offsetTrail.Add(scroll.Offset.Y);
        }

        var trackTop = bar.TranslatePoint(new Point(bar.Bounds.Width / 2, 2), window)!.Value;
        var trackBottom = bar.TranslatePoint(new Point(bar.Bounds.Width / 2, bar.Bounds.Height - 2), window)!.Value;

        
        var from = ThumbCenter();
        window.MouseDown(from, MouseButton.Left); Frame();
        var lastPoint = from;
        for (var step = 1; step <= StepsPerDirection; step++)
        {
            lastPoint = from + (trackBottom - from) * (step / (double)StepsPerDirection);
            DragStep(lastPoint);
        }
        window.MouseUp(lastPoint, MouseButton.Left); Frame();
        trackTop = bar.TranslatePoint(new Point(bar.Bounds.Width / 2, 2), window)!.Value;

        
        
        window.MouseDown(ThumbCenter(), MouseButton.Left); Frame();
        for (var step = 1; step <= StepsPerDirection; step++)
        {
            var range = Math.Max(1, scroll.Extent.Height - scroll.Viewport.Height);
            var targetOffset = range * (1 - step / (double)StepsPerDirection);
            var trackLength = Math.Max(1, bar.Bounds.Height - thumb.Bounds.Height);
            var move = (targetOffset - scroll.Offset.Y) / range * trackLength;
            DragStep(ThumbCenter() + new Vector(0, move));
        }

        
        
        DragStep(trackTop + new Vector(0, -thumb.Bounds.Height));
        window.MouseUp(ThumbCenter(), MouseButton.Left);
        Idle(3);

        var target = Path.Combine(output, "record-scroll", "fast-drag.gif");
        DemoGifRecorder.EncodeGif(frames, target);
        Console.WriteLine($"GIF {target} frames={frames.Count} size={new FileInfo(target).Length / 1024}KB " +
            $"crop={crop.Width}x{crop.Height} realizedTrail={string.Join(',', realizedTrail)}");
        Console.WriteLine($"EXTENT trail={string.Join(',', extentTrail.Select(v => v.ToString("F0")))}");
        Console.WriteLine($"OFFSET trail={string.Join(',', offsetTrail.Select(v => v.ToString("F0")))}");
        foreach (var gap in Enumerable.Range(0, panel.ItemCount)
                     .Where(panel.IsItemMeasured)
                     .Select(i => (Index: i, Before: firstPassHeights[i], After: panel.GetItemHeight(i)))
                     .OrderByDescending(item => Math.Abs(item.After - item.Before))
                     .Take(3))
        {
            var block = viewer.CurrentModel.Blocks[gap.Index];
            var sourceChars = Math.Max(0, block.SourceSpan.End - block.SourceSpan.Start);
            Console.WriteLine($"ESTIMATE GAP block#{gap.Index} kind={block.Kind} sourceChars={sourceChars:N0} " +
                $"firstPass={gap.Before:F0} measured={gap.After:F0}");
        }
        Check(realizedTrail.Max() < panel.ItemCount,
            $"Fast dragging keeps the realized set windowed throughout (max={realizedTrail.Max()}/{panel.ItemCount})");
        Check(ViewportCovered(panel, scroll), "Viewport fully covered after fast drag");
        Check(scroll.Offset.Y <= 1, $"Drag back lands on the document top (offset={scroll.Offset.Y:F0})");
    }

        private static bool ViewportCovered(CodeWF.Avalonia.Markdown.Controls.WindowedStackPanel panel, ScrollViewer scroll)
    {
        if (scroll.Viewport.Height <= 0 || panel.ItemCount == 0) return false;
        var viewportTop = scroll.Offset.Y;
        var viewportBottom = viewportTop + scroll.Viewport.Height;
        for (var index = 0; index < panel.ItemCount; index++)
        {
            if (!panel.TryGetItemTop(index, out var top)) return false;
            if (top + panel.GetItemHeight(index) <= viewportTop || top >= viewportBottom) continue;
            var realized = panel.GetRealizedItem(index);
            if (realized is null) return false;
            if (realized is Decorator { Child: null }) return false;
        }

        return true;
    }
}
