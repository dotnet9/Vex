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
    public Action<string>? RemoveRequested { get; set; }
    public Action<string>? RenameRequested { get; set; }
    public Action<string>? DeleteRequested { get; set; }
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
            Vm.SetStatus(T(VexL.OpenInNewWindow) + " · " + T(VexL.ErrorMessageCannotOpenLocationFormat));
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
            Vm.SetStatus(T(VexL.OpenFileLocation) + " · " + Path.GetFileName(path));
        }
        else
        {
            Vm.SetStatus(string.Format(T(VexL.ErrorMessageCannotOpenLocationFormat), Path.GetFileName(path)));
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
            Vm.SetStatus(T(VexL.WorkbenchCopied));
        }
    }

    private void OnTreeSelected(object? key)
    {
        if (key is string path && File.Exists(path) && DocumentStore.IsMarkdownFile(path))
        {
            Vm.RequestOpen(path);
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

    private void OnExpandedKeysChanged(IReadOnlyCollection<object> keys)
    {
        _expandedFolders = keys;
        Vm.PersistExpansion(keys.OfType<string>().ToList());
        Invalidate();
    }

    private IReadOnlyList<TreeViewItem> MapTree(FileNode root)
    {
        return [MapNode(root)];
    }

    private IReadOnlyList<TreeViewItem> MapRootGroup(WorkspaceRoot root)
    {
        var count = 0;
        foreach (var child in root.Tree)
        {
            count += _fileTree.CountMarkdownFiles(child);
        }
        var children = root.Tree.Select(MapNode).ToList();
        return [new TreeViewItem(root.Path, root.Name + "  " + count, children, HasChildren: true)];
    }

    private static readonly ImageSource MarkdownIcon = LoadIcon("markdown");
    private static readonly ImageSource ReadmeIcon = LoadIcon("readme");
    private static readonly AwAUI.Svg.SvgDocument FolderIcon = AwAUI.Svg.SvgDocument.Parse(
        "<svg viewBox=\"0 0 24 24\" fill=\"none\" stroke=\"currentColor\" stroke-width=\"1.4\" stroke-linecap=\"round\" stroke-linejoin=\"round\"><path d=\"M22 19a2 2 0 0 1-2 2H4a2 2 0 0 1-2-2V5a2 2 0 0 1 2-2h5l2 3h9a2 2 0 0 1 2 2z\"/></svg>");

    private static ImageSource LoadIcon(string name)
    {
        var key = $"Vex.FileIcons.{name}.png";
        using var stream = typeof(FileTreeView).Assembly.GetManifestResourceStream(key)
            ?? throw new FileNotFoundException(key);
        using var bytes = new MemoryStream();
        stream.CopyTo(bytes);
        return ImageSource.FromBytes(bytes.ToArray(), key);
    }

    private void OnFileTreeVmChanged(object? sender, System.ComponentModel.PropertyChangedEventArgs e)
    {
        if (e.PropertyName == nameof(WorkbenchViewModel.FileListFontSize)) Invalidate();
    }

    private Node FileMarker(string name, string? badge, string badgeClass)
    {
        if (badge is not null || Path.GetExtension(name).ToLowerInvariant() is not (".md" or ".markdown" or ".mdown"))
            return new AwAUI.UI.Text(badge ?? string.Empty) { Class = badgeClass };
        var iconSize = (float)Math.Round(Vm.FileListFontSize * 0.85f);
        return new AwAUI.UI.Image
        {
            Source = string.Equals(name, "readme.md", StringComparison.OrdinalIgnoreCase) ? ReadmeIcon : MarkdownIcon,
            Width = iconSize,
            Height = iconSize,
            Class = "file-icon"
        };
    }

    private AwAUI.UI.Node RenderItem(TreeViewItem item)
    {
        if (item.HasChildren != true && item.Children is { Count: 0 })
        {
            var (badge, badgeClass) = ResolveBadge((string)item.Key);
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
                    FileMarker(item.Header, badge, badgeClass),
                    new AwAUI.UI.Text(item.Header) { Class = "file-name" },
                ],
            };
        }
        var separator = item.Header.LastIndexOf("  ", StringComparison.Ordinal);
        var isDropTarget = _dropTarget.Value == (string)item.Key;
        return new AwAUI.UI.Div
        {
            Class = isDropTarget ? "folder-row drop-target" : "folder-row",
            OnPointerDown = e => ShowContextMenu(e, (string)item.Key, false),
            Children =
            [
                new AwAUI.UI.Svg(FolderIcon) { Class = "folder-ico" },
                new AwAUI.UI.Text(separator < 0 ? item.Header : item.Header[..separator]) { Class = "folder-title" },
                new AwAUI.UI.Text(separator < 0 ? string.Empty : item.Header[(separator + 2)..]) { Class = "folder-count" },
                new AwAUI.UI.Button
                {
                    Class = "folder-more",
                    AriaLabel = T(VexL.StatusViewMore),
                    OnClick = e =>
                    {
                        e.StopPropagation();
                        OpenMenu((string)item.Key, false, e.Position);
                    },
                    Children = [new AwAUI.UI.Text("⋮")],
                },
            ],
        };
    }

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

    private (string? Badge, string Class) ResolveBadge(string path)
    {
        var badge = Vm.GitBadgeFor(path);
        return badge switch
        {
            null => (null, "file-badge"),
            "?" => (badge, "file-badge git-u"),
            "!" => (badge, "file-badge git-c"),
            _ => (badge, "file-badge git-" + badge.ToLowerInvariant()),
        };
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

    private Node RenderListRow(object? value)
    {
        var row = (FileListRow)value!;
        var (badge, badgeClass) = ResolveBadge(row.Path);
        AwAUI.UI.NodeList children = new AwAUI.UI.NodeList
        {
            FileMarker(row.Name, badge, badgeClass),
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
