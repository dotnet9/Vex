using Avalonia;
using Avalonia.Controls;
using Avalonia.Controls.Primitives;
using Avalonia.Controls.Presenters;
using Avalonia.Headless;
using Avalonia.Input;
using Avalonia.Media;
using Avalonia.Media.Imaging;
using Avalonia.Threading;
using Avalonia.VisualTree;
using SkiaSharp;
using Vex.Modules.Shell.ViewModels;
using Vex.Modules.Shell.Views;

internal static class ButtonStateProbe
{
    public static void Run(VerificationVexApp app, MainWindow window, string output)
    {
        void Check([System.Diagnostics.CodeAnalysis.DoesNotReturnIf(false)] bool value, string message)
        {
            if (!value) throw new InvalidOperationException(message);
            Console.WriteLine("PASS " + message);
        }
        void Render()
        {
            Dispatcher.UIThread.RunJobs();
            window.UpdateLayout();
            Dispatcher.UIThread.RunJobs();
        }
        Color Token(string key)
        {
            if (!Application.Current!.TryGetResource(key, window.ActualThemeVariant, out var resource))
                throw new InvalidOperationException("Missing token resource: " + key);
            return ((ISolidColorBrush)resource!).Color;
        }
        bool Close(SKColor pixel, Color want, int tolerance = 10)
            => Math.Abs(pixel.Red - want.R) <= tolerance && Math.Abs(pixel.Green - want.G) <= tolerance && Math.Abs(pixel.Blue - want.B) <= tolerance;

        var hover = Token("VexHoverBrush");
        var pressed = Token("VexPressedBrush");
        var accent = Token("VexAccentBrush");
        var value = Token("VexValueBrush");
        window.Width = 1280; window.Height = 800; Render();

        SKBitmap Raster()
        {
            var frame = new RenderTargetBitmap(new PixelSize((int)window.Bounds.Width, (int)window.Bounds.Height));
            frame.Render(window);
            using var stream = new MemoryStream();
            frame.Save(stream);
            return SKBitmap.Decode(stream.ToArray())!;
        }
        Rect Box(Control target)
        {
            var origin = target.TranslatePoint(default, window)!.Value;
            return new Rect(origin, target.Bounds.Size);
        }
        
        (int AccentPixels, int TopRow, int BottomRow) AccentRows(SKBitmap raster, Rect box, int tolerance = 26)
        {
            var count = 0;
            var top = int.MaxValue;
            var bottom = int.MinValue;
            for (var y = (int)box.Y; y < box.Bottom; y++)
            for (var x = (int)box.X; x < box.Right; x++)
            {
                if (!Close(raster.GetPixel(x, y), accent, tolerance)) continue;
                count++;
                if (y < top) top = y;
                if (y > bottom) bottom = y;
            }
            return (count, top, bottom);
        }
        int CountColor(SKBitmap raster, Rect box, Color want, int tolerance = 6)
        {
            var count = 0;
            for (var y = (int)box.Y; y < box.Bottom; y++)
            for (var x = (int)box.X; x < box.Right; x++)
                if (Close(raster.GetPixel(x, y), want, tolerance)) count++;
            return count;
        }
        bool Same(Color pixel, Color want, int tolerance = 10)
            => Math.Abs(pixel.R - want.R) <= tolerance && Math.Abs(pixel.G - want.G) <= tolerance && Math.Abs(pixel.B - want.B) <= tolerance;
        ContentPresenter? Presenter(Control target) => target.GetVisualDescendants().OfType<ContentPresenter>()
            .FirstOrDefault(c => c.Name == "PART_ContentPresenter");
        Color PresenterColor(Button target) => ((ISolidColorBrush)Presenter(target)!.Background!).Color;
        void MoveAway() { window.MouseMove(new Point(6, 6), RawInputModifiers.None); Render(); }

        var vm = (MainWindowViewModel)window.DataContext!;

        
        var filesTool = window.GetVisualDescendants().OfType<Button>()
            .Single(b => b.IsEffectivelyVisible && b.Name == "FilesSortButton");
        var filesBox = Box(filesTool);
        Check(filesBox.Width == 26 && filesBox.Height == 26,
            "Icon state probe targets the 26px footer tool, not the search clear action");
        MoveAway();
        using var idleRaster = Raster();
        var idleAccent = AccentRows(idleRaster, filesBox, tolerance: 6);
        var idleBackground = PresenterColor(filesTool);
        Check(!filesTool.Classes.Contains(":pointerover") && idleAccent.AccentPixels == 0 && idleBackground.A == 0,
            $"Idle icon button paints no accent glyph and no hover plate (accent pixels={idleAccent.AccentPixels}, plate=#{idleBackground.ToString()})");

        var center = new Point(filesBox.X + filesBox.Width / 2, filesBox.Y + filesBox.Height / 2);
        window.MouseMove(center, RawInputModifiers.None); Render();
        using var hoverRaster = Raster();
        var hoverAccent = AccentRows(hoverRaster, filesBox);
        var glyph = filesTool.GetVisualDescendants().OfType<Avalonia.Controls.Shapes.Path>().Single();
        Check(filesTool.Classes.Contains(":pointerover")
            && Same(PresenterColor(filesTool), hover)
            && Same(((ISolidColorBrush)filesTool.Foreground!).Color, accent)
            && glyph.Fill is ISolidColorBrush fill && Same(fill.Color, accent)
            && hoverAccent.AccentPixels > 0,
            $"Hover takes the prototype grey plate plus accent stroke: plate=#{PresenterColor(filesTool)} (want #{hover}), foreground=#{((ISolidColorBrush)filesTool.Foreground!).Color} (want #{accent}), accent pixels={hoverAccent.AccentPixels}");
        var hoverPressedPixels = CountColor(hoverRaster, filesBox, pressed, tolerance: 2);
        Check(hoverPressedPixels < 8,
            $"Hover plate stays clear of the pressed tint (pixels={hoverPressedPixels}, pressed=#{pressed})");

        window.MouseDown(center, MouseButton.Left); Render();
        using var pressRaster = Raster();
        using (var encodedPress = pressRaster.Encode(SKEncodedImageFormat.Png, 100))
            File.WriteAllBytes(Path.Combine(output, "button-state-icon-pressed.png"), encodedPress.ToArray());
        
        
        var pressAccent = AccentRows(pressRaster, new Rect(filesBox.X, filesBox.Y + 1, filesBox.Width, filesBox.Height));
        Check(filesTool.Classes.Contains(":pressed") && Same(PresenterColor(filesTool), pressed),
            $"Press swaps the plate to the accent-derived pressed tint: #{PresenterColor(filesTool)} (want #{pressed})");
        Check(filesTool.RenderTransform is TranslateTransform lift && Math.Abs(lift.Y - 1) < 0.01,
            "Press carries the prototype 1px translate on the button itself");
        Check(pressAccent.TopRow == hoverAccent.TopRow + 1 && pressAccent.BottomRow == hoverAccent.BottomRow + 1,
            $"Pressed glyph really sits one pixel lower on the raster: rows {hoverAccent.TopRow}-{hoverAccent.BottomRow} to {pressAccent.TopRow}-{pressAccent.BottomRow}");
        window.MouseMove(new Point(6, 6), RawInputModifiers.None);
        window.MouseUp(new Point(6, 6), MouseButton.Left);
        MoveAway();

        
        var quiet = window.GetVisualDescendants().OfType<Button>()
            .First(b => b.IsEffectivelyVisible && b.Classes.Contains("wb-quiet"));
        var quietBox = Box(quiet);
        var quietCenter = new Point(quietBox.X + quietBox.Width / 2, quietBox.Y + quietBox.Height / 2);
        MoveAway();
        var quietIdle = ((ISolidColorBrush)quiet.Foreground!).Color;
        window.MouseMove(quietCenter, RawInputModifiers.None); Render();
        var quietHover = ((ISolidColorBrush)quiet.Foreground!).Color;
        Check(quietHover == value && quietIdle != value,
            $"Toolbar button text brightens from muted to body colour on hover: #{quietIdle} to #{quietHover}");
        window.MouseDown(quietCenter, MouseButton.Left); Render();
        Check(quiet.Classes.Contains(":pressed") && quiet.RenderTransform is TranslateTransform,
            "Toolbar button presses with the same 1px lift");
        window.MouseUp(quietCenter, MouseButton.Left);
        MoveAway();

        
        var checkedToggle = window.GetVisualDescendants().OfType<ToggleButton>()
            .FirstOrDefault(t => t.IsEffectivelyVisible && t.IsChecked == true && t.Classes.Contains("wb-quiet"));
        if (checkedToggle is not null)
        {
            var checkedBox = Box(checkedToggle);
            var checkedCenter = new Point(checkedBox.X + checkedBox.Width / 2, checkedBox.Y + checkedBox.Height / 2);
            window.MouseMove(checkedCenter, RawInputModifiers.None);
            window.MouseDown(checkedCenter, MouseButton.Left); Render();
            var plate = ((ISolidColorBrush)Presenter(checkedToggle)!.Background!).Color;
            var soft = Token("VexAccentSoftBrush");
            Check(Same(plate, soft, 8),
                $"Checked tool stays on the accent-soft plate while pressed: #{plate} (want #{soft})");
            window.MouseUp(checkedCenter, MouseButton.Left);
            MoveAway();
        }

        
        var overlayTask = app.Resolve<Vex.Modules.Shell.Services.IShellOverlayService>()
            .ShowMcpSettingsAsync(app.Resolve<McpSettingsViewModel>());
        var deadline = DateTime.UtcNow.AddSeconds(10);
        McpSettingsOverlayView? mcp = null;
        while (mcp is null && DateTime.UtcNow <= deadline)
        {
            Render();
            mcp = window.GetVisualDescendants().OfType<McpSettingsOverlayView>().FirstOrDefault(v => v.IsEffectivelyVisible);
            if (mcp is null) Thread.Sleep(20);
        }
        var primary = mcp!.GetVisualDescendants().OfType<Button>().First(b => b.IsEffectivelyVisible && b.Classes.Contains("primary"));
        var primaryBox = Box(primary);
        var primaryCenter = new Point(primaryBox.X + primaryBox.Width / 2, primaryBox.Y + primaryBox.Height / 2);
        
        
        int Closeness(SKBitmap raster, double x, double y)
        {
            var c = raster.GetPixel((int)Math.Round(x), (int)Math.Round(y));
            return 765 - (Math.Abs(c.Red - accent.R) + Math.Abs(c.Green - accent.G) + Math.Abs(c.Blue - accent.B));
        }
        MoveAway();
        
        
        var halo = primary.GetVisualDescendants().OfType<Border>().FirstOrDefault(b => b.Name == "PART_Halo");
        Check(halo is not null && halo.CornerRadius == primary.CornerRadius,
            $"Halo rides a dedicated Border that hugs the plate radius: {halo?.CornerRadius} vs {primary.CornerRadius}");
        Check(halo!.BoxShadow.Equals(BoxShadows.Parse($"0 2 5 0 #26{accent.R:X2}{accent.G:X2}{accent.B:X2}")),
            "Idle halo uses the prototype offsets, blur and 15% accent color");
        
        halo.BoxShadow = default;
        using var noShadowRaster = Raster();
        var noShadowNear = Closeness(noShadowRaster, primaryBox.X + primaryBox.Width / 2, primaryBox.Bottom + 2);
        halo.ClearValue(Border.BoxShadowProperty);
        using var restRaster = Raster();
        var restControl = Closeness(restRaster, primaryBox.X - 24, primaryBox.Bottom + 2);
        
        int HaloReach(SKBitmap raster)
        {
            var reach = 0;
            for (var dy = 1; dy <= 14; dy++)
            {
                var tinted = 0;
                for (var x = (int)primaryBox.X + 2; x < primaryBox.Right - 2; x++)
                    if (Closeness(raster, x, primaryBox.Bottom + dy) > restControl + 6) tinted++;
                if (tinted < 10) break;
                reach = dy;
            }
            return reach;
        }
        var restReach = HaloReach(restRaster);
        var restNear = Closeness(restRaster, primaryBox.X + primaryBox.Width / 2, primaryBox.Bottom + 2);
        var restAbove = Closeness(restRaster, primaryBox.X + primaryBox.Width / 2, primaryBox.Y - 3);
        Check(restReach >= 2 && restNear > noShadowNear + 6 && restAbove < restControl + 8,
            $"Idle primary paints the specified halo: {restReach}px of tint below the plate, 2px below scores {restNear} vs shadow removed {noShadowNear}, above {restAbove}");
        window.MouseMove(primaryCenter, RawInputModifiers.None); Render();
        Check(halo.BoxShadow.Equals(BoxShadows.Parse($"0 4 12 0 #38{accent.R:X2}{accent.G:X2}{accent.B:X2}")),
            "Hover halo uses the prototype offsets, blur and 22% accent color");
        using var haloRaster = Raster();
        var hoverReach = HaloReach(haloRaster);
        var hoverNear = Closeness(haloRaster, primaryBox.X + primaryBox.Width / 2, primaryBox.Bottom + 2);
        Check(hoverReach > restReach && hoverNear > restNear,
            $"Hover widens the halo to the 0 4 12 tier: reach {restReach}px to {hoverReach}px, strength {restNear} to {hoverNear}");
        window.MouseDown(primaryCenter, MouseButton.Left); Render();
        using var primaryRaster = Raster();
        Check(primary.Classes.Contains(":pressed") && primary.RenderTransform is TranslateTransform
            && CountColor(primaryRaster, primaryBox, accent, 30) > 100,
            $"Primary action presses with the lift and keeps its accent plate ({CountColor(primaryRaster, primaryBox, accent, 30)} accent pixels)");
        var cropArea = new SKRectI((int)primaryBox.X - 6, (int)primaryBox.Y - 8, (int)primaryBox.Right + 6, (int)primaryBox.Bottom + 16);
        using var crop = new SKBitmap();
        primaryRaster.ExtractSubset(crop, cropArea);
        using var encoded = crop.Encode(SKEncodedImageFormat.Png, 100);
        File.WriteAllBytes(Path.Combine(output, "button-state-primary-pressed.png"), encoded.ToArray());
        Console.WriteLine("CAPTURE button-state-primary-pressed: " + cropArea);
        window.MouseMove(new Point(6, 6), RawInputModifiers.None);
        window.MouseUp(new Point(6, 6), MouseButton.Left);
        Render();
        if (mcp?.DataContext is McpSettingsViewModel mcpVm) mcpVm.Cancel();
        for (var i = 0; i < 50 && window.GetVisualDescendants().OfType<McpSettingsOverlayView>().Any(); i++) { Render(); Thread.Sleep(20); }

        window.CaptureRenderedFrame()?.Save(Path.Combine(output, "button-state.png"));
        Check(vm.DocumentFiles.Count > 0, "Demo document still loaded through the press probes");
        Console.WriteLine("PASS button state probe complete");
    }
}
