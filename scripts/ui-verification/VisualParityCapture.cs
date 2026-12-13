using Avalonia;
using Avalonia.Controls;
using Avalonia.Headless;
using Avalonia.Input;
using Avalonia.Media;
using Avalonia.VisualTree;
using Avalonia.Threading;
using Vex.Core.Services;
using Vex.Modules.Shell.Services;
using Vex.Modules.Shell.ViewModels;
using Vex.Modules.Shell.Views;

internal static class VisualParityCapture
{
    public const int Width = 1440;
    public const int Height = 900;

        public static string SampleDocument => File.ReadAllText(Path.Combine(AppContext.BaseDirectory, "parity-sample.md"));

    public static void Run(VerificationVexApp app, MainWindow window, string output)
    {
        var vm = (MainWindowViewModel)window.DataContext!;
        void Render()
        {
            Dispatcher.UIThread.RunJobs();
            window.UpdateLayout();
            LayoutSettle.Run();
            Dispatcher.UIThread.RunJobs();
            window.UpdateLayout();
            Dispatcher.UIThread.RunJobs();
        }

        window.Width = Width; window.Height = Height; Render();
        
        
        
        app.Resolve<IShellOverlayService>().StartUpdateWatch();
        vm.Appearance.SelectLanguageByCulture("zh-CN");
        vm.Appearance.SelectThemeByKey("light");
        vm.Appearance.SelectPaletteByKey("indigo");
        vm.Appearance.SelectedTypography = vm.Appearance.TypographyOptions.First(option => option.Key == "Simple");
        vm.Layout.IsSidebarVisible = true;
        vm.Layout.IsOutlineVisible = false;
        var files = app.Resolve<ShellFilesViewModel>();
        if (!files.IsListView) files.ToggleListView();
        files.SetSortKey("name-asc");
        
        const char cNewline = (char)10;
        CodeWF.Toolkit.EventBus.EventBus.Default.Publish(
            new Vex.Core.Messaging.MarkdownTextChangedCommand(SampleDocument, 1, 1, SampleDocument.Count(character => character == cNewline) + 1));
        Render();
        
        Thread.Sleep(900);
        Render();

        
        
        
        Thread.Sleep(2600);
        Render();
        Capture("01-instant", () => Select(vm, "instant"));
        Capture("02-source", () => Select(vm, "source"));
        Capture("03-read", () => Select(vm, "read"));
        Capture("04-map", () => { Select(vm, "map"); DelayMap(); });
        Capture("05-source-render", () => Select(vm, "source-render"));
        Capture("06-three", () => { Select(vm, "three"); DelayMap(); });
        Capture("07-appearance-menu", () =>
        {
            Select(vm, "instant");
            var appearance = window.FindControl<ShellAppearanceMenuView>("AppearanceMenu")!;
            appearance.AppearanceButton.Flyout!.ShowAt(appearance.AppearanceButton);
            Render();
        });
        Capture("08-preferences", () =>
        {
            CloseFlyout(window);
            
            vm.Layout.EnableMotion = true;
            _ = app.Resolve<IShellOverlayService>().ShowPreferencesAsync(app.Resolve<ShellPreferencesViewModel>(), "appearance");
            Render();
        });
        Capture("09-typography-gallery", () =>
        {
            app.Resolve<ShellPreferencesViewModel>().Close();
            Render();
            vm.Workbench.ShowTypography = true;
            Render();
        });
        Capture("10-presentation", () =>
        {
            vm.Workbench.ShowTypography = false;
            vm.Workbench.StartPresentation();
            Render();
        });
        vm.Workbench.StopPresentation(); Render();

        void Capture(string name, Action setup)
        {
            setup();
            Render();
            ResetScrolls();
            Render();
            
            ResetScrolls();
            Dispatcher.UIThread.RunJobs();
            
            var settling = System.Diagnostics.Stopwatch.StartNew();
            while (settling.ElapsedMilliseconds < 350)
            {
                AvaloniaHeadlessPlatform.ForceRenderTimerTick();
                Render();
                Thread.Sleep(8);
            }
            ResetScrolls();
            Render();
            window.CaptureRenderedFrame()?.Save(Path.Combine(output, name + ".png"));
            Console.WriteLine("CAPTURED " + name);
        }

        
        
        void ResetScrolls()
        {
            if (window.Workspace.FindControl<Vex.Modules.Workspace.Views.MarkdownEditorView>("EditorGuideTarget")
                    ?.FindControl<CodeWF.Avalonia.Markdown.Editor.Controls.MarkdownEditorView>("MarkdownEditor") is { } source)
            {
                source.Editor.CaretOffset = 0;
                source.Editor.ScrollToHome();
                foreach (var scroll in source.GetVisualDescendants().OfType<ScrollViewer>()) scroll.Offset = default;
            }
            foreach (Control? host in new Control?[]
            {
                window.Workspace.FindControl<Control>("PreviewGuideTarget"),
                window.Workspace.FindControl<Control>("InstantGuideTarget"),
            })
            {
                if (host is null) continue;
                foreach (var scroll in host.GetVisualDescendants().OfType<ScrollViewer>()) scroll.Offset = default;
            }
        }

        static void Select(MainWindowViewModel vm, string layout)
        {
            vm.Workbench.ShowTypography = false;
            vm.Workbench.SelectLayout(layout);
        }

        
        void DelayMap()
        {
            for (var i = 0; i < 6; i++)
            {
                Dispatcher.UIThread.RunJobs();
                window.UpdateLayout();
            }
        }

        static void CloseFlyout(MainWindow window)
        {
            var menu = window.FindControl<ShellAppearanceMenuView>("AppearanceMenu")!;
            if (menu.AppearanceButton.Flyout?.IsOpen == true) menu.AppearanceButton.Flyout.Hide();
        }
    }
}
