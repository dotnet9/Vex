using Avalonia;
using Avalonia.Controls;
using Avalonia.Media;
using Avalonia.Threading;
using Avalonia.VisualTree;using CodeWF.Avalonia.Markdown.Editor.Controls;
using Xunit;

namespace CodeWF.Avalonia.Markdown.Tests;

[Collection("AvaloniaPlatform")]
public sealed class InlineImageDeleteReclaimTests(AvaloniaPlatformFixture platform)
{
    private static void Pump(Window window, int passes = 8)
    {
        for (var pass = 0; pass < passes; pass++)
        {
            Dispatcher.UIThread.RunJobs();
            window.UpdateLayout();
            
            global::Avalonia.Headless.AvaloniaHeadlessPlatform.ForceRenderTimerTick();
        }
    }

    [Fact]
    public void DeletingImageSyntax_ReclaimsTheImageHost()
    {
        platform.Run(() =>
        {
            
            var imageDirectory = Path.Combine(Path.GetTempPath(), "vex-inline-image-" + Guid.NewGuid().ToString("N"));
            Directory.CreateDirectory(imageDirectory);
            var imagePath = Path.Combine(imageDirectory, "inline.png");
            using (var bitmap = new global::Avalonia.Media.Imaging.WriteableBitmap(new global::Avalonia.PixelSize(600, 400), new global::Avalonia.Vector(96, 96), global::Avalonia.Platform.PixelFormat.Bgra8888))
            {
                using var stream = File.Create(imagePath);
                bitmap.Save(stream);
            }

            var view = new MarkdownLiveEditorView();
            var window = new Window { Width = 900, Height = 800, Content = view };
            window.Show();
            Dispatcher.UIThread.RunJobs();
            try
            {
                view.SetText($"![截图]({imagePath})\n\n以上配置均可按通道覆盖。");
                Pump(window);

                
                view.FocusBlock(0);
                var deadline = Environment.TickCount64 + 20_000;
                var mounted = false;
                while (Environment.TickCount64 < deadline && !mounted)
                {
                    Pump(window);
                    mounted = view.GetVisualDescendants().OfType<Image>()
                        .Any(image => image.Source is not null && image.Bounds.Height > 100);
                }

                Assert.True(mounted, "图片应在编辑层位图挂载后才开始删除");
                var box = view.GetVisualDescendants().OfType<TextBox>()
                    .FirstOrDefault(candidate => candidate.IsEffectivelyVisible && candidate.IsFocused);
                Assert.NotNull(box);
                Assert.Contains("![截图]", box.Text);
                box.Text = "";
                Pump(window);

                var stale = view.GetVisualDescendants().OfType<Image>()
                    .Where(image => image.Source is not null && image.Bounds.Height > 100).ToList();
                Assert.True(stale.Count == 0,
                    $"图片语法删除后位图层必须回收：仍悬着 {string.Join(',', stale.Select(image => $"{image.Bounds.Width:F0}x{image.Bounds.Height:F0}"))}");
                var firstBlock = view.GetVisualDescendants()
                    .Where(c => c.GetType().Name == "MarkdownBlockView").OfType<Control>()
                    .OrderBy(c => c.TranslatePoint(default, window)?.Y ?? 0).First();
                var model = firstBlock.GetType().GetProperty("Model")?.GetValue(firstBlock);
                Assert.Equal(string.Empty, model?.GetType().GetProperty("Text")?.GetValue(model) as string);
            }
            finally
            {
                window.Close();
                Dispatcher.UIThread.RunJobs();
                try { Directory.Delete(imageDirectory, recursive: true); } catch (IOException) { }
            }
        });
    }
}
