using Avalonia;
using Avalonia.Controls;
using Avalonia.Controls.Primitives;
using Avalonia.Headless;
using Avalonia.Threading;
using Avalonia.VisualTree;
using Vex.Core.Messaging;
using Vex.Git;
using Vex.Modules.Git.ViewModels;
using Vex.Modules.Git.Views;
using Vex.Modules.Shell.ViewModels;
using Vex.Modules.Shell.Views;

internal static class GitPanelVerification
{
        public static void Run(VerificationVexApp app, MainWindow window, string output)
    {
        var vm = (MainWindowViewModel)window.DataContext!;
        void Check(bool value, string message)
        {
            if (!value) throw new InvalidOperationException(message);
            Console.WriteLine("PASS " + message);
        }
        void Render() { Dispatcher.UIThread.RunJobs(); window.UpdateLayout(); Dispatcher.UIThread.RunJobs(); }
        void Pump(Task task)
        {
            var deadline = DateTime.UtcNow.AddSeconds(12);
            while (!task.IsCompleted && DateTime.UtcNow < deadline) { Render(); Thread.Sleep(10); }
            Check(task.IsCompleted, "Async operation completes"); task.GetAwaiter().GetResult(); Render();
        }
        T Control<T>(string name) where T : Control => window.GetVisualDescendants().OfType<T>().Single(x => x.Name == name);
        IReadOnlyList<T> Controls<T>() where T : Control => window.GetVisualDescendants().OfType<T>().ToList();

        window.Width = 1280; window.Height = 820;
        var folder = Path.Combine(Path.GetTempPath(), "vex-uia-git", Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(folder);
        
        Pump(vm.OpenStartupDocumentAsync([folder]));
        Render();
        Check(!vm.IsGitMode, "Startup stays in files mode");
        Check(!Control<ShellGitView>("GitPanel").IsVisible, "Git panel hidden in files mode");

        
        var railFiles = Control<ToggleButton>("RailFilesToggle");
        var railGit = Control<ToggleButton>("RailGitToggle");
        Check(railFiles.IsChecked == true && railGit.IsChecked == false, "Rail files mode checked by default");
        railGit.Command!.Execute(null); Render();
        Check(vm.IsGitMode && railGit.IsChecked == true && !railFiles.IsChecked!.Value, "Rail switches to git mode");
        Check(Control<ShellGitView>("GitPanel").IsVisible, "Git panel visible in git mode");
        
        Check(!Controls<ShellFilesView>().Any(v => v.IsEffectivelyVisible), "Files sidebar leaves the stage in git mode");
        
        Check(!Control<ToggleButton>("TitlebarSidebarToggle").IsVisible, "Titlebar sidebar toggle hidden in git mode");
        Check(!Control<ToggleButton>("TitlebarOutlineToggle").IsVisible, "Titlebar outline toggle hidden in git mode");
        
        vm.ShowFindPanel(); Render();
        Check(!vm.IsGitMode, "Find action returns to files mode first");

        
        vm.EnterGitMode(); Render();
        var initButton = Control<Button>("InitRepoButton");
        Check(initButton.IsVisible, "Empty hero shows initialize button");
        Pump(((ShellGitViewModel)Control<ShellGitView>("GitPanel").DataContext!).InitRepositoryAsync()); Render(); Render();
        Check(GitService.IsRepository(folder), "Initialize creates a local repository");
        Check(!initButton.IsEffectivelyVisible, "Hero leaves the stage after initialization");
        var git = (ShellGitViewModel)Control<ShellGitView>("GitPanel").DataContext!;
        Check(git.BranchName == "main", "Default branch is main (prototype wording)");
        Check(git.IsCleanWorkdir, "Clean workdir shows blank state");
        
        Console.Error.WriteLine("STAGE queue-pump begin");
        var pumpDeadline = DateTime.UtcNow.AddSeconds(4);
        while (DateTime.UtcNow < pumpDeadline)
        {
            try { Dispatcher.UIThread.RunJobs(); }
            catch (Exception ex)
            {
                Console.Error.WriteLine("QUEUE CRASH STACK:");
                Console.WriteLine(ex.ToString());
                throw;
            }
            Thread.Sleep(50);
        }
        Console.Error.WriteLine("STAGE queue-pump survived");
        
        try { object? nothing = null; _ = nothing!.ToString(); }
        catch (NullReferenceException probe)
        {
            Console.Error.WriteLine("PROBE STACK: " + (string.IsNullOrWhiteSpace(probe.StackTrace) ? "<EMPTY>" : probe.StackTrace));
        }
        Console.Error.WriteLine("STAGE write-baseline");

        
        
        File.WriteAllText(Path.Combine(folder, "笔记.md"), "# 笔记\n\n第一稿。\n");
        Pump(git.RefreshAsync());
        git.AllChecked = true; git.Summary = "docs: 初始化笔记";
        Console.Error.WriteLine("STAGE commit-1 begin");
        Pump(git.CommitAsync());
        Console.Error.WriteLine("STAGE commit-1 done");
        Pump(git.RefreshAsync());
        Console.Error.WriteLine("STAGE refresh-2 done");
        Check(git.Changes.Count == 0, "Commit clears the working tree");
        File.WriteAllText(Path.Combine(folder, "笔记.md"), "# 笔记\n\n第一稿改。\n");
        File.WriteAllText(Path.Combine(folder, "草稿箱.md"), "# 草稿\n");
        Pump(git.RefreshAsync());
        Check(git.Changes.Count == 2, "Changes lists tracked modification and untracked file");
        var modified = git.Changes.Single(c => c.Kind == GitChangeKind.Modified);
        var untracked = git.Changes.Single(c => c.Kind == GitChangeKind.Untracked);
        Check(modified.Checked && !untracked.Checked, "Tracked pre-checked, untracked unchecked (prototype seed)");
        Check(git.AllChecked == false, "Stage-all checkbox reflects partial selection");
        git.AllChecked = true; Render();
        Check(git.CheckedCount == 2, "Stage-all checks every change");
        Check(!git.CanCommit, "Commit disabled without summary");
        git.Summary = "docs: 加入草稿箱"; Render();
        Check(git.CanCommit, "Commit enabled with summary and checked files");
        Thread.Sleep(1100);
        Pump(git.CommitAsync()); Pump(git.RefreshAsync());
        Check(git.Changes.Count == 0, "Commit clears the working tree");
        Check(git.IsCleanWorkdir, "Clean workdir blank returns after commit");

        
        File.WriteAllText(Path.Combine(folder, "笔记.md"), "# 笔记\n\n第二稿。\n");
        Pump(git.RefreshAsync());
        git.Summary = "docs: 第二稿"; Pump(git.CommitAsync()); Pump(git.RefreshAsync());
        git.ShowHistoryTab(); Render();
        Check(git.IsHistoryTab, "History tab activates");
        Check(git.History.Count == 3, "History lists all three commits");
        Check(git.History[0].Subject.StartsWith("docs: 第二稿"), "Newest commit first");
        git.SelectedCommit = git.History[0]; Render();
        Check(git.HasCommitDetail, "Commit detail header renders");
        Check(git.CommitFiles.Count == 1 && git.CommitFiles[0].Path == "笔记.md", "Commit file list shows changed path");
        
        Check(git.UnifiedRows.Any(r => r.IsDeleted) && git.UnifiedRows.Any(r => r.IsAdded), "Modification diff pairs deletion and addition");
        
        git.SelectedCommit = git.History[^1]; Render();
        Check(git.History[^1].Subject == "docs: 初始化笔记" && git.CommitFiles.All(f => f.Path == "笔记.md"), "Initial commit lists only the first file");
        Check(git.UnifiedRows.All(r => r.IsAdded), "Initial-state diff renders added lines for the file");
        
        
        var commitFilesGrid = window.GetVisualDescendants().OfType<Grid>()
            .FirstOrDefault(g => g.ColumnDefinitions.Count == 3 && g.ColumnDefinitions[1].Width.IsAuto
                && g.ColumnDefinitions[0].Width.IsAbsolute && Math.Abs(g.ColumnDefinitions[0].Width.Value - git.CommitFileListWidth.Value) < .1);
        Check(commitFilesGrid is not null && git.CommitFileListWidth.Value == 220, "Commit file list column binds the draggable width");
        git.CommitFileListWidth = new Avalonia.Controls.GridLength(300); Render();
        Check(Math.Abs(commitFilesGrid!.ColumnDefinitions[0].Width.Value - 300) < .1, "Commit file list width is draggable via the view model");
        git.CommitFileListWidth = new Avalonia.Controls.GridLength(220); Render();
        git.SelectedCommit = git.History[0]; Render();

        
        git.ShowChangesTab();
        File.WriteAllText(Path.Combine(folder, "笔记.md"), "# 笔记\n\n第三稿：四视图共享同一份文档状态。\n");
        Pump(git.RefreshAsync());
        var changeItem = git.Changes.Single(c => c.Kind == GitChangeKind.Modified);
        git.SelectedChange = changeItem; Render();
        Check(git.HasDiffSelection && git.HasDiffText, "Selecting a change renders its diff");
        Check(git.IsUnified && git.UnifiedRows.Any(r => r.IsDeleted) && git.UnifiedRows.Any(r => r.IsAdded),
            "Unified diff pairs deletion and addition");
        Check(git.UnifiedRows.All(r => r.LeftNumberText.Length == 0 || int.TryParse(r.LeftNumberText, out _)),
            "Unified rows carry numeric line numbers");
        git.DiffMode = GitDiffViewMode.Split; Render();
        Check(git.IsSplit && git.SplitRows.Any(p => p.Left.IsDeleted && p.Right.IsAdded), "Split diff pairs sides row-by-row");
        
        Check(git.HasDiffText, "Split mode keeps the diff area visible");
        Check(Control<ItemsControl>("SplitDiff").IsVisible, "Split diff ItemsControl is bound in split mode");
        git.DiffMode = GitDiffViewMode.Unified; Render();
        Check(git.HasDiffText && Control<ItemsControl>("UnifiedDiff").IsVisible, "Unified diff ItemsControl is bound");

        
        Check(!git.HasRemote && git.RemoteChipText.Length == 0, "No remote chip before configuration");
        Pump(git.SaveRemoteAsync("git@github.com:dotnet9/vex-notes.git"));
        Check(git.IsSshRemote && git.RemoteChipText == "origin · SSH", "SSH remote shows warn chip wording");
        Pump(git.SaveRemoteAsync("https://github.com/dotnet9/vex-notes.git"));
        Check(!git.IsSshRemote && git.RemoteChipText == "origin · HTTPS", "HTTPS remote switches chip wording");
        Check(git.RepoName == "vex-notes", "Repo name derives from remote url");
        
        Check(git.CanPush, "Sync button stays clickable while in sync (GHD semantics)");
        Check(git.PushHint.Contains("与远程同步"), "Sync hint wording matches prototype");

        
        var preferencesView = OpenPreferences(window);
        Check(preferencesView.GetVisualDescendants().OfType<ListBox>().Single().ItemCount == 7,
            "Preferences has seven categories with Git");
        preferencesView.SelectCategory("git"); Render();
        var toggles = preferencesView.GetVisualDescendants().OfType<ToggleButton>().Where(b => b.Classes.Contains("pref-switch")).ToList();
        Check(toggles.Any(t => t.Name == "GitAutoCommit"), "Git page hosts auto-commit switch");
        
        var gitPref = preferencesView.GetVisualDescendants().OfType<Slider>().FirstOrDefault();
        Check(gitPref is not null && gitPref.Minimum == 5 && gitPref.Maximum == 120, "Git page hosts commit interval slider 5 to 120");
        var messageBox = preferencesView.GetVisualDescendants().OfType<TextBox>().FirstOrDefault(b => b.Name == "GitAutoCommitMessage");
        Check(messageBox is not null && messageBox.Text == "auto: {date}", "Git page message template defaults to auto: {date}");
        ClosePreferences(preferencesView);

        Console.WriteLine("Git panel verification PASS");
    }

    private static ShellPreferencesOverlayView OpenPreferences(MainWindow window)
    {
        CodeWF.Toolkit.EventBus.EventBus.Default.Publish(new ShellActionCommand(ShellActionKind.ShowPreferences));
        var deadline = DateTime.UtcNow.AddSeconds(10);
        while (true)
        {
            Dispatcher.UIThread.RunJobs(); window.UpdateLayout(); Dispatcher.UIThread.RunJobs();
            var view = window.GetVisualDescendants().OfType<ShellPreferencesOverlayView>().FirstOrDefault();
            if (view is not null) return view;
            if (DateTime.UtcNow > deadline) throw new TimeoutException("Preferences did not open");
            Thread.Sleep(20);
        }
    }

    private static void ClosePreferences(ShellPreferencesOverlayView view) =>
        ((ShellPreferencesViewModel)view.DataContext!).Close();
}
