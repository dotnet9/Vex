using System;
using System.IO;
using Vex.Services;
using Xunit;

namespace Vex.Tests.UiVerification;

public sealed class MarkdownSelectionTests
{
    [Fact]
    public void EndStalePress_ToleratesMissingViewAndPress()
    {
        MarkdownSelectionInterop.EndStalePress(null, null);
    }

    [Fact]
    public void LinkHandlers_DisarmStalePressInAllMarkdownViews()
    {
        Assert.True(TryFindRepoRoot(out var root), "repository root not found");
        foreach (var name in new[] { "PreviewPane", "InstantPane", "DocumentWindowView" })
        {
            var source = File.ReadAllText(Path.Combine(root, "src", "Vex", "Modules", "Workspace", "Views", "Workbench", name + ".awaui.cs"));
            Assert.Contains("EndStalePress", source);
        }
    }

    private static bool TryFindRepoRoot(out string root)
    {
        var directory = new DirectoryInfo(AppContext.BaseDirectory);
        while (directory is not null && !Directory.Exists(Path.Combine(directory.FullName, "src")))
        {
            directory = directory.Parent;
        }
        root = directory?.FullName ?? string.Empty;
        return directory is not null;
    }
}
