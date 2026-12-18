using System;
using System.Globalization;
using System.IO;

namespace Vex.Core.Services;

public sealed class UpdateResumeMarker
{
    private static readonly TimeSpan Lifetime = TimeSpan.FromHours(24);

    private readonly string _directory;

    public UpdateResumeMarker(string? directory = null)
    {
        _directory = directory ?? DefaultDirectory();
    }

    public void Write(DateTimeOffset? now = null)
    {
        try
        {
            Directory.CreateDirectory(_directory);
            File.WriteAllText(
                MarkerPath,
                (now ?? DateTimeOffset.Now).UtcTicks.ToString(CultureInfo.InvariantCulture),
                System.Text.Encoding.ASCII);
        }
        catch (Exception error) when (error is IOException or UnauthorizedAccessException)
        {
            CodeWF.Toolkit.Logging.Logger.Warn($"[UpdateResume] {error}", error);
        }
    }

    public bool TryConsume(DateTimeOffset? now = null)
    {
        try
        {
            if (!File.Exists(MarkerPath))
            {
                return false;
            }
            var text = File.ReadAllText(MarkerPath, System.Text.Encoding.ASCII).Trim();
            File.Delete(MarkerPath);
            return long.TryParse(text, CultureInfo.InvariantCulture, out var utcTicks)
                && new DateTimeOffset(utcTicks, TimeSpan.Zero) >= (now ?? DateTimeOffset.Now).Add(-Lifetime);
        }
        catch (Exception error) when (error is IOException or UnauthorizedAccessException)
        {
            CodeWF.Toolkit.Logging.Logger.Warn($"[UpdateResume] {error}", error);
            return false;
        }
    }

    private string MarkerPath => Path.Combine(_directory, "update-resume.txt");

    private static string DefaultDirectory() => Path.Combine(
        Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
        "VexNext");
}
