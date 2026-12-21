using StreamMark.Core.Model;

namespace StreamMark.AwAUI.Selection;

public enum SourcePrecision
{
    Block,
    Nearest,
}

public readonly record struct SourceTarget(TextPoint Point, SourceRange Range, SourcePrecision Precision);

public enum SourceNavigationStatus
{
    Navigated,
    NoDocument,
    OutOfRange,
    LayoutPending,
}

public readonly record struct SourceNavigationResult(SourceNavigationStatus Status, SourceTarget? Target = null);

public sealed record ReadingAnchor(int DocumentId, int BlockKey, int Segment, int Offset, double Displacement)
{
    public int SourceOffset => BlockKey;
}

public enum AnchorRestoreStatus
{
    Restored,
    Approximate,
    WrongDocument,
    NoDocument,
    NoViewport,
    LayoutPending,
}
