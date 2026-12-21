using System.Collections.Frozen;
using System.Collections.Immutable;
using StreamMark.AwAUI.Extensions;
using StreamMark.AwAUI.Rendering;
using StreamMark.Core.Highlighting;
using StreamMark.Core.Model;
using StreamMark.Core.Parsing;

namespace StreamMark.AwAUI.Plugins;

public sealed class PluginRegistry
{
    private readonly FrozenDictionary<string, BlockComponentRegistration> _blockComponents;
    private readonly FrozenDictionary<string, IInlineComponentRenderer> _inlineComponents;
    private readonly bool _hasComponentTexts;
    private readonly FrozenDictionary<string, FenceViewRegistration> _fenceViews;
    private readonly ImmutableArray<BlockActionDescriptor> _codeActions;
    private readonly ImmutableArray<BlockActionDescriptor> _tableActions;
    private readonly ImmutableArray<BlockActionDescriptor> _diagramActions;

    internal PluginRegistry(MarkdownServices services)
    {
        var builder = new MarkdownPluginBuilder(new MarkdownProfileBuilder());
        IEnumerable<IMarkdownPlugin> plugins = [BuiltInComponentsPlugin.Instance, .. services.Plugins];
        foreach (var plugin in plugins)
        {
            builder.CurrentPlugin = plugin.Name;
            try
            {
                plugin.Configure(builder);
            }
            catch (Exception e)
            {
                throw new PluginConfigurationException(plugin.Name, e);
            }
        }
        if (services.Math is not null && builder.Math is not null)
        {
            builder.Diagnostics.Add(new PluginDiagnostic(PluginDiagnosticKind.Replaced, "A plugin replaced MarkdownServices.Math.", "math", null, nameof(MarkdownServices)));
        }
        if (services.Highlighter is not null && builder.Highlighter is not null)
        {
            builder.Diagnostics.Add(new PluginDiagnostic(PluginDiagnosticKind.Replaced, "A plugin replaced MarkdownServices.Highlighter.", "highlighter", null, nameof(MarkdownServices)));
        }
        Diagnostics = [.. builder.Diagnostics];
        Math = builder.Math ?? services.Math;
        Highlighter = builder.Highlighter ?? services.Highlighter;
        Diagrams = [.. builder.Diagrams, .. services.Diagrams];
        _blockComponents = builder.BlockComponents.ToFrozenDictionary(StringComparer.OrdinalIgnoreCase);
        _inlineComponents = builder.InlineComponents.ToFrozenDictionary(StringComparer.OrdinalIgnoreCase);
        _hasComponentTexts = builder.BlockComponents.Values.Any(r => r.Text is not null);
        _fenceViews = builder.FenceViews.ToFrozenDictionary(StringComparer.OrdinalIgnoreCase);
        BlockActions = [.. builder.BlockActions];
        _codeActions = [.. BlockActions.Where(a => a.Targets.HasFlag(BlockActionTargets.Code))];
        _tableActions = [.. BlockActions.Where(a => a.Targets.HasFlag(BlockActionTargets.Table))];
        _diagramActions = [.. BlockActions.Where(a => a.Targets.HasFlag(BlockActionTargets.Diagram))];
        Profile = builder.Profile.Build();
    }

    public MarkdownProfile Profile { get; }
    public IMathRenderer? Math { get; }
    public ISyntaxHighlighter? Highlighter { get; }
    public ImmutableArray<IDiagramRenderer> Diagrams { get; }
    public ImmutableArray<BlockActionDescriptor> BlockActions { get; }
    public ImmutableArray<PluginDiagnostic> Diagnostics { get; }

    public ImmutableArray<BlockActionDescriptor> ActionsFor(BlockActionTargets target) => target switch
    {
        BlockActionTargets.Code => _codeActions,
        BlockActionTargets.Table => _tableActions,
        BlockActionTargets.Diagram => _diagramActions,
        _ => [.. BlockActions.Where(a => (a.Targets & target) != 0)],
    };

    public IDiagramRenderer? FindDiagramRenderer(string? language)
    {
        foreach (var renderer in Diagrams)
        {
            if (renderer.CanRender(language)) return renderer;
        }
        return null;
    }

    public bool TryGetBlockComponent(string name, out Func<ComponentBlock, BlockView> factory)
    {
        if (_blockComponents.TryGetValue(name, out var registration))
        {
            factory = registration.Factory;
            return true;
        }
        factory = null!;
        return false;
    }

    internal BlockComponentRegistration? FindBlockComponent(ComponentBlock component) =>
        _blockComponents.TryGetValue(component.Name, out var registration) && (!component.IsOpen || registration.WhileStreaming)
            ? registration
            : null;

    public IInlineComponentRenderer? FindInlineComponent(string name) => _inlineComponents.GetValueOrDefault(name);

    public ComponentTextCollector? FindComponentText(string name) =>
        _hasComponentTexts && _blockComponents.TryGetValue(name, out var registration) ? registration.Text : null;

    internal ComponentTextCollector? FindComponentText(ComponentBlock component) =>
        _hasComponentTexts ? FindBlockComponent(component)?.Text : null;

    internal FenceViewRegistration? FindFenceView(CodeBlock code) =>
        code.Language is { } language && _fenceViews.TryGetValue(language, out var registration) && (!code.IsOpen || registration.WhileStreaming)
            ? registration
            : null;
}
