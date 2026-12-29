using System.Globalization;
using AwAUI;
using AwAUI.UI;
using Xunit;

namespace Vex.Tests.UiVerification;

[Collection("VexSequential")]
public sealed class ShellProbeTests
{
    [Fact]
    public void DumpShellGeometry()
    {
        var output = Environment.GetEnvironmentVariable("VEX_SHELL_PROBE_OUTPUT");
        if (string.IsNullOrWhiteSpace(output)) return;
        var width = int.Parse(Environment.GetEnvironmentVariable("VEX_PARITY_WIDTH") ?? "800", CultureInfo.InvariantCulture);
        var height = int.Parse(Environment.GetEnvironmentVariable("VEX_PARITY_HEIGHT") ?? "540", CultureInfo.InvariantCulture);
        var scale = double.Parse(Environment.GetEnvironmentVariable("VEX_PARITY_SCALE") ?? "1", CultureInfo.InvariantCulture);
        var theme = Environment.GetEnvironmentVariable("VEX_PARITY_THEME") ?? "light";
        var anchors = (Environment.GetEnvironmentVariable("VEX_SHELL_PROBE_ANCHORS") ?? "titlebar").Split(',', StringSplitOptions.RemoveEmptyEntries);
        var depthLimit = int.TryParse(Environment.GetEnvironmentVariable("VEX_SHELL_PROBE_DEPTH"), out var parsedDepth) ? parsedDepth : 2;
        var layout = Environment.GetEnvironmentVariable("VEX_SHELL_PROBE_LAYOUT") ?? "instant";
        var gitMode = Environment.GetEnvironmentVariable("VEX_SHELL_PROBE_GIT") == "1";
        using var host = ShellTestHost.Create(width, height, scale, theme, layout, gitMode);
        var lines = new List<string> { $"== window {width}x{height} scale={scale} theme={theme} layout={layout} git={gitMode}" };
        void Describe(Element element, int depth)
        {
            var rect = element.GetBoundingClientRect();
            var css = element.ComputedStyle;
            var text = element.ElementChildren.Count == 0 ? element.TextContent : string.Empty;
            lines.Add(string.Create(CultureInfo.InvariantCulture, $"{new string(' ', depth * 2)}{element.GetType().Name.Replace("Element", string.Empty)} [{string.Join(" ", element.Classes)}] x={rect.X:F2} y={rect.Y:F2} w={rect.Width:F2} h={rect.Height:F2} fs={css?.FontSize} fw={css?.FontWeight} pl={css?.PaddingLeft} pr={css?.PaddingRight} pt={css?.PaddingTop} width={css?.Width} maxWidth={css?.MaxWidth} display={css?.Display} justify={css?.JustifyContent}{(text.Length > 0 ? " \"" + text[..Math.Min(text.Length, 20)] + "\"" : string.Empty)}"));
            if (depth >= depthLimit) return;
            foreach (var child in element.ElementChildren) Describe(child, depth + 1);
        }
        foreach (var anchor in anchors)
        {
            var found = host.Root.RootElement.CollectByClass(anchor);
            lines.Add($"== anchor {anchor} count={found.Count}");
            foreach (var item in found.Take(3)) Describe(item, 0);
        }
        File.WriteAllLines(output, lines);
    }
}
