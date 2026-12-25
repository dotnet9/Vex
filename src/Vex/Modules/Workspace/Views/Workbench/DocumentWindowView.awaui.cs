using System;
using System.IO;
using AwA.Arc;
using AwAUI.Mvvm;
using AwAUI.UI;
using StreamMark.AwAUI;
using StreamMark.AwAUI.Extensions;
using StreamMark.AwAUI.Rendering;
using StreamMark.Mermaid;
using Vex.Modules.Workspace.Services;

namespace Vex.Modules.Workspace.Views.Workbench;

public sealed partial class DocumentWindowView
{
    public string Path { get; set; } = string.Empty;

    public string Title { get; set; } = string.Empty;
    public ViewModels.WorkbenchViewModel Owner { get; set; } = null!;

    private DocumentMarkdownPipeline Pipeline { get; } = new();

    private State<string>? _text;
    private MarkdownView? _docView;
    private PointerEvent? _press;

    private void OnDocMarkdownReady(Markdown markdown)
    {
        if (_docView is not null)
        {
            _docView.ImageClicked -= OnDocImageClicked;
        }
        _docView = markdown.View;
        Pipeline.AttachView(_docView);
        if (_docView is not null)
        {
            _docView.ImageClicked += OnDocImageClicked;
            Root?.RequestAfterLayout(Pipeline.NotifyDocumentChanged);
        }
    }

    private void OnDocImageClicked(object? sender, ImageClickedEventArgs args)
    {
        if (!Pipeline.MediaZoom)
        {
            args.Handled = true;
        }
    }

    private void RecordPress(PointerEvent press)
    {
        _press = press;
    }

    private void OnDocLinkClicked(LinkClickedEventArgs args)
    {
        if (string.IsNullOrWhiteSpace(args.Url)) return;
        args.Handled = true;
        Vex.Services.MarkdownSelectionInterop.EndStalePress(_docView, _press);
        Owner.OpenMarkdownLink(args.Url, args.Text, args.RequiresConfirmation, Path);
    }

    private void OnDocumentChanged(object? sender, System.ComponentModel.PropertyChangedEventArgs args)
    {
        if (args.PropertyName == nameof(Owner.Writing))
        {
            Pipeline.Configure(Owner.Writing.Markdown);
            Invalidate();
        }
        if (args.PropertyName is not (nameof(Owner.Markdown) or nameof(Owner.FilePath) or nameof(Owner.IsGuiding))) return;
        if (_text is not null && !Owner.IsGuiding && Owner.Store.IsCurrent(Path)) _text.Value = Owner.Markdown;
    }

    protected override void OnMount()
    {
        Pipeline.MenuTextResolver = command => MarkdownMenuText.Resolve(Owner, command);
        Pipeline.Configure(Owner.Writing.Markdown);
        Pipeline.Update(Path);
        Owner.PropertyChanged += OnDocumentChanged;
        try
        {
            _text = new State<string>(Owner.Store.IsCurrent(Path) ? Owner.Markdown : File.ReadAllText(Path));
        }
        catch (Exception error)
        {
            CodeWF.Toolkit.Logging.Logger.Warn($"[DocWindow.Read] {error.Message}", error);
            _text = new State<string>(Owner.T(Lang.WorkbenchView.ErrorMessageCannotOpenFile));
        }
        Invalidate();
    }

    protected override void OnUnmount()
    {
        if (_docView is not null)
        {
            _docView.ImageClicked -= OnDocImageClicked;
            _docView = null;
        }
        Owner.PropertyChanged -= OnDocumentChanged;
        _text = null;
        Pipeline.Dispose();
    }
}
