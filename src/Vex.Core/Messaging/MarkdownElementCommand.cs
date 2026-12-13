using CodeWF.Toolkit.EventBus;
using Vex.Modules.Workspace.Services;

namespace Vex.Core.Messaging;

public enum MarkdownElementOperation
{
    Table,
    FormatTable,
    Convert,
    InsertParagraphAbove,
    InsertParagraphBelow,
    ToggleTask,
    CopyBlock,
    DeleteBlock,
}

public sealed class MarkdownElementCommand : Command
{
    public MarkdownElementOperation Operation { get; }

    public MarkdownTableAction? TableAction { get; }

    public string? ConvertKind { get; }

        public int SourceLine { get; }

    public MarkdownElementCommand(MarkdownElementOperation operation, int sourceLine,
        MarkdownTableAction? tableAction = null, string? convertKind = null)
    {
        Operation = operation;
        SourceLine = sourceLine;
        TableAction = tableAction;
        ConvertKind = convertKind;
    }
}
