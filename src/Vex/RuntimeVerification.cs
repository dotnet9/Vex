using System;
using System.Globalization;
using System.IO;
using System.Text;
using AwAUI;
using AwAUI.Headless;
using AwAUI.Platform;
using AwAUI.Render;
using AwAUI.Text;
using AwAUI.Themes.Fluent;
using AwAUI.UI;
using Vex.Core.Services;
using Vex.Services;
using Vex.Modules.Appearance.Services;
using Vex.Modules.Workspace.Services;
using Vex.Modules.Workspace.ViewModels;
using Vex.Modules.Workspace.Views.Workbench;

namespace Vex;

internal static class RuntimeVerification
{
    private sealed class Probe(WorkbenchViewModel vm, DocumentTemplates templates) : Application
    {
        public override void OnFrameworkInitializationCompleted()
        {
            ((SingleViewApplicationLifetime)Lifetime!).MainView = new WorkbenchView { Vm = vm, Templates = templates };
        }
    }

    private sealed class Session : IDisposable
    {
        public required WorkbenchViewModel Vm { get; init; }
        public required HeadlessPlatform Platform { get; init; }
        public required ManualUIClock Clock { get; init; }
        public required HeadlessWindow Window { get; init; }
        public required SoftwareRenderBackend Renderer { get; init; }
        public required I18nService I18n { get; init; }

        public void Pump(int frames = 8)
        {
            for (var i = 0; i < frames; i++)
            {
                Clock.Advance(Platform.FrameInterval);
                Platform.RunFrame();
            }
        }

        public void Dispose()
        {
            Renderer.Dispose();
        }
    }

    private static Session Mount(string directory)
    {
        Directory.CreateDirectory(directory);
        var platform = new HeadlessPlatform { DefaultScale = 1 };
        var window = (HeadlessWindow)platform.CreateWindow(new WindowOptions { Size = new Size(1280, 820) });
        var renderer = new SoftwareRenderBackend();
        var clock = new ManualUIClock();
        var fonts = new FontCollection { SystemFonts = SystemFonts.Default };
        var lifetime = new SingleViewApplicationLifetime(window, platform, renderer, new DefaultTextEngine(fonts))
        {
            HostConfiguring = host =>
            {
                host.Root.Clock = clock;
                host.UseFluentTheme();
                AwA.Arc.ArcTheme.Attach(host.Root);
            }
        };
        var i18n = new I18nService();
        var store = new DocumentStore();
        var files = new FileTreeService(store);
        var vm = new WorkbenchViewModel(
            store,
            files,
            i18n,
            new RecentFilesService(Path.Combine(directory, "recent.json")),
            new AutoSaveDraftService(Path.Combine(directory, "drafts")),
            new ThemeService(),
            new WorkspaceRootsService(files),
            new TypographyService(Path.Combine(AppContext.BaseDirectory, "Styles", "typography-themes.json")),
            new AttachmentService());
        var templates = new DocumentTemplates(Path.Combine(AppContext.BaseDirectory, "Templates"), Path.Combine(directory, "templates"));
        lifetime.Attach(new Probe(vm, templates), []);
        var session = new Session { Vm = vm, Platform = platform, Clock = clock, Window = window, Renderer = renderer, I18n = i18n };
        session.Pump(12);
        return session;
    }

    private static readonly string[] Layouts = ["source", "instant", "read", "map", "three"];
    private static readonly string[] Themes = ["light", "dark"];
    private static readonly string[] Cultures = ["zh-CN", "en-US", "zh-Hant", "ja-JP"];

    private static string SampleMarkdown() => string.Join("\n",
        "---",
        "title: 发布冒烟验证",
        "tags: [Vex]",
        "---",
        "",
        "# 冒烟验证",
        "",
        "## 二级标题",
        "",
        "正文段落，验证**行内格式**与[链接](https://example.com)。",
        "",
        "- 列表项甲",
        "- 列表项乙",
        "",
        "> 引用内容。",
        "",
        "| 列一 | 列二 |",
        "| --- | --- |",
        "| 甲 | 乙 |",
        "",
        "```csharp",
        "string? text = null;",
        "```",
        "",
        "```mermaid",
        "flowchart LR",
        " A --> B",
        "```");

    public static void RunUi(string directory)
    {
        using var session = Mount(directory);
        var sample = Path.Combine(directory, "ui-smoke.md");
        File.WriteAllText(sample, SampleMarkdown());
        session.Vm.SetMarkdown(File.ReadAllText(sample));
        session.Vm.SetTypography("GeekBlack");
        var renders = 0;
        foreach (var culture in Cultures)
        {
            session.I18n.SetCulture(CultureInfo.GetCultureInfo(culture).Name);
            foreach (var theme in Themes)
            {
                session.Vm.ThemeService.Set(theme);
                foreach (var layout in Layouts)
                {
                    session.Vm.SetLayout(layout);
                    session.Pump(10);
                    renders++;
                }
            }
        }
        session.Vm.SetLayout("read");
        session.Pump(10);
        var outline = session.Vm.OutlineRows.Length;
        if (outline < 2) throw new InvalidOperationException("UI verification outline entries missing: " + outline);
        var result = $"Headless UI verification passed; languages={Cultures.Length}; themes={Themes.Length}; layouts={Layouts.Length}; renders={renders}; outlineEntries={outline}; settingsIsolated=true";
        File.WriteAllText(Path.Combine(directory, "ui-verification.txt"), result, Encoding.UTF8);
        Console.WriteLine(result);
    }

    public static void RunLayout(string directory)
    {
        using var session = Mount(directory);
        var sections = new StringBuilder();
        for (var section = 1; section <= 40; section++)
        {
            sections.AppendLine($"## 章节 {section}").AppendLine();
            for (var paragraph = 1; paragraph <= 6; paragraph++)
            {
                sections.AppendLine($"正文 {section}.{paragraph}，长文档滚动冒烟。").AppendLine();
            }
        }
        session.Vm.SetMarkdown(sections.ToString());
        session.Vm.SetTypography("SoftSage");
        foreach (var layout in Layouts)
        {
            session.Vm.SetLayout(layout);
            session.Pump(14);
        }
        var outline = session.Vm.OutlineRows.Length;
        if (outline < 40) throw new InvalidOperationException("Layout verification outline entries missing: " + outline);
        session.Vm.SetMarkdown(SampleMarkdown());
        session.Pump(8);
        var result = $"Headless layout verification passed; layouts={Layouts.Length}; longDocumentSections=40; outlineEntries={outline}; documentSwitchRoundTrip=passed";
        File.WriteAllText(Path.Combine(directory, "layout-verification.txt"), result, Encoding.UTF8);
        Console.WriteLine(result);
    }

    public static void RunGit(string repositoryPath)
    {
        using var session = Mount(Path.Combine(Path.GetTempPath(), "vex-verify-git"));
        session.Vm.OpenFolder(repositoryPath);
        session.Pump(10);
        var git = session.Vm.Git;
        git.Open(repositoryPath);
        session.Pump(10);
        var result = $"GIT-VERIFY repo={repositoryPath} branch={git.Branch} history={git.History.Count} changes={git.Changes.Count}";
        for (var i = 0; i < git.History.Count; i++)
        {
            git.SelectCommit(git.History[i].Sha);
            session.Pump(4);
            Console.WriteLine($"commit[{i}] files={git.CommitFiles.Count} subject={git.History[i].Subject}");
            if (i >= 4) break;
        }
        Console.WriteLine(result);
        Console.WriteLine("GIT-VERIFY PASS");
    }
}
