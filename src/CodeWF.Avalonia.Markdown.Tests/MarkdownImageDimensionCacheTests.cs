using Avalonia;
using CodeWF.Avalonia.Markdown.Controls;
using Xunit;

namespace CodeWF.Avalonia.Markdown.Tests;

public sealed class MarkdownImageDimensionCacheTests
{
    [Fact]
    public async Task ConcurrentFirstRead_WaitsUntilDimensionCacheIsFullyLoaded()
    {
        var path = Path.Combine(Path.GetTempPath(), "vex-image-dimensions-" + Guid.NewGuid().ToString("N") + ".tsv");
        File.WriteAllText(path, "shared-image\t1600\t1200");
        var originalResolver = MarkdownImage.DimensionCachePathResolver;
        using var loadStarted = new ManualResetEventSlim();
        using var allowLoadToFinish = new ManualResetEventSlim();
        using var secondStarted = new ManualResetEventSlim();

        static (bool Found, Size Size) Read()
        {
            var found = MarkdownImage.TryGetImageDimensions("shared-image", out var size);
            return (found, size);
        }

        MarkdownImage.DimensionCachePathResolver = () =>
        {
            loadStarted.Set();
            if (!allowLoadToFinish.Wait(TimeSpan.FromSeconds(10)))
            {
                throw new TimeoutException("Dimension cache test did not release its first reader.");
            }

            return path;
        };
        MarkdownImage.ResetDimensionCacheForTests();

        try
        {
            var first = Task.Run(Read);
            Assert.True(loadStarted.Wait(TimeSpan.FromSeconds(5)), "The first reader should begin loading the persisted dimensions.");

            var second = Task.Run(() =>
            {
                secondStarted.Set();
                return Read();
            });
            Assert.True(secondStarted.Wait(TimeSpan.FromSeconds(5)), "The concurrent reader should start.");
            Assert.False(second.Wait(TimeSpan.FromMilliseconds(100)),
                "A concurrent first access must wait for the in-progress cache initialization instead of observing an empty cache.");

            allowLoadToFinish.Set();
            var results = await Task.WhenAll(first, second);
            Assert.All(results, result =>
            {
                Assert.True(result.Found);
                Assert.Equal(new Size(1600, 1200), result.Size);
            });
        }
        finally
        {
            allowLoadToFinish.Set();
            MarkdownImage.DimensionCachePathResolver = originalResolver;
            MarkdownImage.ResetDimensionCacheForTests();
            try { File.Delete(path); } catch (IOException) { }
        }
    }
}
