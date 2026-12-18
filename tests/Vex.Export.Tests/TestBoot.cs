using System.Runtime.CompilerServices;

namespace Vex.Export.Tests;

internal static class TestBoot
{
    [ModuleInitializer]
    internal static void Initialize() =>
        RuntimeHelpers.RunClassConstructor(typeof(AwA.Arc.ArcThemeManager).TypeHandle);
}
