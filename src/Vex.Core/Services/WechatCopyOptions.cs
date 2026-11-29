namespace Vex.Core.Services;

/// <summary>
/// 公众号复制选项（Vex.Core 自有记录——接口保持原始参数，不依赖 UI 库）。
/// 全部默认开：外链转文末引用（正文外链不可点）、mermaid 与公式转 PNG
/// （正文不执行 JS、不认 LaTeX，源码降级没有阅读价值）。
/// </summary>
public sealed record WechatCopyOptions(
    bool LinkToFootnote = true,
    string? FootnoteSectionTitle = null,
    bool MermaidToImage = true,
    bool MathToImage = true);
