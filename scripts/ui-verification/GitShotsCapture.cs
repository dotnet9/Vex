using Avalonia.Controls;
using Avalonia.Headless;
using Avalonia.Media;
using Avalonia.Threading;
using Avalonia.VisualTree;
using Vex.Git;
using Vex.Modules.Git.ViewModels;
using Vex.Modules.Git.Views;
using Vex.Modules.Shell.ViewModels;
using Vex.Modules.Shell.Views;

internal static class GitShotsCapture
{
        public static void Run(VerificationVexApp app, MainWindow window, string output)
    {
        var vm = (MainWindowViewModel)window.DataContext!;
        void Render() { Dispatcher.UIThread.RunJobs(); window.UpdateLayout(); Dispatcher.UIThread.RunJobs(); }
        void Pump(Task task)
        {
            var deadline = DateTime.UtcNow.AddSeconds(12);
            while (!task.IsCompleted && DateTime.UtcNow < deadline) { Render(); Thread.Sleep(10); }
            task.GetAwaiter().GetResult(); Render();
        }
        void Shot(string name)
        {
            Render();
            window.CaptureRenderedFrame()?.Save(Path.Combine(output, name));
            Console.WriteLine("SHOT " + name);
        }

        window.Width = 1440; window.Height = 948;
        var folder = Path.Combine(Path.GetTempPath(), "vex-git-shots", Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(folder);
        Pump(vm.OpenStartupDocumentAsync([folder]));
        Render();

        var gitPanel = window.GetVisualDescendants().OfType<ShellGitView>().Single();
        var git = (ShellGitViewModel)gitPanel.DataContext!;
        
        vm.EnterGitMode();
        Pump(git.RefreshAsync());
        Shot("native-git-empty.png");

        
        GitService.InitRepository(folder);
        var service = new GitService(folder);
        service.SetIdentity("Dotnet9(dotnet9.com)", "632871194@qq.com");
        Directory.CreateDirectory(Path.Combine(folder, "笔记"));
        File.WriteAllText(Path.Combine(folder, "笔记", "架构设计.md"), "# 架构总览\n\n编辑器采用单文档模型，视图共享状态。\n切换布局时保留当前章节位置与撤销栈。\n");
        File.WriteAllText(Path.Combine(folder, "笔记", "模板中心调研.md"), "### 模板格式\n\n模板携带 YAML 元数据。\n");
        
        Pump(git.RefreshAsync());
        git.AllChecked = true; git.Summary = "init: 初始化本地仓库";
        Pump(git.CommitAsync());
        Thread.Sleep(1100);
        File.WriteAllText(Path.Combine(folder, "笔记", "架构设计.md"), "# 架构总览\n\n编辑器采用单文档模型，四视图共享同一份文档状态。\n视图间通过 IWorkspaceDocumentState 同步光标与选区。\n切换布局时保留当前章节位置与撤销栈。\n");
        Directory.CreateDirectory(Path.Combine(folder, "草稿"));
        File.WriteAllText(Path.Combine(folder, "草稿", "待整理.md"), "# 待整理\n\n- 阅读视图的断行规则\n");
        Pump(git.RefreshAsync());
        git.SelectedChange = git.Changes.FirstOrDefault(c => c.Kind == GitChangeKind.Modified);
        Shot("native-git-changes.png");

        
        git.Summary = "docs: 四视图共享状态"; Pump(git.CommitAsync());
        Thread.Sleep(1100);
        Pump(git.RefreshAsync());
        git.ShowHistoryTab();
        git.SelectedCommit = git.History.FirstOrDefault(); Render();
        Shot("native-git-history.png");

        
        git.ShowChangesTab();
        Pump(git.RefreshAsync());
        File.WriteAllText(Path.Combine(folder, "笔记", "架构设计.md"), "# 架构总览\n\n编辑器采用单文档模型，Split 对照。\n视图间通过 IWorkspaceDocumentState 同步光标与选区。\n");
        Pump(git.RefreshAsync());
        git.SelectedChange = git.Changes.FirstOrDefault(c => c.Kind == GitChangeKind.Modified);
        git.DiffMode = GitDiffViewMode.Split; Render();
        Shot("native-git-split.png");
        
        File.WriteAllText(Path.Combine(folder, "草稿", "新特性.md"), "# 新特性\n\n- Split 两栏等分\n- 长行自动换行不横穿\n");
        Pump(git.RefreshAsync());
        git.SelectedChange = git.Changes.FirstOrDefault(c => c.Kind == GitChangeKind.Untracked);
        Render();
        Shot("native-git-split-added.png");

        vm.ExitGitMode();
        Console.WriteLine("Git shots done");
    }
}
