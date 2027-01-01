using Vex.Core.Services;
using Xunit;

namespace Vex.Tests.Services;

[Collection("VexSequential")]
public sealed class VexDataTests : IDisposable
{
    private readonly string _marker;
    private readonly bool _markerExisted;

    public VexDataTests()
    {
        _marker = Path.Combine(AppContext.BaseDirectory, "Vex-data");
        _markerExisted = Directory.Exists(_marker);
    }

    public void Dispose()
    {
        VexData.SetRootForTests(TestLoggingBoot.TestDataRoot);
        if (!_markerExisted && Directory.Exists(_marker)) Directory.Delete(_marker);
    }

    [Fact]
    public void PortableDirectoryBesideExecutableRedirectsRoot()
    {
        var created = !Directory.Exists(_marker);
        if (created) Directory.CreateDirectory(_marker);
        VexData.ResetForTests();
        Assert.Equal(Path.GetFullPath(_marker), Path.GetFullPath(VexData.Root));
        Assert.Equal(Path.Combine(Path.GetFullPath(_marker), "settings.json"),
            Path.GetFullPath(Path.Combine(VexData.Root, "settings.json")));
    }

    [Fact]
    public void RootFallsBackToAppDataWhenNoPortableMarker()
    {
        if (Directory.Exists(_marker)) Directory.Delete(_marker);
        VexData.ResetForTests();
        var expected = Path.Combine(
            Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "Vex");
        Assert.Equal(Path.GetFullPath(expected), Path.GetFullPath(VexData.Root));
    }
}
