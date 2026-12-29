using Vex.Modules.Workspace.Services;
using Xunit;

namespace Vex.Core.Tests;

public sealed class DocumentTemplatesTests : IDisposable
{
    private readonly DirectoryInfo _root = Directory.CreateTempSubdirectory("vex-templates-");
    private readonly DocumentTemplates _catalog;
    private readonly string _users;
    private readonly string _builtins;
    private readonly DocumentTemplate _item = new("My", "Alpha", "# Title\nBody", new(Tags: ["demo"]), false);

    public DocumentTemplatesTests()
    {
        _builtins = _root.CreateSubdirectory("builtin").FullName;
        _users = _root.CreateSubdirectory("users").FullName;
        _catalog = new DocumentTemplates(_builtins, _users);
    }

    public void Dispose() => _root.Delete(true);

    [Theory]
    [InlineData(" ")]
    [InlineData("..")]
    [InlineData("../escape")]
    [InlineData(@"a\b")]
    [InlineData("name.")]
    [InlineData("nul.md")]
    [InlineData("LPT3")]
    [InlineData("COM1.tmp")]
    [InlineData("a:b")]
    [InlineData("test*")]
    public void RejectsInvalidNamesAndGroups(string part)
    {
        Assert.Throws<ArgumentException>(() => _catalog.Save(_item with { Name = part }));
        Assert.Throws<ArgumentException>(() => _catalog.Save(_item with { Group = part }));
        Assert.Empty(_catalog.Load());
    }

    [Fact]
    public void BuiltinsCannotBeShadowedOrRemoved()
    {
        var folder = Directory.CreateDirectory(Path.Combine(_builtins, _item.Group));
        File.WriteAllText(Path.Combine(folder.FullName, "Alpha.md"), "protected");
        var builtin = Assert.Single(_catalog.Load());
        Assert.True(builtin.BuiltIn);
        Assert.Throws<InvalidOperationException>(() => _catalog.Save(_item));
        Assert.Throws<InvalidOperationException>(() => _catalog.Delete(builtin));
        Assert.Throws<InvalidOperationException>(() => _catalog.Save(_item with { Name = "Other" }, builtin));
        Assert.Equal("protected", Assert.Single(_catalog.Load()).Body);
    }

    [Fact]
    public void OverwriteAndRenameKeepMetadataConsistent()
    {
        _catalog.Save(_item);
        Assert.Throws<IOException>(() => _catalog.Save(_item));
        var changed = _item with { Body = "new", Metadata = new(Tags: ["new"]) };
        _catalog.Save(changed, _item);
        var renamed = changed with { Group = "Daily", Name = "Beta" };
        _catalog.Save(renamed, changed);
        var current = Assert.Single(_catalog.Load());
        Assert.Equal(renamed.Id, current.Id);
        Assert.Equal("new", current.Body);
        Assert.Equal(["new"], current.Tags);
        _catalog.Save(_item);
        Assert.Throws<IOException>(() => _catalog.Save(_item, current));
        Assert.Equal(2, _catalog.Load().Length);
        _catalog.Delete(current);
        Assert.Equal(_item.Id, Assert.Single(_catalog.Load()).Id);
        Assert.DoesNotContain("Beta", File.ReadAllText(Path.Combine(_users, "templates.json")));
    }

    [Fact]
    public void ExternalChangesAreNeverOverwritten()
    {
        _catalog.Save(_item);
        File.WriteAllText(Path.Combine(_users, "templates.json"), "{}");
        Assert.Throws<IOException>(() => _catalog.Delete(_item));
        var current = Assert.Single(_catalog.Load());
        File.WriteAllText(Path.Combine(_users, "My", "Alpha.md"), "outside");
        Assert.Throws<IOException>(() => _catalog.Save(_item, current));
        Assert.Throws<IOException>(() => _catalog.Delete(current));
        Assert.Equal("outside", Assert.Single(_catalog.Load()).Body);
    }

    [Fact]
    public void RollbackRestoresTheOriginalBodyWhenMetadataCannotBeWritten()
    {
        Directory.CreateDirectory(Path.Combine(_users, "templates.json"));
        var folder = Directory.CreateDirectory(Path.Combine(_users, _item.Group));
        var path = Path.Combine(folder.FullName, "Alpha.md");
        File.WriteAllText(path, "original");
        var previous = Assert.Single(_catalog.Load());
        Assert.True(Record.Exception(() => _catalog.Save(_item, previous)) is IOException or UnauthorizedAccessException);
        Assert.Equal("original", File.ReadAllText(path));
        Assert.True(Record.Exception(() => _catalog.Delete(previous)) is IOException or UnauthorizedAccessException);
        Assert.Equal("original", File.ReadAllText(path));
        Assert.Single(folder.EnumerateFiles());
    }
}
