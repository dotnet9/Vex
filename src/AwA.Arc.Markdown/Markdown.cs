using System.Runtime.CompilerServices;
using AwAUI;
using AwAUI.UI;
using StreamMark.AwAUI;
using StreamMark.AwAUI.Extensions;
using StreamMark.AwAUI.Rendering;
using StreamMark.AwAUI.Selection;
using StreamMark.Core.Pacing;
using StreamMark.Core.Parsing;
using StreamMark.Core.Streaming;

namespace AwA.Arc;

/// <summary>
/// Arc-styled Markdown component backed by <see cref="MarkdownView"/> (StreamMark).
/// Supports static text, incremental <see cref="MarkdownStream"/> streaming (or convenience <see cref="Append"/>/<see cref="Complete"/>),
/// reactive Arc theme tokens, Monarch/custom code highlighting, outline &amp; anchor navigation, search, selection &amp; clipboard copy,
/// reading-anchor preservation on <see cref="RefreshMarkdown"/>, interactive task toggles, and link launching.
/// </summary>
public class Markdown : Component
{
    private static readonly TimeSpan s_standardFade = TimeSpan.FromMilliseconds(260);
    private static readonly TimeSpan s_fastFade = TimeSpan.FromMilliseconds(140);
    private static readonly ConditionalWeakTable<MarkdownServices, MarkdownServices> s_monarchAugmentedServices = new();
    private static readonly MarkdownHighlightPlugin s_highlightPlugin = new();

    private readonly State<int> _stateVersion = new(0);
    private MarkdownView? _view;
    private MarkdownStream? _ownStream;
    private MarkdownStream? _subscribedStream;
    private StreamingDocument? _ownDocument;
    private StreamingDocument? _watchedDocument;
    private MarkdownProfile? _documentProfile;
    private DocumentSnapshot? _readySnapshot;
    private string _query = string.Empty;
    private bool _matchCase;
    private bool _attached;
    private int _applyPending;

    private string? _lastText;
    private MarkdownStream? _lastStream;
    private MarkdownServices? _lastServices;

    /// <summary>
    /// Default services for <see cref="Markdown"/>: Arc palette syntax highlighting (when <c>ArcHighlighting.Enable()</c>
    /// has been called) and Arc code-block copy labels.
    /// </summary>
    public static MarkdownServices DefaultServices { get; } = new()
    {
        Plugins = [new MarkdownHighlightPlugin()],
    };

    public string? Text { get; set; }
    public MarkdownStream? Stream { get; set; }
    public MarkdownServices? Services { get; set; }
    public MarkdownStyle? StyleOverride { get; set; }
    public string? ImageBaseUri { get; set; }
    public Size? ImageMaxSize { get; set; }

    public double FontSize { get; set; } = 14;
    public IReadOnlyList<string>? FontFamily { get; set; }
    public IReadOnlyList<string>? MonospaceFontFamily { get; set; }
    public double LineHeight { get; set; } = double.NaN;
    public double Leading { get; set; } = 1.6;
    public double BlockSpacing { get; set; } = 12;

    public bool OpensLinks { get; set; } = true;
    public bool UseMonarchHighlighting { get; set; } = true;
    public bool IsTaskInteractionEnabled { get; set; }
    public StreamRevealOptions? StreamReveal { get; set; }
    public bool ShowStreamCaret { get; set; } = true;
    public TimeSpan? RevealFadeDuration { get; set; }
    public bool RevealFadeInReducedMotion { get; set; } = true;
    public bool IsPaced { get; set; } = true;

    public string? Class { get; set; }
    public string? InlineStyle { get; set; }

    public Action<Markdown>? OnReady { get; set; }
    public Action<LinkClickedEventArgs>? OnLinkClicked { get; set; }
    public Action<TaskToggleRequestedEventArgs>? OnTaskToggleRequested { get; set; }
    public Func<StreamMark.Core.Model.CodeBlock, string, bool>? OnDiagramSourceEdit { get; set; }
    public Action? OnDocumentReady { get; set; }
    public Action? OnSearchChanged { get; set; }
    public Action? OnSelectionChanged { get; set; }

    public event EventHandler<LinkClickedEventArgs>? LinkClicked;
    public event EventHandler<TaskToggleRequestedEventArgs>? TaskToggleRequested;
    public event EventHandler? DocumentReady;
    public event EventHandler? SearchChanged;
    public event EventHandler? SelectionChanged;

    public MarkdownView? View => _view;
    public bool IsStreaming { get; private set; }
    public bool IsDocumentReady { get; private set; }
    public int MatchCount { get; private set; }
    public int CurrentMatchIndex { get; private set; } = -1;
    public bool HasSelection { get; private set; }

    /// <summary>
    /// Appends a streamed Markdown chunk, automatically creating and binding an internal <see cref="MarkdownStream"/>
    /// paced according to <see cref="IsPaced"/> and <see cref="ArcThemeManager.MotionLevel"/>.
    /// </summary>
    public void Append(string? chunk)
    {
        if (string.IsNullOrEmpty(chunk)) return;
        if (_ownStream is null || !ReferenceEquals(Stream, _ownStream) || _ownStream.Document.IsComplete)
        {
            var services = EffectiveServices();
            _ownStream?.Dispose();
            _ownStream = new MarkdownStream(
                pacing: null,
                smooth: IsPaced,
                fadeDuration: ResolveFadeDuration(),
                profile: services.Profile,
                reveal: ResolveRevealOptions())
            {
                ShowCaret = ShowStreamCaret,
            };
            Stream = _ownStream;
            SubscribeStream(_ownStream);
            UpdateSource();
            BumpState();
        }
        _ownStream.Push(chunk);
    }

    /// <summary>Signals the end of an active stream started via <see cref="Append"/> (or bound via <see cref="Stream"/>).</summary>
    public void Complete()
    {
        (Stream ?? _ownStream)?.Complete();
    }

    public void RefreshMarkdown(string? markdown)
    {
        if (Stream is not null)
        {
            throw new InvalidOperationException("RefreshMarkdown only applies to static Text, not Stream.");
        }
        Text = markdown;
        _lastText = markdown;
        if (_view is not null)
        {
            _view.RefreshMarkdown(markdown);
            UpdateReady();
        }
        else
        {
            UpdateSource();
        }
    }

    public IReadOnlyList<OutlineItem> GetOutline()
    {
        if (_view is null || _watchedDocument?.Latest is not { } snapshot)
        {
            return Array.Empty<OutlineItem>();
        }
        return DocumentNavigation.Outline(snapshot, 0, EffectiveServices().Registry);
    }

    public bool ScrollToPoint(TextPoint point)
    {
        if (_view is null) return false;
        ApplyLatest();
        return _view.ScrollToPoint(point);
    }

    public bool ScrollToBlock(int blockKey) => ScrollToPoint(new TextPoint(0, blockKey, 0, 0));

    public bool ScrollToAnchor(string? anchor)
    {
        if (string.IsNullOrWhiteSpace(anchor) || _watchedDocument?.Latest is not { } snapshot)
        {
            return false;
        }
        var url = anchor[0] == '#' ? anchor : "#" + anchor;
        return DocumentNavigation.ResolveAnchor(snapshot, 0, url, EffectiveServices().Registry) is { } target
            && ScrollToPoint(target);
    }

    public ReadingAnchor? CaptureAnchor() => _view?.CaptureAnchor();

    public AnchorRestoreStatus RestoreAnchor(ReadingAnchor anchor) =>
        _view?.RestoreAnchor(anchor) ?? AnchorRestoreStatus.NoDocument;

    public int Find(string? query, bool matchCase = false)
    {
        _query = query ?? string.Empty;
        _matchCase = matchCase;
        return RunSearch();
    }

    public void FindNext() => _view?.Search.Next();
    public void FindPrevious() => _view?.Search.Previous();
    public void FindAt(int index) => _view?.Search.MoveTo(index);
    public void ClearSearch() => Find(null);

    public string GetSelectedText() => _view?.SelectionController.GetSelectedText() ?? string.Empty;
    public string GetSelectedMarkdown() => _view?.SelectionController.GetSelectedMarkdown() ?? string.Empty;
    public void SelectAll() => _view?.SelectionController.SelectAll();

    public Task CopySelectionAsync(bool asMarkdown = false) =>
        _view is { } view ? view.SelectionController.CopyAsync(asMarkdown) : Task.CompletedTask;

    protected override bool PropsEqual(Component other) =>
        other is Markdown o
        && string.Equals(Text, o.Text, StringComparison.Ordinal)
        && ReferenceEquals(Stream, o.Stream)
        && ReferenceEquals(Services, o.Services)
        && ReferenceEquals(StyleOverride, o.StyleOverride)
        && string.Equals(ImageBaseUri, o.ImageBaseUri, StringComparison.Ordinal)
        && ImageMaxSize == o.ImageMaxSize
        && FontSize.Equals(o.FontSize)
        && MarkdownArcStyle.FontListKey.SequenceEquals(FontFamily, o.FontFamily)
        && MarkdownArcStyle.FontListKey.SequenceEquals(MonospaceFontFamily, o.MonospaceFontFamily)
        && LineHeight.Equals(o.LineHeight)
        && Leading.Equals(o.Leading)
        && BlockSpacing.Equals(o.BlockSpacing)
        && OpensLinks == o.OpensLinks
        && UseMonarchHighlighting == o.UseMonarchHighlighting
        && IsTaskInteractionEnabled == o.IsTaskInteractionEnabled
        && Equals(StreamReveal, o.StreamReveal)
        && ShowStreamCaret == o.ShowStreamCaret
        && RevealFadeDuration == o.RevealFadeDuration
        && RevealFadeInReducedMotion == o.RevealFadeInReducedMotion
        && IsPaced == o.IsPaced
        && string.Equals(Class, o.Class, StringComparison.Ordinal)
        && string.Equals(InlineStyle, o.InlineStyle, StringComparison.Ordinal);

    protected override void AdoptProps(Component other)
    {
        var o = (Markdown)other;
        Text = o.Text;
        Stream = o.Stream;
        Services = o.Services;
        StyleOverride = o.StyleOverride;
        ImageBaseUri = o.ImageBaseUri;
        ImageMaxSize = o.ImageMaxSize;
        FontSize = o.FontSize;
        FontFamily = o.FontFamily;
        MonospaceFontFamily = o.MonospaceFontFamily;
        LineHeight = o.LineHeight;
        Leading = o.Leading;
        BlockSpacing = o.BlockSpacing;
        OpensLinks = o.OpensLinks;
        UseMonarchHighlighting = o.UseMonarchHighlighting;
        IsTaskInteractionEnabled = o.IsTaskInteractionEnabled;
        StreamReveal = o.StreamReveal;
        ShowStreamCaret = o.ShowStreamCaret;
        RevealFadeDuration = o.RevealFadeDuration;
        RevealFadeInReducedMotion = o.RevealFadeInReducedMotion;
        IsPaced = o.IsPaced;
        Class = o.Class;
        InlineStyle = o.InlineStyle;
        OnReady = o.OnReady;
        OnLinkClicked = o.OnLinkClicked;
        OnTaskToggleRequested = o.OnTaskToggleRequested;
        OnDocumentReady = o.OnDocumentReady;
        OnSearchChanged = o.OnSearchChanged;
        OnSelectionChanged = o.OnSelectionChanged;
    }

    protected override void OnMount()
    {
        _attached = true;
        if (_watchedDocument is not null)
        {
            _watchedDocument.SnapshotReady -= OnSnapshotReady;
            _watchedDocument.SnapshotReady += OnSnapshotReady;
        }
        SyncSourceIfChanged(initial: _watchedDocument is null);
        UpdateReady();
        OnReady?.Invoke(this);
    }

    protected override void OnUnmount()
    {
        _attached = false;
        DetachView();
        Watch(null);
        ListenToStream(null);
        _ownStream?.Dispose();
        _ownStream = null;
    }

    private MarkdownServices EffectiveServices()
    {
        MarkdownServices baseServices;
        if (Services is { } explicitServices)
        {
            baseServices = explicitServices;
        }
        else if (TryUse<MarkdownServices>(out var inherited) && !ReferenceEquals(inherited, MarkdownServices.Default))
        {
            baseServices = inherited;
        }
        else
        {
            return UseMonarchHighlighting ? DefaultServices : MarkdownServices.Default;
        }

        if (!UseMonarchHighlighting || baseServices.Registry.Highlighter is not null)
        {
            return baseServices;
        }

        return s_monarchAugmentedServices.GetValue(baseServices, static s => new MarkdownServices
        {
            Plugins = [.. s.Plugins, s_highlightPlugin],
            Math = s.Math,
            Highlighter = s.Highlighter,
            Diagrams = s.Diagrams,
            HtmlColors = s.HtmlColors,
            Links = s.Links,
            Sources = s.Sources,
            ContextMenu = s.ContextMenu,
            MenuText = s.MenuText,
            CodeBlocks = s.CodeBlocks,
            Images = s.Images,
        });
    }

    private TimeSpan ResolveFadeDuration() => ArcThemeManager.Peek().MotionLevel switch
    {
        ArcMotionLevel.Full => RevealFadeDuration ?? s_standardFade,
        ArcMotionLevel.Reduced => RevealFadeInReducedMotion ? s_fastFade : TimeSpan.Zero,
        _ => TimeSpan.Zero,
    };

    private StreamRevealOptions ResolveRevealOptions()
    {
        var configured = StreamReveal;
        var motion = ArcThemeManager.Peek().MotionLevel;
        if (motion == ArcMotionLevel.Off)
        {
            return configured is null
                ? StreamRevealOptions.None
                : StreamRevealOptions.None with { Unit = configured.Unit, CharsPerSecond = configured.CharsPerSecond };
        }
        if (motion == ArcMotionLevel.Reduced)
        {
            if (!RevealFadeInReducedMotion || configured?.Kind == StreamRevealKind.None)
            {
                return configured is null
                    ? StreamRevealOptions.None
                    : StreamRevealOptions.None with { Unit = configured.Unit, CharsPerSecond = configured.CharsPerSecond };
            }
            return StreamRevealOptions.DefaultFade with
            {
                Duration = s_fastFade,
                Unit = configured?.Unit ?? StreamRevealUnit.Letter,
                CharsPerSecond = configured?.CharsPerSecond,
            };
        }
        if (configured is not null)
        {
            return configured;
        }
        var fade = RevealFadeDuration ?? s_standardFade;
        return fade > TimeSpan.Zero
            ? StreamRevealOptions.DefaultFade with { Duration = fade }
            : StreamRevealOptions.None;
    }

    private void SyncSourceIfChanged(bool initial)
    {
        var services = EffectiveServices();
        var stream = Stream;
        var text = Text;

        var streamChanged = initial || !ReferenceEquals(stream, _lastStream);
        var textChanged = initial || text != _lastText;
        var servicesChanged = initial || !ReferenceEquals(services, _lastServices);

        if (streamChanged)
        {
            SubscribeStream(stream);
        }

        if (servicesChanged && _ownDocument is not null && !ReferenceEquals(_documentProfile, services.Profile))
        {
            _ownDocument = null;
        }

        _lastStream = stream;
        _lastText = text;
        _lastServices = services;

        if (streamChanged || (stream is null && (textChanged || servicesChanged)))
        {
            UpdateSource();
        }
    }

    private void UpdateSource()
    {
        StreamingDocument document;
        if (Stream is { } stream)
        {
            document = stream.Document;
        }
        else
        {
            if (_ownDocument is null)
            {
                var services = EffectiveServices();
                _documentProfile = services.Profile;
                _ownDocument = new StreamingDocument(_documentProfile);
            }
            document = _ownDocument;
            document.LoadNow(Text ?? string.Empty);
        }

        _readySnapshot = null;
        IsDocumentReady = false;
        Watch(document);
        ApplyLatest();
    }

    private void Watch(StreamingDocument? document)
    {
        if (ReferenceEquals(document, _watchedDocument)) return;
        if (_watchedDocument is not null)
        {
            _watchedDocument.SnapshotReady -= OnSnapshotReady;
        }
        _watchedDocument = document;
        if (document is not null && _attached)
        {
            document.SnapshotReady += OnSnapshotReady;
        }
    }

    private void OnSnapshotReady(DocumentSnapshot _)
    {
        if (Interlocked.Exchange(ref _applyPending, 1) == 0)
        {
            StreamUiDispatch.Post(Root, () =>
            {
                Volatile.Write(ref _applyPending, 0);
                ApplyLatest();
            });
        }
    }

    private void ApplyLatest()
    {
        if (_view is { } view && _watchedDocument is { } document && !ReferenceEquals(view.Snapshot, document.Latest))
        {
            view.ApplyLatest();
        }
        UpdateReady();
    }

    private void UpdateReady()
    {
        var latest = _watchedDocument?.Latest;
        var ready = latest is { IsComplete: true } && (_view is null || ReferenceEquals(_view.Snapshot, latest));
        if (ready)
        {
            if (ReferenceEquals(latest, _readySnapshot)) return;
            _readySnapshot = latest;
            IsDocumentReady = true;
            if (_query.Length > 0)
            {
                RunSearch();
            }
            OnDocumentReady?.Invoke();
            DocumentReady?.Invoke(this, EventArgs.Empty);
            return;
        }
        _readySnapshot = null;
        IsDocumentReady = false;
    }

    private int RunSearch()
    {
        if (_view is null)
        {
            MatchCount = 0;
            CurrentMatchIndex = -1;
            return 0;
        }
        ApplyLatest();
        var count = _view.Search.Find(_query, _matchCase);
        HandleSearchChanged();
        return count;
    }

    private void HandleSearchChanged()
    {
        MatchCount = _view?.Search.Count ?? 0;
        CurrentMatchIndex = _view?.Search.CurrentIndex ?? -1;
        OnSearchChanged?.Invoke();
        SearchChanged?.Invoke(this, EventArgs.Empty);
    }

    private void HandleSelectionChanged()
    {
        HasSelection = _view is { } view && !view.Selection.IsEmpty;
        OnSelectionChanged?.Invoke();
        SelectionChanged?.Invoke(this, EventArgs.Empty);
    }

    private void AttachView(MarkdownView view)
    {
        if (ReferenceEquals(_view, view)) return;
        DetachView();
        _view = view;
        view.Search.Changed += HandleSearchChanged;
        view.Selection.Changed += HandleSelectionChanged;
        ApplyLatest();
    }

    private void DetachView()
    {
        if (_view is { } view)
        {
            view.Search.Changed -= HandleSearchChanged;
            view.Selection.Changed -= HandleSelectionChanged;
        }
        _view = null;
        HasSelection = false;
    }

    private void SubscribeStream(MarkdownStream? stream)
    {
        ListenToStream(_attached ? stream : null);
        if (!ReferenceEquals(stream, _ownStream))
        {
            _ownStream = null;
        }
        IsStreaming = stream is not null && !stream.Document.IsComplete;
    }

    private void ListenToStream(MarkdownStream? stream)
    {
        if (ReferenceEquals(stream, _subscribedStream)) return;
        if (_subscribedStream is not null) _subscribedStream.Completed -= OnStreamCompleted;
        _subscribedStream = stream;
        if (stream is not null) stream.Completed += OnStreamCompleted;
    }

    private void OnStreamCompleted() => StreamUiDispatch.Post(Root, () =>
    {
        if (Stream is { } stream && stream.Document.IsComplete)
        {
            IsStreaming = false;
            ApplyLatest();
        }
    });

    private void HandleLinkClicked(LinkClickedEventArgs e)
    {
        OnLinkClicked?.Invoke(e);
        LinkClicked?.Invoke(this, e);
        if (e.Handled || !OpensLinks || e.RequiresConfirmation) return;
        if (Uri.TryCreate(e.Url, UriKind.Absolute, out var uri) && uri.Scheme is "http" or "https" or "mailto")
        {
            if (Root?.Launcher is { } launcher)
            {
                _ = launcher.LaunchUriAsync(uri);
                e.Handled = true;
            }
        }
    }

    private void HandleTaskToggle(TaskToggleRequestedEventArgs e)
    {
        OnTaskToggleRequested?.Invoke(e);
        TaskToggleRequested?.Invoke(this, e);
    }

    private void BumpState() => _stateVersion.Value = _stateVersion.Peek() + 1;

    protected override Node Build()
    {
        _ = _stateVersion.Value;
        var tokens = ArcThemeManager.Tokens;
        var services = EffectiveServices();

        if (Stream is null && _ownDocument is null)
        {
            _documentProfile = services.Profile;
            _ownDocument = new StreamingDocument(_documentProfile);
            _ownDocument.LoadNow(Text ?? string.Empty);
            _lastText = Text;
            _lastServices = services;
            _lastStream = null;
            Watch(_ownDocument);
        }

        if (_attached)
        {
            BlockView.SuppressStateWriteDepth++;
            try
            {
                SyncSourceIfChanged(initial: false);
            }
            finally
            {
                BlockView.SuppressStateWriteDepth--;
            }
        }

        var style = StyleOverride ?? MarkdownArcStyle.FromTokens(
            tokens,
            fontSize: FontSize,
            lineHeight: LineHeight,
            leading: Leading,
            blockSpacing: BlockSpacing,
            fontFamilies: FontFamily,
            monospaceFontFamilies: MonospaceFontFamily);

        return new MarkdownView
        {
            Stream = Stream,
            Document = Stream is null ? _ownDocument : null,
            Markdown = Stream is null && _ownDocument is null ? Text : null,
            Services = services,
            Style = style,
            ImageBaseUri = ImageBaseUri,
            ImageMaxSize = ImageMaxSize,
            IsTaskInteractionEnabled = IsTaskInteractionEnabled,
            Class = Class,
            InlineStyle = InlineStyle,
            OnReady = AttachView,
            OnLinkClicked = HandleLinkClicked,
            OnTaskToggleRequested = HandleTaskToggle,
            OnDiagramSourceEdit = (code, source) => OnDiagramSourceEdit?.Invoke(code, source) ?? false,
        };
    }
}
