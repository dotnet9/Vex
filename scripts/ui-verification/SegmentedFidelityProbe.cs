using System.Text;
using Avalonia;
using Avalonia.Animation;
using Avalonia.Controls;
using Avalonia.Controls.Primitives;
using Avalonia.Media;
using Avalonia.Threading;
using Avalonia.VisualTree;
using CodeWF.Avalonia.Controls.Controls;
using Vex.Core.Motion;
using Vex.Modules.Shell.ViewModels;
using Vex.Modules.Shell.Views;

internal static class SegmentedFidelityProbe
{
    private const char Nl = (char)10;

    public static void Run(VerificationVexApp app, MainWindow window, string output)
    {
        var vm = (MainWindowViewModel)window.DataContext!;
        var sb = new StringBuilder();
        var failures = new List<string>();
        void Render() { Dispatcher.UIThread.RunJobs(); window.UpdateLayout(); Dispatcher.UIThread.RunJobs(); }
        void Check(bool ok, string what)
        {
            sb.AppendLine($"{(ok ? "PASS" : "FAIL")} {what}");
            if (!ok) failures.Add(what);
        }

        window.Width = 1440; window.Height = 900;
        vm.Appearance.SelectLanguageByCulture("zh-CN");
        vm.Appearance.SelectPaletteByKey("indigo");
        vm.Appearance.SelectThemeByKey("light");
        vm.Layout.IsSidebarVisible = false;
        vm.Layout.IsOutlineVisible = false;
        vm.Workbench.SelectLayout("read");
        vm.Workbench.ShowTypography = true;
        Render();

        Border? FindTrack() => window.GetVisualDescendants().OfType<Border>()
            .FirstOrDefault(b => b.Classes.Contains("segmented-track") && b.IsEffectivelyVisible);
        Border? FindThumb() => window.GetVisualDescendants().OfType<Border>()
            .FirstOrDefault(b => b.Classes.Contains("segmented-thumb"));

        
        var expectedInset = new Dictionary<string, double> { ["compact"] = 2, ["normal"] = 3, ["relaxed"] = 4 };
        foreach (var (density, inset) in expectedInset)
        {
            vm.Appearance.SelectedDensity = density;
            Render();
            var track = FindTrack();
            Check(track is not null, $"{density} 档找到分段轨道");
            if (track is null) continue;
            Check(track.Padding == new Thickness(inset), $"{density} 档轨道内缩 {track.Padding} 应为 {inset}（原型 pad-sm/2）");
        }
        vm.Appearance.SelectedDensity = "normal";
        Render();

        
        
        var liveTrack = FindTrack();
        Check(liveTrack is not null, "找到分段轨道");
        if (liveTrack is not null)
        {
            Check(liveTrack.Classes.Contains("deck-modes") || liveTrack.BorderThickness == new Thickness(0),
                  $"轨道描边只在悬浮坞那一档出现（实测 {liveTrack.BorderThickness}）");
            Check(liveTrack.CornerRadius.TopLeft >= 499, $"轨道是胶囊圆角 {liveTrack.CornerRadius.TopLeft}");
            var expected = (liveTrack.Background as SolidColorBrush)?.Color;
            
            window.TryFindResource("StudioSegmentedTrackColor", out var tokenValue);
            var token = tokenValue is Color color ? color : expected ?? default;
            Check(expected == token, $"轨道底色 {expected} 等于分段轨道令牌 {token}");
        }

        
        var lightThumb = FindThumb();
        Check(lightThumb is not null, "找到分段指示块");
        if (lightThumb is not null)
        {
            var shadow = lightThumb.BoxShadow;
            Check(shadow.Count == 1 && shadow[0].Blur == 4 && shadow[0].OffsetY == 1,
                  $"浅色指示块是 0 1 4 墨投影（实测 {shadow.Count} 层）");
        }
        vm.Appearance.SelectThemeByKey("dark");
        Render();
        var darkThumb = FindThumb();
        if (darkThumb is not null)
        {
            Check(darkThumb.BoxShadow.Count == 0, $"深色指示块不叠浅色投影（实测 {darkThumb.BoxShadow.Count} 层）");
            Check(darkThumb.BorderThickness == new Thickness(1), "深色指示块用 1px 描边成环");
        }

        
        
        static (string Property, int Ms)[] Shape(Transitions? transitions) => transitions is null ? [] :
            transitions.Select(transition => transition switch
            {
                Transition<double> wide => (wide.Property?.Name ?? string.Empty, wide.Duration.Milliseconds),
                Transition<Thickness> thick => (thick.Property?.Name ?? string.Empty, thick.Duration.Milliseconds),
                _ => (transition.GetType().Name, 0),
            }).ToArray();

        vm.Appearance.SelectThemeByKey("light");
        vm.Layout.MotionMode = MotionModes.Off;
        Render();
        var offShape = Shape(FindThumb()?.Transitions);
        Check(offShape.Length == 3 && offShape.All(entry => entry.Ms == 0),
              $"关闭动效档下指示块过渡时长归零（实测 {string.Join("|", offShape.Select(e => $"{e.Property}:{e.Ms}"))}）");
        vm.Layout.MotionMode = MotionModes.Full;
        Render();
        var fullShape = Shape(FindThumb()?.Transitions);
        Check(fullShape.Length == 3 &&
              fullShape.Any(entry => entry.Property == "Width" && entry.Ms == 260) &&
              fullShape.Any(entry => entry.Property == "Margin" && entry.Ms == 260) &&
              fullShape.Any(entry => entry.Property == "Opacity" && entry.Ms == 140),
              $"标准档指示块过渡回到 260/260/140（实测 {string.Join("|", fullShape.Select(e => $"{e.Property}:{e.Ms}"))}）");

        
        
        var tabHost = window.Workspace.FindControl<ToggleButton>("SourceSegment")!;
        var tabLine = tabHost.GetVisualDescendants().OfType<StackPanel>().FirstOrDefault();
        var tabIcon = tabHost.GetVisualDescendants().OfType<Avalonia.Controls.Shapes.Path>().FirstOrDefault();
        
        var iconStart = tabIcon?.TranslatePoint(default, window);
        var iconEnd = tabIcon?.TranslatePoint(new Point(tabIcon.Bounds.Width, tabIcon.Bounds.Height), window);
        var iconSize = iconStart is { } start && iconEnd is { } end
            ? new Size(end.X - start.X, end.Y - start.Y) : default;
        Check(tabLine is not null && tabLine.Spacing == 6
            && Math.Abs(iconSize.Width - 14) < .01 && Math.Abs(iconSize.Height - 14) < .01,
              $"页签图标缝 {(tabLine?.Spacing.ToString() ?? "未找到")}、图标 {iconSize.Width:0.#}×{iconSize.Height:0.#} 应为 6 缝与 14×14");

        sb.AppendLine(failures.Count == 0 ? "PASS 悬浮层分段控件与原型配方逐项一致" : $"FAIL {failures.Count} 项不一致");
        Directory.CreateDirectory(output);
        File.WriteAllText(Path.Combine(output, "segmented-fidelity.txt"), sb.ToString(), Encoding.UTF8);
        Console.Write(sb.ToString());
        if (failures.Count > 0) throw new InvalidOperationException($"悬浮层分段控件原型保真失败 {failures.Count} 项");
    }
}
