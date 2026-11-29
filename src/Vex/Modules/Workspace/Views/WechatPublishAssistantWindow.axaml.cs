using Avalonia.Interactivity;
using CodeWF.Avalonia.Controls.Controls;

namespace Vex.Modules.Workspace.Views;

/// <summary>
/// 公众号发布助手：复制前审计当前文档里公众号环境不友好的元素
/// （外链 / 远程图 / mermaid / 公式 / 原始 HTML）与字数口径，
/// 「复制到公众号」确认后由宿主服务执行带选项的复制。
/// </summary>
public partial class WechatPublishAssistantWindow : CodeWFWindow
{
    public WechatPublishAssistantWindow()
    {
        InitializeComponent();
    }

    public WechatPublishAssistantWindow(WechatPublishAssistantModel model)
        : this()
    {
        DataContext = model;
    }

    public WechatPublishAssistantModel Model => (WechatPublishAssistantModel)DataContext!;

    private void Copy_OnClick(object? sender, RoutedEventArgs e)
    {
        Model.ConfirmCopy();
        Close();
    }

    private void Cancel_OnClick(object? sender, RoutedEventArgs e)
    {
        Close();
    }
}

/// <summary>对话框数据：审计行 + 复制选项。文案由宿主按四语言构造。</summary>
public sealed class WechatPublishAssistantModel
{
    public string Title { get; init; } = string.Empty;

    public string Intro { get; init; } = string.Empty;

    public IReadOnlyList<WechatPublishAuditRow> Issues { get; init; } = [];

    public string FootnoteOptionText { get; init; } = string.Empty;

    public string MermaidOptionText { get; init; } = string.Empty;

    public string MathOptionText { get; init; } = string.Empty;

    public string CopyText { get; init; } = string.Empty;

    public string CloseText { get; init; } = string.Empty;

    /// <summary>文末引用清单标题（随界面语言），复制时透传给渲染器。</summary>
    public string FootnoteSectionTitle { get; init; } = string.Empty;

    /// <summary>外链转文末引用开关（默认开——公众号正文外链不可点）。</summary>
    public bool LinkToFootnote { get; set; } = true;

    /// <summary>mermaid 转图片开关（默认开——公众号不执行 JS）。</summary>
    public bool MermaidToImage { get; set; } = true;

    /// <summary>公式转图片开关（默认开——公众号不渲染 LaTeX）。</summary>
    public bool MathToImage { get; set; } = true;

    public bool CopyConfirmed { get; private set; }

    public void ConfirmCopy() => CopyConfirmed = true;
}

/// <summary>单条审计行：严重度决定底色，标题含计数，说明给处置建议。</summary>
public sealed class WechatPublishAuditRow
{
    public bool IsWarning { get; init; }

    public bool IsInfo => !IsWarning;

    public string Glyph => IsWarning ? "!" : "i";

    public string Title { get; init; } = string.Empty;

    public string Hint { get; init; } = string.Empty;
}
