using System.Runtime.CompilerServices;

namespace Lang.WorkbenchView.ExportTests;

internal static class TestBoot
{
    [ModuleInitializer]
    internal static void Initialize() =>
        RuntimeHelpers.RunClassConstructor(typeof(AwA.Arc.ArcThemeManager).TypeHandle);
}
