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

    private DocumentMarkdownPipeline Pipeline { get; } = new();

    private State<string>? _text;
    private MarkdownView? _docView;
    private PointerEvent? _press;

    private void OnDocMarkdownReady(Markdown markdown)
    {
        _docView = markdown.View;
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
        var resolved = Vex.Core.Services.LinkResolver.Resolve(args.Url, Path);
        try
        {
            switch (resolved.Kind)
            {
                case Vex.Core.Services.ResolvedLinkKind.Web:
                case Vex.Core.Services.ResolvedLinkKind.File:
                    System.Diagnostics.Process.Start(new System.Diagnostics.ProcessStartInfo(resolved.Path) { UseShellExecute = true });
                    return;
                case Vex.Core.Services.ResolvedLinkKind.Directory:
                    System.Diagnostics.Process.Start("explorer.exe", $"\"{resolved.Path}\"");
                    return;
            }
        }
        catch (Exception error)
        {
            CodeWF.Toolkit.Logging.Logger.Warn($"[DocWindow] {error}", error);
        }
    }

    protected override void OnMount()
    {
        Pipeline.Update(Path);
        try
        {
            _text = new State<string>(File.ReadAllText(Path));
        }
        catch (Exception)
        {
            _text = new State<string>(string.Empty);
        }
        Invalidate();
    }

    protected override void OnUnmount()
    {
        _text = null;
        Pipeline.Dispose();
    }
}
