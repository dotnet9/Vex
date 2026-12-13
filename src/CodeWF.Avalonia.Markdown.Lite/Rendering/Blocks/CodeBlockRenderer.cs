using global::Avalonia.Controls;
using Markdig.Syntax;

namespace CodeWF.Avalonia.Markdown.Rendering;

internal sealed class CodeBlockRenderer : IMarkdownBlockRenderer
{
    public Control? TryRender(Block block, string? sourceMarkdown, IMarkdownRenderContext context)
    {
        
        if (block is not CodeBlock codeBlock || block is Markdig.Extensions.Yaml.YamlFrontMatterBlock)
        {
            return null;
        }

        
        
        var blockKey = context.CurrentBlockOrigin + Math.Max(codeBlock.Span.Start, 0);
        return new CodeBlockFrame(blockKey, codeBlock, context);
    }
}
