using AwAUI;
using AwAUI.UI;
using Xunit;

namespace Vex.Tests.UiVerification;

[Collection("VexSequential")]
public sealed class ShellNarrowLayoutTests : IDisposable
{
    private ShellTestHost? _host;

    public void Dispose() => _host?.Dispose();

    private static Element ByClass(UIRoot root, string className) => Assert.Single(root.RootElement.CollectByClass(className));

    private static Element TitlebarChild(UIRoot root, string className) =>
        Assert.Single(ByClass(root, "titlebar").ElementChildren.Where(item => item.Classes.Contains(className)));

    private ShellTestHost Narrow() => _host = ShellTestHost.Create(800, 540);

    [Fact]
    public void NarrowTitlebarFollowsPrototypeBreakpoint()
    {
        var host = Narrow();
        var brand = ByClass(host.Root, "brand");
        Assert.InRange(brand.GetBoundingClientRect().X, 10, 12);

        var filesToggle = TitlebarChild(host.Root, "files-toggle");
        Assert.Equal(46, filesToggle.GetBoundingClientRect().Width, 1);

        var menu = ByClass(host.Root, "tb-menu");
        Assert.InRange(menu.GetBoundingClientRect().X, 120, 124);

        var document = ByClass(host.Root, "tb-document");
        Assert.InRange(document.GetBoundingClientRect().X, menu.GetBoundingClientRect().Right + 3, menu.GetBoundingClientRect().Right + 9);

        var actions = ByClass(host.Root, "tb-actions");
        var captions = ByClass(host.Root, "caption-btns");
        Assert.InRange(captions.GetBoundingClientRect().X - actions.GetBoundingClientRect().Right, 5, 9);
        Assert.Equal(661, captions.GetBoundingClientRect().X, 1);
    }

    [Fact]
    public void NarrowTitlebarKeepsTitleAfterMenuNotCentered()
    {
        var host = Narrow();
        var drag = ByClass(host.Root, "tb-drag");
        var document = ByClass(host.Root, "tb-document");
        var dragRect = drag.GetBoundingClientRect();
        var docRect = document.GetBoundingClientRect();
        Assert.InRange(docRect.X - dragRect.X, 0, 2);
        Assert.True(dragRect.Width < 200, $"tb-drag should shrink to content at 800, was {dragRect.Width}");
    }

    [Fact]
    public void NarrowSidebarKeepsPrototypeWidthAndFooter()
    {
        var host = Narrow();
        var rail = ByClass(host.Root, "nav-rail");
        Assert.Equal(57, rail.GetBoundingClientRect().Width, 1);

        var leftColumn = ByClass(host.Root, "left-column");
        Assert.Equal(226, leftColumn.GetBoundingClientRect().Width, 1);

        var rootAdd = ByClass(host.Root, "root-add");
        Assert.InRange(rootAdd.GetBoundingClientRect().Width, 146, 152);

        var more = ByClass(host.Root, "files-more");
        Assert.InRange(more.GetBoundingClientRect().X, 217.5, 220.5);
    }

    [Fact]
    public void NarrowFooterPlacesModePillAtPrototypePosition()
    {
        var host = Narrow();
        var mode = ByClass(host.Root, "document-mode");
        Assert.InRange(mode.GetBoundingClientRect().X, 666, 670);

        var count = ByClass(host.Root, "document-word-count");
        Assert.InRange(count.GetBoundingClientRect().X, 722, 726);
    }

    [Fact]
    public void SearchClearButtonAlwaysVisible()
    {
        var host = Narrow();
        var search = ByClass(host.Root, "sidebar-search");
        Assert.Single(search.ElementChildren.Where(child => child.Classes.Contains("aw-button")));
    }

    [Fact]
    public void StandardTitlebarKeepsCenteredTitle()
    {
        var wide = _host = ShellTestHost.Create(1440, 900);
        var toggle = TitlebarChild(wide.Root, "files-toggle");
        Assert.Equal(30, toggle.GetBoundingClientRect().Width, 1);

        var drag = ByClass(wide.Root, "tb-drag");
        var document = ByClass(wide.Root, "tb-document");
        var dot = Assert.Single(wide.Root.RootElement.CollectByClass("doc-dot"));
        var dragRect = drag.GetBoundingClientRect();
        var docRect = document.GetBoundingClientRect();
        var dotRect = dot.GetBoundingClientRect();
        var groupCenter = (docRect.X + dotRect.Right) / 2;
        var dragCenter = dragRect.X + dragRect.Width / 2;
        Assert.InRange(groupCenter - dragCenter, -2, 2);

        var captions = ByClass(wide.Root, "caption-btns");
        Assert.Equal(1301, captions.GetBoundingClientRect().X, 1);
    }
}
