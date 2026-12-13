using CodeWF.Avalonia.Markdown.Tests;
using CodeWF.Avalonia.Markdown.Controls;
using global::Avalonia.Controls;
using global::Avalonia.Controls.Presenters;
using global::Avalonia.Controls.Templates;
using global::Avalonia.Headless;
using global::Avalonia.Threading;
using Xunit;

namespace CodeWF.Avalonia.Markdown.Tests;

[Collection("AvaloniaPlatform")]
public sealed class WindowedStackPanelDecoratorTests(AvaloniaPlatformFixture platform)
{
    public static TheoryData<string> HostNames { get; } = new(["markdown", "controls"]);

    [Theory]
    [MemberData(nameof(HostNames))]
    public void ShortContentKeepsItsNaturalWidthInsideAnAutoColumn(string hostName) => platform.Run(() =>
    {
        var panel = CreatePanel(hostName);
        panel.AddItem(new TextBlock { Text = "Natural width for table-cell content", TextWrapping = global::Avalonia.Media.TextWrapping.Wrap });
        var grid = new Grid { ColumnDefinitions = new ColumnDefinitions("Auto,*") };
        grid.Children.Add(panel.View);
        var window = new Window { Width = 500, Height = 300, Content = grid };
        window.Show();
        try
        {
            Dispatcher.UIThread.RunJobs(); window.UpdateLayout();
            Assert.InRange(panel.View.Bounds.Width, 100, 500);
            Assert.True(panel.View.DesiredSize.Height < 100);
        }
        finally { window.Close(); }
    });

    [Theory]
    [MemberData(nameof(HostNames))]
    public void UnregisteredChildSharesItsBandInsteadOfShiftingEveryLaterBlock(string hostName) => platform.Run(() =>
    {
        var panel = CreatePanel(hostName);
        var blocks = new List<Control>();
        for (var i = 1; i <= 4; i++)
        {
            var block = new Border { Height = i * 20 };
            blocks.Add(block);
            panel.AddItem(block);
        }

        var toolbar = new Border { Height = 12 };
        panel.View.Children.Insert(1, toolbar);

        var presenter = new ScrollContentPresenter { Content = panel.View };
        var scroll = new ScrollViewer
        {
            Template = new FuncControlTemplate<ScrollViewer>((_, scope) =>
            {
                scope.Register("PART_ScrollContentPresenter", presenter);
                return presenter;
            })
        };

        var window = new Window { Width = 300, Height = 100, Content = scroll };
        window.Show();
        Dispatcher.UIThread.RunJobs();
        window.CaptureRenderedFrame()?.Dispose();
        Dispatcher.UIThread.RunJobs();
        try
        {
            
            Assert.Equal(4, panel.ItemCount);
            Assert.Equal(0, blocks[0].Bounds.Y);
            Assert.Equal(20, toolbar.Bounds.Y);
            Assert.Equal(32, blocks[1].Bounds.Y);
            Assert.Equal(72, blocks[2].Bounds.Y);
            Assert.Equal(132, blocks[3].Bounds.Y);
            Assert.Equal(212, panel.View.DesiredSize.Height);
            Assert.Equal(52, panel.GetItemHeight(1));
            Assert.Equal(72, panel.GetItemTop(2));
        }
        finally
        {
            window.Close();
            Dispatcher.UIThread.RunJobs();
        }
    });

    [Theory]
    [MemberData(nameof(HostNames))]
    public void TrailingUnregisteredChildLandsBelowTheLastBlock(string hostName) => platform.Run(() =>
    {
        var panel = CreatePanel(hostName);
        var first = new Border { Height = 30 };
        var second = new Border { Height = 40 };
        panel.AddItem(first);
        panel.AddItem(second);
        var footnote = new Border { Height = 15 };
        panel.View.Children.Add(footnote);

        var presenter = new ScrollContentPresenter { Content = panel.View };
        var scroll = new ScrollViewer
        {
            Template = new FuncControlTemplate<ScrollViewer>((_, scope) =>
            {
                scope.Register("PART_ScrollContentPresenter", presenter);
                return presenter;
            })
        };

        var window = new Window { Width = 300, Height = 100, Content = scroll };
        window.Show();
        Dispatcher.UIThread.RunJobs();
        window.CaptureRenderedFrame()?.Dispose();
        Dispatcher.UIThread.RunJobs();
        try
        {
            Assert.Equal(0, first.Bounds.Y);
            Assert.Equal(30, second.Bounds.Y);
            
            Assert.Equal(70, footnote.Bounds.Y);
            Assert.Equal(85, panel.View.DesiredSize.Height);
        }
        finally
        {
            window.Close();
            Dispatcher.UIThread.RunJobs();
        }
    });

    private static IPanelAdapter CreatePanel(string hostName) => hostName switch
    {
        "markdown" => new MarkdownAdapter(new global::CodeWF.Avalonia.Markdown.Controls.WindowedStackPanel()),
        _ => new ControlsAdapter(new global::CodeWF.Avalonia.Controls.Controls.WindowedStackPanel()),
    };

    private interface IPanelAdapter
    {
        Panel View { get; }

        int ItemCount { get; }

        void AddItem(Control control);

        double GetItemHeight(int index);

        double GetItemTop(int index);
    }

    private sealed class MarkdownAdapter(global::CodeWF.Avalonia.Markdown.Controls.WindowedStackPanel panel) : IPanelAdapter
    {
        public Panel View => panel;

        public int ItemCount => panel.ItemCount;

        public void AddItem(Control control) => panel.AddItem(control);

        public double GetItemHeight(int index) => panel.GetItemHeight(index);

        public double GetItemTop(int index) => panel.TryGetItemTop(index, out var top) ? top : double.NaN;
    }

    private sealed class ControlsAdapter(global::CodeWF.Avalonia.Controls.Controls.WindowedStackPanel panel) : IPanelAdapter
    {
        public Panel View => panel;

        public int ItemCount => panel.ItemCount;

        public void AddItem(Control control) => panel.AddItem(control);

        public double GetItemHeight(int index) => panel.GetItemHeight(index);

        public double GetItemTop(int index) => panel.TryGetItemTop(index, out var top) ? top : double.NaN;
    }
}
