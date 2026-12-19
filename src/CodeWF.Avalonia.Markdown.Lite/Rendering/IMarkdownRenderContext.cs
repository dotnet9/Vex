using System;
using Avalonia;
using global::Avalonia.Controls;
using global::Avalonia.Data;
using global::Avalonia.Media;
using global::Avalonia.Styling;
using CodeWF.Avalonia.Markdown.Controls;
using CodeWF.Avalonia.Markdown.Shared.Rendering;
using Markdig.Syntax;
namespace CodeWF.Avalonia.Markdown.Rendering;

public interface IMarkdownRenderContext
{
    double ParagraphLineHeight { get; }

    double ParagraphFontSize { get; }

        string? MarkdownText { get; }

        string? ImageBasePath { get; }

        Func<string, string?>? ImageSourceResolver { get; }

    double UnorderedListMarkerWidth { get; }

    double OrderedListMarkerMinWidth { get; }

    double OrderedListMarkerCharacterWidth { get; }

    double OrderedListMarkerExtraWidth { get; }

    Thickness ListFirstParagraphMargin { get; }

    Thickness ListNestedParagraphMargin { get; }

        Control? ConvertBlock(Block block, string? sourceMarkdown);

    Control CreateParagraph(ParagraphBlock paragraph, bool stripTaskPrefix, Thickness? marginOverride);

        MarkdownTextSegmentView CreateTextSegment(params string[] classes);

        System.Collections.Generic.IEnumerable<global::Avalonia.Controls.Documents.Inline> ConvertInlines(
        Markdig.Syntax.Inlines.ContainerInline? container,
        bool stripTaskPrefix);

        void AttachLinkInteraction(
        SelectableTextBlock textBlock,
        Markdig.Syntax.Inlines.ContainerInline? container,
        bool stripTaskPrefix);

        void RaiseLinkClicked(MarkdownLinkClickEventArgs args);

        void RaiseLinkContextRequested(MarkdownLinkContextEventArgs args);

        void RaiseTocEntryClicked(int line);

        bool IsCodeBlockFolded(int blockKey);

        void SetCodeBlockFolded(int blockKey, bool folded);

        bool EnableCodeBlockFolding { get; }

        bool IsCodeBlockWrapped(int blockKey);

        void PersistCodeBlockWrap(int blockKey, bool wrapped);

        void PersistCodeBlockFolded(int blockKey, bool folded);

        Task SaveCodeBlockAsync(string code, string? language, string? path);

        int CurrentBlockOrigin { get; }

    IDisposable BindTheme<T>(
        AvaloniaObject target,
        AvaloniaProperty<T> targetProperty,
        StyledProperty<T> sourceProperty);

        IDisposable BindTheme<T>(AvaloniaObject target, AvaloniaProperty<T> targetProperty,
        StyledProperty<T> sourceProperty, BindingPriority priority) => BindTheme(target, targetProperty, sourceProperty);

    SelectableTextBlock CreateSelectableText(params string[] classes);

    void AddMarkdownClass(Control control, params string[] classes);

        IBrush? TocForegroundBrush { get; }

        bool ShowTocNumbers { get; }

    MarkdownMathViewFactory? MathViewFactory { get; }

    Control? CreateMathView(string latex, double fontSize, MarkdownMathLineStyle lineStyle);

        MarkdownImageControlFactory? ImageControlFactory { get; }

    Control? CreateImageControl(string source, string altText);

        Control DecorateTable(Border table, MarkdownTableData data) => table;

    Control CreateFallbackText(string text, string className);

        bool TaskMarkersInteractive { get; }

        void AttachTaskMarkerInteraction(CheckBox checkBox, int sourceMarkerOffset);

    

        MarkdownCodeHighlighter? CodeHighlighter { get; }

        MarkdownCodeHighlightSession? GetCodeHighlightSession(int blockKey);

    bool CodeBlockIsDark { get; }

    FontFamily CodeFontFamily { get; }

    double CodeBlockFontSize { get; }
    bool CodeBlockWrap => false;

    double CodeBlockLineHeight { get; }

    bool HasSelection { get; }

        void CopyCodeToClipboard(string code);

    Task CopySelectionAsync();

        void RaiseCodeBlockToolRender(StackPanel header, StackPanel content, CodeBlock codeBlock);
}
