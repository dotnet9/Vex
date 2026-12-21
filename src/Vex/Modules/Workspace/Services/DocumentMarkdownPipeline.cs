using System;
using System.Collections.Generic;
using System.IO;
using AwA.Arc;
using StreamMark.AwAUI;
using StreamMark.AwAUI.Extensions;
using StreamMark.AwAUI.Images;
using StreamMark.AwAUI.Plugins;
using StreamMark.Mermaid;
using Vex.Modules.Appearance.Services;

namespace Vex.Modules.Workspace.Services;

public sealed class DocumentMarkdownPipeline : IDisposable
{
    private string? _root;
    private ImagePipeline? _images;

    private MarkdownPreferences _options = new();
    public MarkdownServices Services { get; private set; } = CreateServices(null, new());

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
            _images?.Dispose();
            _images = new ImagePipeline(new ImagePipelineOptions
            {
                Policy = new ImagePolicy { AllowedFileRoots = [root!] },
            });
            ImageBaseUri = new Uri(new Uri(full), ".").AbsoluteUri;
            Services = CreateServices(_images, _options);
            return;
        }
        _images?.Dispose();
        _images = null;
        ImageBaseUri = null;
        Services = CreateServices(null, _options);
    }

    private static MarkdownServices CreateServices(ImagePipeline? images, MarkdownPreferences options)
    {
        var plugins = new List<IMarkdownPlugin> { new MarkdownSyntaxPlugin(options), new MarkdownHighlightPlugin() };
        if (options.Diagrams) plugins.Add(new MermaidPlugin());
        var links = new LinkPolicy { AllowedSchemes = ["https", "http", "mailto", "file"] };
        return images is null
            ? new MarkdownServices { Plugins = plugins, Links = links, Math = CSharpMathRenderer.Instance, MediaZoom = options.MediaZoom }
            : new MarkdownServices { Plugins = plugins, Links = links, Math = CSharpMathRenderer.Instance, MediaZoom = options.MediaZoom, Images = images };
    }

    public void Dispose()
    {
        _images?.Dispose();
        _images = null;
    }
}
