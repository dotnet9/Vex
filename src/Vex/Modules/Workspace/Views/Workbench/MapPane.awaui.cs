using System;
using System.Collections.Generic;
using System.ComponentModel;
using System.Globalization;
using System.Linq;
using System.Text;
using AwAUI;
using AwAUI.Svg;
using AwAUI.UI;
using AwAUI.Controls;
using AwAUI.Mvvm;
using AwAUI.Platform;
using Vex.Modules.Workspace.Services;
using Vex.Modules.Workspace.ViewModels;

namespace Vex.Modules.Workspace.Views.Workbench;

public sealed partial class MapPane
{
    public WorkbenchViewModel Vm { get; set; } = null!;
    public int LanguageVersion { get; set; }
    public Action? PresentSection { get; set; }

    private const float ZoomMinimum = 0.01f;
    private const float ZoomMaximum = 2f;
    private const float ZoomStep = 1.12f;

    private ChapterMapLayout.Graph? _graph;
    private readonly Ref<Element> _viewport = new();
    private readonly Ref<Element> _minimap = new();
    private readonly Ref<Element> _minimapHost = new();
    private Point _minimapDragLast;
    private bool _minimapDragging;
    private readonly Ref<Element> _scene = new();
    private readonly Ref<Element> _grid = new();
    private readonly Ref<Element> _titleHost = new();
    private int _graphMapVersion = -1;
    private int _graphLayoutVersion = -1;
    private int _graphSettingsVersion = -1;
    private int _graphCollapsedVersion = -1;
    private SvgDocument? _links;
    private float _zoom = 1f;
    private float _panX;
    private float _panY;
    private bool _panning;
    private Point _panLast;
    private Point _panOrigin;
    private ChapterMapLayout.Item? _pressItem;
    private Point _pressPoint;
    private bool _dragging;
    private ChapterMapDrop.Decision? _drop;
    private readonly Dictionary<string, SvgDocument> _miniatures = [];
    private readonly State<int> _renamingStart = new(-1);
    private readonly State<string> _renameDraft = new(string.Empty);
    private long _lastClickTick;
    private int _lastClickStart = -2;
    private readonly State<bool> _settingsVisible = new(false);
    private readonly State<bool> _appearanceVisible = new(false);
    private readonly State<string?> _summaryLengthInput = new((string?)null);
    private readonly State<string> _titleDraft = new(string.Empty);
    private readonly State<string> _bodyDraft = new(string.Empty);
    private readonly State<bool> _deleteDialogVisible = new(false);
    private readonly State<bool> _keepContent = new(false);

    protected override void OnMount()
    {
        Vm.PropertyChanged += OnVmPropertyChanged;
        RefreshDrafts();
        Root?.RequestAfterLayout(FitForReading);
    }

    protected override void OnUnmount()
    {
        _zoomBubbleTimer?.Dispose();
        _zoomBubbleTimer = null;
        Vm.PropertyChanged -= OnVmPropertyChanged;
    }

    private void OnVmPropertyChanged(object? sender, PropertyChangedEventArgs e)
    {
        if (e.PropertyName == nameof(WorkbenchViewModel.Writing)) Invalidate();
        if (e.PropertyName == nameof(WorkbenchViewModel.MapVersion)
            || e.PropertyName == nameof(WorkbenchViewModel.MapLayoutVersion)
            || e.PropertyName == nameof(WorkbenchViewModel.MapSettingsVersion)
            || e.PropertyName == nameof(WorkbenchViewModel.MapCollapsedVersion)
            || e.PropertyName == nameof(WorkbenchViewModel.MapSelectionVersion))
        {
            RefreshDrafts();
            Invalidate();
        }
    }

    private void RefreshDrafts()
    {
        var start = Vm.SelectedChapterStart;
        if (start < 0)
        {
            return;
        }
        Reactive.Batch(() =>
        {
            _titleDraft.Value = Vm.ChapterTitle(start);
            _bodyDraft.Value = Vm.ChapterBody(start);
        });
    }

    private void OnTitleInput(string value) => _titleDraft.Value = value;

    private void OnBodyInput(string value) => _bodyDraft.Value = value;

    private void ApplyTitleOnBlur(FocusEvent e) => ApplyTitleDraft();

    private void ApplyTitleOnSubmit(SubmitEvent e) => ApplyTitleDraft();

    private void ApplyBodyOnBlur(FocusEvent e) => ApplyBodyDraft();

    private void ApplyTitleDraft()
    {
        var start = Vm.SelectedChapterStart;
        if (start < 0 || string.Equals(_titleDraft.Value, Vm.ChapterTitle(start), StringComparison.Ordinal))
        {
            return;
        }
        Vm.RenameChapter(start, _titleDraft.Value);
    }

    private void ApplyBodyDraft()
    {
        var start = Vm.SelectedChapterStart;
        if (start < 0 || string.Equals(_bodyDraft.Value, Vm.ChapterBody(start), StringComparison.Ordinal))
        {
            return;
        }
        Vm.SetChapterBody(start, _bodyDraft.Value);
    }

    private void FlushDrafts()
    {
        ApplyTitleDraft();
        ApplyBodyDraft();
    }

    private bool InspectorVisible() => Vm.SelectedMapContent is not null || Vm.SelectedChapterStart >= 0 && ChapterLevel() > 0;

    private int ChapterLevel() => Vm.ChapterLevel(Vm.SelectedChapterStart);

    private string InspectorKind() => Vm.SelectedMapContent is { } content
        ? Vm.MapContentKindLabel(content.Kind)
        : Vm.T(Lang.MapPane.ChapterLevelBadge, ChapterLevel());

    private bool AllowSibling() => !Vm.ChapterIsRoot(Vm.SelectedChapterStart);

    private bool AllowChild() => ChapterLevel() < 6;

    private bool AllowPromote() => Vm.ChapterCanPromote(Vm.SelectedChapterStart);

    private bool AllowDemote() => Vm.ChapterCanDemote(Vm.SelectedChapterStart);

    private bool AllowMoveUp() => Vm.ChapterCanMove(Vm.SelectedChapterStart, -1);

    private bool AllowMoveDown() => Vm.ChapterCanMove(Vm.SelectedChapterStart, 1);

    private bool AllowDelete() => !Vm.ChapterIsRoot(Vm.SelectedChapterStart);

    private string LineLabel()
    {
        var content = Vm.SelectedMapContent;
        if (content is not null && content.Line != content.EndLine)
            return Vm.T(Lang.MapPane.MapLineRange, content.Line, content.EndLine);
        return Vm.T(Lang.MapPane.ChapterLineLabel, content?.Line ?? Vm.ChapterLine(Vm.SelectedChapterStart));
    }

    private string DeleteDescription()
    {
        var start = Vm.SelectedChapterStart;
        var children = Vm.ChapterDescendantCount(start);
        var title = Vm.ChapterTitle(start);
        var body = Vm.T(Lang.MapPane.ChapterDeleteBody);
        return title.Length > 0
            ? "「" + title + "」 " + body + (children > 0 ? " " + Vm.T(Lang.MapPane.ChapterDeleteChildren, children) : "")
            : body + (children > 0 ? " " + Vm.T(Lang.MapPane.ChapterDeleteChildren, children) : "");
    }

    private void CloseInspector()
    {
        FlushDrafts();
        Vm.SelectChapter(-1);
    }

    private void AddSibling() => Vm.AddChapter(Vm.SelectedChapterStart, child: false);

    private void AddChild() => Vm.AddChapter(Vm.SelectedChapterStart, child: true);

    private void Promote() => Vm.PromoteChapter(Vm.SelectedChapterStart);

    private void Demote() => Vm.DemoteChapter(Vm.SelectedChapterStart);

    private void MoveUp() => Vm.MoveChapterSibling(Vm.SelectedChapterStart, -1);

    private void MoveDown() => Vm.MoveChapterSibling(Vm.SelectedChapterStart, 1);

    private void FocusTitleInput()
    {
        FindPartInput(_titleHost.Current)?.Focus();
    }

    private static Element? FindPartInput(Element? element)
    {
        if (element is null)
        {
            return null;
        }
        foreach (var attribute in element.Attributes)
        {
            if (attribute.Key == "part" && attribute.Value == "input")
            {
                return element;
            }
        }
        foreach (var child in element.Children)
        {
            var found = FindPartInput(child);
            if (found is not null)
            {
                return found;
            }
        }
        return null;
    }

    private void RequestDelete()
    {
        FlushDrafts();
        _keepContent.Value = false;
        _deleteDialogVisible.Value = true;
    }

    private void ToggleKeepContent() => _keepContent.Value = !_keepContent.Value;

    private void CancelDelete() => _deleteDialogVisible.Value = false;

    private void ConfirmDelete()
    {
        var start = Vm.SelectedChapterStart;
        _deleteDialogVisible.Value = false;
        if (start >= 0)
        {
            Vm.DeleteChapter(start, _keepContent.Value);
        }
    }

    private void LocateSource()
    {
        Vm.LocateChapterSource();
    }

    private ChapterMapLayout.Graph? Graph()
    {
        if (_graph is null || Vm.MapVersion != _graphMapVersion || Vm.MapLayoutVersion != _graphLayoutVersion
            || Vm.MapSettingsVersion != _graphSettingsVersion || Vm.MapCollapsedVersion != _graphCollapsedVersion)
        {
            var tree = Vm.BuildChapterMap();
            ChapterMapLayoutModeCatalog.TryParse(Vm.MapLayout, out var mode);
            _graph = ChapterMapLayout.Layout(tree, mode, Measure);
            _graphMapVersion = Vm.MapVersion;
            _graphLayoutVersion = Vm.MapLayoutVersion;
            _graphSettingsVersion = Vm.MapSettingsVersion;
            _graphCollapsedVersion = Vm.MapCollapsedVersion;
            _links = null;
        }
        return _graph.Items.Count > 0 ? _graph : null;
    }

    private static (float Width, float Height) Measure(ChapterMapTree.Node node)
    {
        var width = node.IsRoot ? 214f : 224f;
        var usable = width - (node.IsHeading ? 58f : 26f);
        var size = node.IsHeading ? 13f : 12f;
        var rows = 1;
        var used = 0f;
        foreach (var rune in node.Title.EnumerateRunes())
        {
            var advance = rune.IsAscii ? size * 0.55f : size;
            if (used + advance > usable)
            {
                rows++;
                used = 0;
            }
            used += advance;
        }
        return (width, 22f + rows * 20f);
    }

    private string MapTitle()
    {
        var graph = Graph();
        var chapters = graph is null ? 0 : graph.Items.Count - 1;
        return chapters > 0
            ? T(Lang.MapPane.MapStructureTitle) + " · " + chapters.ToString(CultureInfo.InvariantCulture)
            : T(Lang.MapPane.MapStructureTitle);
    }

    private string MapLayoutLabel()
    {
        foreach (var (mode, key) in ChapterMapLayoutModeCatalog.Items)
        {
            if (mode.ToString().Equals(Vm.MapLayout, StringComparison.Ordinal)
                || key.Equals(Vm.MapLayout, StringComparison.Ordinal))
            {
                return T(MapModeKey(mode));
            }
        }
        return T(Lang.MapPane.MapModeRight);
    }

    private void ToggleAppearance()
    {
        _settingsVisible.Value = false;
        _appearanceVisible.Value = !_appearanceVisible.Peek();
    }

    private void ClosePopovers()
    {
        _settingsVisible.Value = false;
        _appearanceVisible.Value = false;
    }

    private static string MapModeKey(ChapterMapLayoutMode mode) => mode switch
    {
        ChapterMapLayoutMode.Balanced => Lang.MapPane.MapModeBalanced,
        ChapterMapLayoutMode.Radial => Lang.MapPane.MapModeRadial,
        ChapterMapLayoutMode.Down => Lang.MapPane.MapModeDown,
        ChapterMapLayoutMode.Outline => Lang.MapPane.MapModeOutline,
        ChapterMapLayoutMode.Fishbone => Lang.MapPane.MapModeFishbone,
        _ => Lang.MapPane.MapModeRight,
    };

    private void DrawGrid(AwAUI.Graphics.DrawingContext context, Rect area)
    {
        if (_grid.Current?.ComputedStyle is not { } style) return;
        var color = style.Color.Value.WithAlpha(0.18f);
        for (var y = area.Y + 11f; y < area.Bottom; y += 22f)
        {
            for (var x = area.X + 11f; x < area.Right; x += 22f)
                context.FillCircle(new Point(x, y), 0.78f, color);
        }
    }

    private string SceneStyle(ChapterMapLayout.Graph graph)
    {
        return "transform:translate(" + F(_panX) + "px," + F(_panY) + "px) scale(" + _zoom.ToString("0.#####", CultureInfo.InvariantCulture) + ");"
            + "transform-origin:0 0;width:" + F(graph.Width) + "px;height:" + F(graph.Height) + "px;";
    }

    private SvgDocument LinksDocument(ChapterMapLayout.Graph graph)
    {
        if (_links is not null)
        {
            return _links;
        }
        var builder = new StringBuilder();
        builder.Append("<svg xmlns=\"http://www.w3.org/2000/svg\" width=\"").Append(F(graph.Width))
            .Append("\" height=\"").Append(F(graph.Height))
            .Append("\" viewBox=\"0 0 ").Append(F(graph.Width)).Append(' ').Append(F(graph.Height)).Append("\">");
        foreach (var link in graph.Links)
        {
            var index = ChapterMapLayout.BranchIndexOf(link.Child);
            var color = Vm.MapStyle == "colorful" && index >= 0
                ? ChapterMapLayout.BranchColor(index) : "currentColor";
            builder.Append("<path d=\"").Append(link.Path)
                .Append("\" fill=\"none\" stroke=\"").Append(color)
                .Append("\" stroke-width=\"1.8\" vector-effect=\"non-scaling-stroke\"/>");
        }
        builder.Append("</svg>");
        _links = SvgDocument.Parse(builder.ToString());
        return _links;
    }

    private string LinksStyle(ChapterMapLayout.Graph graph)
    {
        return "position:absolute;left:0;top:0;width:" + F(graph.Width) + "px;height:" + F(graph.Height)
            + "px;color:color-mix(in srgb,var(--accent) 58%,var(--border));opacity:0.68;pointer-events:none;";
    }

    private string NodeClass(ChapterMapLayout.Item item)
    {
        var classes = item.Parent is null
            ? "map-node root"
            : IsSelectedNode(item.Node) ? "map-node selected" : "map-node";
        if (item.Parent is not null && item.Node.IsHeading is false)
        {
            classes += " content";
        }
        if (Vm.MapStyle == "colorful" && item.Parent is not null)
        {
            classes += " map-branch-" + ChapterMapLayout.BranchIndexOf(item).ToString(System.Globalization.CultureInfo.InvariantCulture);
        }
        if (_dragging && _drop is { Valid: true } drop && drop.Target == item)
        {
            classes += " chapter-drag-" + drop.Position;
        }
        return classes;
    }

    private string ToolbarOn(bool active) => active ? "toolbar-button on" : "toolbar-button";

    private bool HeadingsOnlyActive() => Vm.MapHeadingsOnly;

    private void ToggleHeadingsOnly()
    {
        FlushDrafts();
        Vm.ToggleMapHeadingsOnly();
    }

    private string CollapseAllLabel() => Vm.MapCollapsedCount > 0 ? T(Lang.MapPane.MapExpandAll) : T(Lang.MapPane.MapCollapseAll);

    private void ToggleCollapseAll()
    {
        if (Vm.MapCollapsedCount > 0)
        {
            Vm.ExpandMapAll();
        }
        else
        {
            Vm.CollapseMapAll();
        }
    }

    private bool IsSourceMap() => Vm.Layout == "source-map";

    private void ToggleMapSource() => Vm.ToggleMapSource();

    private void ToggleSettings()
    {
        Reactive.Batch(() =>
        {
            _appearanceVisible.Value = false;
            _summaryLengthInput.Value = null;
            _settingsVisible.Value = !_settingsVisible.Peek();
        });
    }

    private string CollapseGlyph(ChapterMapLayout.Item item) => Vm.IsMapCollapsed(item.Node.Start) ? "+" : "\u2212";

    private void ToggleCollapse(ChapterMapLayout.Item item, PointerEvent e)
    {
        e.StopPropagation();
        Vm.ToggleMapCollapsed(item.Node.Start);
    }

    private void OnSummaryLengthInput(string value)
    {
        Reactive.Batch(() =>
        {
            _summaryLengthInput.Value = value;
            Vm.ApplyMapSummaryInput(value);
        });
    }

    private void OnSummaryLengthBlur(FocusEvent e) => _summaryLengthInput.Value = null;

    private void OnSummaryLengthSubmit(SubmitEvent e) => _summaryLengthInput.Value = null;

    private void SetDisplay(bool? paragraphs, bool? lists, bool? blocks)
    {
        Vm.SetMapDisplay(null, paragraphs, lists, blocks);
    }

    private string SummaryExample()
    {
        var sample = T(Lang.MapPane.WBSummarySample);
        return ChapterMapBlocks.Clip(sample, Vm.MapSummaryLength);
    }

    private static (string Key, string Label)[] StyleItems() =>
    [
        ("quiet", Lang.MapPane.MapStyleQuiet),
        ("colorful", Lang.MapPane.MapStyleColorful),
        ("outline", Lang.MapPane.MapStyleOutline),
        ("capsule", Lang.MapPane.MapStyleCapsule),
        ("underline", Lang.MapPane.MapStyleUnderline),
        ("mono", Lang.MapPane.MapStyleMono),
    ];

    private (ChapterMapLayoutMode Mode, string Key, string Label)[] ModeItems() =>
    [
        (ChapterMapLayoutMode.Right, "right", Lang.MapPane.MapModeRight),
        (ChapterMapLayoutMode.Balanced, "balanced", Lang.MapPane.MapModeBalanced),
        (ChapterMapLayoutMode.Radial, "radial", Lang.MapPane.MapModeRadial),
        (ChapterMapLayoutMode.Down, "down", Lang.MapPane.MapModeDown),
        (ChapterMapLayoutMode.Outline, "outline", Lang.MapPane.MapModeOutline),
        (ChapterMapLayoutMode.Fishbone, "fishbone", Lang.MapPane.MapModeFishbone),
    ];

    private string ModeButtonClass(string key) => Vm.MapLayout == key ? "map-choice mode-choice on" : "map-choice mode-choice";

    private void SelectChoice(KeyEvent e, string key, bool layout)
    {
        if (e.Key is not ("Enter" or " ")) return;
        e.PreventDefault();
        e.StopPropagation();
        if (layout) SetMode(key);
        else SetStyle(key);
    }

    private void SetMode(string key) => Vm.SetMapLayout(key);

    private SvgDocument ModeMiniature(ChapterMapLayoutMode mode) => Miniature(mode, Vm.MapStyle);

    private SvgDocument StyleMiniature(string style)
    {
        ChapterMapLayoutModeCatalog.TryParse(Vm.MapLayout, out var mode);
        return Miniature(mode, style);
    }

    private SvgDocument Miniature(ChapterMapLayoutMode mode, string style)
    {
        var key = mode.ToString() + ":" + style;
        if (_miniatures.TryGetValue(key, out var cached))
        {
            return cached;
        }
        var document = SvgDocument.Parse(ChapterMapLayout.MiniatureSvg(mode, style));
        _miniatures[key] = document;
        return document;
    }

    private string StyleButtonClass(string key) => Vm.MapStyle == key ? "map-choice style-choice on" : "map-choice style-choice";

    private void SetStyle(string key) => Vm.SetMapStyle(key);

    private void ResetSettings()
    {
        Reactive.Batch(() =>
        {
            Vm.SetMapDisplay(30, true, true, false);
            _summaryLengthInput.Value = null;
        });
    }

    private string NodeStyle(ChapterMapLayout.Item item)
    {
        return "left:" + F(item.X) + "px;top:" + F(item.Y) + "px;width:" + F(item.Width)
            + "px;height:" + F(item.Height) + "px;";
    }

    private bool IsSelectedNode(ChapterMapTree.Node node) => node.IsHeading
        ? node.Start >= 0 && Vm.SelectedChapterStart == node.Start
        : Vm.SelectedMapContent?.Line == -node.Start;

    private void HandleNodeKey(KeyEvent e, ChapterMapLayout.Item item)
    {
        if (_renamingStart.Peek() >= 0)
        {
            OnRenameKeyDown(e);
            return;
        }
        if (e.Target != e.CurrentTarget || e.Key is not ("Enter" or " ")) return;
        e.PreventDefault();
        e.StopPropagation();
        if (!e.IsRepeat) OnNodeClick(item);
    }

    private void OnNodeClick(ChapterMapLayout.Item item)
    {
        if (PresentSection is not null)
        {
            var index = Array.FindLastIndex(Vm.Slides, page => page.Heading.SourceOffset <= item.Node.Start);
            Vm.NavigatePresentation(Math.Max(0, index));
            PresentSection();
            return;
        }
        if (item.Node.IsHeading is false)
        {
            if (Vm.SelectedChapterStart >= 0) FlushDrafts();
            Vm.SelectMapContent(item.Node);
            _lastClickStart = -2;
            return;
        }
        if (Vm.SelectedChapterStart >= 0 && Vm.SelectedChapterStart != item.Node.Start)
        {
            FlushDrafts();
        }
        Vm.SelectChapter(item.Node.Start);
        var now = Environment.TickCount64;
        if (_lastClickStart == item.Node.Start && now - _lastClickTick < 400 && item.Parent is not null)
        {
            BeginRename(item);
            _lastClickStart = -2;
            return;
        }
        _lastClickStart = item.Node.Start;
        _lastClickTick = now;
    }

    private void BeginRename(ChapterMapLayout.Item item)
    {
        _renameDraft.Value = item.Node.Title;
        _renamingStart.Value = item.Node.Start;
        Invalidate();
    }

    private void OnRenameInput(string value) => _renameDraft.Value = value;

    private void ApplyRenameOnBlur(FocusEvent e) => ApplyRename();

    private void ApplyRenameOnSubmit(SubmitEvent e) => ApplyRename();

    private void ApplyRename()
    {
        var start = _renamingStart.Value;
        if (start < 0)
        {
            return;
        }
        _renamingStart.Value = -1;
        if (string.Equals(_renameDraft.Value, Vm.ChapterTitle(start), StringComparison.Ordinal) is false)
        {
            Vm.RenameChapter(start, _renameDraft.Value);
        }
        Invalidate();
    }

    private void OnRenameKeyDown(KeyEvent e)
    {
        if (e.Key == "Escape" && _renamingStart.Value >= 0)
        {
            _renamingStart.Value = -1;
            Invalidate();
            e.PreventDefault();
        }
    }

    private void OnNodePointerDown(ChapterMapLayout.Item item, PointerEvent e)
    {
        for (var source = e.Target; source is not null && source != e.CurrentTarget; source = source.Parent)
        {
            if (source.Classes.Contains("map-collapse")) return;
        }
        if (PresentSection is not null || !item.Node.IsHeading || e.Button != PointerButtons.Left) return;
        if (item.Parent is null)
        {
            return;
        }
        _pressItem = item;
        _pressPoint = e.Position;
        e.StopPropagation();
    }

    private string? DropPreview()
    {
        if (_drop is not { Valid: true } drop || drop.Target is null || _pressItem is null)
        {
            return null;
        }
        var title = drop.Target.Node.Title;
        var location = drop.Position switch
        {
            "before" => Vm.T(Lang.MapPane.ChapterDropBefore, title),
            "after" => Vm.T(Lang.MapPane.ChapterDropAfter, title),
            _ => Vm.T(Lang.MapPane.ChapterDropChild, title),
        };
        var descendants = Vm.ChapterDescendantCount(_pressItem.Node.Start);
        return location + " " + Vm.T(Lang.MapPane.ChapterDropSuffix, drop.NewLevel, descendants);
    }

    private void OnViewportPointerDown(PointerEvent e)
    {
        if (e.Button != PointerButtons.Left || e.Target != _viewport.Current && e.Target != _scene.Current)
        {
            return;
        }
        _panning = true;
        _panOrigin = new Point(_panX, _panY);
        _viewport.Current?.SetPointerCapture(e.PointerId);
        _panLast = e.Position;
    }

    private void OnViewportPointerMove(PointerEvent e)
    {
        if (_pressItem is not null && !_dragging)
        {
            var deltaX = MathF.Abs(e.Position.X - _pressPoint.X);
            var deltaY = MathF.Abs(e.Position.Y - _pressPoint.Y);
            if (deltaX > 4f || deltaY > 4f)
            {
                _dragging = true;
                _viewport.Current?.SetPointerCapture(e.PointerId);
                _drop = null;
            }
        }
        if (_dragging)
        {
            UpdateDrop(e.Position);
            return;
        }
        if (!_panning)
        {
            return;
        }
        Pan(e.Position.X - _panLast.X, e.Position.Y - _panLast.Y);
        _panLast = e.Position;
    }

    private void Pan(float dx, float dy)
    {
        _panX += dx;
        _panY += dy;
        _scene.Current?.SetVisualOverride(new VisualProps { TranslateX = _panX - _panOrigin.X, TranslateY = _panY - _panOrigin.Y });
        BumpMinimap();
    }

    private void OnViewportPointerUp(PointerEvent e)
    {
        _viewport.Current?.ReleasePointerCapture(e.PointerId);
        if (!_panning && _pressItem is null) return;
        _scene.Current?.ClearVisualOverride();
        if (_dragging && _drop is { Valid: true } drop && drop.Target is not null && _pressItem is not null)
        {
            Vm.MoveChapter(_pressItem.Node.Start, drop.Target.Node.Start, drop.Position);
        }
        EndDrag();
        _panning = false;
    }

    private void EndDrag()
    {
        _pressItem = null;
        _dragging = false;
        _drop = null;
        Invalidate();
    }

    private void UpdateDrop(Point client)
    {
        var graph = _graph;
        if (graph is null || _pressItem is null || Root is null)
        {
            return;
        }
        var viewport = _viewport.Current;
        if (viewport is null)
        {
            return;
        }
        var rect = viewport.BoundingRect;
        var sceneX = (client.X - rect.X - _panX) / _zoom;
        var sceneY = (client.Y - rect.Y - _panY) / _zoom;
        _drop = ChapterMapDrop.Resolve(graph.Items, _pressItem, sceneX, sceneY);
        Invalidate();
    }

    private void OnViewportWheel(WheelEvent e)
    {
        if (e.Modifiers.HasFlag(KeyModifiers.Control))
        {
            var bounds = _viewport.Current!.BoundingRect;
            ZoomAt(e.DeltaY > 0 ? 1f / ZoomStep : ZoomStep, new Point(e.Position.X - bounds.X, e.Position.Y - bounds.Y));
        }
        else
        {
            _panX -= e.DeltaX;
            _panY -= e.DeltaY;
            Invalidate();
        }
        e.PreventDefault();
    }

    private void RevealFocusedNode(FocusEvent e) => Root?.RequestAfterLayout(RevealFocusedNodeAfterLayout);

    private void RevealFocusedNodeAfterLayout()
    {
        if (Root?.FocusManager.FocusedElement is not { } node || _viewport.Current is not { } viewport || _panning || _dragging) return;
        if (!node.Classes.Contains("map-node-button")) return;
        var bounds = viewport.GetBoundingClientRect();
        var target = node.GetBoundingClientRect();
        if (bounds.Width <= 0 || bounds.Height <= 0 || target.Width <= 0 || target.Height <= 0) return;
        static float Shift(float start, float end, float low, float high)
        {
            var margin = Math.Min(24f, Math.Max(0f, (high - low - (end - start)) / 2f));
            if (end - start > high - low) return low - start;
            if (start < low + margin) return low + margin - start;
            if (end > high - margin) return high - margin - end;
            return 0;
        }
        var dx = Shift(target.Left, target.Right, bounds.Left, bounds.Right);
        var dy = Shift(target.Top, target.Bottom, bounds.Top, bounds.Bottom);
        if (Math.Abs(dx) < 0.5f && Math.Abs(dy) < 0.5f) return;
        _panX += dx;
        _panY += dy;
        Invalidate();
    }

    private void OnViewportKeyDown(KeyEvent e)
    {
        if (PresentSection is not null || e.Target != _viewport.Current || e.IsComposing) return;
        if (e.Modifiers != KeyModifiers.None && !(e.Modifiers == KeyModifiers.Shift && e.Key is "+" or "_")) return;
        switch (e.Key)
        {
            case "f" or "F":
                Fit();
                break;
            case "ArrowLeft":
                _panX += 40f;
                Invalidate();
                break;
            case "ArrowRight":
                _panX -= 40f;
                Invalidate();
                break;
            case "ArrowUp":
                _panY += 40f;
                Invalidate();
                break;
            case "ArrowDown":
                _panY -= 40f;
                Invalidate();
                break;
            case "+" or "=":
                ZoomAt(ZoomStep, ViewportCenter());
                break;
            case "-" or "_":
                ZoomAt(1f / ZoomStep, ViewportCenter());
                break;
            default:
                return;
        }
        e.PreventDefault();
        e.StopPropagation();
    }

    private readonly State<bool> _zoomDragging = new(false);
    private System.Threading.Timer? _zoomBubbleTimer;

    private void ZoomDragStart()
    {
        _zoomBubbleTimer?.Dispose();
        _zoomBubbleTimer = null;
        _zoomDragging.Value = true;
    }

    private void ZoomDragEnd()
    {
        _zoomBubbleTimer?.Dispose();
        _zoomBubbleTimer = new System.Threading.Timer(_ => Root?.Host?.Dispatcher?.Post(() =>
        {
            _zoomDragging.Value = false;
            Invalidate();
        }), null, 120, System.Threading.Timeout.Infinite);
    }

    private void OnZoomSliderChanged(double value)
    {
        var next = Math.Clamp((float)value / 100f, ZoomMinimum, ZoomMaximum);
        var anchor = ViewportCenter();
        ApplyZoom(next, anchor);
    }

    private void ZoomAt(float factor, Point anchor)
    {
        var next = Math.Clamp(_zoom * factor, ZoomMinimum, ZoomMaximum);
        ApplyZoom(next, anchor);
    }

    private int _minimapVersion;

    private void BumpMinimap()
    {
        _minimapVersion++;
        Invalidate();
    }

    private (float Scale, float OffsetX, float OffsetY) MinimapTransform(ChapterMapLayout.Graph graph)
    {
        var width = _minimapHost.Current?.BoundingRect.Width ?? 168f;
        var height = _minimapHost.Current?.BoundingRect.Height ?? 116f;
        var scale = Math.Clamp(MathF.Min((width - 12f) / MathF.Max(1f, graph.Width),
            (height - 12f) / MathF.Max(1f, graph.Height)), 0.001f, 1f);
        return (scale, (width - graph.Width * scale) / 2f, (height - graph.Height * scale) / 2f);
    }

    private void DrawMinimap(AwAUI.Graphics.DrawingContext dc, Rect area)
    {
        if (Graph() is not { } graph || _graph is null) return;
        var (scale, offsetX, offsetY) = MinimapTransform(graph);
        var surface = _minimapHost.Current?.ComputedStyle;
        var tint = surface is not null && surface.Color is { } baseColor ? baseColor.Value : AwAUI.Color.Parse("#8A9196");
        var background = tint.WithAlpha(0.10f);
        dc.FillRoundRect(new RoundRect(new Rect(0, 0, area.Width, area.Height), 8f), background);
        var worldRect = new Rect(offsetX, offsetY, graph.Width * scale, graph.Height * scale);
        dc.FillRoundRect(new RoundRect(worldRect, 4f), tint.WithAlpha(0.08f));
        foreach (var item in graph.Items)
        {
            var point = new Point(offsetX + (item.X + item.Width / 2f) * scale, offsetY + (item.Y + item.Height / 2f) * scale);
            var radius = item.Node.Kind == "root" ? 2.6f : 1.6f;
            dc.FillCircle(point, radius, item.Node.Kind == "root" ? tint : tint.WithAlpha(0.55f));
        }
        var viewportRect = _viewport.Current?.BoundingRect ?? default;
        var viewX = offsetX + (-_panX / _zoom) * scale;
        var viewY = offsetY + (-_panY / _zoom) * scale;
        var viewW = MathF.Max(6f, viewportRect.Width / _zoom * scale);
        var viewH = MathF.Max(6f, viewportRect.Height / _zoom * scale);
        dc.StrokeRoundRect(new RoundRect(new Rect(viewX, viewY, viewW, viewH), 3f), tint, new AwAUI.Graphics.Stroke(1.2f));
    }

    private Point MinimapWorldPoint(PointerEvent e)
    {
        if (Graph() is not { } graph) return default;
        var (scale, offsetX, offsetY) = MinimapTransform(graph);
        var bounds = _minimapHost.Current?.BoundingRect ?? default;
        return new Point((e.Position.X - bounds.X - offsetX) / scale, (e.Position.Y - bounds.Y - offsetY) / scale);
    }

    private void CenterOnWorld(Point world)
    {
        var (width, height) = ViewportSize();
        _panX = width / 2f - world.X * _zoom;
        _panY = height / 2f - world.Y * _zoom;
        _scene.Current?.SetVisualOverride(new VisualProps { TranslateX = _panX - _panOrigin.X, TranslateY = _panY - _panOrigin.Y });
        BumpMinimap();
    }

    private void OnMinimapPointerDown(PointerEvent e)
    {
        if (e.Button != PointerButtons.Left) return;
        _minimapDragging = true;
        _minimapDragLast = e.Position;
        _minimapHost.Current?.SetPointerCapture(e.PointerId);
        CenterOnWorld(MinimapWorldPoint(e));
    }

    private void OnMinimapPointerMove(PointerEvent e)
    {
        if (!_minimapDragging) return;
        var dx = e.Position.X - _minimapDragLast.X;
        var dy = e.Position.Y - _minimapDragLast.Y;
        _minimapDragLast = e.Position;
        Pan(-dx, -dy);
    }

    private void OnMinimapPointerUp(PointerEvent e)
    {
        if (!_minimapDragging) return;
        _minimapDragging = false;
        _minimapHost.Current?.ReleasePointerCapture(e.PointerId);
    }

    private void ApplyZoom(float next, Point anchor)
    {
        if (Math.Abs(next - _zoom) < 0.0001f)
        {
            return;
        }
        var ratio = next / _zoom;
        _panX = anchor.X - (anchor.X - _panX) * ratio;
        _panY = anchor.Y - (anchor.Y - _panY) * ratio;
        _zoom = next;
        BumpMinimap();
        Invalidate();
    }

    private void Fit() => FitGraph(false);

    private void FitForReading() => FitGraph(PresentSection is null);

    private void FitGraph(bool readable)
    {
        if (_graph is null)
        {
            return;
        }
        var (width, height) = ViewportSize();
        var verticalPadding = height < 180f ? MathF.Min(24f, height / 4f) : 84f;
        var scale = Math.Clamp(MathF.Min((width - 64f) / MathF.Max(1f, _graph.Width),
            (height - verticalPadding) / MathF.Max(1f, _graph.Height)), readable ? 0.75f : ZoomMinimum, 1f);
        _zoom = scale;
        _panX = (width - _graph.Width * scale) / 2f;
        _panY = (height - _graph.Height * scale) / 2f;
        if (readable && _graph.Items.Count > 0)
        {
            var target = _graph.Items.First(item => item.Parent is null);
            if (_graph.Height * scale > height)
            {
                var offset = Vm.SelectedChapterStart >= 0 ? Vm.SelectedChapterStart : Vm.EditorSelection().StartOffset;
                var headings = _graph.Items.Where(item => item.Parent is not null && item.Node.IsHeading);
                target = headings.LastOrDefault(item => item.Node.Start <= offset) ?? headings.FirstOrDefault() ?? target;
            }
            _panY = height / 2f - (target.Y + target.Height / 2f) * scale;
        }
        Invalidate();
    }

    private void Center()
    {
        if (_graph is null)
        {
            return;
        }
        var (width, height) = ViewportSize();
        _panX = (width - _graph.Width * _zoom) / 2f;
        _panY = (height - _graph.Height * _zoom) / 2f;
        Invalidate();
    }

    private Point ViewportCenter()
    {
        var (width, height) = ViewportSize();
        return new Point(width / 2f, height / 2f);
    }

    private (float Width, float Height) ViewportSize()
    {
        var viewport = _viewport.Current;
        if (viewport is null || viewport.BoundingRect.Width <= 0)
        {
            return (800f, 480f);
        }
        return (viewport.BoundingRect.Width, viewport.BoundingRect.Height);
    }

    private int ZoomPercent() => (int)MathF.Round(_zoom * 100f);

    private string ZoomLabel() => ZoomPercent().ToString(CultureInfo.InvariantCulture) + "%";

    private string T(string key) => Vm.T(key);

    private static string F(float value) => value.ToString("0.##", CultureInfo.InvariantCulture);
}
