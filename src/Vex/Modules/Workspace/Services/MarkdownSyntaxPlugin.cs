using System;
using StreamMark.AwAUI.Plugins;
using StreamMark.Core.Model;
using StreamMark.Core.Parsing;
using Vex.Modules.Appearance.Services;

namespace Vex.Modules.Workspace.Services;

internal sealed class MarkdownSyntaxPlugin(MarkdownPreferences options) : IMarkdownPlugin, IInlineSyntaxRule
{
    public string Name => "Vex.Markdown";
    public string OpeningCharacters => "=~^$";

    public void Configure(MarkdownPluginBuilder builder)
    {
        builder.Profile.UseAutoLinks(options.AutoLinks)
            .UseMathematics(options.Math)
            .UseSoftlineBreakAsHardline(options.SoftBreaks)
            .AddInlineRule(this);
    }

    public bool TryMatch(ReadOnlySpan<char> text, InlineSyntaxContext context, out int consumed)
    {
        consumed = 0;
        if (text.Length < 3 || (context.Style & InlineStyle.Code) != 0) return false;
        if (text[0] == '$') return TryChemistry(text, context, out consumed);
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
        if (end <= 0 || inner[..end].IndexOfAny('\r', '\n') >= 0 || char.IsWhiteSpace(inner[0])
            || char.IsWhiteSpace(inner[end - 1]) || size == 1 && inner[..end].Contains(' ')) return false;
        context.ParseInlines(inner[..end], style);
        consumed = end + size * 2;
        return true;
    }

    private bool TryChemistry(ReadOnlySpan<char> text, InlineSyntaxContext context, out int consumed)
    {
        consumed = 0;
        if (!options.Math || !text.StartsWith(@"$\ce{") && !text.StartsWith(@"$\pu{")) return false;
        var end = text.IndexOf("}$");
        if (end < 6 || text[1..end].IndexOfAny('\n', '\r', '$') >= 0) return false;
        consumed = end + 2;
        if (!options.Chemistry)
        {
            context.AppendText(text[..consumed]);
            return true;
        }
        var formula = text[5..end];
        if (text[2] == 'p')
        {
            context.AppendText(formula);
            return true;
        }
        for (var i = 0; i < formula.Length;)
        {
            var start = i++;
            if (start > 0 && char.IsAsciiDigit(formula[start]) && (char.IsAsciiLetter(formula[start - 1]) || formula[start - 1] == ')'))
            {
                while (i < formula.Length && char.IsAsciiDigit(formula[i])) i++;
                context.AppendText(formula[start..i], InlineStyle.Subscript);
            }
            else context.AppendText(formula[start..i]);
        }
        return true;
    }
}
