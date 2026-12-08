using Avalonia;
using CodeWF.Avalonia.Markdown.Controls;
using Avalonia.Controls;
using Avalonia.Threading;
using Xunit;

namespace CodeWF.Avalonia.Markdown.Tests;

/// <summary>
/// 外部改写被引用图片后的精确重载钉。缓存键带文件大小+写入时间，重算键必然穿透缓存；
/// 这里钉的是触发面：只有「当前引用着该文件」的在树实例才重载（虚拟化离树实例不跑，
/// 未引用实例与远程/数据 URI 不命中）。
/// </summary>
[Collection("AvaloniaPlatform")]
public sealed class MarkdownImageReloadTests(AvaloniaPlatformFixture platform)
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
    public void ReloadReferencing_ReloadsOnlyTheReferencingInstance()
    {
        platform.Run(() =>
        {
            var directory = Path.Combine(Path.GetTempPath(), "vex-image-reload-" + Guid.NewGuid().ToString("N"));
            Directory.CreateDirectory(directory);
            try
            {
                var firstPath = Path.Combine(directory, "first.png");
                var secondPath = Path.Combine(directory, "second.png");
                File.WriteAllBytes(firstPath, [0x89, 0x50, 0x4E, 0x47]);
                File.WriteAllBytes(secondPath, [0x89, 0x50, 0x4E, 0x47]);

                var referencing = new MarkdownImage { Source = "first.png", ImageBasePath = directory };
                var otherFile = new MarkdownImage { Source = "second.png", ImageBasePath = directory };
                var remote = new MarkdownImage { Source = "https://example.invalid/a.png" };
                var window = new Window
                {
                    Width = 400,
                    Height = 300,
                    Content = new StackPanel { Children = { referencing, otherFile, remote } },
                };
                window.Show();
                Dispatcher.UIThread.RunJobs();
                try
                {
                    Pump(window);
                    var firstVersion = referencing.CurrentLoadVersion;
                    var otherVersion = otherFile.CurrentLoadVersion;
                    var remoteVersion = remote.CurrentLoadVersion;

                    MarkdownImage.ReloadReferencing([firstPath]);
                    Pump(window);

                    Assert.True(referencing.CurrentLoadVersion > firstVersion, "被引用实例应重载");
                    Assert.Equal(otherVersion, otherFile.CurrentLoadVersion);
                    Assert.Equal(remoteVersion, remote.CurrentLoadVersion);

                    // 未引用路径：谁都不该动。
                    MarkdownImage.ReloadReferencing([Path.Combine(directory, "missing.png")]);
                    Pump(window);
                    Assert.Equal(otherVersion, otherFile.CurrentLoadVersion);
                    Assert.Equal(remoteVersion, remote.CurrentLoadVersion);
                }
                finally
                {
                    window.Close();
                    Dispatcher.UIThread.RunJobs();
                }
            }
            finally
            {
                try { Directory.Delete(directory, recursive: true); } catch (IOException) { }
            }
        });
    }

    [Fact]
    public void ReferencesLocalPath_MatchesByResolvedKeyPathPrefix()
    {
        platform.Run(() =>
        {
            var directory = Path.Combine(Path.GetTempPath(), "vex-image-key-" + Guid.NewGuid().ToString("N"));
            Directory.CreateDirectory(directory);
            try
            {
                var imagePath = Path.Combine(directory, "pic.svg");
                File.WriteAllText(imagePath, "<svg xmlns=\"http://www.w3.org/2000/svg\" width=\"1\" height=\"1\"/>");

                var relative = new MarkdownImage { Source = "pic.svg", ImageBasePath = directory };
                Assert.True(relative.ReferencesLocalPath(imagePath));
                Assert.False(relative.ReferencesLocalPath(Path.Combine(directory, "other.svg")));

                var remote = new MarkdownImage { Source = "https://example.invalid/pic.svg" };
                Assert.False(remote.ReferencesLocalPath(imagePath));

                var dataUri = new MarkdownImage { Source = "data:image/svg+xml;base64,PHN2Zy8+" };
                Assert.False(dataUri.ReferencesLocalPath(imagePath));
            }
            finally
            {
                try { Directory.Delete(directory, recursive: true); } catch (IOException) { }
            }
        });
    }
}
