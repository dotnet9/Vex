using System;
using System.Collections.Generic;
using System.IO;
using AwA.Arc;
using StreamMark.AwAUI;
using StreamMark.AwAUI.Extensions;
using StreamMark.AwAUI.Images;
using StreamMark.AwAUI.Plugins;
using Vex.FormulaMath;
using Vex.Modules.Appearance.Services;

namespace Vex.Modules.Workspace.Services;

public sealed class DocumentMarkdownPipeline : IDisposable
{
    private string? _root;
    private ImagePipeline? _images;
    private readonly List<ImagePipeline> _retiredImages = [];
    private MarkdownView? _view;
    private readonly List<VexTocBlockView> _tocViews = [];
    private IMarkdownPlugin? _tableActions;

    internal void ConfigureTableActions(string label, Func<string, System.Threading.Tasks.Task> export)
    {
        _tableActions = new ReaderTableActions(label, export);
        Services = CreateServices(_images, _options);
    }

    private MarkdownPreferences _options = new();
    private readonly bool _instant;
    public MarkdownServices Services { get; private set; }
    public Func<StreamMark.AwAUI.Selection.MarkdownMenuCommand, string?>? MenuTextResolver { get; set; }
    public Func<StreamMark.Core.Model.CodeBlock, string, bool>? OnDiagramSourceEdit { get; set; }
    public bool MediaZoom => _options.MediaZoom;

    public DocumentMarkdownPipeline(bool instant = false)
    {
        _instant = instant;
        Services = CreateServices(null, _options);
    }

    public void AttachView(MarkdownView? view)
    {
        _view = view;
        NotifyDocumentChanged();
    }

    public void NotifyDocumentChanged()
    {
        foreach (var toc in _tocViews)
        {
            toc.RefreshOutline();
        }
    }

    public void RefreshRemoteImages()
    {
        Services.Images.Memory.Clear();
        RetireImages(_images);
        _images = _root is not null
            ? new ImagePipeline(new ImagePipelineOptions { Policy = new ImagePolicy { AllowedFileRoots = [_root] } })
            : new ImagePipeline();
        Services = CreateServices(_images, _options);
    }

    public void Configure(MarkdownPreferences options)
    {
        if (_options == options) return;
        _options = options;
        Services = CreateServices(_images, options);
    }

    public string? ImageBaseUri { get; private set; }

    public void Update(string? documentPath)
    {
        if (string.IsNullOrEmpty(documentPath))
        {
            if (_root is null) return;
            _root = null;
        }
        else
        {
            var full = Path.GetFullPath(documentPath);
            var root = Path.GetDirectoryName(full);
            if (string.Equals(_root, root, StringComparison.OrdinalIgnoreCase)) return;
            _root = root;
            RetireImages(_images);
            _images = new ImagePipeline(new ImagePipelineOptions
            {
                Policy = new ImagePolicy { AllowedFileRoots = [root!] },
            });
            ImageBaseUri = new Uri(new Uri(full), ".").AbsoluteUri;
            Services = CreateServices(_images, _options);
            return;
        }
        RetireImages(_images);
        _images = null;
        ImageBaseUri = null;
        Services = CreateServices(null, _options);
    }

    private void RetireImages(ImagePipeline? pipeline)
    {
        if (pipeline is null) return;
        pipeline.Memory.Clear();
        while (_retiredImages.Count >= 4)
        {
            _retiredImages[0].Dispose();
            _retiredImages.RemoveAt(0);
        }
        _retiredImages.Add(pipeline);
    }

    private MarkdownServices CreateServices(ImagePipeline? images, MarkdownPreferences options)
    {
        var plugins = new List<IMarkdownPlugin>
        {
            new MarkdownSyntaxPlugin(
                options,
                () => _view,
                toc => { if (!_tocViews.Contains(toc)) _tocViews.Add(toc); },
                toc => _tocViews.Remove(toc)),
            new MarkdownHighlightPlugin(),
        };
        if (_tableActions is not null) plugins.Add(_tableActions);
        if (options.Diagrams)
        {
            plugins.Add(new VexMermaidPlugin(
                VexMermaidDiagramRenderer.Shared,
                (code, source) => OnDiagramSourceEdit?.Invoke(code, source) ?? false));
        }
        var links = new LinkPolicy { AllowedSchemes = ["https", "http", "mailto", "file"] };
        var menuText = new Func<StreamMark.AwAUI.Selection.MarkdownMenuCommand, string>(command =>
            MenuTextResolver?.Invoke(command) ?? StreamMark.AwAUI.Selection.MarkdownContextMenu.DefaultText(command));
        return images is null
            ? new MarkdownServices { Plugins = plugins, Links = links, Math = FormulaRenderer.Instance, ContextMenu = !_instant, MenuText = menuText }
            : new MarkdownServices { Plugins = plugins, Links = links, Math = FormulaRenderer.Instance, Images = images, ContextMenu = !_instant, MenuText = menuText };
    }

    public void Dispose()
    {
        _tocViews.Clear();
        _view = null;
        _images?.Dispose();
        _images = null;
        foreach (var retired in _retiredImages)
        {
            retired.Dispose();
        }
        _retiredImages.Clear();
    }
}
