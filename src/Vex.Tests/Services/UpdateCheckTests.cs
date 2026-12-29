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

    [Theory]
    [InlineData("win-x64", "Vex-v3.0.0.70-win-x64-setup.exe")]
    [InlineData("linux-x64", "Vex-v3.0.0.70-linux-x64.deb")]
    [InlineData("linux-arm64", "Vex-v3.0.0.70-linux-arm64.deb")]
    [InlineData("osx-x64", "Vex-3.0.0.70-osx-x64.dmg")]
    [InlineData("osx-arm64", "Vex-3.0.0.70-osx-arm64.dmg")]
    public void ExactPackageForRuntime(string rid, string expected)
    {
        var template = UpdateCheckService.AssetTemplateFor(rid)!;
        Assert.Equal(expected, template.Replace("{version}", "3.0.0.70"));
        Assert.True(UpdateCheckService.AssetMatches(template, expected, "3.0.0.7"));
        Assert.False(UpdateCheckService.AssetMatches(template, expected + ".sha256", "3.0.0.7"));
        Assert.Null(UpdateCheckService.AssetTemplateFor("win-arm64"));
    }

    private sealed class DownloadHandler(string mode) : HttpMessageHandler
    {
        protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
        {
            var checksum = request.RequestUri!.AbsolutePath.EndsWith(".sha256");
            var hash = Convert.ToHexString(System.Security.Cryptography.SHA256.HashData("file"u8));
            if (checksum && mode == "missing" || !checksum && mode == "failure")
                return Task.FromResult(new HttpResponseMessage(System.Net.HttpStatusCode.NotFound));
            var body = mode switch { "bad" => new string('g', 64), "mismatch" => new string('0', 64), _ => hash };
            return Task.FromResult(new HttpResponseMessage { Content = new StringContent(checksum ? body + (mode == "wrong-name" ? "  other" : "  package") : "file") });
        }
    }

    [Theory]
    [InlineData("missing")]
    [InlineData("wrong-name")]
    [InlineData("bad")]
    [InlineData("mismatch")]
    [InlineData("failure")]
    [InlineData("valid")]
    public async Task OnlyVerifiedDownloadsReplaceDestination(string mode)
    {
        var dir = Directory.CreateTempSubdirectory("vex-update-");
        var path = Path.Combine(dir.FullName, "package");
        await File.WriteAllTextAsync(path, "previous");
        using var client = new HttpClient(new DownloadHandler(mode));
        var download = UpdateCheckService.DownloadVerifiedAsync("https://example.invalid/package", path, transport: client);
        if (mode == "valid") await download;
        else if (mode is "missing" or "failure") await Assert.ThrowsAsync<HttpRequestException>(() => download);
        else await Assert.ThrowsAsync<InvalidDataException>(() => download);
        Assert.Equal(mode == "valid" ? "file" : "previous", await File.ReadAllTextAsync(path));
        Assert.Single(dir.EnumerateFiles());
        dir.Delete(true);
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
