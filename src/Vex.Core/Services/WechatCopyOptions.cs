namespace Vex.Core.Services;

public sealed record WechatCopyOptions(
    bool LinkToFootnote = true,
    string? FootnoteSectionTitle = null,
    bool MermaidToImage = true,
    bool MathToImage = true);
