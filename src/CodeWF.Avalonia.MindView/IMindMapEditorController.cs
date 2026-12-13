namespace CodeWF.Avalonia.MindView;

public interface IMindMapEditorController
{
        int GetLevel(MindMapNode node);

        bool IsRoot(MindMapNode? node);

        MindMapNode HandleMapEnter(MindMapNode node)
    {
        return IsRoot(node) ? AddChild(node, string.Empty) : AddSibling(node, string.Empty);
    }

        MindMapNode HandleMapTab(MindMapNode node)
    {
        DemoteNode(node);
        return node;
    }

        MindMapNode AddChild(MindMapNode? parent, string title = "");

        MindMapNode AddSibling(MindMapNode? node, string title = "");

        bool CanPromoteNode(MindMapNode? node);

        bool PromoteNode(MindMapNode? node);

        bool CanDemoteNode(MindMapNode? node);

        bool DemoteNode(MindMapNode? node);

        bool CanMoveNodeUp(MindMapNode? node) => false;

        bool MoveNodeUp(MindMapNode? node) => false;

        bool CanMoveNodeDown(MindMapNode? node) => false;

        bool MoveNodeDown(MindMapNode? node) => false;

        MindMapNode DeleteNode(MindMapNode? node);

        bool CanMoveNode(MindMapNode? node, MindMapNode? target);

        bool MoveNode(MindMapNode? node, MindMapNode? target, MindMapDropPlacement placement);
}
