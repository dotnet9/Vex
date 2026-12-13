using System.Reflection;

namespace Vex.Core.Services;

public static class ProjectLinks
{
    public static readonly string Website = typeof(App).Assembly
        .GetCustomAttributes<AssemblyMetadataAttribute>()
        .Single(attribute => attribute.Key == nameof(Website)).Value
        ?? throw new InvalidOperationException("Missing website in project configuration.");
}
