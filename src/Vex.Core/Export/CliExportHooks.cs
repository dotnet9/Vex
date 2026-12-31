using System;
using Vex.Export;

namespace Vex.Core.Export;

public static class CliExportHooks
{
    public static Action? EnableHighlighting { get; set; }
    public static Func<string?, MarkdownExportStyle?>? ResolveStyle { get; set; }
    public static Func<string?, object?>? ResolveMarkdownStyle { get; set; }
    public static Func<string?, bool, string?>? ExportCss { get; set; }
}
