using System;
using System.IO;
using System.Text.Json;

namespace Vex.Modules.Appearance.Services;

public sealed class AppSettings
{
    public string Theme { get; set; } = "light";
    public string Palette { get; set; } = "graphite";
    public double WindowLeft { get; set; } = double.NaN;
    public double WindowTop { get; set; } = double.NaN;
    public double WindowWidth { get; set; } = double.NaN;
    public double WindowHeight { get; set; } = double.NaN;
    public bool WindowMaximized { get; set; }
}

public sealed class AppSettingsService
{
    private readonly string _storePath;
    private readonly object _gate = new();

    public AppSettingsService(string storePath)
    {
        _storePath = storePath;
    }

    public AppSettings Load()
    {
        lock (_gate)
        {
            try
            {
                if (!File.Exists(_storePath))
                {
                    return new AppSettings();
                }
                var settings = JsonSerializer.Deserialize<AppSettings>(File.ReadAllText(_storePath));
                return settings ?? new AppSettings();
            }
            catch (IOException)
            {
                return new AppSettings();
            }
            catch (JsonException)
            {
                return new AppSettings();
            }
        }
    }

    public void Save(AppSettings settings)
    {
        lock (_gate)
        {
            try
            {
                var directory = Path.GetDirectoryName(_storePath);
                if (!string.IsNullOrEmpty(directory))
                {
                    Directory.CreateDirectory(directory);
                }
                var temporary = _storePath + "." + Guid.NewGuid().ToString("N") + ".tmp";
                File.WriteAllText(temporary, JsonSerializer.Serialize(settings, new JsonSerializerOptions
                {
                    WriteIndented = true,
                }));
                File.Move(temporary, _storePath, overwrite: true);
            }
            catch (IOException)
            {
            }
        }
    }

    public void Update(Action<AppSettings> update)
    {
        lock (_gate)
        {
            var settings = Load();
            update(settings);
            Save(settings);
        }
    }
}
