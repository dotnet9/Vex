using System;
using System.IO;
using AwA.Arc;
using AwAUI.Mvvm;
using AwAUI.UI;
using StreamMark.AwAUI;
using StreamMark.AwAUI.Extensions;
using StreamMark.Mermaid;

namespace Vex.Modules.Workspace.Views.Workbench;

public sealed partial class DocumentWindowView
{
    public string Path { get; set; } = string.Empty;

    public string Title { get; set; } = string.Empty;

    public MarkdownServices Services { get; } = new()
    {
        Plugins = [new MermaidPlugin()],
    };

    private State<string>? _text;

    protected override void OnMount()
    {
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
    }
}
