using System;
using System.Collections.Generic;
using System.Threading;
using System.Threading.Tasks;
using AwAUI;
using AwAUI.UI;
using StreamMark.AwAUI;
using StreamMark.AwAUI.Extensions;
using StreamMark.AwAUI.Images;
using StreamMark.AwAUI.Rendering;
using StreamMark.Core.Model;
using StreamMark.Core.Parsing;

namespace Vex.Modules.Workspace.Views.Workbench;

public sealed class InlineTextView : Component
{
    private CancellationTokenSource? _probeCts;
    private bool _hasFailedImageSlots;
    private string? _probedText;
    private string? _probedBaseUri;
    private MarkdownServices? _probedServices;

    private MarkdownStyle? _cachedBaseStyle;
    private double _cachedFontSize = double.NaN;
    private MarkdownStyle? _cachedCellStyle;

    public string Text { get; set; } = string.Empty;
    public MarkdownServices? Services { get; set; }
    public MarkdownStyle? Style { get; set; }
    public string? ImageBaseUri { get; set; }
    public double FontSize { get; set; } = 14;

    public bool HasFailedImageSlots => _hasFailedImageSlots;

    protected override bool PropsEqual(Component other) =>
        other is InlineTextView o
        && o.Text == Text
        && ReferenceEquals(o.Services, Services)
        && ReferenceEquals(o.Style, Style)
        && o.ImageBaseUri == ImageBaseUri
        && o.FontSize == FontSize;

    protected override void OnMount()
    {
        EnsureImageProbe();
    }

    protected override void OnUnmount()
    {
        _probeCts?.Cancel();
        _probeCts?.Dispose();
        _probeCts = null;
    }

    protected override Node Build()
    {
        EnsureImageProbe();
        return new MarkdownView
        {
            Markdown = Text,
            Services = Services,
            Style = ResolveStyle(),
            ImageBaseUri = ImageBaseUri,
        };
    }

    private MarkdownStyle ResolveStyle()
    {
        var baseStyle = Style ?? MarkdownStyle.DefaultLight;
        if (_cachedCellStyle is not null
            && ReferenceEquals(_cachedBaseStyle, baseStyle)
            && _cachedFontSize.Equals(FontSize))
        {
            return _cachedCellStyle;
        }
        _cachedBaseStyle = baseStyle;
        _cachedFontSize = FontSize;
        _cachedCellStyle = new MarkdownStyle
        {
            IsDark = baseStyle.IsDark,
            ForegroundColor = baseStyle.ForegroundColor,
            SecondaryForegroundColor = baseStyle.SecondaryForegroundColor,
            LinkForegroundColor = baseStyle.LinkForegroundColor,
            SelectionBackgroundColor = baseStyle.SelectionBackgroundColor,
            CodeBackgroundColor = baseStyle.CodeBackgroundColor,
            CodeBorderColor = baseStyle.CodeBorderColor,
            InlineCodeBackgroundColor = baseStyle.InlineCodeBackgroundColor,
            InlineCodeForegroundColor = baseStyle.InlineCodeForegroundColor,
            ListMarkerForegroundColor = baseStyle.ListMarkerForegroundColor,
            MarkBackgroundColor = baseStyle.MarkBackgroundColor,
            SearchHighlightBackgroundColor = baseStyle.SearchHighlightBackgroundColor,
            SearchCurrentBackgroundColor = baseStyle.SearchCurrentBackgroundColor,
            QuoteBorderColor = baseStyle.QuoteBorderColor,
            TableBorderColor = baseStyle.TableBorderColor,
            TableHeaderBackgroundColor = baseStyle.TableHeaderBackgroundColor,
            HoverBackgroundColor = baseStyle.HoverBackgroundColor,
            FontFamilies = baseStyle.FontFamilies,
            MonospaceFontFamilies = baseStyle.MonospaceFontFamilies,
            FontSize = FontSize,
            LineHeight = Math.Round(FontSize * 1.6, 1),
            BlockSpacing = 0,
            CornerRadius = baseStyle.CornerRadius,
        };
        return _cachedCellStyle;
    }

    private static bool MayContainImage(string text)
    {
        var span = text.AsSpan();
        return span.Contains("![", StringComparison.Ordinal)
            || span.Contains("<img", StringComparison.OrdinalIgnoreCase);
    }

    private void EnsureImageProbe()
    {
        var services = Services ?? MarkdownServices.Default;
        if (string.Equals(_probedText, Text, StringComparison.Ordinal)
            && string.Equals(_probedBaseUri, ImageBaseUri, StringComparison.Ordinal)
            && ReferenceEquals(_probedServices, services))
        {
            return;
        }
        _probedText = Text;
        _probedBaseUri = ImageBaseUri;
        _probedServices = services;
        _hasFailedImageSlots = false;
        _probeCts?.Cancel();
        _probeCts?.Dispose();
        _probeCts = null;

        if (string.IsNullOrWhiteSpace(Text) || !MayContainImage(Text)) return;

        List<string>? urls = null;
        foreach (var block in MarkdownParser.Parse(Text, services.Profile))
        {
            if (block is not ParagraphBlock paragraph) continue;
            foreach (var obj in paragraph.Content.Objects)
            {
                if (obj.Kind == InlineObjectKind.Image && !string.IsNullOrWhiteSpace(obj.Value))
                {
                    urls ??= [];
                    urls.Add(MarkdownServices.ResolveImageUrl(obj.Value, ImageBaseUri));
                }
            }
        }
        if (urls is null || urls.Count == 0) return;

        var cts = new CancellationTokenSource();
        _probeCts = cts;
        var pipeline = services.Images;
        _ = Task.Run(async () =>
        {
            var failed = false;
            foreach (var url in urls)
            {
                if (cts.Token.IsCancellationRequested) return;
                try
                {
                    var result = await pipeline.LoadAsync(url, 256, cts.Token).ConfigureAwait(false);
                    result.Lease?.Dispose();
                    if (result.Status is ImageLoadStatus.Failed or ImageLoadStatus.Blocked)
                    {
                        failed = true;
                        break;
                    }
                }
                catch (OperationCanceledException)
                {
                    return;
                }
                catch (Exception error)
                {
                    CodeWF.Toolkit.Logging.Logger.Warn($"[InlineTextView.Probe] {error.Message}", error);
                    failed = true;
                    break;
                }
            }
            if (!cts.Token.IsCancellationRequested)
            {
                _hasFailedImageSlots = failed;
            }
        }, CancellationToken.None);
    }
}
