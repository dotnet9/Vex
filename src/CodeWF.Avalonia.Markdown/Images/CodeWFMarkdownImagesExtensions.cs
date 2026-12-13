using global::Avalonia.Layout;

using CodeWF.Avalonia.Markdown.Controls;
using CodeWF.Avalonia.Markdown.Rendering;

namespace CodeWF.Avalonia.Markdown.Images;

public static class CodeWFMarkdownImagesExtensions
{
    public static void UseImages()
    {
        MarkdownViewer.RegisterImageCacheInvalidator(MarkdownImage.InvalidateRemoteCaches);
        MarkdownViewer.RegisterImageControlFactory(static (context, source, altText) =>
        {
            var image = new MarkdownImage
            {
                Source = source,
                AltText = altText,
                ImageBasePath = context.ImageBasePath,
                ImageSourceResolver = context.ImageSourceResolver
            };
            context.AddMarkdownClass(image, MarkdownStyleKeys.Image);
            return image;
        });
    }
}
