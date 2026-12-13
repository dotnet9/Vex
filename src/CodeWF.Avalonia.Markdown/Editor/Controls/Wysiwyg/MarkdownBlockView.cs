using Avalonia;
using CodeWF.Avalonia.Markdown.Core.Blocks;
using global::Avalonia.Controls;
using global::Avalonia.Input;
using global::Avalonia.Input.Platform;
using global::Avalonia.Interactivity;
using global::Avalonia.Layout;
using global::Avalonia.Media;
using global::Avalonia.VisualTree;
using CodeWF.Avalonia.Markdown.Controls;
using CodeWF.Toolkit.Lang;
using global::Avalonia.Threading;
using global::Avalonia.Controls.Templates;
using global::Avalonia.Controls.Presenters;
using global::Avalonia.Data;
using CodeWF.Avalonia.Markdown.Mermaid;

namespace CodeWF.Avalonia.Markdown.Editor.Controls.Wysiwyg;

/// <summary>在 TextBox 默认插入之前处理已提交文本，保留输入法预编辑流程。</summary>
internal class MarkdownInputTextBox : TextBox
{
    protected override Type StyleKeyOverride => typeof(TextBox);
    public Action<TextInputEventArgs>? BeforeTextInput { get; set; }
    protected override void OnTextInput(TextInputEventArgs e)
    {
        BeforeTextInput?.Invoke(e);
        if (!e.Handled) base.OnTextInput(e);
    }

    /// <summary>行内图片叠绘：presenter.Render 密封，挂到 TextBox 渲染层（其层级在 presenter 文字之下，
    /// 占位字符零宽且透明，视觉互不遮挡）。</summary>
    public override void Render(DrawingContext context)
    {
        base.Render(context);
        foreach (var presenter in this.GetVisualDescendants().OfType<MarkdownInlinePresenter>())
            presenter.DrawImageOverlays(context, this);
    }
}

/// <summary>
/// 一个块的就地编辑视图：默认渲染为富文本（只读显示，可选中），点入后使用原位
/// 富文本输入（<see cref="TextBox"/>）。纯文本块与代码块编辑态常驻（失焦不翻态，
/// Esc 恢复进入前内容、Ctrl+Enter 显式提交）；其余块失焦提交回渲染。文本变化通过
/// <see cref="TextCommitted"/> 回抛给宿主视图。
/// </summary>
internal sealed class MarkdownBlockView : UserControl
{
    private readonly MarkdownRichTextView _richText = new();
    private MarkdownInputTextBox _editor;
    private readonly TextBox? _codeLanguage;
    private readonly Border _root;
    private readonly Grid _layer = new();
    private readonly Canvas _editingLayer = new() { IsVisible = false };
    private Control? _editingText;
    private bool _inlineEditing;
    private MarkdownViewer? _preview;
    private readonly bool _isCode;
    private readonly bool _isTableCell;
    private readonly MarkdownBlockViewOptions _options;
    private TopLevel? _diagramOwner;
    private bool IsDiagram => _isCode && string.Equals(Model.Language, "mermaid", StringComparison.OrdinalIgnoreCase);

    /// <summary>
    /// 块正文包含图片语法（不含表格单元格/代码）。渲染态（未首击）仍由 Viewer 出图；
    /// 进入单表面后由 InlinePresenter 内嵌绘制（阶段 3），不再走源码覆盖模式。
    /// </summary>
    private bool HasImageSyntax => !_isCode && !_isTableCell && Model.Kind != MarkdownBlockKind.Raw
        && ModelText.Contains("![", StringComparison.Ordinal);
    private bool IsSourceOverlay => IsDiagram;

    private double _runFontSize = 15;

    private bool _editing;
    private bool _syncingText;
    private Button? _grip;
    private IPointer? _selectionPointer;
    private int _pointerSelectionAnchor;
    private string _editOriginalText = string.Empty;
    private string _editOriginalLanguage = string.Empty;
    private int _stableSelectionStart;
    private int _stableSelectionEnd;

    public MarkdownBlockView(MarkdownBlockModel model, bool isCode, MarkdownBlockViewOptions options, bool isTableCell = false)
    {
        Model = model;
        _isCode = isCode;
        _isTableCell = isTableCell;
        _options = options;
        _editor = IsSourceOverlay ? new MermaidSourceInput() : new MarkdownInputTextBox();
        ApplyHeadingAlignment();

        if (isCode && !IsDiagram)
        {
            // 语言选择占用代码块原有的下方留白，出现光标时不推动正文。
            _layer.RowDefinitions = new RowDefinitions("Auto,20");
            Grid.SetRowSpan(_editingLayer, 2);
            // 语言框默认只读（Typora 式：右下角仅显示语言名，点击才进入编辑）——
            // 只读态 TextInput 直接被 TextBox 忽略，键入字符永不污染语言框。
            _codeLanguage = new TextBox
            {
                Classes = { "MdCodeLanguageInput" }, Width = 180, Height = 24, MinHeight = 0,
                Padding = new Thickness(8, 2), FontSize = 12, TextAlignment = TextAlignment.Center, PlaceholderText = "text",
                Background = options.CodeBackgroundBrush, Foreground = options.TextBrush,
                BorderBrush = options.SeparatorBrush, BorderThickness = new Thickness(1),
                CornerRadius = new CornerRadius(3), IsReadOnly = true, Cursor = new Cursor(StandardCursorType.Hand)
            };
            _codeLanguage.PointerPressed += (_, e) =>
            {
                if (!_editing) return;
                _codeLanguage.IsReadOnly = false;
                _codeLanguage.Focus();
                e.Handled = true;
            };
            _codeLanguage.LostFocus += (_, _) =>
            {
                _codeLanguage.IsReadOnly = true;
                CommitIfFocusLeft();
            };
            _codeLanguage.TextChanged += (_, _) =>
            {
                if (!_editing || _syncingText) return;
                var language = (_codeLanguage.Text ?? string.Empty).Trim().Replace("`", string.Empty);
                if (Model.Language == language) return;
                Model.Language = language; UpdateRichText(); TextCommitted?.Invoke(this, ModelText, null);
            };
            _codeLanguage.KeyDown += (_, e) =>
            {
                if (e.Key == Key.Enter) { _editor.Focus(); _codeLanguage.IsReadOnly = true; e.Handled = true; }
                else if (e.Key == Key.Escape) { CancelEdit(); e.Handled = true; }
            };
            _editingLayer.Children.Add(_codeLanguage);
        }

        ConfigureSourceInput();

        _editingLayer.Children.Add(_editor);
        _layer.Children.Add(_richText); _layer.Children.Add(_editingLayer);
        // 拖拽把手（Notion 式 ⠿）：悬停显示于块右上角；按下交给宿主做块重排序。
        _grip = new Button
        {
            Classes = { "md-block-grip" },
            Content = new TextBlock { Text = "⠿", FontSize = 11, FontWeight = FontWeight.Bold },
            Focusable = false,
            Width = 18, Height = 18, MinWidth = 0, MinHeight = 0,
            Padding = new Thickness(0),
            HorizontalAlignment = HorizontalAlignment.Right,
            VerticalAlignment = VerticalAlignment.Top,
            Margin = new Thickness(0, 2, 2, 0),
            IsVisible = false,
            Cursor = new Cursor(StandardCursorType.SizeAll),
        };
        // 提示走库内本地化（EditorReorderGripToolTip 四语齐全）：提交信息宣称接线了，
        // 实际 Language.cs 字段缺失、此处硬编码中文——再生成与消费两侧断链，成文时补上。
        ToolTip.SetTip(_grip, MarkdownLocalization.GetResource(MarkdownL.EditorReorderGripToolTip));
        // 按下交给宿主做块重排序。必须 handledEventsToo:true：ButtonBase 的类处理器
        // 会把 PointerPressed 标成 Handled，默认订阅永远轮不到——块拖拽自出生起
        // 按下即被吞（录制素材时经装饰层无指示线实锤），与 SetDisplay 的孤儿化同批修复。
        // Handled 已真不早退：那枚 Handled 正是基类类处理器设置的，穿透它才是本意。
        _grip.AddHandler(Button.PointerPressedEvent, (_, args) =>
        {
            if (args.GetCurrentPoint(_grip).Properties.IsLeftButtonPressed && !_editing)
            {
                ReorderDragStarted?.Invoke(this, args);
                args.Handled = true;
            }
        }, RoutingStrategies.Bubble, handledEventsToo: true);
        _layer.Children.Add(_grip);
        PropertyChanged += (_, args) =>
        {
            if (args.Property.Name == nameof(IsPointerOver)) UpdateGripVisibility();
        };
        _root = new Border { Child = _layer };
        Content = _root;

        // 先接管渲染块的点击，避免 SelectableTextBlock 在冒泡前后抢回焦点，
        // 导致刚打开的编辑框立即触发 LostFocus 并消失。
        AddHandler(PointerPressedEvent, OnPointerPressed, RoutingStrategies.Tunnel);
        AddHandler(PointerMovedEvent, OnPointerMoved, RoutingStrategies.Tunnel);
        AddHandler(PointerReleasedEvent, OnPointerReleased, RoutingStrategies.Tunnel);
        PointerCaptureLost += (_, _) => _selectionPointer = null;
        UpdateRichText();
        LayoutUpdated += (_, _) =>
        {
            if (_inlineEditing) PositionInlineEditor();
            // 编辑中始终喂行内图片宿主：图片语法被删掉时要走撤下分支（只守 HasImageSyntax
            // 会让守卫短路，悬空 Image 永不回收）。
            if (_editing && _inlineEditing) UpdateInlineImageHost();
        };
        DetachedFromVisualTree += (_, _) => StopWatchingDiagramPointer();
    }

    /// <summary>
    /// 标题对齐随排版主题（ArticleHeadingStyle.Alignment）：SoftSage 等主题标题居中、其余居左。
    /// 阅读视图由 HeadingRenderer 绑定同名资源；这里把对齐应用到编辑框——常驻编辑态
    /// （纯文本块+代码块）的标题在打字时就保持主题对齐，不等到预览才居中。
    /// </summary>
    private void ApplyHeadingAlignment()
    {
        if (Model.Kind != MarkdownBlockKind.Heading || Model.HeadingLevel is < 1 or > 6) return;
        if (CodeWF.Avalonia.Markdown.Themes.ArticleTypographyResolver.Find(_options.TypographyTheme)
            is not { } article || Model.HeadingLevel > article.Headings.Length) return;
        if (Enum.TryParse<TextAlignment>(article.Headings[Model.HeadingLevel - 1].Alignment, out var alignment))
        {
            _editor.TextAlignment = alignment;
            _richText.TextAlignment = alignment;
        }
    }

    private void ConfigureSourceInput()
    {
        _editor.AcceptsReturn = true;
        _editor.ClearSelectionOnLostFocus = false;
        _editor.TextWrapping = TextWrapping.Wrap;
        _editor.FontFamily = _isCode || IsSourceOverlay ? _options.CodeFontFamily : _options.ContentFontFamily;
        if (_isCode) _editor.TextWrapping = _options.CodeWrap ? TextWrapping.Wrap : TextWrapping.NoWrap;
        _editor.FontSize = _runFontSize;
        _editor.Foreground = _options.TextBrush;
        _editor.CaretBrush = _options.AccentBrush;
        _editor.HorizontalAlignment = HorizontalAlignment.Stretch;
        _editor.Text = ModelText;
        if (IsSourceOverlay)
        {
            _layer.RowDefinitions = new RowDefinitions("Auto,Auto");
            _editor.Margin = new Thickness(0, 0, 0, 10);
            _editor.Background = _options.CodeBackgroundBrush;
            _editor.BorderBrush = _options.SeparatorBrush;
            if (!IsDiagram)
            {
                // 图片源通常一行写完，不留图表源码卡的最小高度，编辑时更贴近 Typora 的紧凑源码框。
                _editor.MinHeight = 0;
            }
        }
        else
        {
            _editor.Padding = new Thickness(0);
            _editor.BorderThickness = new Thickness(0);
            _editor.Background = Brushes.Transparent;
            // 空文档/空段落：一行高度的空白块也要可点击可显光标（Typora 空文档行为）。
            // MinWidth 兜底：Canvas 内空文本期望宽为 0，无它则编辑框 0 宽不可见——
            // 真机实测内容照进（字数/模型更新）但光标与文字全部不可见。
            _editor.MinWidth = 160;
            _editor.MinHeight = _runFontSize * 1.6;
            // 空预览（Viewer 零段落）时 Grid 高度塌陷为 0：Canvas 不贡献量测尺寸，
            // 块没有可视存在。层高兜底一行，光标/编辑框有绘制空间。
            _layer.MinHeight = _editor.MinHeight;
            _editor.Template = new FuncControlTemplate<TextBox>((box, scope) =>
            {
                // 同引擎排版（2026-12-02 立项）：IncrementalTextPresenter 用渲染态段视图
                // 同款 IncrementalTextLayout 排版，断行/字距与渲染态逐像素一致
                // （两引擎度量差 ~5% 导致的点击变样式根治）。属性桥与官方 presenter 同面。
                var presenter = new IncrementalTextPresenter { Name = "PART_TextPresenter" };
                scope.Register("PART_TextPresenter", presenter);
                foreach (var (boxProperty, presenterProperty) in new (AvaloniaProperty, AvaloniaProperty)[]
                         {
                             (TextBox.TextProperty, IncrementalTextPresenter.TextProperty),
                             (TextBox.CaretIndexProperty, IncrementalTextPresenter.CaretIndexProperty),
                             (TextBox.SelectionStartProperty, IncrementalTextPresenter.SelectionStartProperty),
                             (TextBox.SelectionEndProperty, IncrementalTextPresenter.SelectionEndProperty),
                             (TextBox.FontFamilyProperty, global::Avalonia.Controls.Documents.TextElement.FontFamilyProperty),
                             (TextBox.FontSizeProperty, global::Avalonia.Controls.Documents.TextElement.FontSizeProperty),
                             (TextBox.FontWeightProperty, global::Avalonia.Controls.Documents.TextElement.FontWeightProperty),
                             (TextBox.FontStyleProperty, global::Avalonia.Controls.Documents.TextElement.FontStyleProperty),
                             (TextBox.ForegroundProperty, global::Avalonia.Controls.Documents.TextElement.ForegroundProperty),
                             (TextBox.CaretBrushProperty, IncrementalTextPresenter.CaretBrushProperty),
                             (TextBox.SelectionBrushProperty, IncrementalTextPresenter.SelectionBrushProperty),
                             (TextBox.TextWrappingProperty, IncrementalTextPresenter.TextWrappingProperty),
                             (TextBox.LineHeightProperty, IncrementalTextPresenter.LineHeightProperty),
                             (TextBox.LineHeightProperty, IncrementalTextPresenter.ParagraphLineHeightProperty),
                             (TextBox.TextAlignmentProperty, IncrementalTextPresenter.TextAlignmentProperty),
                         })
                {
                    presenter.Bind(presenterProperty, box.GetObservable(boxProperty));
                }
                // IME 组合串由官方 TextBoxTextInputMethodClient 直写 presenter 的 PreeditText
                // （SetCurrentValue on TextPresenter.PreeditTextProperty，继承属性对子类生效），
                // 无需模板桥。
                var scroll = new ScrollViewer { Name = "PART_ScrollViewer", Content = presenter,
                    HorizontalScrollBarVisibility = global::Avalonia.Controls.Primitives.ScrollBarVisibility.Disabled,
                    VerticalScrollBarVisibility = global::Avalonia.Controls.Primitives.ScrollBarVisibility.Disabled };
                scope.Register("PART_ScrollViewer", scroll); return scroll;
            });
        }
        _editor.TextChanged += (_, _) =>
        {
            if (!_editing || _syncingText) return;
            var text = _editor.Text ?? string.Empty;
            if (string.Equals(ModelText, text, StringComparison.Ordinal)) return;
            var previous = ModelText;
            ModelText = text;
            UpdateRichText();
            TextCommitted?.Invoke(this, ModelText, previous);
            _stableSelectionStart = _editor.SelectionStart;
            _stableSelectionEnd = _editor.SelectionEnd;
        };
        // Ctrl+Click 打开链接（Typora 交互，单击仍落光标）：命中 LinkUrl run 才拦截默认按下。
        _editor.AddHandler(PointerPressedEvent, OnEditorPointerPressed, RoutingStrategies.Tunnel);
        _editor.LostFocus += (_, _) => CommitIfFocusLeft();
        _editor.AddHandler(KeyDownEvent, OnEditorKeyDown, RoutingStrategies.Tunnel);
        _editor.PropertyChanged += (_, e) =>
        {
            if (_editing && e.Property.Name is "CaretIndex" or "SelectionStart" or "SelectionEnd")
            {
                if (!_syncingText && string.Equals(_editor.Text, ModelText, StringComparison.Ordinal))
                {
                    _stableSelectionStart = _editor.SelectionStart;
                    _stableSelectionEnd = _editor.SelectionEnd;
                }
                EditorSelectionChanged?.Invoke();
            }
        };
    }

    private void EnsureSourceInput()
    {
        if (IsSourceOverlay == (_editor is MermaidSourceInput)) return;
        var wasEditing = _editing;
        var caret = _editor.CaretIndex;
        var originalText = _editOriginalText;
        var originalLanguage = _editOriginalLanguage;
        var textEntering = _editor.BeforeTextInput;
        _editing = false;
        UpdateGripVisibility();
        EndInlineEditor();
        _editingLayer.Children.Remove(_editor);
        _editor = IsSourceOverlay ? new MermaidSourceInput() : new MarkdownInputTextBox();
        ConfigureSourceInput();
        _editor.BeforeTextInput = textEntering;
        _editingLayer.Children.Add(_editor);
        _layer.RowDefinitions = new RowDefinitions(IsSourceOverlay ? "Auto,Auto" : "Auto,20");
        if (wasEditing)
        {
            BeginEdit(caret);
            _editOriginalText = originalText;
            _editOriginalLanguage = originalLanguage;
        }
    }

    /// <summary>块内容变化的回调（参数：视图、新文本、变更前文本——勾选/语言等路径前者不变、旧文本为 null 表示未知）。</summary>
    public Action<MarkdownBlockView, string, string?>? TextCommitted { get; set; }

    /// <summary>请求把焦点移到相邻块（参数为相对方向：-1 上一块，+1 下一块）。</summary>
    public Action<int>? NavigateRequested { get; set; }
    public Func<int, double?, bool>? BoundaryNavigateRequested { get; set; }
    public Func<int, bool>? MergeRequested { get; set; }
    public Action<int>? IndentRequested { get; set; }

    /// <summary>编辑开始（宿主借此记录活动块并防虚拟化回收）。</summary>
    public Action<MarkdownBlockView>? EditingStarted { get; set; }
    /// <summary>编辑框选区/光标变化（驱动选区统计与浮条）。</summary>
    public Action? EditorSelectionChanged { get; set; }
    /// <summary>文本输入前钩子（自动配对等预编辑处理）。</summary>
    internal Action<TextInputEventArgs>? TextEntering { get => _editor.BeforeTextInput; set => _editor.BeforeTextInput = value; }

    /// <summary>围栏补全判定（宿主强灌 ```/```lang 转代码块）：true=已转换并重建。</summary>
    public Func<MarkdownBlockView, bool>? FenceCompleted { get; set; }

    /// <summary>Ctrl+V 剪贴板钩子：返回 true 表示已处理（如图片落盘插入）；
    /// false 或异常时回落 TextBox 默认文本粘贴。</summary>
    public Func<Task<bool>>? PasteFromClipboard { get; set; }

    /// <summary>拖拽把手按下（宿主接管指针循环做块重排序）。</summary>
    public event EventHandler<PointerPressedEventArgs>? ReorderDragStarted;

    private async Task RunClipboardPasteAsync(Func<Task<bool>> handler)
    {
        try
        {
            if (await handler()) return;
        }
        catch (Exception ex)
        {
            CodeWF.Toolkit.Logging.Logger.Warn($"[MarkdownBlockView] {ex}", ex);
            // 钩子异常回落默认粘贴。
        }
        if (_editing)
        {
            if (_isTableCell) await PasteTableCellTextAsync();
            else _editor.Paste();
        }
    }

    private async Task PasteTableCellTextAsync()
    {
        var clipboard = TopLevel.GetTopLevel(_editor)?.Clipboard;
        if (clipboard is null) return;
        var text = await clipboard.TryGetTextAsync();
        if (!string.IsNullOrEmpty(text)) InsertText(MarkdownTableCellText.Normalize(text));
    }

    /// <summary>回车拆块请求（参数为光标偏移）。</summary>
    public Action<MarkdownBlockView, int>? SplitRequested { get; set; }

    public MarkdownBlockModel Model { get; }

    private bool _renderQuoteAsParagraph;
    internal bool RenderQuoteAsParagraph
    {
        get => _renderQuoteAsParagraph;
        set { _renderQuoteAsParagraph = value; UpdateRichText(); }
    }

    /// <summary>正文字号；标题与代码块按类型设置。</summary>
    public double RunFontSize
    {
        get => _runFontSize;
        set
        {
            _runFontSize = value;
            _editor.FontSize = value;
            UpdateRichText();
        }
    }

    internal double RunLineHeight
    {
        get => _richText.LineHeight;
        set { _richText.LineHeight = value; _editor.LineHeight = value; }
    }

    /// <summary>外部修改模型后刷新显示并通知宿主（勾选等路径旧文本未知：旧文本参数为 null）。</summary>
    public void NotifyModelChanged()
    {
        RefreshFromModel();
        TextCommitted?.Invoke(this, Model.Text, null);
    }

    public bool IsEditing => _editing;

    public void InsertText(string text)
    {
        if (!_editing) BeginEditAtEnd();
        var start = Math.Min(_editor.SelectionStart, _editor.SelectionEnd);
        var length = Math.Abs(_editor.SelectionEnd - _editor.SelectionStart);
        _editor.Text = CurrentText.Remove(start, length).Insert(start, text);
        _editor.CaretIndex = start + text.Length;
    }

    /// <summary>正在编辑时的底层文本框（用于格式化动作），否则为 null。</summary>
    internal TextBox? ActiveEditor => _editing ? _editor : null;
    internal TextBox EditingInput => _editor;
    internal (int Start, int End) SelectionBeforeTextChange => (_stableSelectionStart, _stableSelectionEnd);

    /// <summary>当前编辑文本（非编辑态返回模型文本）。</summary>
    internal string CurrentText => _editing ? _editor.Text ?? string.Empty : ModelText;

    private string ModelText
    {
        get => Model.Kind == MarkdownBlockKind.Raw ? Model.Raw : Model.Text;
        set { if (Model.Kind == MarkdownBlockKind.Raw) Model.Raw = value; else Model.Text = value; }
    }

    /// <summary>进入编辑态并把光标放到行尾（等价于点入该块）。</summary>
    public void BeginEditAtEnd() => BeginEdit(ModelText.Length);

    /// <summary>进入编辑态，并把光标放到指定偏移。</summary>
    public void BeginEdit(int caretIndex)
    {
        if (_editing)
        {
            _editor.CaretIndex = Math.Clamp(caretIndex, 0, _editor.Text?.Length ?? 0);
            _stableSelectionStart = _stableSelectionEnd = _editor.CaretIndex;
            _editor.Focus();
            return;
        }

        _editOriginalText = ModelText;
        _editOriginalLanguage = Model.Language;
        _syncingText = true;
        _editor.Text = ModelText;
        if (_codeLanguage is not null) _codeLanguage.Text = Model.Language;
        _syncingText = false;
        _editing = true;
        UpdateRichText();
        UpdateGripVisibility();
        _inlineEditing = !IsSourceOverlay && (_isCode || Model.Kind != MarkdownBlockKind.Raw);
        if (IsSourceOverlay)
        {
            _editingLayer.Children.Remove(_editor);
            SetDisplay(_preview!);
            _diagramOwner = TopLevel.GetTopLevel(this);
            _diagramOwner?.AddHandler(PointerPressedEvent, OnDiagramOutsidePointer, RoutingStrategies.Tunnel, handledEventsToo: true);
        }
        else if (_inlineEditing)
        {
            _editingLayer.IsVisible = true;
            PositionInlineEditor();
        }
        else
        {
            _editingLayer.Children.Remove(_editor);
            _root.Child = _editor;
        }
        var focusGranted = _editor.Focus();
        CodeWF.Toolkit.Logging.Logger.Debug($"beginedit focus={focusGranted} immediate={_editor.IsFocused} " +
            $"editorAttached={_editor.IsAttachedToVisualTree()} visible={IsEffectivelyVisible} layerVisible={_editingLayer.IsVisible} inline={_inlineEditing}");
        _editor.CaretIndex = Math.Clamp(caretIndex, 0, _editor.Text?.Length ?? 0);
        _stableSelectionStart = _stableSelectionEnd = _editor.CaretIndex;
        EditingStarted?.Invoke(this);
        if (!_editor.IsFocused)
        {
            // 真机上 BeginEdit 可能发生在视图可见性传播完成之前（切布局/文档切换瞬间），
            // 同步 Focus 静默失败；推到布局稳定后重试一次（headless 时序不同，探针一直绿）。
            var retryCaret = Math.Clamp(caretIndex, 0, _editor.Text?.Length ?? 0);
            Dispatcher.UIThread.Post(() =>
            {
                if (_editing && !_editor.IsFocused && IsEffectivelyVisible)
                {
                    _editor.Focus();
                    _editor.CaretIndex = Math.Clamp(retryCaret, 0, _editor.Text?.Length ?? 0);
                    _editor.SelectionStart = _editor.SelectionEnd = _editor.CaretIndex;
                }
            }, DispatcherPriority.Background);
        }
    }

    /// <summary>回渲染（提交文本）。</summary>
    public void CommitAndRender()
    {
        if (!_editing)
        {
            return;
        }

        _editing = false;
        UpdateGripVisibility();
        EndInlineEditor();
        var text = _editor.Text ?? string.Empty;
        if (!string.Equals(text, ModelText, StringComparison.Ordinal))
        {
            var previous = ModelText;
            ModelText = text;
            TextCommitted?.Invoke(this, text, previous);
        }
        UpdateRichText();
    }

    /// <summary>纯文本块（非覆盖/代码/含图/含式）：编辑态常驻，失焦不翻回渲染态。
    /// 模型已逐键同步，失焦提交只剩「翻态」效果——那正是双态架构的脆弱源；渲染保真由
    /// InlinePresenter（源码+富文本样式+语法标记隐藏）承担，复杂块仍走失焦提交回渲染。</summary>
    public bool IsPureText =>
        !_isCode && !_isTableCell && !IsDiagram
        && Model.Kind is MarkdownBlockKind.Paragraph or MarkdownBlockKind.Heading
            or MarkdownBlockKind.ListItem or MarkdownBlockKind.Quote;

    /// <summary>
    /// 常驻编辑（P1 连续所见即所得，Typora 对齐）：纯文本块之外，代码块也失焦不翻态——
    /// 其编辑态视觉（透明前景输入层叠在语法高亮上）与提交后的预览完全同形，翻态只剩
    /// 状态机意义而无视觉差异；模型逐键同步无内容可丢。Mermaid 源码覆盖不常驻
    /// （编辑态多出源码卡，视觉必须翻回）。
    /// </summary>
    public bool IsPersistentEdit => IsPureText || (_isCode && !IsDiagram);

    private void CommitIfFocusLeft() => Dispatcher.UIThread.Post(() =>
    {
        if (IsPersistentEdit) return;
        if (!_editor.IsKeyboardFocusWithin && _codeLanguage?.IsKeyboardFocusWithin != true) CommitAndRender();
    }, DispatcherPriority.Input);

    private void OnDiagramOutsidePointer(object? sender, PointerPressedEventArgs args)
    {
        if (args.Source is Visual source && (source == this || source.GetVisualAncestors().Contains(this))) return;
        CommitAndRender();
    }

    private void StopWatchingDiagramPointer()
    {
        _diagramOwner?.RemoveHandler(PointerPressedEvent, OnDiagramOutsidePointer);
        _diagramOwner = null;
    }

    private void CancelEdit()
    {
        var previousText = ModelText;
        var previousLanguage = Model.Language;
        _syncingText = true;
        _editor.Text = _editOriginalText;
        if (_codeLanguage is not null) _codeLanguage.Text = _editOriginalLanguage;
        _syncingText = false;
        Model.Language = _editOriginalLanguage;
        ModelText = _editOriginalText;
        UpdateRichText();
        _editor.CaretIndex = Math.Clamp(_editor.CaretIndex, 0, _editor.Text?.Length ?? 0);
        _editor.SelectionStart = _editor.SelectionEnd = _editor.CaretIndex;
        _stableSelectionStart = _stableSelectionEnd = _editor.CaretIndex;
        if (!string.Equals(previousText, _editOriginalText, StringComparison.Ordinal)
            || !string.Equals(previousLanguage, _editOriginalLanguage, StringComparison.Ordinal))
        {
            TextCommitted?.Invoke(this, ModelText, previousText);
        }
    }

    /// <summary>外部替换内容（例如预览回写）时刷新显示。</summary>
    public void RefreshFromModel()
    {
        if (_editing)
        {
            return;
        }

        UpdateRichText();
    }

    /// <summary>
    /// 外部已直接改写模型文本（增量结构操作：拆块截头/合并续接），编辑态下强制同步
    /// 编辑器与覆盖定位——否则失焦提交会把编辑器里的旧全文写回截断后的模型造成内容回滚。
    /// 非编辑态等价 RefreshFromModel。
    /// </summary>
    public void SyncEditorFromModel(int caretIndex)
    {
        if (!_editing)
        {
            UpdateRichText();
            return;
        }

        _syncingText = true;
        _editor.Text = ModelText;
        if (_codeLanguage is not null) _codeLanguage.Text = Model.Language;
        _syncingText = false;
        UpdateRichText();
        if (_inlineEditing) PositionInlineEditor();
        _editor.CaretIndex = Math.Clamp(caretIndex, 0, _editor.Text?.Length ?? 0);
        _editor.SelectionStart = _editor.SelectionEnd = _editor.CaretIndex;
        _stableSelectionStart = _stableSelectionEnd = _editor.CaretIndex;
    }

    private void OnPointerPressed(object? sender, PointerPressedEventArgs e)
    {
        if (e.Source is Visual interactive && IsInteractiveChild(interactive)) return;
        if (e.Source is Visual languageSource && _codeLanguage is not null && (languageSource == _codeLanguage || languageSource.GetVisualAncestors().Contains(_codeLanguage))) return;
        if (_editing || !e.GetCurrentPoint(this).Properties.IsLeftButtonPressed)
        {
            return;
        }

        var offset = GetPointerTextOffset(e);
        BeginEdit(offset);
        _pointerSelectionAnchor = offset;
        _editor.SelectionStart = _editor.SelectionEnd = offset;
        // 初次按下发生在只读预览上，TextBox 没有收到按下事件，必须保留拖选起点。
        _selectionPointer = e.Pointer;
        e.Pointer.Capture(this);
        e.Handled = true;
    }

    internal static bool IsInteractiveChild(Visual source) => source.GetVisualAncestors().Prepend(source)
        .Any(element => element is global::Avalonia.Controls.Primitives.ScrollBar or Button);

    /// <summary>Ctrl+Click：光标命中 LinkUrl run 时经共享策略打开（仅 http/https/mailto），拦截默认落光标。</summary>
    private void OnEditorPointerPressed(object? sender, PointerPressedEventArgs e)
    {
        if (!IsPureText) return;
        var point = e.GetCurrentPoint(_editor);
        if (!point.Properties.IsLeftButtonPressed || (e.KeyModifiers & KeyModifiers.Control) == 0) return;
        var offset = GetPointerTextOffset(e);
        var url = MarkdownTextRunParser.Parse(ModelText)
            .Where(run => run.LinkUrl is not null
                && offset >= run.SourceStart && offset < run.SourceStart + run.Text.Length)
            .Select(run => run.LinkUrl)
            .FirstOrDefault();
        if (url is null) return;
        Shared.Rendering.MarkdownUrlPolicy.Open(url);
        e.Handled = true;
    }

    internal int GetPointerTextOffset(PointerEventArgs e) => GetPositionTextOffset(e.GetPosition(this));

    /// <summary>按块内坐标求源码偏移（拖放落点定位与指针事件共用同一命中口径）。</summary>
    internal int GetPositionTextOffset(Point position)
    {
        if (_editing && _editor.GetVisualDescendants().OfType<TextPresenter>().FirstOrDefault() is { } presenter)
        {
            var presenterPosition = this.TranslatePoint(position, presenter) ?? default;
            return Math.Clamp(presenter.TextLayout.HitTestPoint(presenterPosition).TextPosition, 0, ModelText.Length);
        }
        var offset = _preview is null
            ? MarkdownTextRunParser.GetSourceOffset(ModelText, _richText.GetTextOffset(position))
            : ModelText.Length;
        if (_preview is not null)
        {
            var text = _preview.GetVisualDescendants().OfType<SelectableTextBlock>()
                .FirstOrDefault(block => !_isCode || block.Classes.Contains("MdCodeBlockText"));
            if (text?.TextLayout is { } layout)
            {
                var textPosition = this.TranslatePoint(position, text) ?? default;
                var visible = layout.HitTestPoint(textPosition).TextPosition;
                offset = _isCode || Model.Kind == MarkdownBlockKind.Raw ? visible
                    : MarkdownTextRunParser.GetSourceOffset(ModelText, visible);
            }
            else
            {
                // 自绘段控件路径：段视图自己做 TextLayout 级命中（跨块拖选的末端块此前
                // 落到 ModelText.Length 兜底，拖选末端恒吸到段尾）。
                var segment = _preview.GetVisualDescendants()
                    .OfType<global::CodeWF.Avalonia.Markdown.Rendering.MarkdownTextSegmentView>()
                    .FirstOrDefault(block => !_isCode || block.Classes.Contains("MdCodeBlockText"));
                if (segment is CodeWF.Avalonia.Markdown.Shared.Rendering.IMarkdownTextSelectionVisual visual
                    && this.TranslatePoint(position, segment) is { } local)
                {
                    var visible = visual.HitTestOffset(local);
                    offset = _isCode || Model.Kind == MarkdownBlockKind.Raw ? visible
                        : MarkdownTextRunParser.GetSourceOffset(ModelText, visible);
                }
            }
        }
        return Math.Clamp(offset, 0, ModelText.Length);
    }

    internal void SetTextSelection(int start, int end)
    {
        start = Math.Clamp(start, 0, ModelText.Length); end = Math.Clamp(end, 0, ModelText.Length);
        if (_editing)
        {
            _editor.CaretIndex = end; _editor.SelectionStart = start; _editor.SelectionEnd = end;
            return;
        }
        if (_preview is null) return;
        var text = _preview.GetVisualDescendants().OfType<SelectableTextBlock>()
            .FirstOrDefault(block => !_isCode || block.Classes.Contains("MdCodeBlockText"));
        if (text is null)
        {
            // 自绘段控件路径（普通段落/列表项的多数）：跨块选择的中间块此前拿不到选区
            // 视觉——文档级选区范围正确但视觉缺整段，表现为拖选"跳段"（2026-12-02 真机）。
            // 源码偏移经 GetTextOffset 换算成段内可见偏移后交给 IMarkdownTextSelectionVisual。
            var segment = _preview.GetVisualDescendants()
                .OfType<global::CodeWF.Avalonia.Markdown.Rendering.MarkdownTextSegmentView>()
                .FirstOrDefault(block => !_isCode || block.Classes.Contains("MdCodeBlockText"));
            if (segment is null) return;
            if (start == 0 && end == 0)
            {
                ((CodeWF.Avalonia.Markdown.Shared.Rendering.IMarkdownTextSelectionVisual)segment).ClearSelection();
                return;
            }

            var visibleStart = _isCode || Model.Kind == MarkdownBlockKind.Raw ? start : MarkdownTextRunParser.GetTextOffset(ModelText, start);
            var visibleEnd = _isCode || Model.Kind == MarkdownBlockKind.Raw ? end : MarkdownTextRunParser.GetTextOffset(ModelText, end);
            ((CodeWF.Avalonia.Markdown.Shared.Rendering.IMarkdownTextSelectionVisual)segment).ApplySelection(visibleStart, visibleEnd);
            return;
        }
        text.SelectionStart = _isCode || Model.Kind == MarkdownBlockKind.Raw ? start : MarkdownTextRunParser.GetTextOffset(ModelText, start);
        text.SelectionEnd = _isCode || Model.Kind == MarkdownBlockKind.Raw ? end : MarkdownTextRunParser.GetTextOffset(ModelText, end);
    }

    internal Rect? GetTextBounds(int offset)
    {
        Visual? text;
        global::Avalonia.Media.TextFormatting.TextLayout? layout;
        int textLength;
        int visibleOffset;
        if (_editing)
        {
            if (_editor.GetVisualDescendants().OfType<TextPresenter>().FirstOrDefault() is not { } presenter) return null;
            text = presenter;
            layout = presenter.TextLayout;
            textLength = _editor.Text?.Length ?? 0;
            visibleOffset = offset;
        }
        else
        {
            var previewText = _preview?.GetVisualDescendants().OfType<SelectableTextBlock>()
                .FirstOrDefault(block => !_isCode || block.Classes.Contains("MdCodeBlockText"));
            if (previewText is not null)
            {
                text = previewText;
                layout = previewText.TextLayout;
                textLength = previewText.Text?.Length ?? 0;
                visibleOffset = _isCode || Model.Kind == MarkdownBlockKind.Raw
                    ? offset
                    : MarkdownTextRunParser.GetTextOffset(ModelText, offset);
            }
            else if (_preview?.GetVisualDescendants()
                .OfType<global::CodeWF.Avalonia.Markdown.Rendering.MarkdownTextSegmentView>()
                .FirstOrDefault(candidate => !_isCode || candidate.Classes.Contains("MdCodeBlockText")) is { } segment
                && segment.GetTextBounds(_isCode || Model.Kind == MarkdownBlockKind.Raw
                    ? offset : MarkdownTextRunParser.GetTextOffset(ModelText, offset)) is { } segmentBounds)
            {
                var segmentOrigin = segment.TranslatePoint(segmentBounds.TopLeft, this);
                return segmentOrigin is { } point ? new Rect(point, segmentBounds.Size) : null;
            }
            else return null;
        }

        var position = layout.HitTestTextPosition(Math.Clamp(visibleOffset, 0, textLength));
        return text.TranslatePoint(position.TopLeft, this) is { } origin ? new Rect(origin, position.Size) : null;
    }

    private void OnPointerMoved(object? sender, PointerEventArgs e)
    {
        if (_selectionPointer != e.Pointer || !e.GetCurrentPoint(this).Properties.IsLeftButtonPressed) return;
        var offset = GetPointerTextOffset(e);
        _editor.CaretIndex = offset;
        _editor.SelectionStart = _pointerSelectionAnchor;
        _editor.SelectionEnd = offset;
        e.Handled = true;
    }

    private void OnPointerReleased(object? sender, PointerReleasedEventArgs e)
    {
        if (_selectionPointer != e.Pointer) return;
        _selectionPointer = null;
        e.Pointer.Capture(null);
        e.Handled = true;
    }

    private void OnEditorKeyDown(object? sender, KeyEventArgs e)
    {
        // Ctrl+V：剪贴板含图片（文件复制/截图）时由宿主落盘并插入 Markdown 链接；
        // 处理失败或未命中图片回落默认文本粘贴。
        if (e.Key == Key.V && e.KeyModifiers == KeyModifiers.Control && PasteFromClipboard is { } paste)
        {
            e.Handled = true;
            _ = RunClipboardPasteAsync(paste);
            return;
        }
        // 中文输入法激活时，回车/退格等按键以 Key.ImeProcessed 形态到达（真机实测），
        // 所有 case Key.Enter 全部不匹配——回车/边界导航/合并静默失效。用 PhysicalKey 归一化。
        var key = e.Key == Key.ImeProcessed
            ? e.PhysicalKey switch
            {
                PhysicalKey.Enter => Key.Enter,
                PhysicalKey.Backspace => Key.Back,
                PhysicalKey.Delete => Key.Delete,
                PhysicalKey.Escape => Key.Escape,
                PhysicalKey.Tab => Key.Tab,
                PhysicalKey.ArrowLeft => Key.Left,
                PhysicalKey.ArrowRight => Key.Right,
                PhysicalKey.ArrowUp => Key.Up,
                PhysicalKey.ArrowDown => Key.Down,
                _ => e.Key
            }
            : e.Key;
        CodeWF.Toolkit.Logging.Logger.Debug("block keydown " + e.Key + " -> " + key);
        if (e.KeyModifiers == KeyModifiers.None && _editor.SelectionStart == _editor.SelectionEnd)
        {
            var caret = _editor.CaretIndex;
            var length = CurrentText.Length;
            var direction = key is Key.Left or Key.Up or Key.Back ? -1 : 1;
            if (key is Key.Left or Key.Right && (direction < 0 ? caret == 0 : caret == length)
                && BoundaryNavigateRequested?.Invoke(direction, null) == true) { e.Handled = true; return; }
            if (key is Key.Up or Key.Down && _editor.GetVisualDescendants().OfType<TextPresenter>().FirstOrDefault() is { } presenter)
            {
                var rect = presenter.TextLayout.HitTestTextPosition(caret);
                if ((direction < 0 ? rect.Top < rect.Height : rect.Bottom >= presenter.TextLayout.Height - .5)
                    && BoundaryNavigateRequested?.Invoke(direction, rect.X) == true) { e.Handled = true; return; }
            }
            if (key is Key.Back or Key.Delete && (direction < 0 ? caret == 0 : caret == length)
                && MergeRequested?.Invoke(direction) == true) { e.Handled = true; return; }
        }
        switch (key)
        {
            case Key.Escape:
                CancelEdit();
                e.Handled = true;
                break;

            case Key.Enter when e.KeyModifiers == KeyModifiers.Control:
                CommitAndRender(); e.Handled = true; break;

            case Key.Enter when !_isCode && !HasImageSyntax && Model.Kind != MarkdownBlockKind.Raw && e.KeyModifiers == KeyModifiers.None:
                // Typora 语义：回车=在光标处拆出新段落（焦点进新块），空段落可连续存在
                // （末尾连敲即持续加空行）。有选区时先删选区再拆。
                e.Handled = true;
                // 围栏补全优先：整行恰为 ``` / ```lang 时转代码块源码编辑（Typora 行为）。
                if (FenceCompleted?.Invoke(this) == true) return;
                var enterText = _editor.Text ?? string.Empty;
                var enterStart = Math.Clamp(Math.Min(_editor.SelectionStart, _editor.SelectionEnd), 0, enterText.Length);
                var enterEnd = Math.Clamp(Math.Max(_editor.SelectionStart, _editor.SelectionEnd), enterStart, enterText.Length);
                if (enterEnd > enterStart)
                {
                    _editor.Text = enterText.Remove(enterStart, enterEnd - enterStart);
                    _editor.CaretIndex = enterStart;
                }
                CommitAndRender();
                SplitRequested?.Invoke(this, _editor.CaretIndex);
                break;

            case Key.Enter when HasImageSyntax && e.KeyModifiers == KeyModifiers.None:
                // 图片源码一行为主：回车即提交，不走段内换行/拆块。
                CommitAndRender(); e.Handled = true; break;

            case Key.Enter when e.KeyModifiers == KeyModifiers.Shift:
                var start = Math.Min(_editor.SelectionStart, _editor.SelectionEnd);
                var length = Math.Abs(_editor.SelectionEnd - _editor.SelectionStart);
                var insertion = _isTableCell ? "<br>" : _isCode ? "\n" : "  \n";
                _editor.Text = CurrentText.Remove(start, length).Insert(start, insertion);
                _editor.CaretIndex = start + insertion.Length;
                e.Handled = true;
                break;

            case Key.Tab:
                e.Handled = true;
                // 列表项：Tab/Shift+Tab 缩进/降级（muya 键盘矩阵）；代码块：插入/退一格
                //（选中多行整段缩进）；其余块保持提交+移焦点。
                if (Model.Kind == MarkdownBlockKind.ListItem)
                {
                    IndentRequested?.Invoke(e.KeyModifiers.HasFlag(KeyModifiers.Shift) ? -1 : 1);
                    break;
                }
                if (_isCode)
                {
                    var unit = "    ";
                    var codeStart = Math.Min(_editor.SelectionStart, _editor.SelectionEnd);
                    var codeEnd = Math.Max(_editor.SelectionStart, _editor.SelectionEnd);
                    var codeText = _editor.Text ?? string.Empty;
                    if (e.KeyModifiers.HasFlag(KeyModifiers.Shift))
                    {
                        // 退格：行首四空格（选中多行则逐行）删除一层。
                        var lineBegin = codeText.LastIndexOf('\n', Math.Max(0, codeStart - 1)) + 1;
                        var blockStart = codeText.IndexOf('\n', codeEnd) is { } stop && stop >= 0 ? stop : codeText.Length;
                        var segment = codeText[lineBegin..blockStart];
                        var replaced = segment.Replace("\n    ", "\n");
                        replaced = replaced.Length >= 4 && replaced.StartsWith("    ")
                            ? replaced[4..]
                            : replaced.TrimStart(' ').Length < segment.TrimStart(' ').Length ? replaced.TrimStart(' ') : replaced;
                        if (replaced == segment) break;
                        _editor.Text = codeText[..lineBegin] + replaced + codeText[blockStart..];
                        _editor.CaretIndex = codeStart;
                        _editor.SelectionStart = _editor.SelectionEnd = codeStart;
                        break;
                    }
                    var selection = codeEnd - codeStart;
                    if (selection == 0)
                    {
                        _editor.Text = codeText[..codeStart] + unit + codeText[codeStart..];
                        _editor.CaretIndex = codeStart + unit.Length;
                        _editor.SelectionStart = _editor.SelectionEnd = _editor.CaretIndex;
                        break;
                    }
                    // 选中区每行行首插一层缩进（含选中首行）；选区平移覆盖整段缩进文本。
                    var selBegin = codeText.LastIndexOf('\n', Math.Max(0, codeStart - 1)) + 1;
                    var indented = codeText[selBegin..codeEnd].Replace("\n", "\n" + unit);
                    _editor.Text = codeText[..selBegin] + unit + indented + codeText[codeEnd..];
                    var addedUnits = 1 + (indented.Length - (codeEnd - selBegin)) / unit.Length;
                    _editor.CaretIndex = codeStart + unit.Length;
                    _editor.SelectionStart = codeStart + unit.Length;
                    _editor.SelectionEnd = codeEnd + addedUnits * unit.Length;
                    break;
                }
                CommitAndRender();
                NavigateRequested?.Invoke(e.KeyModifiers.HasFlag(KeyModifiers.Shift) ? -1 : 1);
                break;
        }
    }

    private void UpdateGripVisibility()
    {
        if (_grip is null) return;
        _grip.IsVisible = !_editing && IsPointerOver && !IsDiagram;
    }

    private void UpdateRichText()
    {
        if (_isCode) EnsureSourceInput();
        if (_editing && !_inlineEditing && !IsSourceOverlay) return;
        if (IsDiagram)
        {
            _editor.Foreground = _options.TextBrush;
            _editor.Background = _options.CodeBackgroundBrush;
            _editor.BorderBrush = _options.SeparatorBrush;
        }
        var useViewer = !_isTableCell || ModelText.Contains("![", StringComparison.Ordinal) || ModelText.Contains('$');
        if (useViewer)
        {
            // 纯文本 inline 编辑中冻结预览：编辑框已覆盖显示，逐键击重解析预览
            // （如输入 ">" 会被写成 ">\n" 立即渲染成空引用框）既闪假象又拖慢输入；
            // 预览只服务失焦后的整块渲染。代码块前景透明透出高亮，必须继续刷新。
            if (_editing && _inlineEditing && !_isCode) return;
            var preview = _preview ??= CreatePreview();
            preview.Classes.Set("MdLiveListContent", Model.Kind == MarkdownBlockKind.ListItem);
            preview.Classes.Set("MdBeforeHeading", Classes.Contains("MdBeforeHeading"));

            preview.SyntaxOptions = _options.SyntaxOptions;
            preview.ImageBasePath = _options.ImageBasePath;
            preview.TypographyTheme = _options.TypographyTheme;
            preview.TypographySize = _options.TypographySize;
            preview.ContentFontFamily = _options.ContentFontFamily;
            preview.ParagraphFontSize = _isTableCell ? _runFontSize : _options.FontSize;
            preview.CodeBlockFontSize = _options.CodeFontSize;
            preview.CodeBlockWrap = _options.CodeWrap;
            preview.Markdown = Model.Kind == MarkdownBlockKind.ListItem || RenderQuoteAsParagraph
                ? Model.Text : MarkdownBlockParser.WriteCanonical([Model]);
            SetDisplay(preview);
            return;
        }

        _richText.BindPalette(_options);
        _richText.FontWeight = Model.HeadingLevel > 0 ? FontWeight.Bold : FontWeight.Normal;
        _richText.RunFontSize = _runFontSize;
        _richText.SetRuns(_isCode
            ? MarkdownTextRunParser.Plain(Model.Text, code: true)
            : MarkdownTextRunParser.Parse(Model.Text, _options.SyntaxOptions));
        SetDisplay(_richText);
    }

    private void SetDisplay(Control display)
    {
        if (!_layer.Children.Contains(display))
        {
            _layer.Children.Clear();
            _layer.Children.Add(display);
            _layer.Children.Add(_editingLayer);
            // 拖拽把手是构造期常驻件：Clear 把它一起清掉后必须补回（挂在最上层），
            // 否则首次显示面切换后把手游离在树外——悬停照常把 IsVisible 置真，
            // 界面上却永远不出现（块拖拽自 11-21 出生即此病，录制博文素材时抓出）。
            if (_grip is not null) _layer.Children.Add(_grip);
        }
        Grid.SetRow(display, IsSourceOverlay ? 1 : 0);
        if (IsSourceOverlay)
        {
            if (_editing && !_layer.Children.Contains(_editor))
            {
                _editingLayer.Children.Remove(_editor);
                _layer.Children.Add(_editor);
            }
        }
        if (!ReferenceEquals(_root.Child, _layer)) _root.Child = _layer;
    }
    private void PositionInlineEditor()
    {
        // 显示面隐身是前置动作，无论哪个定位分支：段落经段控件自绘后（无 STB 可寻址）
        // text 查找失败走回退分支，漏隐身会让旧预览叠在新输入上——拆块后必现的重叠
        // （muya/Typora 的块是单表面，无此缝；此处编辑框成为唯一可见文本面）。
        HideDisplaySurfaces();
        // 显示面两种形态都要寻址：SelectableTextBlock（富段落回退路径）与
        // MarkdownTextSegmentView（纯文本+强调+行内码的自绘段控件，任务项/普通段落
        // 的大多数落在这里）——此前只找前者，任务项进编辑必落 fallback 分支，
        // 字族/字号/行高取的是兜底值而非预览真值（编辑↔渲染文字跳变的根因）。
        // 段控件的 FontFamily/Foreground/TextAlignment 复用 TextBlock 属性键；
        // FontSize/FontWeight/FontStyle/LineHeight 是自有属性，定位编辑框时须按控件类型读取。
        var text = _preview?.GetVisualDescendants().OfType<Control>()
            .FirstOrDefault(block => (!_isCode || block.Classes.Contains("MdCodeBlockText"))
                && (block is SelectableTextBlock or global::CodeWF.Avalonia.Markdown.Rendering.MarkdownTextSegmentView));
        if (text is not null && text.TranslatePoint(default, _layer) is { } point)
        {
            if (_editingText is not null && !ReferenceEquals(_editingText, text)) _editingText.Opacity = 1;
            _editingText = text; text.Opacity = _isCode ? 1 : 0;
            // 代码沿用预览的语法高亮；选区只由上方的输入层绘制，避免遗留只读选区。
            if (_isCode && text is SelectableTextBlock codeText) codeText.SelectionStart = codeText.SelectionEnd = 0;
            Canvas.SetLeft(_editor, point.X); Canvas.SetTop(_editor, point.Y);
            // MarkdownTextSegmentView 的字号/字重/字形/行高是独立注册属性，并非
            // TextBlock.AddOwner；从 TextBlock 属性键读取会拿到继承值/默认值（常见表现
            // 是段落实际 14px，编辑框却读到 12px）。按真实渲染控件读取有效样式。
            var segmentStyle = text as global::CodeWF.Avalonia.Markdown.Rendering.MarkdownTextSegmentView;
            var previewFontSize = segmentStyle?.FontSize ?? text.GetValue(TextBlock.FontSizeProperty);
            var previewFontWeight = segmentStyle?.FontWeight ?? text.GetValue(TextBlock.FontWeightProperty);
            var previewFontStyle = segmentStyle?.FontStyle ?? text.GetValue(TextBlock.FontStyleProperty);
            var previewFontFamily = text.GetValue(TextBlock.FontFamilyProperty);
            var previewLineHeight = segmentStyle?.LineHeight ?? text.GetValue(TextBlock.LineHeightProperty);
            // 段视图 LineHeight 绑定主题（MarkdownViewer.ParagraphLineHeight，默认 28），
            // 但主题延迟生效时控件值可能是 NaN——直接从宿主 Viewer 读绑定源兜底，
            // 否则编辑框落到自身默认行距（紧），点击后两行挤紧=「行距变了」（真机对比截图实锤）。
            if (double.IsNaN(previewLineHeight) && _preview is not null)
            {
                previewLineHeight = _preview.GetValue(MarkdownViewer.ParagraphLineHeightProperty);
            }

            if (_isCode)
            {
                // 代码：编辑框宽度贴预览文本（透明字叠高亮层），保持既有裁剪逻辑。
                _editor.Width = Math.Max(1, text.Bounds.Width);
                _editor.TextWrapping = TextWrapping.NoWrap;
                _editor.Foreground = Brushes.Transparent;
                _editor.FontSize = previewFontSize; _editor.FontWeight = previewFontWeight; _editor.FontStyle = previewFontStyle; _editor.FontFamily = previewFontFamily;
                _editor.LineHeight = previewLineHeight;
                if (text.GetVisualAncestors().OfType<ScrollViewer>().FirstOrDefault() is { } codeScroll)
                {
                    // 输入层位于预览上方，只能覆盖代码的可见文字范围，不能挡住滚动条。
                    var clip = new Rect(text.Bounds.Size);
                    if (codeScroll.GetVisualDescendants().OfType<ScrollContentPresenter>().FirstOrDefault() is { } viewport
                        && viewport.TranslatePoint(default, text) is { } viewportOrigin)
                        clip = clip.Intersect(new Rect(viewportOrigin, viewport.Bounds.Size));
                    foreach (var bar in codeScroll.GetVisualDescendants().OfType<global::Avalonia.Controls.Primitives.ScrollBar>().Where(bar => bar.IsVisible))
                    {
                        if (bar.TranslatePoint(default, text) is not { } origin) continue;
                        if (bar.Orientation == Orientation.Horizontal)
                            clip = clip.Intersect(new Rect(clip.X, clip.Y, clip.Width, Math.Max(0, origin.Y - clip.Y)));
                    }
                    _editor.Clip = new RectangleGeometry(clip);
                }
            }
            else
            {
                // 文本块：编辑期间整段预览隐身，编辑框是唯一可见文本面——
                // ①占满光标行右侧可用宽（旧实现按预览行宽定宽，长文本在窄框内换行）；
                // ②层高显式跟随编辑框底部（Canvas 不量测子级，换行行超出块界会叠到
                //   下一块=「输入与其他元素重叠」）。LayoutUpdated 每帧重跑，两帧内收敛。
                // 显示面有两个候选（_preview MarkdownViewer / _richText），按 _layer
                // 实际子级隐身——此前只隐 _richText，_preview 在显示面时旧文本照画=重叠。
                HideDisplaySurfaces();
                // 编辑框宽度=layer 全宽（已知边界：IncrementalTextLayout 与 TextBox
                // TextLayout 度量差 ~5%，临界宽度段落点击前后换行点可能移动——2026-12-02
                // 双引擎断行对齐实验（段宽贴齐/+12/+32）均无法复刻断点，根治需编辑框
                // 换 IncrementalTextLayout 同引擎排版，单独立项）。
                _editor.Width = Math.Max(120, _layer.Bounds.Width - point.X - 8);
                _editor.TextWrapping = TextWrapping.Wrap;
                _editor.Foreground = text.GetValue(TextBlock.ForegroundProperty);
                _editor.FontSize = previewFontSize; _editor.FontWeight = previewFontWeight; _editor.FontStyle = previewFontStyle; _editor.FontFamily = previewFontFamily;
                _editor.LineHeight = previewLineHeight;
                // 点击不变样式（2026-12-02 用户反馈）：对齐跟随段视图（Left/Start 渲染等价
                // 但显式同步消除歧义）；单行段落的编辑框高度贴段视图实际行框——旧固定
                // MinHeight（1.6×字号）高于单行行框，TextBox 垂直居中使文字位移 2~3px
                // （「点击后文字动了/变样式」的微移来源）。
                _editor.TextAlignment = text.GetValue(TextBlock.TextAlignmentProperty);
                if (!double.IsNaN(previewLineHeight) && previewLineHeight > 0)
                {
                    _editor.MinHeight = previewLineHeight;
                }
                else
                {
                    _editor.MinHeight = Math.Max(text.Bounds.Height, previewFontSize * 1.4);
                }
                _editingLayer.MinHeight = Math.Max(0, _editor.Bounds.Bottom + 4);
            }

            if (_codeLanguage is not null && text.GetVisualAncestors().OfType<Border>().FirstOrDefault(border => border.Classes.Contains("MdCodeBlock")) is { } frame
                && frame.TranslatePoint(new Point(frame.Bounds.Width, frame.Bounds.Height), _layer) is { } bottom)
            {
                Canvas.SetLeft(_codeLanguage, Math.Max(0, bottom.X - _codeLanguage.Width));
                Canvas.SetTop(_codeLanguage, bottom.Y + 3);
            }
        }
        else
        {
            // 预览无可用文字几何（空文档 Viewer 零段落，或无预览）：Canvas 上未定位且
            // 空文本期望宽为 0，编辑框不可见——光标"消失"。回退到块顶原点 + 面板宽。
            // 显式设正文字号/字族/前景（不再依赖继承默认≈12——编辑态字号骤小的根因）。
            _richText.Opacity = 0;
            _editor.Width = Math.Max(1, _layer.Bounds.Width > 1 ? _layer.Bounds.Width : _richText.Bounds.Width);
            Canvas.SetLeft(_editor, 0);
            Canvas.SetTop(_editor, 0);
            _editor.FontSize = Math.Max(_options.FontSize, 15);
            _editor.FontFamily = _options.ContentFontFamily;
            _editor.Foreground = _options.TextBrush;
            _editingLayer.IsVisible = true;
        }
    }
    private void EndInlineEditor()
    {
        StopWatchingDiagramPointer();
        _layer.Children.Remove(_editor);
        _editor.Clip = null;
        _inlineEditing = false; _editingLayer.IsVisible = false;
        RestoreDisplaySurfaces();
        if (ReferenceEquals(_root.Child, _editor)) _root.Child = null;
        if (!_editingLayer.Children.Contains(_editor)) _editingLayer.Children.Add(_editor);
        if (_editingText is not null) _editingText.Opacity = 1;
        _editingText = null;
        // P1.5 行内图片兄弟层撤下（同块下次进编辑按需重挂）
        if (_inlineImageHost is not null)
        {
            _editingLayer.Children.Remove(_inlineImageHost);
            _inlineImageHost = null;
        }
    }

    /// <summary>P1.5 行内图片兄弟层：presenter 的 Render 被基类 sealed，位图由块视图
    /// 挂 Image 兄弟并按 presenter 暴露的占位矩形定位（挂载+定位都在此处完成）。</summary>
    private Image? _inlineImageHost;

    private void UpdateInlineImageHost()
    {
        var presenter = _editor.GetVisualDescendants().OfType<IncrementalTextPresenter>().FirstOrDefault();
        // 以编辑框实时文本判定图片语法：常驻编辑下删掉图片语法后 HasImageSyntax
        // （按 ModelText）虽转 false，但此前的注入不撤——828×518 的 Image 兄弟悬在
        // 可见的编辑层上，占位与位图都不回收（删除图片后的大白占位）。
        var sourceText = _editing ? (_editor.Text ?? ModelText) : ModelText;
        var match = System.Text.RegularExpressions.Regex.Match(sourceText, @"!\[([^\]]*)\]\(([^)]+)\)");
        if (!match.Success)
        {
            if (_inlineImageHost is not null)
            {
                _editingLayer.Children.Remove(_inlineImageHost);
                _inlineImageHost = null;
            }

            if (presenter is not null && presenter.ImageUrl is not null)
            {
                presenter.ImageUrl = null;
                presenter.ImageBasePath = null;
                presenter.RefreshExternalInputs();
            }

            return;
        }

        var imageUrl = match.Groups[2].Value;
        if (presenter is not null
            && (!string.Equals(presenter.ImageUrl, imageUrl, StringComparison.Ordinal)
                || !string.Equals(presenter.ImageBasePath, _options.ImageBasePath, StringComparison.Ordinal)))
        {
            // 替换图片或切换文档基准目录时，先撤下旧 Image，再让 presenter 释放旧位图并重排。
            if (_inlineImageHost is not null)
            {
                _editingLayer.Children.Remove(_inlineImageHost);
                _inlineImageHost = null;
            }

            presenter.ImageUrl = imageUrl;
            presenter.ImageBasePath = _options.ImageBasePath;
            presenter.RefreshExternalInputs();
        }
        var rect = presenter?.GetImagePlaceholderRect();
        var bitmap = presenter?.ResolvedImage;
        if (rect is not { } target || bitmap is null)
        {
            if (_inlineImageHost is not null)
            {
                _editingLayer.Children.Remove(_inlineImageHost);
                _inlineImageHost = null;
            }
            return;
        }

        if (_inlineImageHost is null)
        {
            _inlineImageHost = new Image { IsHitTestVisible = false };
            _editingLayer.Children.Add(_inlineImageHost);
        }
        if (!ReferenceEquals(_inlineImageHost.Source, bitmap)) _inlineImageHost.Source = bitmap;
        // presenter 位于 _editingLayer 的 ScrollViewer 内：占位矩形是 presenter 本地坐标，
        // 经 presenter.TranslatePoint 转到 _editingLayer 坐标系。
        if (presenter!.TranslatePoint(target.Position, _editingLayer) is { } mapped)
        {
            Canvas.SetLeft(_inlineImageHost, mapped.X);
            Canvas.SetTop(_inlineImageHost, mapped.Y);
            _inlineImageHost.Width = target.Width;
            _inlineImageHost.Height = target.Height;
            _inlineImageHost.IsVisible = true;
        }
    }

    /// <summary>编辑期间把显示面（_layer 中除编辑层外的全部子级）隐身——显示面候选有
    /// _preview（MarkdownViewer）与 _richText 两个，按实际子级处理，漏一个就双绘重叠。
    /// 代码块例外：编辑框前景透明、叠于语法高亮预览之上，隐预览=代码隐形（回归防护）。</summary>
    private void HideDisplaySurfaces()
    {
        if (_isCode) return;
        foreach (var child in _layer.Children)
        {
            if (!ReferenceEquals(child, _editingLayer)) child.Opacity = 0;
        }
    }

    private void RestoreDisplaySurfaces()
    {
        foreach (var child in _layer.Children)
        {
            if (!ReferenceEquals(child, _editingLayer)) child.Opacity = 1;
        }
    }

    // 即时编辑保持「底部语言输入框」的既有约定（测试 CodeLanguageAppearsBelow... 守住）；
    // 头部与输入框并存属冗余，整合进头部可编辑留后续版本。
    private MarkdownViewer CreatePreview() => new()
    {
        DocumentBottomPadding = 0,
        IsTaskEditingEnabled = false,
        ShowCodeBlockHeader = false,
        CodeFontFamily = _options.CodeFontFamily,
        IsDefaultContextMenuEnabled = _options.IsDefaultContextMenuEnabled,
        // 块内的图表/图片编辑由本视图（上方源码框）承担，内嵌预览保持纯渲染：
        // 关闭阅读态放大（IsMediaZoomEnabled）避免点击预览弹遮罩对话框抢占块编辑入口。
        IsDiagramEditingEnabled = false,
        IsMediaZoomEnabled = false
    };
}
