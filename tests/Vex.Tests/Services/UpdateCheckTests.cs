using Vex.Modules.Help.Services;
using Xunit;

namespace Vex.Tests.Services;

[Collection("VexSequential")]
public sealed class UpdateCheckTests
{
    [Theory]
    [InlineData("1.2.4", "1.2.3", 1)]
    [InlineData("1.2.4", "1.2.4", 0)]
    [InlineData("1.2.4", "1.2.5", -1)]
    [InlineData("2.0.0", "1.9.9", 1)]
    [InlineData("1.10.0", "1.9.0", 1)]
    public void CompareVersions_OrdersSemantically(string latest, string current, int expectedSign)
    {
        var result = UpdateCheckService.CompareVersions(latest, current);
        Assert.Equal(expectedSign, Math.Sign(result));
    }

    [Fact]
    public async Task VerifySha256_MatchesKnownHash()
    {
        var temp = Path.Combine(Path.GetTempPath(), "vex-sha-test", Guid.NewGuid().ToString("N") + ".bin");
        Directory.CreateDirectory(Path.GetDirectoryName(temp)!);
        await File.WriteAllBytesAsync(temp, [1, 2, 3, 4, 5]);
        var bytes = await File.ReadAllBytesAsync(temp);
        var hash = Convert.ToHexString(System.Security.Cryptography.SHA256.HashData(bytes)).ToLowerInvariant();

        Assert.True(await UpdateCheckService.VerifySha256Async(temp, hash));
        Assert.False(await UpdateCheckService.VerifySha256Async(temp, new string('0', 64)));
        Directory.Delete(Path.GetDirectoryName(temp)!, recursive: true);
    }

    [Fact]
    public async Task LaunchInstaller_MissingFileFailsAndWritesLog()
    {
        if (!OperatingSystem.IsWindows())
        {
            return;
        }
        var directory = Path.Combine(Path.GetTempPath(), "vex-installer-test", Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(directory);
        var installer = Path.Combine(directory, "缺失.exe");

        var ready = await UpdateCheckService.LaunchInstallerAndAwaitWindowAsync(installer, timeoutMs: 1500);

        Assert.False(ready);
        Assert.True(File.Exists(Path.Combine(directory, "缺失.exe.install.log")));
        Directory.Delete(directory, recursive: true);
    }
}
