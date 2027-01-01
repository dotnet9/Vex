using System;
using Vex.Core.Services;
using Xunit;

namespace Vex.Core.Tests;

public sealed class StartupReportTests
{
    [Fact]
    public void Format_RoundsMillisecondsAndPhases()
    {
        Assert.Equal("[Startup] ui-ready=1235ms", StartupReport.Format("ui-ready", TimeSpan.FromMilliseconds(1234.6)));
        Assert.Equal("[Startup] first-document=0ms", StartupReport.Format("first-document", TimeSpan.Zero));
    }
}
