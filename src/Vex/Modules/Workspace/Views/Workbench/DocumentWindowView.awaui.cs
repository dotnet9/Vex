using System;
using System.IO;
using AwA.Arc;
using AwAUI.Mvvm;
using AwAUI.UI;
using StreamMark.AwAUI;
using StreamMark.AwAUI.Extensions;
using StreamMark.Mermaid;
using Vex.Modules.Workspace.Services;

namespace Vex.Modules.Workspace.Views.Workbench;

public sealed partial class DocumentWindowView
{
    public string Path { get; set; } = string.Empty;

    public string Title { get; set; } = string.Empty;

    private DocumentMarkdownPipeline Pipeline { get; } = new();

    private State<string>? _text;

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
