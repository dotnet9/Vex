using Avalonia;
using Avalonia.Controls;
using Avalonia.Layout;
using Avalonia.Media;
using CodeWF.Avalonia.Markdown.Controls;

namespace Vex.Modules.Help.Views;

public sealed class HelpDocumentWindow : Window
{
    public HelpDocumentWindow(string title, string markdown)
    {
        Title = title;
        Width = 860;
        Height = 680;
        MinWidth = 520;
        MinHeight = 360;
        FontFamily = new FontFamily("Segoe UI, Microsoft YaHei UI, PingFang SC, Noto Sans CJK SC");
        var viewer = new MarkdownViewer
        {
            Markdown = markdown,
            
            IsDiagramEditingEnabled = false,
            HorizontalAlignment = HorizontalAlignment.Stretch,
            VerticalAlignment = VerticalAlignment.Stretch,
            Margin = new Thickness(28, 22, 28, 32),
        };
        viewer.Bind(BackgroundProperty, this.GetResourceObservable("VexPreviewBackgroundBrush"));
        var scroll = new ScrollViewer { Content = viewer };
        scroll.Bind(BackgroundProperty, this.GetResourceObservable("VexPreviewBackgroundBrush"));
        Content = scroll;
        this.Bind(BackgroundProperty, this.GetResourceObservable("VexWindowBackgroundBrush"));
    }
}
