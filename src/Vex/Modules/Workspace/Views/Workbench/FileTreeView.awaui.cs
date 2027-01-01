using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Threading.Tasks;
using AwAUI;
using AwAUI.Controls;
using AwAUI.Mvvm;
using AwAUI.Platform;
using AwAUI.UI;
using Vex.Modules.Appearance.Services;
using Vex.Modules.Workspace.Services;
using Vex.Modules.Workspace.ViewModels;

namespace Vex.Modules.Workspace.Views.Workbench;

public sealed partial class FileTreeView
{
    public WorkbenchViewModel Vm { get; set; } = null!;

    private string TreeFontStyle() => FormattableString.Invariant(
        $"font-size:{Vm.FileListFontSize:F1}px;--vex-filelist-font:{Vm.FileListFontSize:F1}px;");
    public string? SelectedPath { get; set; }
    public string ListMode { get; set; } = "tree";
    public string FilterQuery { get; set; } = string.Empty;
    public Action? OpenFolderRequested { get; set; }
    public Action<string>? RemoveRequested { get; set; }
    public Action<string>? ImportRequested { get; set; }
    public Action<string>? RenameRequested { get; set; }
    public Action<string>? DeleteRequested { get; set; }
    public Action<string>? SaveTemplateRequested { get; set; }
    public int LanguageVersion { get; set; }

    private readonly FileTreeService _fileTree = new(new DocumentStore());

    private Func<object?, Node> _listTemplate = null!;
    private static readonly Func<object?, object> ListRowKey = value => ((FileListRow)value!).Path;

    private sealed record FileListRow(string Path, string Name, string Folder);

    private ObservableStateAdapter<FileNode?>? _treeAdapter;
    private State<FileNode?>? _tree;
    private ObservableStateAdapter<System.Collections.Generic.IReadOnlyList<WorkspaceRoot>>? _rootsViewAdapter;
    private State<System.Collections.Generic.IReadOnlyList<WorkspaceRoot>>? _rootsView;
    private ObservableStateAdapter<int>? _gitStatusAdapter;
    private State<int>? _gitStatus;
    private IReadOnlyCollection<object>? _expandedFolders;
    private int _expansionVersion = -1;
    private readonly State<bool> _menuVisible = new(false);
    private readonly State<string> _menuPath = new(string.Empty);
    private readonly State<bool> _menuIsFile = new(false);
    private readonly State<float> _menuX = new(0f);
    private readonly State<float> _menuY = new(0f);
    private readonly State<bool> _previewVisible = new(false);
    private readonly State<string> _previewName = new(string.Empty);
    private readonly State<string> _previewText = new(string.Empty);
    private readonly State<float> _previewX = new(0f);
    private readonly State<float> _previewY = new(0f);
    private readonly Dictionary<string, string> _previewCache = new(StringComparer.OrdinalIgnoreCase);
    private bool _dragMoved;

    protected override void OnMount()
    {
        _listTemplate = RenderListRow;
        _treeAdapter = ObservableStateAdapter.For(Vm, nameof(WorkbenchViewModel.TreeRoot), x => x.TreeRoot);
        _tree = _treeAdapter.State;
        _rootsViewAdapter = ObservableStateAdapter.For(Vm, nameof(WorkbenchViewModel.MountedRoots), x => x.MountedRoots);
        _rootsView = _rootsViewAdapter.State;
        _gitStatusAdapter = ObservableStateAdapter.For(Vm, nameof(WorkbenchViewModel.GitStatusVersion), x => x.GitStatusVersion);
        _gitStatus = _gitStatusAdapter.State;
        Vm.PropertyChanged += OnFileTreeVmChanged;
        Invalidate();
    }

    protected override void OnUnmount()
    {
        Vm.PropertyChanged -= OnFileTreeVmChanged;
        _treeAdapter?.Dispose();
        _treeAdapter = null;
        _tree = null;
        _rootsViewAdapter?.Dispose();
        _rootsViewAdapter = null;
        _rootsView = null;
        _gitStatusAdapter?.Dispose();
        _gitStatusAdapter = null;
        _gitStatus = null;
    }

    private string T(string key) => Vm.T(key);

    private void ShowContextMenu(PointerEvent e, string path, bool isFile)
    {
        if (e.Button != PointerButtons.Right)
        {
            return;
        }
        OpenMenu(path, isFile, e.Position);
        e.StopPropagation();
        e.PreventDefault();
    }

    private void OpenMenu(string path, bool isFile, Point point)
    {
        Reactive.Batch(() =>
        {
            _menuPath.Value = path;
            _menuIsFile.Value = isFile;
            _menuX.Value = Math.Max(8f, Math.Min(point.X, Root?.ViewportSize.Width ?? point.X) - 168f);
            _menuY.Value = Math.Max(8f, point.Y - 100f);
            _menuVisible.Value = true;
        });
    }

    private void CloseContextMenu()
    {
        _menuVisible.Value = false;
    }

    private void RetryRoot()
    {
        CloseContextMenu();
        Vm.RetryWatcher(_menuPath.Peek());
    }

    private bool RootSortMark(string sort) =>
        sort.Length == 0
            ? !Vm.WorkspaceSorts.ContainsKey(_menuPath.Peek())
            : Vm.WorkspaceSorts.TryGetValue(_menuPath.Peek(), out var current) && current == sort;

    private void SortRoot(string sort)
    {
        CloseContextMenu();
        if (_menuPath.Peek().Length == 0) return;
        Vm.SetRootSort(_menuPath.Peek(), sort);
    }

    private void RemoveRoot()
    {
        CloseContextMenu();
        RemoveRequested?.Invoke(_menuPath.Peek());
    }

    private bool _draggingFile;
    private long _dragPointerId;
    private string _dragFilePath = string.Empty;
    private readonly State<string> _dropTarget = new(string.Empty);
    private Point _dragStartPoint;

    private Element? _dragCaptureElement;

    private void BeginFileDrag(PointerEvent e, string path)
    {
        if (e.Button != PointerButtons.Left) return;
        _draggingFile = true;
        _dragPointerId = e.PointerId;
        _dragFilePath = path;
        _dragStartPoint = e.Position;
        _dragCaptureElement = e.CurrentTarget ?? e.Target;
        _dragCaptureElement?.SetPointerCapture(e.PointerId);
    }

    private void OnTreePanePointerMove(PointerEvent e)
    {
        if (!_draggingFile || e.PointerId != _dragPointerId)
        {
            return;
        }
        var deltaX = Math.Abs(e.Position.X - _dragStartPoint.X);
        var deltaY = Math.Abs(e.Position.Y - _dragStartPoint.Y);
        if (deltaX > 6 || deltaY > 6) _dragMoved = true;
        if (_draggingFile && _dragMoved)
        {
            var hover = FindRootAt(e.Position)?.Path ?? string.Empty;
            if (_dropTarget.Peek() != hover) _dropTarget.Value = hover;
        }
    }

    private void OnTreePanePointerUp(PointerEvent e)
    {
        if (!_draggingFile || e.PointerId != _dragPointerId)
        {
            return;
        }
        var wasDrag = _dragMoved;
        _draggingFile = false;
        _dragMoved = false;
        if (_dropTarget.Peek().Length > 0) _dropTarget.Value = string.Empty;
        _dragCaptureElement?.ReleasePointerCapture(e.PointerId);
        _dragCaptureElement = null;
        if (!wasDrag)
        {
            return;
        }
        var targetRoot = FindRootAt(e.Position);
        if (targetRoot is null)
        {
            return;
        }
        var error = Vm.AssignFileToRoot(_dragFilePath, targetRoot.Path);
        if (error is not null)
        {
            Vm.SetStatus(error);
        }
        else
        {
            Vm.SetStatus(Path.GetFileName(_dragFilePath) + " → " + targetRoot.Name);
        }
        _dragFilePath = string.Empty;
    }

    private WorkspaceRoot? FindRootAt(Point position)
    {
        if (_rootsView?.Peek() is not { } roots)
        {
            return null;
        }
        foreach (var root in roots)
        {
            var normalized = WorkspaceRootsService.Normalize(root.Path);
            if (Root is null)
            {
                continue;
            }
            if (FindByDataRoot(Root.RootElement, normalized) is { } group)
            {
                var rect = group.GetBoundingClientRect();
                if (position.X >= rect.X && position.X <= rect.Right
                    && position.Y >= rect.Y && position.Y <= rect.Bottom)
                {
                    return root;
                }
            }
        }
        return null;
    }

    private static Element? FindByDataRoot(Element element, string rootPath)
    {
        foreach (var kv in element.Attributes)
        {
            if (kv.Key == "data-root" && string.Equals(kv.Value, rootPath, StringComparison.OrdinalIgnoreCase))
            {
                return element;
            }
        }
        foreach (var child in element.Children)
        {
            var found = FindByDataRoot(child, rootPath);
            if (found is not null)
            {
                return found;
            }
        }
        return null;
    }

    private void RenameFromMenu()
    {
        var path = _menuPath.Value;
        CloseContextMenu();
        if (path.Length > 0)
        {
            RenameRequested?.Invoke(path);
        }
    }

    private void DeleteFromMenu()
    {
        var path = _menuPath.Value;
        CloseContextMenu();
        if (path.Length > 0)
        {
            DeleteRequested?.Invoke(path);
        }
    }

    private void OpenInNewWindowFromMenu()
    {
        var path = _menuPath.Value;
        CloseContextMenu();
        if (path.Length == 0 || File.Exists(path) is false)
        {
            return;
        }
        if (WindowManager is not { SupportsMultipleWindows: true } manager)
        {
            Vm.SetStatus(T(Lang.FileTreeView.OpenInNewWindow) + " · " + T(Lang.WorkbenchView.ErrorMessageCannotOpenLocationFormat));
            return;
        }
        var key = "doc-window:" + Path.GetFullPath(path).ToLowerInvariant();
        manager.OpenOrActivate(key, () =>
        {
            var window = new Window(new WindowOptions
            {
                Title = Path.GetFileName(path),
                Size = new Size(880, 640),
                Icon = AppIcon.TryLoad(),
            })
            {
                Content = new DocumentWindowView { Owner = Vm, Path = Path.GetFullPath(path), Title = Path.GetFileName(path) },
            };
            window.Key = key;
            return window;
        }, Root?.Host?.TopLevel as Window);
    }

    private void RevealFromMenu()
    {
        var path = _menuPath.Value;
        CloseContextMenu();
        if (path.Length == 0)
        {
            return;
        }
        if (Vex.Core.Shell.ShellRevealService.Reveal(path))
        {
            Vm.SetStatus(T(Lang.FileTreeView.OpenFileLocation) + " · " + Path.GetFileName(path));
        }
        else
        {
            Vm.SetStatus(string.Format(T(Lang.WorkbenchView.ErrorMessageCannotOpenLocationFormat), Path.GetFileName(path)));
        }
    }

    private void RefreshFromMenu()
    {
        CloseContextMenu();
        Vm.RefreshWorkspaceFiles();
    }

    private void OpenFromMenu()
    {
        var path = _menuPath.Value;
        CloseContextMenu();
        if (path.Length > 0 && File.Exists(path))
        {
            Vm.RequestOpen(path);
        }
    }

    private void ImportFromMenu()
    {
        var path = _menuPath.Value;
        CloseContextMenu();
        if (path.Length > 0 && File.Exists(path))
        {
            ImportRequested?.Invoke(path);
        }
    }

    private void OpenExternalFromMenu()
    {
        var path = _menuPath.Value;
        CloseContextMenu();
        if (path.Length > 0 && File.Exists(path))
        {
            Vm.OpenWithSystemApp(path);
        }
    }

    private void SaveTemplateFromMenu()
    {
        var path = _menuPath.Value;
        CloseContextMenu();
        if (path.Length > 0 && File.Exists(path))
        {
            SaveTemplateRequested?.Invoke(path);
        }
    }

    private void CreateDocumentFromMenu()
    {
        var path = _menuPath.Value;
        CloseContextMenu();
        if (path.Length > 0)
        {
            _ = Vm.CreateDocumentInFolderAsync(path);
        }
    }

    private void RevealFolderFromMenu()
    {
        var path = _menuPath.Value;
        CloseContextMenu();
        if (path.Length == 0 || Directory.Exists(path) is false)
        {
            return;
        }
        if (Vex.Core.Shell.ShellRevealService.Reveal(path))
        {
            Vm.SetStatus(T(Lang.FileTreeView.OpenFileLocation) + " · " + Path.GetFileName(path));
        }
        else
        {
            Vm.SetStatus(string.Format(T(Lang.WorkbenchView.ErrorMessageCannotOpenLocationFormat), Path.GetFileName(path)));
        }
    }

    private void CopyPathFromMenu()
    {
        var path = _menuPath.Value;
        CloseContextMenu();
        if (path.Length == 0)
        {
            return;
        }
        var clipboard = Root?.Host?.Window.Clipboard;
        if (clipboard is not null)
        {
            _ = clipboard.SetTextAsync(path);
            Vm.SetStatus(T(Lang.WorkbenchView.WorkbenchCopied));
        }
    }

    private void OnTreeSelected(object? key)
    {
        if (key is not string path || !File.Exists(path))
        {
            return;
        }
        if (DocumentStore.IsMarkdownFile(path))
        {
            Vm.RequestOpen(path);
        }
        else if (DocumentStore.IsPlainTextFile(path))
        {
            Vm.RequestOpen(path);
        }
        else if (Vex.Core.Import.ImportService.IsImportCandidate(path))
        {
            ImportRequested?.Invoke(path);
        }
        else if (Path.GetExtension(path).Equals(".pdf", StringComparison.OrdinalIgnoreCase))
        {
            Vm.OpenWithSystemApp(path);
        }
    }

    private IReadOnlyCollection<object> ExpandedFolders()
    {
        if (_expandedFolders is null || _expansionVersion != Vm.RootsVersion)
        {
            var settings = Vex.Core.Services.AppSettingsStore.Shared.Current;
            _expandedFolders = WorkspaceRootsService.RestoreExpansion(Vm.MountedRootPaths, settings.WorkspaceRoots ?? [], settings.ExpandedFolders ?? []);
            _expansionVersion = Vm.RootsVersion;
        }
        return _expandedFolders;
    }

    private List<FileListRow> FilterListRows(IReadOnlyList<FileListRow> rows)
    {
        if (FilterQuery.Length == 0) return [.. rows];
        return rows.Where(row => MatchesFilter(row.Name, FilterQuery)).ToList();
    }

    private void OnExpandedKeysChanged(IReadOnlyCollection<object> keys)
    {
        _expandedFolders = keys;
        if (FilterQuery.Length == 0) Vm.PersistExpansion(keys.OfType<string>().ToList());
        Invalidate();
    }

    private IReadOnlyList<TreeViewItem> MapTree(FileNode root)
    {
        return [MapNode(root)];
    }

    private IReadOnlyList<TreeViewItem> MapRootGroup(WorkspaceRoot root)
    {
        if (FilterQuery.Length == 0)
        {
            var countAll = 0;
            foreach (var child in root.Tree)
            {
                countAll += _fileTree.CountMarkdownFiles(child);
            }
            var allChildren = root.Tree.Select(MapNode).ToList();
            return [new TreeViewItem(root.Path, root.Name + "  " + countAll, allChildren, HasChildren: true)];
        }
        var children = root.Tree.Select(node => FilterNode(node, FilterQuery)).OfType<FileNode>().ToList();
        var count = 0;
        foreach (var child in children)
        {
            count += _fileTree.CountMarkdownFiles(child);
        }
        return [new TreeViewItem(root.Path, root.Name + "  " + count, children.Select(MapNode).ToList(), HasChildren: true)];
    }

    private static bool MatchesFilter(string name, string query) =>
        name.Contains(query, StringComparison.OrdinalIgnoreCase);

    private static FileNode? FilterNode(FileNode node, string query)
    {
        if (node.IsDirectory is false)
        {
            return MatchesFilter(node.Name, query) ? node : null;
        }
        if (MatchesFilter(node.Name, query))
        {
            return node;
        }
        var children = node.Children.Select(child => FilterNode(child, query)).OfType<FileNode>().ToList();
        if (children.Count == 0) return null;
        return new FileNode
        {
            Name = node.Name,
            FullPath = node.FullPath,
            IsDirectory = true,
            LastWriteTime = node.LastWriteTime,
            CreationTime = node.CreationTime,
            Children = children,
        };
    }

    private IReadOnlyCollection<object> ExpandedKeysForFilter(WorkspaceRoot root)
    {
        var persisted = ExpandedFolders();
        if (FilterQuery.Length == 0) return persisted;
        var keys = new HashSet<object>(persisted);
        CollectMatchFolderKeys(root.Tree, FilterQuery, keys);
        return [.. keys];
    }

    private static void CollectMatchFolderKeys(IReadOnlyList<FileNode> nodes, string query, HashSet<object> keys)
    {
        foreach (var node in nodes)
        {
            if (node.IsDirectory is false) continue;
            if (HasFilterMatch(node, query)) keys.Add(node.FullPath);
            CollectMatchFolderKeys(node.Children, query, keys);
        }
    }

    private static bool HasFilterMatch(FileNode node, string query)
    {
        if (node.IsDirectory is false) return MatchesFilter(node.Name, query);
        return MatchesFilter(node.Name, query) || node.Children.Any(child => HasFilterMatch(child, query));
    }

    private static readonly FileIconCatalog IconCatalog = FileIconCatalog.Load();
    private static readonly Dictionary<string, AwAUI.Svg.SvgDocument> MaterialIconCache = new(StringComparer.Ordinal);
    private static readonly AwAUI.Svg.SvgDocument FolderIcon = AwAUI.Svg.SvgDocument.Parse(
        "<svg viewBox=\"0 0 24 24\" fill=\"none\" stroke=\"currentColor\" stroke-width=\"1.4\" stroke-linecap=\"round\" stroke-linejoin=\"round\"><path d=\"M22 19a2 2 0 0 1-2 2H4a2 2 0 0 1-2-2V5a2 2 0 0 1 2-2h5l2 3h9a2 2 0 0 1 2 2z\"/></svg>");
    private static readonly AwAUI.Svg.SvgDocument GitAddedIcon = AwAUI.Svg.SvgDocument.Parse(
        "<svg viewBox=\"0 0 16 16\" fill=\"currentColor\"><path d=\"M2.75 1h10.5c.966 0 1.75.784 1.75 1.75v10.5A1.75 1.75 0 0 1 13.25 15H2.75A1.75 1.75 0 0 1 1 13.25V2.75C1 1.784 1.784 1 2.75 1Zm10.5 1.5H2.75a.25.25 0 0 0-.25.25v10.5c0 .138.112.25.25.25h10.5a.25.25 0 0 0 .25-.25V2.75a.25.25 0 0 0-.25-.25ZM8 4a.75.75 0 0 1 .75.75v2.5h2.5a.75.75 0 0 1 0 1.5h-2.5v2.5a.75.75 0 0 1-1.5 0v-2.5h-2.5a.75.75 0 0 1 0-1.5h2.5v-2.5A.75.75 0 0 1 8 4Z\"/></svg>");

    private static readonly AwAUI.Svg.SvgDocument GitDeletedIcon = AwAUI.Svg.SvgDocument.Parse(
        "<svg viewBox=\"0 0 16 16\" fill=\"currentColor\"><path d=\"M13.25 1c.966 0 1.75.784 1.75 1.75v10.5A1.75 1.75 0 0 1 13.25 15H2.75A1.75 1.75 0 0 1 1 13.25V2.75C1 1.784 1.784 1 2.75 1ZM2.75 2.5a.25.25 0 0 0-.25.25v10.5c0 .138.112.25.25.25h10.5a.25.25 0 0 0 .25-.25V2.75a.25.25 0 0 0-.25-.25Zm8.5 6.25h-6.5a.75.75 0 0 1 0-1.5h6.5a.75.75 0 0 1 0 1.5Z\"/></svg>");

    private static readonly AwAUI.Svg.SvgDocument GitConflictedIcon = AwAUI.Svg.SvgDocument.Parse(
        "<svg viewBox=\"0 0 16 16\" fill=\"currentColor\"><path d=\"M6.457 1.047c.659-1.234 2.427-1.234 3.086 0l6.082 11.378A1.75 1.75 0 0 1 14.082 15H1.918a1.75 1.75 0 0 1-1.543-2.575Zm1.763.707a.25.25 0 0 0-.44 0L1.698 13.132a.25.25 0 0 0 .22.368h12.164a.25.25 0 0 0 .22-.368Zm.53 3.996v2.5a.75.75 0 0 1-1.5 0v-2.5a.75.75 0 0 1 1.5 0ZM9 11a1 1 0 1 1-2 0 1 1 0 0 1 2 0Z\"/></svg>");

    private static readonly AwAUI.Svg.SvgDocument GitTrackedIcon = AwAUI.Svg.SvgDocument.Parse(
        "<svg viewBox=\"0 0 16 16\" fill=\"currentColor\"><path d=\"M4 4a4 4 0 0 1 8 0v2h.25c.966 0 1.75.784 1.75 1.75v5.5A1.75 1.75 0 0 1 12.25 15h-8.5A1.75 1.75 0 0 1 2 13.25v-5.5C2 6.784 2.784 6 3.75 6H4Zm8.25 3.5h-8.5a.25.25 0 0 0-.25.25v5.5c0 .138.112.25.25.25h8.5a.25.25 0 0 0 .25-.25v-5.5a.25.25 0 0 0-.25-.25ZM10.5 6V4a2.5 2.5 0 1 0-5 0v2Z\"/></svg>");

    private static readonly AwAUI.Svg.SvgDocument GitModifiedIcon = AwAUI.Svg.SvgDocument.Parse(
        "<svg viewBox=\"0 0 16 16\" fill=\"currentColor\"><path d=\"M13.78 4.22a.75.75 0 0 1 0 1.06l-7.25 7.25a.75.75 0 0 1-1.06 0L2.22 9.28a.751.751 0 0 1 .018-1.042.751.751 0 0 1 1.042-.018L6 10.94l6.72-6.72a.75.75 0 0 1 1.06 0Z\"/></svg>");

    private static bool IsPreviewable(string path) =>
        Path.GetExtension(path) is ".md" or ".markdown" or ".mdown" or ".txt";

    private void ShowPreview(PointerEvent e, string path)
    {
        if (!IsPreviewable(path) || !File.Exists(path)) return;
        if (!_previewCache.TryGetValue(path, out var preview))
        {
            try
            {
                using var reader = new StreamReader(path);
                var buffer = new char[1200];
                var read = reader.Read(buffer, 0, buffer.Length);
                preview = new string(buffer, 0, read);
                if (_previewCache.Count > 64) _previewCache.Clear();
                _previewCache[path] = preview;
            }
            catch (Exception error)
            {
                CodeWF.Toolkit.Logging.Logger.Warn($"[FilePreview] {error}", error);
                return;
            }
        }
        _previewName.Value = Path.GetFileName(path);
        _previewX.Value = e.Position.X + 16;
        _previewY.Value = e.Position.Y + 22;
        _previewText.Value = preview;
        _previewVisible.Value = true;
    }

    private void OnFileTreeVmChanged(object? sender, System.ComponentModel.PropertyChangedEventArgs e)
    {
        if (e.PropertyName == nameof(WorkbenchViewModel.FileListFontSize)) Invalidate();
    }

    private TreeViewItem MapNode(FileNode node)
    {
        if (node.IsDirectory)
        {
            var children = new List<TreeViewItem>();
            foreach (var child in node.Children)
            {
                children.Add(MapNode(child));
            }
            var count = _fileTree.CountMarkdownFiles(node);
            return new TreeViewItem(node.FullPath, node.Name + "  " + count, children, HasChildren: true);
        }
        return new TreeViewItem(node.FullPath, node.Name, Array.Empty<TreeViewItem>());
    }

    private System.Collections.Generic.IReadOnlyList<FileListRow> FlattenFiles(IReadOnlyList<WorkspaceRoot> roots)
    {
        var multiRoot = roots.Count > 1;
        var rows = new List<FileListRow>();
        foreach (var root in roots)
        {
            foreach (var node in root.Tree)
            {
                CollectFiles(root, node, multiRoot, rows);
            }
        }
        return [.. rows];
    }

    private static void CollectFiles(WorkspaceRoot root, FileNode node, bool multiRoot, List<FileListRow> rows)
    {
        if (node.IsDirectory)
        {
            foreach (var child in node.Children)
            {
                CollectFiles(root, child, multiRoot, rows);
            }
            return;
        }
        var relative = Path.GetRelativePath(root.Path, node.FullPath);
        var folder = Path.GetDirectoryName(relative)?.Replace('\\', '/') ?? string.Empty;
        if (multiRoot)
        {
            folder = folder.Length == 0 ? root.Name : root.Name + "/" + folder;
        }
        rows.Add(new FileListRow(node.FullPath, node.Name, folder));
    }

    private static readonly AwAUI.Svg.SvgDocument DocumentFallbackIcon = AwAUI.Svg.SvgDocument.Parse(
        "<svg viewBox=\"0 0 24 24\" fill=\"none\" stroke=\"currentColor\" stroke-width=\"1.4\" stroke-linecap=\"round\" stroke-linejoin=\"round\"><path d=\"M14 2H6a2 2 0 0 0-2 2v16a2 2 0 0 0 2 2h12a2 2 0 0 0 2-2V8z\"/><path d=\"M14 2v6h6\"/></svg>");

    private const string FolderChevronOpen = "<svg viewBox=\"0 0 24 24\" fill=\"none\" stroke=\"currentColor\" stroke-width=\"1.7\" stroke-linecap=\"round\" stroke-linejoin=\"round\"><path d=\"m6 9 6 6 6-6\"/></svg>";

    private const string FolderChevronClosed = "<svg viewBox=\"0 0 24 24\" fill=\"none\" stroke=\"currentColor\" stroke-width=\"1.7\" stroke-linecap=\"round\" stroke-linejoin=\"round\"><path d=\"m9 6 6 6-6 6\"/></svg>";


    private Node GitLead(string path)
    {
        var badge = Vm.GitBadgeFor(path);
        return badge switch
        {
            "M" => new AwAUI.UI.Svg(GitModifiedIcon) { Class = "git-lead git-lead-m" },
            "A" => new AwAUI.UI.Svg(GitAddedIcon) { Class = "git-lead git-lead-a" },
            "D" => new AwAUI.UI.Svg(GitDeletedIcon) { Class = "git-lead git-lead-d" },
            "R" => new AwAUI.UI.Svg(GitModifiedIcon) { Class = "git-lead git-lead-r" },
            "!" => new AwAUI.UI.Svg(GitConflictedIcon) { Class = "git-lead git-lead-c" },
            "T" => new AwAUI.UI.Svg(GitTrackedIcon) { Class = "git-lead git-lead-t" },
            "?" => new AwAUI.UI.Svg(GitAddedIcon) { Class = "git-lead git-lead-a" },
            _ => new AwAUI.UI.Div { Class = "git-lead git-lead-none" },
        };
    }

    private Node FileMarker(string name)
    {
        var svg = IconCatalog.ResolveSvg(name, isFolder: false, light: !Vm.ThemeService.IsDark);
        return MaterialIcon(svg, "file-icon");
    }

    private Node MaterialIcon(string svg, string cssClass)
    {
        lock (MaterialIconCache)
        {
            if (!MaterialIconCache.TryGetValue(svg, out var document))
            {
                document = AwAUI.Svg.SvgDocument.Parse(svg);
                MaterialIconCache[svg] = document;
            }
            return new AwAUI.UI.Svg(document) { Class = cssClass };
        }
    }

    private AwAUI.UI.Node RenderItem(TreeViewItem item)
    {
        if (item.HasChildren != true && item.Children is { Count: 0 })
        {
            return new AwAUI.UI.Div
            {
                Class = "file-row",
                OnPointerDown = e =>
                {
                    BeginFileDrag(e, (string)item.Key);
                    ShowContextMenu(e, (string)item.Key, true);
                },
                OnPointerEnter = e => ShowPreview(e, (string)item.Key),
                OnPointerLeave = _ => _previewVisible.Value = false,
                Children =
                [
                    GitLead((string)item.Key),
                    FileMarker(item.Header),
                    new AwAUI.UI.Text(item.Header) { Class = "file-name" },
                ],
            };
        }
        var separator = item.Header.LastIndexOf("  ", StringComparison.Ordinal);
        var isDropTarget = _dropTarget.Value == (string)item.Key;
        var expanded = ExpandedFolders().Contains(item.Key);
        var fold = new AwAUI.UI.Button
        {
            Class = "folder-fold",
            AriaLabel = T(expanded ? Lang.FileTreeView.FolderFold : Lang.FileTreeView.FolderUnfold),
            OnClick = e =>
            {
                e.StopPropagation();
                ToggleFolder(item.Key);
            },
            Children = [MaterialIcon(expanded ? FolderChevronOpen : FolderChevronClosed, "folder-fold-ico")],
        };
        return new AwAUI.UI.Div
        {
            Class = isDropTarget ? "folder-row drop-target" : "folder-row",
            OnPointerDown = e => ShowContextMenu(e, (string)item.Key, false),
            Children =
            [
                GitLead((string)item.Key),
                fold,
                new AwAUI.UI.Text(separator < 0 ? item.Header : item.Header[..separator]) { Class = "folder-title" },
                new AwAUI.UI.Text(separator < 0 ? string.Empty : item.Header[(separator + 2)..]) { Class = "folder-count" },
            ],
        };
    }

    private void ToggleFolder(object key)
    {
        var keys = new HashSet<object>(ExpandedFolders());
        if (!keys.Remove(key)) keys.Add(key);
        OnExpandedKeysChanged(keys);
    }

    private Node RenderListRow(object? value)
    {
        var row = (FileListRow)value!;
        AwAUI.UI.NodeList children = new AwAUI.UI.NodeList
        {
            GitLead(row.Path),
            FileMarker(row.Name),
            new AwAUI.UI.Text(row.Name) { Class = "file-name" },
        };
        if (row.Folder.Length > 0)
        {
            children.Add(new AwAUI.UI.Text(row.Folder) { Class = "file-list-path" });
        }
        return new AwAUI.UI.Div
        {
            Class = "file-row file-list-row" + (string.Equals(SelectedPath, row.Path, StringComparison.OrdinalIgnoreCase) ? " selected" : string.Empty),
            OnPointerDown = e =>
            {
                BeginFileDrag(e, row.Path);
                ShowContextMenu(e, row.Path, true);
            },
            OnPointerUp = e =>
            {
                if (_dragMoved || e.Button != PointerButtons.Left)
                {
                    return;
                }
                OnTreeSelected(row.Path);
            },
            OnPointerEnter = e => ShowPreview(e, row.Path),
            OnPointerLeave = _ => _previewVisible.Value = false,
            Children = children,
        };
    }
}
