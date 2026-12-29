using Xunit;

namespace Vex.Tests;

[CollectionDefinition("VexSequential")]
public sealed class VexSequentialCollection : IDisposable
{
    public VexSequentialCollection()
    {
        UiVerification.SettingsIsolation.Begin();
    }

    public void Dispose()
    {
        UiVerification.SettingsIsolation.End();
    }
}
