using Vex.Core.Services;
using Xunit;

namespace Vex.Core.Tests;

public sealed class LargeFilePolicyTests
{
    private const long Mb = 1024L * 1024;

    [Theory]
    [InlineData(0)]
    [InlineData(1)]
    [InlineData(10 * Mb - 1)]
    public void Advise_ReturnsNullBelowNoticeThreshold(long length)
    {
        Assert.Null(LargeFilePolicy.Advise(length));
    }

    [Fact]
    public void Advise_NoticesAtNoticeThreshold()
    {
        var advice = LargeFilePolicy.Advise(10 * Mb);
        Assert.NotNull(advice);
        Assert.Equal(LargeFileLevel.Notice, advice!.Level);
        Assert.Equal(10, advice.Megabytes);
    }

    [Fact]
    public void Advise_WarnsAtWarningThreshold()
    {
        Assert.Equal(LargeFileLevel.Warning, LargeFilePolicy.Advise(50 * Mb)!.Level);
        Assert.Equal(LargeFileLevel.Warning, LargeFilePolicy.Advise(1024L * Mb)!.Level);
    }
}
