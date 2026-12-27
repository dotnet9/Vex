using System;
using System.Collections.Generic;
using System.Linq;

namespace Vex.Core.Services;

public static class ExternalEditorScanner
{
    public static IReadOnlyList<(string Name, string Path)> Scan()
    {
        return ExternalEditorDetectorFactory.Shared.Detect()
            .Select(info => (info.Name, info.Path))
            .ToArray();
    }

    public static IReadOnlyList<(string Name, string Path)> ScanIn(string home, string programFiles, string programFilesX86)
    {
        return WindowsExternalEditorDetector.ScanIn(home, programFiles, programFilesX86)
            .Select(info => (info.Name, info.Path))
            .ToArray();
    }
}
