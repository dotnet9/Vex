using Avalonia;
using Avalonia.Controls;
using Avalonia.Media;
using Avalonia.Threading;
using Avalonia.VisualTree;using CodeWF.Avalonia.Markdown.Editor.Controls;
using Xunit;

namespace CodeWF.Avalonia.Markdown.Tests;

/// <summary>
/// 即时编辑删除图片的回收回归钉。含图段落属「常驻编辑」（纯文本块失焦不翻态），
/// 图片语法被删掉后 HasImageSyntax（按 ModelText）转 false 曾让 UpdateInlineImageHost
/// 的守卫短路——只注入不撤下，828×518 的 Image 兄弟悬在可见的编辑层上，占位与位图
/// 都不回收，表现为删除图片后的大白占位。现在以编辑框实时文本判定语法，语法消失即
/// 撤注入、撤位图层。
/// </summary>
[Collection("AvaloniaPlatform")]
public sealed class InlineImageDeleteReclaimTests(AvaloniaPlatformFixture platform)
{
    private static void Pump(Window window, int passes = 8)
    {
        for (var pass = 0; pass < passes; pass++)
        {
            Dispatcher.UIThread.RunJobs();
            window.UpdateLayout();
            // 图片解码挂在渲染帧上：headless 单元会话没有帧循环，手动推帧。
            global::Avalonia.Headless.AvaloniaHeadlessPlatform.ForceRenderTimerTick();
        }
    }

    [Fact]
    public void DeletingImageSyntax_ReclaimsTheImageHost()
    {
        platform.Run(() =>
        {
            // 自包含图片素材：此前硬编码旧机器的 D 盘绝对路径，换机后文件不存在、位图永不挂载、测试超时红。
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

                // 进入常驻编辑：行内图片由 IncrementalTextPresenter 解码、位图挂编辑层。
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
