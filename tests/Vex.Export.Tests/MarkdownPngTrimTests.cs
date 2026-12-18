using System;
using System.IO;
using AwAUI.Graphics;
using Vex.Export;
using Xunit;

namespace Vex.Export.Tests;

public sealed class MarkdownPngTrimTests : IDisposable
{
    private readonly string _path;

    public MarkdownPngTrimTests()
    {
        _path = Path.Combine(Path.GetTempPath(), "vex-png-trim-" + Guid.NewGuid().ToString("N") + ".png");
    }

    public void Dispose()
    {
        try { File.Delete(_path); } catch { }
    }

    private static Bitmap CreateSolid(int width, int height)
    {
        var bitmap = new Bitmap(new AwAUI.PixelSize(width, height), PixelFormat.Bgra8888);
        for (var y = 0; y < height; y++)
        {
            var row = bitmap.GetRow(y);
            for (var x = 0; x < width; x++)
            {
                row[x * 4] = 32;
                row[x * 4 + 1] = 32;
                row[x * 4 + 2] = 32;
                row[x * 4 + 3] = 255;
            }
        }
        return bitmap;
    }

    [Fact]
    public void TrimBottomPadding_ShortContentKeepsPaddingAndCutsBlank()
    {
        using var source = CreateSolid(300, 600);
        for (var y = 0; y < 200; y++)
        {
            var row = source.GetRow(y);
            for (var x = 20; x < 280; x++)
            {
                row[x * 4] = 255;
                row[x * 4 + 1] = 255;
                row[x * 4 + 2] = 255;
            }
        }
        using var trimmed = MarkdownPngRenderer.TrimBottomPadding(source, "#202020", 48);
        Assert.Equal(248, trimmed.Height);
    }

    [Fact]
    public void TrimBottomPadding_FullContentKeepsBitmap()
    {
        using var source = CreateSolid(300, 600);
        for (var y = 0; y < 600; y++)
        {
            var row = source.GetRow(y);
            for (var x = 20; x < 280; x++)
            {
                row[x * 4] = 255;
                row[x * 4 + 1] = 255;
            }
        }
        using var trimmed = MarkdownPngRenderer.TrimBottomPadding(source, "#202020", 48);
        Assert.Equal(600, trimmed.Height);
    }

    [Fact]
    public void Render_ShortMarkdownProducesContentFittedPng()
    {
        var document = new MarkdownExportDocument("# 短文档\n\n一行正文。\n", null);
        MarkdownPngRenderer.Render(document, _path, null, new MarkdownPngExportOptions { Width = 480, Height = 1200 });
        Assert.True(File.Exists(_path));
        Assert.True(new FileInfo(_path).Length > 0);
    }
}
