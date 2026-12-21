using StreamMark.Core.Model;
using StreamMark.Core.Streaming;

namespace StreamMark.AwAUI.Rendering;

/// <summary>
/// 把一个文档的快照序列应用到一组顶层块视图上：按 <see cref="SnapshotDiff"/> 插入、更新、删除，
/// 并维护"文档末尾片段"标记（流式渐显与光标）。
/// </summary>
internal sealed class DocumentPresenter
{
    private readonly List<BlockView> _views = [];
    private readonly Action _structureChanged;
    private TextSegmentView? _tail;

    public DocumentPresenter(Action structureChanged) => _structureChanged = structureChanged;

    public IReadOnlyList<BlockView> Views => _views;
    public DocumentSnapshot? Applied { get; private set; }
    public RenderContext? Context { get; private set; }

    public bool Apply(DocumentSnapshot snapshot, RenderContext context)
    {
        if (ReferenceEquals(Applied, snapshot) && ReferenceEquals(Context, context))
        {
            return false;
        }
        return Apply(SnapshotDiff.Compute(Applied, snapshot), snapshot, context);
    }

    public bool ApplyEdit(SnapshotEdit edit, RenderContext context) =>
        Apply(edit.Ops, edit.Next, context);

    private bool Apply(IReadOnlyList<DiffOp> ops, DocumentSnapshot snapshot, RenderContext context)
    {
        var previousApplied = Applied;
        var contextChanged = !ReferenceEquals(Context, context);
        Context = context;
        var listChanged = false;
        foreach (var op in ops)
        {
            switch (op.Kind)
            {
                case DiffKind.Insert:
                {
                    var view = BlockViewFactory.Create(op.Block!, context);
                    var segment = 0;
                    view.Update(context, op.Block!, op.Block!.Key, ref segment);
                    _views.Insert(op.Index, view);
                    listChanged = true;
                    break;
                }
                case DiffKind.Update:
                {
                    var view = _views[op.Index];
                    if (BlockViewFactory.CanReuse(view, op.Block!, context))
                    {
                        var segment = 0;
                        view.Update(context, op.Block!, op.Block!.Key, ref segment);
                    }
                    else
                    {
                        var replacement = BlockViewFactory.Create(op.Block!, context);
                        var segment = 0;
                        replacement.Update(context, op.Block!, op.Block!.Key, ref segment);
                        _views[op.Index] = replacement;
                        listChanged = true;
                    }
                    break;
                }
                case DiffKind.Remove:
                    _views.RemoveAt(op.Index);
                    listChanged = true;
                    break;
            }
        }
        // Avoid double-updating all N views on initial load (previousApplied is null) or views already updated with this context
        if (contextChanged && previousApplied is not null)
        {
            if (Restyle(snapshot, context)) listChanged = true;
        }
        var previousComplete = previousApplied?.IsComplete ?? false;
        Applied = snapshot;
        var changed = ops.Count > 0 || contextChanged;
        UpdateTail(context, changed || previousComplete != snapshot.IsComplete);
        foreach (var view in _views)
        {
            if (view is IDocumentAwareView aware && aware.RefreshDocumentState())
            {
                listChanged = true;
            }
        }
        if (listChanged) _structureChanged();
        return changed;
    }

    private bool Restyle(DocumentSnapshot snapshot, RenderContext context)
    {
        var listChanged = false;
        for (var i = 0; i < _views.Count && i < snapshot.Count; i++)
        {
            if (ReferenceEquals(_views[i].CurrentContext, context))
            {
                continue;
            }
            var block = snapshot[i];
            var segment = 0;
            if (BlockViewFactory.CanReuse(_views[i], block, context))
            {
                _views[i].Update(context, block, block.Key, ref segment);
                continue;
            }
            var replacement = BlockViewFactory.Create(block, context);
            replacement.Update(context, block, block.Key, ref segment);
            _views[i] = replacement;
            listChanged = true;
        }
        return listChanged;
    }

    private void UpdateTail(RenderContext context, bool invalidateExisting)
    {
        var tail = context.Streaming is null || _views.Count == 0 ? null : _views[^1].LastSegment();
        if (ReferenceEquals(tail, _tail))
        {
            if (invalidateExisting) tail?.InvalidateVisual();
            return;
        }
        if (_tail is not null)
        {
            _tail.IsDocumentTail = false;
            _tail.InvalidateVisual();
        }
        _tail = tail;
        if (_tail is not null)
        {
            _tail.IsDocumentTail = true;
            _tail.InvalidateVisual();
        }
    }

    public void Clear()
    {
        var hadViews = _views.Count > 0;
        _views.Clear();
        Applied = null;
        _tail = null;
        if (hadViews) _structureChanged();
    }
}
