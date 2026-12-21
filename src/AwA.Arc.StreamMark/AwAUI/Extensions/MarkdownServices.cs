using System.Runtime.CompilerServices;
using System.Runtime.ExceptionServices;
using AwAUI;
using AwAUI.UI;
using StreamMark.AwAUI.Images;
using StreamMark.AwAUI.Plugins;
using StreamMark.AwAUI.Transcript;
using StreamMark.Core.Highlighting;
using StreamMark.Core.Pacing;
using StreamMark.Core.Parsing;
using StreamMark.Core.Streaming;

namespace StreamMark.AwAUI.Extensions;

/// <summary>包装图片基准路径的上下文值类型（避免与普通 string 上下文冲突）。</summary>
public sealed record MarkdownImageBaseUri(string? Value);

/// <summary>包装文档内图片最大显示尺寸的上下文值类型。</summary>
public sealed record MarkdownImageMaxSize(Size? Value);

/// <summary>
/// 渲染扩展的集合：公式、代码高亮、图表、图片、安全策略与插件。
/// 可通过 <see cref="Provide"/> 在组件树中向子树级联提供，也可直接传给 <c>MarkdownView</c> / <c>TranscriptView</c>。
/// </summary>
public sealed class MarkdownServices
{
    public static MarkdownServices Default { get; } = new();

    private PluginRegistry? _registry;
    private ExceptionDispatchInfo? _registryError;
    private readonly Lock _registryLock = new();
    private readonly ConditionalWeakTable<StreamingDocument, object> _mismatchReported = new();

    /// <summary>插件（公式、高亮、图表、组件等）。内置组件（details、think、kbd、引用、diff 等）总是启用。</summary>
    public IReadOnlyList<IMarkdownPlugin> Plugins { get; init; } = [];

    /// <summary>兼容写法：等同于注册一个只提供公式的插件。</summary>
    public IMathRenderer? Math { get; init; }

    /// <summary>兼容写法：等同于注册一个只提供代码高亮的插件。</summary>
    public ISyntaxHighlighter? Highlighter { get; init; }

    /// <summary>兼容写法：等同于注册只提供图表渲染的插件。</summary>
    public IReadOnlyList<IDiagramRenderer> Diagrams { get; init; } = [];

    private static ImagePipeline? s_defaultImages;

    /// <summary>HTML 中作者指定的颜色如何处理（默认 Readable：对比度不足时回退主题色）。</summary>
    public HtmlColorMode HtmlColors { get; init; } = HtmlColorMode.Readable;

    /// <summary>链接安全策略：允许的协议、确认要求。</summary>
    public LinkPolicy Links { get; init; } = LinkPolicy.Default;

    /// <summary>引用来源（<c>&lt;Citation id&gt;</c> 悬停卡片与点击），没有时只显示标签。</summary>
    public ISourceProvider? Sources { get; init; }

    /// <summary>显示右键菜单（复制、复制为 Markdown、全选、查找）。</summary>
    public bool ContextMenu { get; init; } = true;

    /// <summary>点击图片打开缩放查看器。</summary>
    public bool MediaZoom { get; init; } = true;

    /// <summary>右键菜单文字（每次打开菜单时调用，可随界面语言变化）。</summary>
    public Func<Selection.MarkdownMenuCommand, string> MenuText { get; init; } = Selection.MarkdownContextMenu.DefaultText;

    /// <summary>代码块选项：行号、折叠、下载、diff 模式。</summary>
    public CodeBlockOptions CodeBlocks { get; init; } = CodeBlockOptions.Default;

    /// <summary>图片管线（加载策略、内存 / 磁盘缓存）。默认进程共享仅内存缓存实例。</summary>
    public ImagePipeline Images { get; init; } = s_defaultImages ??= new ImagePipeline();

    /// <summary>向子树级联提供 <see cref="MarkdownServices"/>。</summary>
    public static Node Provide(MarkdownServices services, Node child) => Context.Provide(services, child);

    /// <summary>向子树级联提供相对图片基准目录 / URI。</summary>
    public static Node ProvideImageBaseUri(string? baseUri, Node child) => Context.Provide(new MarkdownImageBaseUri(baseUri), child);

    /// <summary>向子树级联提供文档内图片最大显示尺寸。</summary>
    public static Node ProvideImageMaxSize(Size? maxSize, Node child) => Context.Provide(new MarkdownImageMaxSize(maxSize), child);

    /// <summary>把图片地址解析为绝对地址：相对路径按 <paramref name="baseUri"/> 解析，绝对文件路径转为 file: 地址。</summary>
    public static string ResolveImageUrl(string url, string? baseUri)
    {
        url = url.Trim();
        if (url.Length == 0 || url.StartsWith("data:", StringComparison.OrdinalIgnoreCase) || (Uri.TryCreate(url, UriKind.Absolute, out var absolute) && absolute.Scheme.Length > 1))
        {
            return url;
        }
        if (Path.IsPathRooted(url))
        {
            return new Uri(Path.GetFullPath(url)).AbsoluteUri;
        }
        if (string.IsNullOrEmpty(baseUri))
        {
            return url;
        }
        var root = Uri.TryCreate(baseUri, UriKind.Absolute, out var b) && b.Scheme.Length > 1
            ? b
            : new Uri(Path.GetFullPath(baseUri) + Path.DirectorySeparatorChar);
        if (!root.AbsoluteUri.EndsWith('/'))
        {
            root = new Uri(root.AbsoluteUri + "/");
        }
        return Uri.TryCreate(root, url, out var resolved) ? resolved.AbsoluteUri : url;
    }

    /// <summary>汇总后的插件注册表（首次访问时构建，只构建一次，线程安全）。</summary>
    public PluginRegistry Registry
    {
        get
        {
            if (Volatile.Read(ref _registry) is { } registry)
            {
                return registry;
            }
            lock (_registryLock)
            {
                _registryError?.Throw();
                if (_registry is null)
                {
                    try
                    {
                        Volatile.Write(ref _registry, new PluginRegistry(this));
                    }
                    catch (PluginConfigurationException e)
                    {
                        _registryError = ExceptionDispatchInfo.Capture(e);
                        throw;
                    }
                }
                return _registry!;
            }
        }
    }

    /// <summary>与插件匹配的 Markdown 方言。</summary>
    public MarkdownProfile Profile => Registry.Profile;

    /// <summary>用这组服务的方言创建文档。</summary>
    public StreamingDocument CreateDocument() => new(Profile);

    /// <summary>用这组服务的方言创建流式回答。</summary>
    public MarkdownStream CreateStream(StreamPacerOptions? pacing = null, bool smooth = true, TimeSpan? fadeDuration = null) =>
        new(pacing, smooth, fadeDuration, Profile);

    /// <summary>用这组服务的方言创建静态会话消息。</summary>
    public MarkdownEntry CreateEntry(string markdown, object? tag = null) => MarkdownEntry.FromText(markdown, Profile, tag);

    /// <summary>用这组服务的方言创建按需解析的会话消息。</summary>
    public MarkdownEntry CreateDeferredEntry(string markdown, object? tag = null) => MarkdownEntry.FromTextDeferred(markdown, Profile, tag);

    /// <summary>运行期诊断（如文档与服务方言不匹配）。</summary>
    public event Action<PluginDiagnostic>? Diagnostic;

    internal void CheckProfile(StreamingDocument document)
    {
        if (ReferenceEquals(document.Profile, Profile) || _mismatchReported.TryGetValue(document, out _))
        {
            return;
        }
        _mismatchReported.AddOrUpdate(document, this);
        var diagnostic = new PluginDiagnostic(PluginDiagnosticKind.ProfileMismatch,
            "A Markdown document was created with a different MarkdownProfile than the MarkdownServices displaying it; "
            + "plugin component tags may not be parsed. Create documents with MarkdownServices.CreateStream / CreateEntry / CreateDocument "
            + "or pass MarkdownServices.Profile.");
        System.Diagnostics.Trace.TraceWarning(diagnostic.Message);
        Diagnostic?.Invoke(diagnostic);
    }

    public IDiagramRenderer? FindDiagramRenderer(string? language) => Registry.FindDiagramRenderer(language);
}

/// <summary>HTML 颜色（<c>color</c>、<c>background</c>、<c>&lt;font color&gt;</c>）的处理方式。</summary>
public enum HtmlColorMode
{
    /// <summary>使用作者颜色；文字颜色与所在背景对比度不足时改用主题文字色。</summary>
    Readable,

    /// <summary>完全按作者颜色。</summary>
    Exact,

    /// <summary>忽略所有作者颜色，只用主题颜色。</summary>
    Ignore,
}
