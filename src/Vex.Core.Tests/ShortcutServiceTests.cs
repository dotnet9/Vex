using Vex.Core.Services;
using Xunit;

namespace Vex.Core.Tests;

public sealed class ShortcutServiceTests
{
    [Fact]
    public void GestureOf_ReturnsDefaultAndOverrideAndBlank()
    {
        var shortcuts = new ShortcutService();
        Assert.Equal("Ctrl+S", shortcuts.GestureOf("file.save"));
        Assert.True(shortcuts.TryRebind("file.save", "Ctrl+9"));
        Assert.Equal("Ctrl+9", shortcuts.GestureOf("file.save"));
        Assert.True(shortcuts.TryRebind("file.save", ""));
        Assert.Equal("Ctrl+S", shortcuts.GestureOf("file.save"));
        Assert.Equal(string.Empty, shortcuts.GestureOf("unknown.command"));
    }

    [Fact]
    public void TryRebind_RejectsConflictsAndUnknownCommands()
    {
        var shortcuts = new ShortcutService();
        Assert.False(shortcuts.TryRebind("file.save", "Ctrl+N"));
        Assert.False(shortcuts.TryRebind("made.up", "Ctrl+9"));
        Assert.True(shortcuts.TryRebind("file.save", "Ctrl+S"));
    }

    [Fact]
    public void ConflictingCommand_FindsOtherCommandAndSkipsSelf()
    {
        var shortcuts = new ShortcutService();
        Assert.Equal("file.new", shortcuts.ConflictingCommand("file.save", "Ctrl+N"));
        Assert.Null(shortcuts.ConflictingCommand("file.save", "Ctrl+S"));
        Assert.True(shortcuts.TryRebind("file.save", "Ctrl+9"));
        Assert.Null(shortcuts.ConflictingCommand("file.save", "Ctrl+9"));
    }

    [Fact]
    public void OverridesSurviveConflictingDefaultWhenOtherReboundFirst()
    {
        var shortcuts = new ShortcutService();
        Assert.True(shortcuts.TryRebind("file.new", "Ctrl+K"));
        Assert.True(shortcuts.TryRebind("file.quick-open", "Ctrl+N"));
        Assert.Equal("Ctrl+K", shortcuts.GestureOf("file.new"));
        Assert.Equal("Ctrl+N", shortcuts.GestureOf("file.quick-open"));
    }

    [Fact]
    public void ResetAndResetAllRestoreDefaults()
    {
        var shortcuts = new ShortcutService();
        shortcuts.TryRebind("file.save", "Ctrl+Shift+S");
        shortcuts.TryRebind("file.new", "Ctrl+K");
        shortcuts.Reset("file.save");
        Assert.Equal("Ctrl+S", shortcuts.GestureOf("file.save"));
        Assert.Equal("Ctrl+K", shortcuts.GestureOf("file.new"));
        shortcuts.ResetAll();
        Assert.Equal("Ctrl+N", shortcuts.GestureOf("file.new"));
    }

    [Fact]
    public void LoadIgnoresUnknownKeysAndBlankValues()
    {
        var shortcuts = new ShortcutService();
        shortcuts.Load(new Dictionary<string, string>
        {
            ["file.save"] = "Ctrl+Shift+S",
            ["made.up"] = "Ctrl+9",
            ["file.new"] = "",
        });
        Assert.Equal("Ctrl+Shift+S", shortcuts.GestureOf("file.save"));
        Assert.Equal("Ctrl+N", shortcuts.GestureOf("file.new"));
        var snapshot = shortcuts.SnapshotOverrides();
        Assert.Equal(["file.save"], snapshot.Keys);
    }

    [Fact]
    public void ChangedEventAndVersionBumpOnMutations()
    {
        var shortcuts = new ShortcutService();
        var changes = 0;
        shortcuts.Changed += () => changes++;
        shortcuts.TryRebind("file.save", "Ctrl+9");
        var versionAfterRebind = shortcuts.Version;
        shortcuts.TryRebind("file.save", "Ctrl+9");
        Assert.Equal(versionAfterRebind, shortcuts.Version);
        Assert.Equal(1, changes);
    }
}
