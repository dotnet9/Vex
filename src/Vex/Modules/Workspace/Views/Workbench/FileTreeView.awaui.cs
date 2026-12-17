using System;
using System.Collections.Generic;
using System.IO;
using System.Threading.Tasks;
using AwAUI.Controls;
using AwAUI.Mvvm;
using AwAUI.UI;
using Vex.Modules.Workspace.Services;
using Vex.Modules.Workspace.ViewModels;

namespace Vex.Modules.Workspace.Views.Workbench;

public sealed partial class FileTreeView
{
    public WorkbenchViewModel Vm { get; set; } = null!;

    private readonly FileTreeService _fileTree = new(new DocumentStore());

    private State<FileNode?>? _tree;

    protected override void OnMount()
    {
        _tree = ObservableStateAdapter.ToState(Vm, nameof(WorkbenchViewModel.TreeRoot), x => x.TreeRoot);
    }

    protected override void OnUnmount()
    {
        _tree = null;
    }

    private string T(string key) => Vm.T(key);

    private void OnTreeSelected(object? key)
    {
        if (key is string path && File.Exists(path) && DocumentStore.IsMarkdownFile(path))
        {
            _ = Vm.OpenPathAsync(path);
        }
    }

    private IReadOnlyList<TreeViewItem> MapTree(FileNode root)
    {
        return [MapNode(root)];
    }

    private AwAUI.UI.Node RenderItem(TreeViewItem item)
    {
        if (item.Children is { Count: 0 })
        {
            return new AwAUI.UI.Div
            {
                Class = "file-row",
                Children =
                [
                    new AwAUI.UI.Text("M") { Class = "file-badge" },
                    new AwAUI.UI.Text(item.Header) { Class = "file-name" },
                ],
            };
        }
        return new AwAUI.UI.Text(item.Header);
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
            return new TreeViewItem(node.FullPath, node.Name + "  " + count, children);
        }
        return new TreeViewItem(node.FullPath, node.Name, Array.Empty<TreeViewItem>());
    }
}
