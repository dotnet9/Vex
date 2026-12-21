using AwAUI;
using AwAUI.Graphics;
using AwAUI.Graphics.Text;
using AwAUI.Text;
using StreamMark.AwAUI.Extensions;
using StreamMark.AwAUI.Rendering;
using StreamMark.Core.Highlighting;
using StreamMark.Core.Model;
using StreamMark.Core.Parsing;

namespace StreamMark.AwAUI.Plugins;

/// <summary>
/// Markdown 插件：注册语法（白名单组件、方言开关、自定义语法规则、remend 处理器）、渲染（块组件视图、
/// 行内组件、代码围栏视图）与交互（块头部操作）。NativeAOT 安全。
/// </summary>
public interface IMarkdownPlugin
{
    string Name { get; }

    void Configure(MarkdownPluginBuilder builder);
}

/// <summary>自闭合行内组件 / 内嵌对象的统一绘制基类（替代 Avalonia DrawableTextRun，配合 ParagraphBuilder.AddPlaceholder 使用）。</summary>
public abstract class InlineObjectDrawable
{
    /// <summary>逻辑尺寸（宽、高）。</summary>
    public abstract Size Size { get; }

    /// <summary>距顶部到基线的距离（逻辑像素）。</summary>
    public abstract float Baseline { get; }

    /// <summary>在 <paramref name="origin"/>（占位盒左上角）绘制。</summary>
    public abstract void Draw(DrawingContext dc, Point origin, TextEngine textEngine);
}

public sealed class MarkdownPluginBuilder
{
    internal MarkdownPluginBuilder(MarkdownProfileBuilder profile)
    {
        Profile = profile;
    }

    public MarkdownProfileBuilder Profile { get; }

    internal IMathRenderer? Math { get; private set; }
    internal ISyntaxHighlighter? Highlighter { get; private set; }
    internal List<IDiagramRenderer> Diagrams { get; } = [];
    internal Dictionary<string, BlockComponentRegistration> BlockComponents { get; } = new(StringComparer.OrdinalIgnoreCase);
    internal Dictionary<string, IInlineComponentRenderer> InlineComponents { get; } = new(StringComparer.OrdinalIgnoreCase);
    internal Dictionary<string, FenceViewRegistration> FenceViews { get; } = new(StringComparer.OrdinalIgnoreCase);
    internal List<BlockActionDescriptor> BlockActions { get; } = [];
    internal List<PluginDiagnostic> Diagnostics { get; } = [];

    internal string CurrentPlugin { get; set; } = "";
    private readonly Dictionary<string, string> _owners = new(StringComparer.OrdinalIgnoreCase);

    internal void Claim(string key)
    {
        if (_owners.TryGetValue(key, out var previous))
        {
            Diagnostics.Add(new PluginDiagnostic(PluginDiagnosticKind.Replaced,
                $"'{CurrentPlugin}' replaced the {key} registered by '{previous}'.", key, CurrentPlugin, previous));
        }
        _owners[key] = CurrentPlugin;
    }

    public MarkdownPluginBuilder UseMath(IMathRenderer renderer)
    {
        Claim("math");
        Math = renderer;
        return this;
    }

    public MarkdownPluginBuilder UseHighlighter(ISyntaxHighlighter highlighter)
    {
        Claim("highlighter");
        Highlighter = highlighter;
        return this;
    }

    public MarkdownPluginBuilder AddDiagramRenderer(IDiagramRenderer renderer)
    {
        Diagrams.Add(renderer);
        return this;
    }

    public MarkdownPluginBuilder AddBlockComponent(string name, Func<ComponentBlock, BlockView> factory, bool registerTag = true) =>
        AddBlockComponent(name, factory, new BlockComponentOptions { RegisterTag = registerTag });

    public MarkdownPluginBuilder AddBlockComponent(string name, Func<ComponentBlock, BlockView> factory, ComponentTextCollector text, bool registerTag = true) =>
        AddBlockComponent(name, factory, new BlockComponentOptions { Text = text, RegisterTag = registerTag });

    public MarkdownPluginBuilder AddBlockComponent(string name, Func<ComponentBlock, BlockView> factory, BlockComponentOptions options)
    {
        ArgumentNullException.ThrowIfNull(options);
        Claim("block:" + name);
        BlockComponents[name] = new BlockComponentRegistration(factory, options.Text, options.WhileStreaming);
        if (options.RegisterTag)
        {
            Profile.AddComponent(new ComponentSpec(name, ComponentKind.Block) { Content = options.Content });
        }
        return this;
    }

    public MarkdownPluginBuilder AddInlineComponent(string name, IInlineComponentRenderer renderer, ComponentKind kind = ComponentKind.SelfClosing, bool registerTag = true)
    {
        Claim("inline:" + name);
        InlineComponents[name] = renderer;
        if (registerTag)
        {
            Profile.AddComponent(new ComponentSpec(name, kind));
        }
        return this;
    }

    public MarkdownPluginBuilder AddFenceView(string language, Func<CodeBlock, BlockView> factory, bool whileStreaming = false)
    {
        Claim("fence:" + language);
        FenceViews[language] = new FenceViewRegistration(factory, whileStreaming);
        return this;
    }

    public MarkdownPluginBuilder AddBlockAction(BlockActionDescriptor action)
    {
        BlockActions.Add(action);
        return this;
    }
}

internal sealed record FenceViewRegistration(Func<CodeBlock, BlockView> Factory, bool WhileStreaming);

internal sealed record BlockComponentRegistration(Func<ComponentBlock, BlockView> Factory, ComponentTextCollector? Text, bool WhileStreaming);

public sealed record BlockComponentOptions
{
    public ComponentContent Content { get; init; } = ComponentContent.Markdown;
    public bool WhileStreaming { get; init; } = true;
    public ComponentTextCollector? Text { get; init; }
    public bool RegisterTag { get; init; } = true;
}

public interface IInlineComponentRenderer
{
    InlineObjectDrawable? CreateDrawable(InlineObject component, InlineComponentContext context) => null;
    InlineComponentStyle? GetStyle(InlineComponent component, MarkdownStyle style) => null;
    string ToPlainText(InlineObject component) => "";
    bool IsClickable(ComponentAttributes attributes) => false;
}

public sealed record InlineComponentStyle(Color? Foreground = null, Color? Background = null, bool Underline = false, FontWeight? Weight = null);

public sealed record InlineComponentContext(MarkdownStyle Style, float FontSize, Color Foreground, TextEngine TextEngine, float MaxWidth);

[Flags]
public enum BlockActionTargets
{
    Code = 1,
    Table = 2,
    Diagram = 4,
}

public sealed record BlockActionDescriptor(
    string Id,
    string Label,
    VectorPath Icon,
    Func<MarkdownBlock, bool> AppliesTo,
    Func<BlockActionContext, Task> Execute)
{
    public BlockActionTargets Targets { get; init; } = BlockActionTargets.Code;
}

public sealed record BlockActionContext(MarkdownBlock Block, BlockView View, CodeFenceInfo? Fence);

public sealed record CodeFenceInfo(string? Language, string? Path, int? StartLine, int? EndLine)
{
    public static CodeFenceInfo Parse(string? info)
    {
        if (string.IsNullOrWhiteSpace(info))
        {
            return new CodeFenceInfo(null, null, null, null);
        }
        var span = info.AsSpan();
        string? language = null;
        string? path = null;
        int? start = null, end = null;
        var index = 0;
        while (!span.IsEmpty)
        {
            var lead = span.IndexOfAnyExcept(' ', '\t');
            if (lead < 0) break;
            span = span[lead..];
            var sep = span.IndexOfAny(' ', '\t');
            var part = sep < 0 ? span : span[..sep];
            span = sep < 0 ? ReadOnlySpan<char>.Empty : span[(sep + 1)..];
            if (index++ == 0)
            {
                language = part.ToString();
                continue;
            }
            if (part.Contains('=') || part[0] == '{') continue;
            var hash = part.IndexOf("#L", StringComparison.Ordinal);
            if (hash >= 0)
            {
                var rangeSpan = part[(hash + 2)..];
                var firstEnd = rangeSpan.IndexOfAny('-', 'L');
                var firstToken = firstEnd < 0 ? rangeSpan : rangeSpan[..firstEnd];
                if (int.TryParse(firstToken, out var s))
                {
                    start = s;
                    if (firstEnd >= 0)
                    {
                        var lastSep = rangeSpan.LastIndexOfAny('-', 'L');
                        var lastToken = rangeSpan[(lastSep + 1)..];
                        end = int.TryParse(lastToken, out var e) ? e : s;
                    }
                    else
                    {
                        end = s;
                    }
                }
                part = part[..hash];
            }
            if (path is null && (part.Contains('/') || part.Contains('.')))
            {
                path = part.ToString();
            }
        }
        return new CodeFenceInfo(language, path, start, end);
    }
}
