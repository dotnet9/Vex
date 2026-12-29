using System.Globalization;
using System.Text.Json;
using AwAUI.UI;
using Xunit;

namespace Vex.Tests.UiVerification;

internal sealed record VisualProfile(int Width, int Height, double Scale, string Theme, string Palette, string Typography, string Language)
{
    public static VisualProfile FromEnvironment()
    {
        static string Read(string key, string fallback) => Environment.GetEnvironmentVariable("VEX_PARITY_" + key) ?? fallback;
        return new(
            int.Parse(Read("WIDTH", "1440"), CultureInfo.InvariantCulture),
            int.Parse(Read("HEIGHT", "900"), CultureInfo.InvariantCulture),
            double.Parse(Read("SCALE", "1"), CultureInfo.InvariantCulture),
            Read("THEME", "light"), Read("PALETTE", "indigo"), Read("TYPOGRAPHY", "Simple"), Read("LANGUAGE", "zh-CN"));
    }

    public void AssertLayout(Element root, int number)
    {
        var pixel = 1 / Scale + 0.001;
        void Within(string name)
        {
            var box = root.ByClass(name).GetBoundingClientRect();
            Assert.True(box.X >= -pixel && box.Y >= -pixel && box.Width > 0 && box.Height > 0 &&
                box.X + box.Width <= Width + pixel && box.Y + box.Height <= Height + pixel, $"{name} {box} exceeds {Width}×{Height}");
        }

        if (number == 1 && Typography == "Simple" && Language == "zh-CN" && Width is 800 or 960 or 1180 or 1440)
        {
            var table = root.ByClass("grid-lines").GetBoundingClientRect();
            var (left, width) = Width switch
            {
                800 => (312d, 449d),
                960 => (343.03, 546.94),
                1180 => (410.17, 632.66),
                _ => (554.5, 604d)
            };
            Assert.InRange(Math.Abs(table.X - left), 0, 1.1);
            Assert.InRange(Math.Abs(table.Width - width), 0, 1.1);
        }
        if (number is 3 or 5)
        {
            var pane = root.ByClass("preview-pane").GetBoundingClientRect();
            var paper = root.ByClass("preview-body").GetBoundingClientRect();
            Assert.True(paper.Width > 0 && paper.X >= pane.X - pixel && paper.Right <= pane.Right + pixel);
            var scroll = root.ByClass("preview-scroll").GetBoundingClientRect();
            Assert.InRange(Math.Abs(paper.X - scroll.X - (scroll.Right - 11 - paper.Right)), 0, 1 + pixel);
        }
        if (number == 41)
        {
            Within("block-context-menu");
            Within("act-block-delete");
            var menu = root.ByClass("block-context-menu").GetBoundingClientRect();
            Assert.InRange(Math.Abs(menu.Width - 254), 0, pixel);
            Assert.True(menu.Height <= 265 + pixel);
        }
        if (number is >= 30 and <= 32)
        {
            var main = root.ByClass("git-main").GetBoundingClientRect();
            var right = root.ByClass("git-right").GetBoundingClientRect();
            Assert.InRange(Math.Abs(main.X + main.Width - right.X - right.Width), 0, pixel);
            Within("git-commit-btn");
            var filter = root.ByClass("git-filter-input").GetBoundingClientRect();
            var icon = root.ByClass("git-filter-icon").GetBoundingClientRect();
            Assert.True(icon.Width > 0 && icon.Right <= filter.Left + pixel && filter.Width > 0);
            var list = root.ByClass("git-list").GetBoundingClientRect();
            var toggle = root.ByClass("git-all-row").ByClass("aw-checkbox").GetBoundingClientRect();
            var changes = root.CollectByClass("change-item");
            Assert.NotEmpty(changes);
            foreach (var change in changes)
            {
                var row = change.GetBoundingClientRect();
                var check = change.ByClass("aw-checkbox").GetBoundingClientRect();
                Assert.InRange(Math.Abs(row.Height - 34), 0, pixel);
                Assert.InRange(Math.Abs(toggle.Left - check.Left), 0, pixel);
                Assert.True(check.Right <= change.ByClass("git-status").GetBoundingClientRect().Left);
            }
            var commit = root.ByClass("git-commit-box").GetBoundingClientRect();
            Assert.True(list.Height >= 34 && list.Bottom <= commit.Top + pixel);
            Assert.True(root.ByClass("git-description").GetBoundingClientRect().Bottom <= root.ByClass("git-commit-btn").GetBoundingClientRect().Top + pixel);
            if (number == 32)
            {
                Within("git-image-cols");
                var stage = root.ByClass("git-image-cols").GetBoundingClientRect();
                var cells = root.CollectByClass("git-image-cell").Select(cell => cell.GetBoundingClientRect()).ToArray();
                Assert.Equal(2, cells.Length);
                Assert.True(cells[0].X >= stage.X && cells[0].X + cells[0].Width <= cells[1].X);
                Assert.True(cells[1].X + cells[1].Width <= stage.X + stage.Width + pixel);
                Assert.InRange(Math.Abs(cells[0].Width - cells[1].Width), 0, pixel);
            }
        }
        if (number is 16 or 17 or 18)
        {
            var name = number == 16 ? "recent-list" : number == 17 ? "export-list" : "encoding-list";
            Within(name);
            var child = root.ByClass(name).GetBoundingClientRect();
            var parent = root.ByClass("file-flyout").GetBoundingClientRect();
            Assert.True(child.X >= parent.X + parent.Width || child.X + child.Width <= parent.X);
        }
        if (number == 35)
        {
            Within("palette-box");
            Within("palette-hints");
            Within("palette-input");
            Assert.InRange(Math.Abs(root.ByClass("palette-input").GetBoundingClientRect().Height - 51), 0, pixel);
        }
        if (number == 37)
        {
            Within("map-settings-pop");
            Within("map-settings-reset");
            var popup = root.ByClass("map-settings-pop").GetBoundingClientRect();
            var pane = root.ByClass("map-pane").GetBoundingClientRect();
            Assert.InRange(Math.Abs(popup.Y - pane.Y - (Width > 1100 ? 49 : 48)), 0, 1.1);
            Assert.InRange(Math.Abs(pane.Right - popup.Right - (Width > 1100 ? 121 : 13)), 0, 1.1);
            var choices = root.CollectByClass("map-content-toggle");
            Assert.Equal(3, choices.Count);
            foreach (var choice in choices)
            {
                var row = choice.GetBoundingClientRect();
                Assert.InRange(row.Width, popup.Width - 32, popup.Width - 28);
                Assert.True(row.Height >= 17 && row.Height <= 20 && row.Right <= popup.Right);
            }
            Assert.Empty(root.CollectByClass("map-minimap"));
            Assert.InRange(Math.Abs(root.ByClass("map-summary-length").GetBoundingClientRect().Width - 68), 0, pixel);
        }
        if (number == 38)
        {
            Within("node-inspector");
            Within("inspector-locate");
            Assert.Empty(root.CollectByClass("map-minimap"));
            var panel = root.ByClass("node-inspector").GetBoundingClientRect();
            var footer = root.ByClass("inspector-foot").GetBoundingClientRect();
            var viewport = root.ByClass("map-viewport").GetBoundingClientRect();
            Assert.True(footer.Y + footer.Height <= panel.Y + panel.Height + pixel);
            Assert.True(panel.Y + panel.Height <= viewport.Y + viewport.Height + pixel);
            var input = root.ByClass("chapter-title-input").GetBoundingClientRect();
            var row = root.ByClass("chapter-title-row").GetBoundingClientRect();
            Assert.True(input.Width >= (Width <= 1000 ? 195 : 217) - pixel);
            Assert.InRange(Math.Abs(row.X + row.Width - input.X - input.Width), 0, pixel);
        }
    }

    public void WriteGeometry(Element root, string file)
    {
        var boxes = new Dictionary<string, object>();
        foreach (var name in new[] { "file-row", "grid-lines", "grid-cell", "preview-pane", "preview-body", "instant-pane-root", "file-flyout",
            "export-list", "recent-list", "encoding-list", "git-main", "git-left", "git-right", "git-diff-row", "git-image-cols",
            "palette-box", "palette-input", "palette-hints", "map-summary-length", "map-settings-pop", "node-inspector", "chapter-title-input", "chapter-title-row",
            "inspector-close", "block-context-menu", "act-block-delete", "save-details", "find-bar", "settings-box", "dg-picker", "dg-card" })
        {
            if (root.CollectByClass(name).FirstOrDefault() is not { } element) continue;
            var r = element.GetBoundingClientRect();
            var css = element.ComputedStyle;
            boxes[name] = new { x = r.X, y = r.Y, width = r.Width, height = r.Height, font = css?.FontSize,
                line = css?.LineHeight.ToString(), padding = css?.PaddingLeft.ToString(), radius = css?.BorderTopLeftRadius.ToString() };
        }
        File.WriteAllText(file, JsonSerializer.Serialize(new { profile = this, boxes }));
    }
}
