using System.IO;
using Vex.Core.Services;

namespace Vex.Core.Shell;

public static class DataDirectoryService
{
    public static string Resolve()
    {
        var settingsPath = AppSettingsStore.ConfigFilePathOverride.Length > 0
            ? AppSettingsStore.ConfigFilePathOverride
            : AppSettingsStore.ConfigFilePath;
        return Path.GetDirectoryName(settingsPath) ?? string.Empty;
    }
}
