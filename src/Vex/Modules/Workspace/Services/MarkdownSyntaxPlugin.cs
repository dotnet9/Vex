using System;
using System.Collections.Generic;
using StreamMark.AwAUI;
using StreamMark.AwAUI.Plugins;
using StreamMark.Core.Model;
using StreamMark.Core.Parsing;
using Vex.Modules.Appearance.Services;

namespace Vex.Modules.Workspace.Services;

internal sealed class MarkdownSyntaxPlugin(
    MarkdownPreferences options,
    Func<MarkdownView?>? viewProvider = null,
    Action<VexTocBlockView>? onTocAttach = null,
    Action<VexTocBlockView>? onTocDetach = null) : IMarkdownPlugin, IInlineSyntaxRule
{
    public string Name => "Vex.Markdown";
    public string OpeningCharacters => "=~^${";

    public void Configure(MarkdownPluginBuilder builder)
    {
        builder.Profile.UseAutoLinks(options.AutoLinks)
            .UseMathematics(options.Math)
            .UseSoftlineBreakAsHardline(options.SoftBreaks)
            .AddBlockRule(new TocBlockRule())
            .AddBlockRule(new ImageStripBlockRule())
            .AddBlockRule(new LegacyInfoAlertRule())
            .AddInlineRule(this);
        builder.AddInlineComponent("ruby", new RubyInlineComponentRenderer(), ComponentKind.SelfClosing, registerTag: false);
        builder.AddBlockComponent(
            TocBlockRule.BlockName,
            _ => new VexTocBlockView(viewProvider ?? (() => null), onTocAttach, onTocDetach),
            registerTag: false);
        builder.AddBlockComponent(
            ImageStripBlockRule.BlockName,
            _ => new VexImageStripBlockView(() => options.MediaZoom),
            registerTag: false);
    }

    public bool TryMatch(ReadOnlySpan<char> text, InlineSyntaxContext context, out int consumed)
    {
        consumed = 0;
        if (text.Length < 3 || (context.Style & InlineStyle.Code) != 0) return false;
        if (text[0] == '$') return TryChemistry(text, context, out consumed);
        if (text[0] == '{') return TryRuby(text, context, out consumed);
        if (text[0] == '~' && text[1] == '~') return false;
        var style = text[0] switch
        {
            '=' when options.Highlight && text[1] == '=' => InlineStyle.Mark,
            '^' when options.Subscript => InlineStyle.Superscript,
            '~' when options.Subscript => InlineStyle.Subscript,
            _ => InlineStyle.None
        };
        if (style == InlineStyle.None) return false;
        var size = style == InlineStyle.Mark ? 2 : 1;
        var inner = text[size..];
        var end = inner.IndexOf(text[..size]);
        if (end <= 0) return false;
        var body = inner[..end];
        if (body.IndexOfAny('\r', '\n') >= 0 || char.IsWhiteSpace(body[0]) || char.IsWhiteSpace(body[^1])) return false;
        if (size == 1 ? body.IndexOfAny(" \t[]") >= 0 : HasUnmatchedCloseBracket(body)) return false;
        context.ParseInlines(body, style);
        consumed = end + size * 2;
        return true;
    }

    private static bool HasUnmatchedCloseBracket(ReadOnlySpan<char> span)
    {
        var depth = 0;
        for (var i = 0; i < span.Length; i++)
        {
            var ch = span[i];
            if (ch == '\\' && i + 1 < span.Length)
            {
                i++;
                continue;
            }
            if (ch == '[') depth++;
            else if (ch == ']')
            {
                if (depth == 0) return true;
                depth--;
            }
        }
        return false;
    }

    private bool TryRuby(ReadOnlySpan<char> text, InlineSyntaxContext context, out int consumed)
    {
        consumed = 0;
        var sep = text.IndexOf('|');
        var close = text.IndexOf('}');
        if (sep < 2 || close <= sep) return false;
        var body = text[1..sep];
        var ruby = text[(sep + 1)..close];
        if (body.IsWhiteSpace() || ruby.IsWhiteSpace()
            || body.IndexOfAny('\n', '\r', '|') >= 0 || ruby.IndexOfAny('\n', '\r', '|') >= 0) return false;
        consumed = close + 1;
        var attrs = new ComponentAttributes(
        [
            new KeyValuePair<string, string>("body", body.ToString()),
            new KeyValuePair<string, string>("ruby", ruby.ToString()),
        ]);
        context.AppendObject(InlineObjectKind.Component, "ruby", attrs, ruby.ToString());
        return true;
    }

    private bool TryChemistry(ReadOnlySpan<char> text, InlineSyntaxContext context, out int consumed)
    {
        consumed = 0;
        if (!text.StartsWith(@"$\ce{") && !text.StartsWith(@"$\pu{")) return false;
        var end = text.IndexOf("}$");
        if (end < 6 || text[1..end].IndexOfAny('\n', '\r', '$') >= 0) return false;
        consumed = end + 2;
        var formula = text[5..end];
        if (!options.Chemistry || text[2] == 'p')
        {
            context.AppendText(text[..consumed]);
            return true;
        }
        foreach (var inline in Vex.Core.Parsing.ChemistryFormula.Parse(formula.ToString()))
        {
            context.AppendText(inline.Text, inline.Kind switch
            {
                Vex.Core.Parsing.ChemInlineKind.Subscript => InlineStyle.Subscript,
                Vex.Core.Parsing.ChemInlineKind.Superscript => InlineStyle.Superscript,
                _ => InlineStyle.None,
            });
        }
        return true;
    }
}
