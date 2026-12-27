using System;
using System.Threading;
using System.Threading.Tasks;
using AwA.Arc;
using AwA.Arc.Editor;
using Vex.Core.Services;

namespace Vex.Modules.Workspace.Services;

public sealed class SourceLinkHoverProvider(Func<string> source) : ICodeEditorHoverProvider
{
    public ValueTask<CodeEditorHover?> ProvideHoverAsync(EditorDocument document, TextPosition position, CancellationToken cancellationToken)
    {
        if (cancellationToken.IsCancellationRequested) return default;
        var text = source();
        if (text.Length == 0) return default;
        var offset = SourceCoordinates.Offset(text, position.LineNumber, position.Column);
        if (LinkResolver.SpanAtOffset(text, offset) is not { } hit) return default;
        var start = SourceCoordinates.Position(text, hit.Start);
        var end = SourceCoordinates.Position(text, hit.End);
        var markdown = $"{hit.Label}\n\n`{hit.Url}`";
        return new ValueTask<CodeEditorHover?>(new CodeEditorHover(
            markdown,
            new TextRange(start.Line, start.Column, end.Line, end.Column)));
    }
}
