using Avalonia;
using Avalonia.Controls;
using Avalonia.Controls.Primitives;
using Avalonia.Controls.Primitives.PopupPositioning;
using Avalonia.Input;
using Avalonia.Threading;
using CodeWF.Avalonia.Markdown.Core.Blocks;
using CodeWF.Avalonia.Markdown.Editor.Controls.Wysiwyg;

namespace CodeWF.Avalonia.Markdown.Editor.Controls;

/// <summary>
/// slash 菜单状态机（参照 TKCode.Arc RichTextEditor 的 slash 交互）：输入 "/"（行首或
/// 空白后）弹出锚定光标的块类型菜单；"/" 与后续输入照常进文本框作为过滤串（不拦截
/// 输入，IME 安全）；Enter/Tab 确认（删除 "/过滤" 后应用动作或插模板）、Esc 关闭、
/// 上下循环导航、光标移到 "/" 之前或出现空白/换行自动关闭。
/// </summary>
public partial class MarkdownLiveEditorView
{
    private MarkdownSlashMenuViewModel? _slash;
    private MarkdownBlockView? _slashBlock;
    private TextBox? _slashBox;
    private int _slashIndex;
    private Popup? _slashPopup;
    private MarkdownSlashMenu? _slashMenu;

    private void TryOpenSlashMenu(MarkdownBlockView view, TextBox box)
    {
        var caret = Math.Min(box.SelectionStart, box.SelectionEnd);
        var text = box.Text ?? string.Empty;
        if (caret > 0 && !char.IsWhiteSpace(text[caret - 1]))
        {
            return;
        }

        OpenSlashMenu(view, box, caret);
    }

    private void OpenSlashMenu(MarkdownBlockView view, TextBox box, int caret)
    {
        CloseSlashMenu();
        _slash = new MarkdownSlashMenuViewModel(MarkdownSlashMenuViewModel.CreateDefaultItems());
        _slashBlock = view;
        _slashBox = box;
        _slashIndex = caret;
        box.TextChanged += OnSlashTextChanged;

        // 锚定光标：块内 caret 像素界 → 换算到视图坐标（选区工具条同款定位）。
        var anchor = view.GetTextBounds(caret) is { } bounds
                     && view.TranslatePoint(bounds.TopLeft, this) is { } origin
            ? new Rect(origin, bounds.Size)
            : new Rect(0, 0, 1, 1);
        _slashMenu = new MarkdownSlashMenu();
        _slashMenu.Bind(_slash);
        _slashPopup = new Popup
        {
            PlacementTarget = this,
            Placement = PlacementMode.Bottom,
            PlacementRect = anchor.Inflate(new Thickness(0, 6)),
            IsLightDismissEnabled = true,
            OverlayDismissEventPassThrough = true,
            OverlayInputPassThroughElement = this,
            ShouldUseOverlayLayer = true,
            Child = _slashMenu,
        };
        _slashPopup.Closed += (_, _) => CloseSlashMenu();
        LogicalChildren.Add(_slashPopup);
        try
        {
            _slashPopup.IsOpen = true;
        }
        catch (InvalidOperationException ex)
        {
            CodeWF.Toolkit.Logging.Logger.Warn($"[MarkdownLiveEditorView.SlashMenu] {ex}", ex);
            // headless 测试平台无 Popup 实现也不建 overlay：弹层不可见但状态机照常
            // （菜单已开、过滤/确认/关闭全可测）；生产平台不受影响。
        }
    }

    private void OnSlashTextChanged(object? sender, EventArgs e)
    {
        if (_slash is null || _slashBox is null)
        {
            return;
        }

        var text = _slashBox.Text ?? string.Empty;
        var caret = _slashBox.CaretIndex;
        if (_slashIndex >= text.Length
            || text[_slashIndex] != '/'
            || caret <= _slashIndex
            || text.AsSpan(_slashIndex, caret - _slashIndex).IndexOfAny([' ', '\t', '\n', '\r']) >= 0)
        {
            CloseSlashMenu();
            return;
        }

        _slash.ApplyFilter(text[(_slashIndex + 1)..caret]);
        _slashMenu?.Refresh(_slash);
    }

    /// <summary>确认：删 "/过滤" 区间 → 关菜单 → 块转换类走 ApplyAction、模板类插文本。
    /// 编辑与撤销均走既有链路（box 手术 + CurrentText 回写 + RaiseChanged）。</summary>
    private void ConfirmSlashMenu()
    {
        if (_slash is null || _slashBox is null || _slashBlock is null)
        {
            CloseSlashMenu();
            return;
        }

        var item = _slash.Confirm();
        var view = _slashBlock;
        var box = _slashBox;
        var text = box.Text ?? string.Empty;
        var caret = Math.Max(box.CaretIndex, _slashIndex);
        CloseSlashMenu();
        if (item is null || caret > text.Length || text[_slashIndex] != '/')
        {
            return;
        }

        box.Text = text.Remove(_slashIndex, caret - _slashIndex);
        box.CaretIndex = box.SelectionStart = box.SelectionEnd = _slashIndex;
        var model = _models.ElementAtOrDefault(_activeIndex);
        if (model is not null)
        {
            if (model.Kind == MarkdownBlockKind.Raw) model.Raw = box.Text; else model.Text = box.Text;
        }

        RaiseChanged();
        if (item.Action is { } action)
        {
            ApplyAction(action);
        }
        else if (item.InsertTemplate is { } template)
        {
            InsertText(template);
        }
    }

    private void CloseSlashMenu()
    {
        if (_slashBox is not null)
        {
            _slashBox.TextChanged -= OnSlashTextChanged;
        }

        if (_slashPopup is { IsOpen: true })
        {
            _slashPopup.IsOpen = false;
        }

        _slashPopup = null;
        _slashMenu = null;
        _slash = null;
        _slashBlock = null;
        _slashBox = null;
        _slashIndex = 0;
    }
}
