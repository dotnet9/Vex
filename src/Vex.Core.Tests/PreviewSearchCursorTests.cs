using Vex.Modules.Workspace.Services;

using Xunit;

namespace Vex.Core.Tests;

public sealed class PreviewSearchCursorTests
{
    private static IReadOnlyList<(int Start, int Length)> Ranges(params int[] starts) =>
        starts.Select(start => (start, 2)).ToList();

    [Fact]
    public void Reset_NoMatches_HasNoCurrent()
    {
        var cursor = new PreviewSearchCursor();
        cursor.Reset([]);
        Assert.Equal(0, cursor.Count);
        Assert.False(cursor.HasCurrent);
        Assert.Equal(-1, cursor.CurrentIndex);
    }

    [Fact]
    public void MoveNext_FromUnlocated_StartsAtFirst()
    {
        var cursor = new PreviewSearchCursor();
        cursor.Reset(Ranges(0, 10, 20));
        Assert.True(cursor.MoveNext());
        Assert.Equal(0, cursor.CurrentIndex);
    }

    [Fact]
    public void MoveNext_AndPrevious_WrapAround()
    {
        var cursor = new PreviewSearchCursor();
        cursor.Reset(Ranges(0, 10, 20));
        cursor.MoveNext();
        cursor.MoveNext();
        Assert.Equal(1, cursor.CurrentIndex);
        cursor.MoveNext();
        Assert.Equal(2, cursor.CurrentIndex);
        cursor.MoveNext();
        Assert.Equal(0, cursor.CurrentIndex);
        cursor.MovePrevious();
        Assert.Equal(2, cursor.CurrentIndex);
        cursor.MovePrevious();
        Assert.Equal(1, cursor.CurrentIndex);
    }

    [Fact]
    public void MovePrevious_FromUnlocated_StartsAtLast()
    {
        var cursor = new PreviewSearchCursor();
        cursor.Reset(Ranges(0, 10, 20));
        Assert.True(cursor.MovePrevious());
        Assert.Equal(2, cursor.CurrentIndex);
    }

    [Fact]
    public void TargetOrFirst_NoCurrent_ReturnsFirstMatch()
    {
        var cursor = new PreviewSearchCursor();
        cursor.Reset(Ranges(5, 25));
        var target = cursor.TargetOrFirst();
        Assert.Equal((5, 2), target);
    }

    [Fact]
    public void TargetOrFirst_WithCurrent_ReturnsCurrent()
    {
        var cursor = new PreviewSearchCursor();
        cursor.Reset(Ranges(5, 25, 45));
        cursor.MoveNext();
        cursor.MoveNext();
        Assert.Equal((25, 2), cursor.TargetOrFirst());
    }

    [Fact]
    public void AdvanceAfterReplace_SkipsMatchesInsideReplacement()
    {
        
        var cursor = new PreviewSearchCursor();
        cursor.Reset([(0, 1), (1, 1)]);
        cursor.MoveNext();

        
        cursor.AdvanceAfterReplace(replacedStart: 0, replacementLength: 2, newMatches: [(0, 1), (1, 1), (3, 1)]);
        Assert.Equal(2, cursor.CurrentIndex);
        Assert.Equal((3, 1), cursor.Current);
    }

    [Fact]
    public void AdvanceAfterReplace_NoMatchBeyondBoundary_CurrentStaysUnlocated()
    {
        var cursor = new PreviewSearchCursor();
        cursor.Reset([(0, 1)]);
        cursor.MoveNext();
        cursor.AdvanceAfterReplace(0, 1, [(0, 1)]);
        Assert.False(cursor.HasCurrent);
    }

    [Fact]
    public void Reset_WithIndex_PreservesLocatedMatch()
    {
        var cursor = new PreviewSearchCursor();
        cursor.Reset(Ranges(0, 10, 20), index: 1);
        Assert.True(cursor.HasCurrent);
        Assert.Equal((10, 2), cursor.Current);
    }
}
