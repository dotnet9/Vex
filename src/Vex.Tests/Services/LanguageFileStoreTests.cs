using System.Text;
using System.Text.Json;
using Vex.Services;
using Xunit;

namespace Vex.Tests.Services;

[Collection("VexSequential")]
public sealed class LanguageFileStoreTests : IDisposable
{
    private readonly string _root;

    public LanguageFileStoreTests()
    {
        _root = Path.Combine(Path.GetTempPath(), "vex-langstore-tests", Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(_root);
        Write("Vex.Core_zh-CN.json", """
            {
              "cultureName": "zh-CN",
              "language": "简体中文",
              "description": "core zh-CN",
              "Lang": { "Workspace": { "Switched": "工作区已切换。", "Nested": { "Leaf": "值" } } }
            }
            """);
        Write("Vex.Core_en-US.json", """
            {
              "cultureName": "en-US",
              "language": "English",
              "description": "core en-US",
              "Lang": { "Workspace": { "Switched": "The workspace has switched.", "Nested": { "Leaf": "value" } } }
            }
            """);
        Write("Vex.Git_zh-CN.json", """
            {
              "cultureName": "zh-CN",
              "language": "简体中文",
              "description": "git zh-CN",
              "Lang": { "Errors": { "NoOriginRemote": "未配置 origin 远端。" } }
            }
            """);
        Write("Vex_zh-CN.json", """
            {
              "cultureName": "zh-CN",
              "language": "简体中文",
              "description": "app zh-CN",
              "Lang": { "GitPane": { "GitBadgeNew": "新增" } }
            }
            """);
        Write("templates.json", "{ \"not\": \"a language file\" }");
    }

    public void Dispose()
    {
        Directory.Delete(_root, recursive: true);
    }

    private void Write(string name, string content)
    {
        File.WriteAllText(Path.Combine(_root, name), content, new UTF8Encoding(false));
    }

    [Fact]
    public void Load_DiscoveresProjectsCulturesAndKeys()
    {
        var store = new LanguageFileStore(_root);
        Assert.Equal(["Vex", "Vex.Core", "Vex.Git"], store.Projects);
        Assert.Equal(["zh-CN", "en-US"], store.Cultures);
        Assert.Equal(["Lang.GitPane.GitBadgeNew"], store.Keys("Vex"));
        Assert.Equal(["Lang.Errors.NoOriginRemote"], store.Keys("Vex.Git"));
        Assert.Equal(2, store.Keys("Vex.Core").Count);
        Assert.Contains("Lang.Workspace.Switched", store.Keys("Vex.Core"));
        Assert.Contains("Lang.Workspace.Nested.Leaf", store.Keys("Vex.Core"));
    }

    [Fact]
    public void GetValue_ReadsLeafByFullPath()
    {
        var store = new LanguageFileStore(_root);
        Assert.Equal("工作区已切换。", store.GetValue("Vex.Core", "zh-CN", "Lang.Workspace.Switched"));
        Assert.Equal("The workspace has switched.", store.GetValue("Vex.Core", "en-US", "Lang.Workspace.Switched"));
        Assert.Equal("新增", store.GetValue("Vex", "zh-CN", "Lang.GitPane.GitBadgeNew"));
        Assert.Null(store.GetValue("Vex.Core", "zh-CN", "Lang.Workspace.Missing"));
    }

    [Fact]
    public void SetValue_MarksDirtyAndSaveRewritesFileWithMetadata()
    {
        var store = new LanguageFileStore(_root);
        Assert.True(store.SetValue("Vex.Core", "zh-CN", "Lang.Workspace.Switched", "已切换。"));
        Assert.True(store.IsDirty("Vex.Core", "zh-CN"));
        Assert.False(store.IsDirty("Vex.Core", "en-US"));
        store.Save("Vex.Core", "zh-CN");
        Assert.False(store.IsDirty("Vex.Core", "zh-CN"));
        var json = JsonDocument.Parse(File.ReadAllText(Path.Combine(_root, "Vex.Core_zh-CN.json")));
        Assert.Equal("zh-CN", json.RootElement.GetProperty("cultureName").GetString());
        Assert.Equal("已切换。", json.RootElement.GetProperty("Lang").GetProperty("Workspace")
            .GetProperty("Switched").GetString());
        Assert.Equal("值", json.RootElement.GetProperty("Lang").GetProperty("Workspace")
            .GetProperty("Nested").GetProperty("Leaf").GetString());
    }

    [Fact]
    public void CreateLanguage_WritesEmptyFilesForEveryProject()
    {
        var store = new LanguageFileStore(_root);
        store.CreateLanguage("fr-FR", "Français");
        foreach (var project in new[] { "Vex", "Vex.Core", "Vex.Git" })
        {
            var path = Path.Combine(_root, project + "_fr-FR.json");
            Assert.True(File.Exists(path));
            var json = JsonDocument.Parse(File.ReadAllText(path));
            Assert.Equal("fr-FR", json.RootElement.GetProperty("cultureName").GetString());
            Assert.Equal("Français", json.RootElement.GetProperty("language").GetString());
        }
        Assert.Equal(string.Empty, store.GetValue("Vex.Git", "fr-FR", "Lang.Errors.NoOriginRemote"));
        Assert.Contains("fr-FR", store.Cultures);
    }

    [Fact]
    public void DeleteLanguage_RemovesFilesOfEveryProject()
    {
        var store = new LanguageFileStore(_root);
        store.CreateLanguage("de-DE", "Deutsch");
        store.DeleteLanguage("de-DE");
        Assert.False(File.Exists(Path.Combine(_root, "Vex_de-DE.json")));
        Assert.False(File.Exists(Path.Combine(_root, "Vex.Core_de-DE.json")));
        Assert.False(File.Exists(Path.Combine(_root, "Vex.Git_de-DE.json")));
        Assert.DoesNotContain("de-DE", store.Cultures);
    }

    [Fact]
    public void Load_SkipsFilesWithoutLanguageMetadata()
    {
        var store = new LanguageFileStore(_root);
        Assert.DoesNotContain("templates", store.Projects);
    }

    [Fact]
    public void BuiltInCultures_AreLocked()
    {
        var store = new LanguageFileStore(_root);
        Assert.True(store.IsBuiltin("zh-CN"));
        Assert.False(store.IsBuiltin("fr-FR"));
    }
}
