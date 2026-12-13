using CodeWF.Avalonia.Markdown;
using CodeWF.Avalonia.Markdown.Controls;
using CodeWF.Avalonia.Markdown.Rendering;

namespace Vex.Modules.Workspace.Views;

internal static class VexMarkdownRendering
{
    private static bool _registered;

    public static void Register()
    {
        if (_registered) return;
        _registered = true;
        VexDocumentTypography.Register();
        MarkdownViewer.RegisterTableToolsFactory((_, data) => TableTools.Create(data));
        MarkdownViewer.RegisterImageCacheInvalidator(MarkdownImage.InvalidateRemoteCaches);
        MarkdownViewer.RegisterImageControlFactory((context, source, alt) =>
        {
            var image = new MarkdownImage
            {
                Source = source, AltText = alt, ImageBasePath = context.ImageBasePath,
                ImageSourceResolver = context.ImageSourceResolver, Sizing = MarkdownImageSizing.FillAvailableWidth
            };
            context.AddMarkdownClass(image, MarkdownStyleKeys.Image);
            return image;
        });
    }
}
