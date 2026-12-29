using System;
using System.IO;
using Vex.Core.Services;
using Xunit;

namespace Vex.Tests.Services;

public sealed class ExternalEditorDetectorTests : IDisposable
{
    private readonly string _root;

    public ExternalEditorDetectorTests()
    {
        _root = Path.Combine(Path.GetTempPath(), "vex-editor-detect-" + Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(_root);
    }

    public void Dispose() => Directory.Delete(_root, true);

    private string Touch(params string[] parts)
    {
        var path = Path.Combine([_root, .. parts]);
        Directory.CreateDirectory(Path.GetDirectoryName(path)!);
        File.WriteAllText(path, string.Empty);
        return path;
    }

    [Fact]
    public void Factory_MapsPlatformToDetector()
    {
        Assert.IsType<WindowsExternalEditorDetector>(ExternalEditorDetectorFactory.Create("windows"));
        Assert.IsType<MacOSExternalEditorDetector>(ExternalEditorDetectorFactory.Create("macos"));
        Assert.IsType<LinuxExternalEditorDetector>(ExternalEditorDetectorFactory.Create("linux"));
        Assert.IsType<UnknownExternalEditorDetector>(ExternalEditorDetectorFactory.Create("unknown"));
        Assert.Equal("windows", ExternalEditorDetectorFactory.Create("windows").Platform);
        Assert.Equal("unknown", ExternalEditorDetectorFactory.Create("unknown").Platform);
    }

    [Fact]
    public void UnknownDetector_FindsNothing()
    {
        Assert.Empty(ExternalEditorDetectorFactory.Create("unknown").Detect());
    }

    [Fact]
    public void WindowsDetector_FindsEditorCandidates()
    {
        var code = Touch("Programs", "Microsoft VS Code", "Code.exe");
        var trae = Touch("Programs", "Trae", "Trae.exe");
        var idea = Touch("JetBrains", "Toolbox", "apps", "idea-ultimate", "bin", "idea64.exe");
        var found = WindowsExternalEditorDetector.ScanIn(_root, _root, _root);
        Assert.Contains(found, info => info.Name == "VS Code" && info.Path == code);
        Assert.Contains(found, info => info.Name == "Trae" && info.Path == trae);
        Assert.Contains(found, info => info.Name == "IntelliJ IDEA" && info.Path == idea);
    }

    [Fact]
    public void WindowsDetector_FindsTraeCnQoderAndRider()
    {
        var traeCn = Touch("Programs", "Trae CN", "Trae CN.exe");
        var qoderCn = Touch("Programs", "Qoder CN", "Qoder CN.exe");
        var qoder = Touch("Programs", "Qoder", "Qoder.exe");
        var rider = Touch("JetBrains", "Rider 2024.3", "bin", "rider64.exe");
        var found = WindowsExternalEditorDetector.ScanIn(_root, _root, _root);
        Assert.Contains(found, info => info.Name == "Trae CN" && info.Path == traeCn);
        Assert.Contains(found, info => info.Name == "Qoder" && info.Path == qoderCn);
        Assert.Contains(found, info => info.Name == "Qoder" && info.Path == qoder);
        Assert.Contains(found, info => info.Name == "Rider" && info.Path == rider);
        Assert.Single(found, info => info.Name == "Trae CN");
        Assert.Single(found, info => info.Path == rider);
    }

    [Fact]
    public void WindowsDetector_DeduplicatesMissingAndDuplicatePaths()
    {
        var code = Touch("Programs", "Microsoft VS Code", "Code.exe");
        var found = WindowsExternalEditorDetector.ScanIn(_root, _root, "X:\\missing\\files");
        Assert.Equal(new[] { new ExternalEditorInfo("VS Code", code) }, found);
        Assert.Equal(new[] { new ExternalEditorInfo("VS Code", code) }, WindowsExternalEditorDetector.ScanIn(_root, _root, _root));
    }

    [Fact]
    public void ScannerFacade_ScanIn_MatchesDetectorResults()
    {
        var code = Touch("Programs", "Microsoft VS Code", "Code.exe");
        var detector = WindowsExternalEditorDetector.ScanIn(_root, _root, _root);
        var facade = ExternalEditorScanner.ScanIn(_root, _root, _root);
        Assert.Contains(("VS Code", code), facade);
        Assert.Equal(detector.Count, facade.Count);
        Assert.All(detector, info => Assert.Contains((info.Name, info.Path), facade));
    }
}
