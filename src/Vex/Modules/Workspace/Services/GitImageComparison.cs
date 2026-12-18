using System;
using System.IO;
using AwAUI;
using AwAUI.Graphics;
using AwAUI.Imaging;
using Vex.Git;

namespace Vex.Modules.Workspace.Services;

public sealed class GitImageComparison : IDisposable
{
    public Bitmap? Before { get; }
    public Bitmap? After { get; }
    public Bitmap? Difference { get; }
    public bool Identical { get; private set; }

    public static GitImageComparison Load(string root, string path, string? sha)
    {
        using var git = new GitService(root);
        var streams = sha is null ? git.OpenImageStreams(path) : git.OpenCommitImageStreams(sha, path);
        using var before = streams.Old;
        using var after = streams.New;
        return new GitImageComparison(before, after);
    }

    private static Bitmap? Decode(Stream? stream)
    {
        if (stream is null) return null;
        using var bytes = new MemoryStream();
        var buffer = new byte[65536];
        int count;
        while ((count = stream.Read(buffer)) > 0)
        {
            if (bytes.Length + count > 32 * 1024 * 1024) throw new InvalidDataException();
            bytes.Write(buffer, 0, count);
        }
        return ImageDecoder.Decode(bytes.ToArray(), 16_000_000) ?? throw new InvalidDataException();
    }

    public GitImageComparison(Stream? oldStream, Stream? newStream)
    {
        try
        {
            Before = Decode(oldStream);
            After = Decode(newStream);
            if (Before is null || After is null) return;
            var width = Math.Max(Before.Width, After.Width);
            var height = Math.Max(Before.Height, After.Height);
            if ((long)width * height > 16_000_000) throw new InvalidDataException();
            Difference = new Bitmap(new PixelSize(width, height), PixelFormat.Rgba8888);
            Identical = Before.Width == After.Width && Before.Height == After.Height;
            for (var y = 0; y < height; y++)
            {
                var row = Difference.GetRow(y);
                var left = y < Before.Height ? Before.GetRow(y) : default;
                var right = y < After.Height ? After.GetRow(y) : default;
                for (var i = 0; i < width * 4; i += 4)
                {
                    var a = i < left.Length ? left.Slice(i, 4) : default;
                    var b = i < right.Length ? right.Slice(i, 4) : default;
                    var alpha = Math.Abs(Read(a, 3) - Read(b, 3));
                    for (var c = 0; c < 3; c++)
                    {
                        var oldValue = Read(a, Before.Format == PixelFormat.Bgra8888 ? 2 - c : c);
                        var newValue = Read(b, After.Format == PixelFormat.Bgra8888 ? 2 - c : c);
                        var delta = Math.Max(alpha, Math.Abs(oldValue - newValue));
                        if (delta != 0) Identical = false;
                        row[i + c] = (byte)delta;
                    }
                    row[i + 3] = 255;
                }
            }
        }
        catch (Exception error)
        {
            CodeWF.Toolkit.Logging.Logger.Warn($"[GitImage] {error}", error);
            Dispose();
            throw;
        }
    }

    private static int Read(ReadOnlySpan<byte> pixel, int channel) => pixel.IsEmpty ? 0 : pixel[channel];

    public void Dispose()
    {
        Before?.Dispose();
        After?.Dispose();
        Difference?.Dispose();
    }
}
