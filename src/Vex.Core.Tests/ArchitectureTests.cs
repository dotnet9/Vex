using System.Reflection.Metadata;
using System.Reflection.PortableExecutable;
using Xunit;

namespace Vex.Core.Tests;

public sealed class ArchitectureTests
{
    [Fact]
    public void CoreDoesNotConsumeDesktopUiTypes()
    {
        using var file = File.OpenRead(typeof(Vex.Core.Models.AppSettings).Assembly.Location);
        using var assembly = new PEReader(file);
        var metadata = assembly.GetMetadataReader();
        var namespaces = metadata.TypeReferences.Select(handle =>
            metadata.GetString(metadata.GetTypeReference(handle).Namespace)).Distinct().ToArray();
        foreach (var prefix in new[] { "AwAUI", "AwA.Arc", "StreamMark.AwAUI", "Avalonia", "System.Windows", "Vex.Modules.Workspace.Views" })
            Assert.DoesNotContain(namespaces, name => name == prefix || name.StartsWith(prefix + ".", StringComparison.Ordinal));
    }
}
