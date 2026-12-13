using Avalonia;
using Avalonia.Controls;
using Avalonia.Input.Platform;
using CodeWF.Avalonia.Markdown.Rendering;
using Avalonia.Media;

namespace Vex.Modules.Workspace.Views;

public static class TableTools
{
        private static Button TableTool(string labelKey)
    {
        var button = new Button { Classes = { "md-table-tool" } };
        button.ContentTemplate = new Avalonia.Controls.Templates.FuncDataTemplate<string>((text, _) =>
            new TextBlock { Text = text, LineHeight = 14.4 });
        if (new CodeWF.Avalonia.Lang.MarkupExtensions.I18nBinding(labelKey).ProvideValue(null!) is Avalonia.Data.BindingBase binding)
            button.Bind(Button.ContentProperty, binding);
        return button;
    }

    public static Control Create(MarkdownTableData data)
    {
        
        
        var copy = TableTool(VexL.TableCopyMarkdown);
        var csv = TableTool(VexL.TableDownloadCsv);
        var preview = TableTool(VexL.TablePreview);
        copy.Click += async (_, _) =>
        {
            var markdown = ToMarkdown(data.Rows, data.HasHeader);
            if (Application.Current?.ApplicationLifetime is Avalonia.Controls.ApplicationLifetimes.IClassicDesktopStyleApplicationLifetime { MainWindow.Clipboard: { } clipboard })
                await clipboard.SetTextAsync(markdown);
        };
        csv.Click += async (_, _) =>
        {
            var csvText = ToCsv(data.Rows);
            if (TopLevel.GetTopLevel(csv) is { } top)
            {
                var file = await top.StorageProvider.SaveFilePickerAsync(new Avalonia.Platform.Storage.FilePickerSaveOptions
                {
                    SuggestedFileName = "table.csv",
                    FileTypeChoices = [new Avalonia.Platform.Storage.FilePickerFileType("CSV") { Patterns = ["*.csv"] }],
                });
                if (file is not null)
                {
                    await using var stream = await file.OpenWriteAsync();
                    stream.SetLength(0);
                    await using var writer = new System.IO.StreamWriter(stream, System.Text.Encoding.UTF8);
                    await writer.WriteAsync(csvText);
                }
            }
        };
        preview.Click += (_, _) => _ = TablePreviewView.Show(data.Rows, preview, data.HasHeader);
        
        return new StackPanel
        {
            Orientation = Avalonia.Layout.Orientation.Horizontal,
            Spacing = 2,
            Margin = new Thickness(0, 0, 0, 4),
            HorizontalAlignment = Avalonia.Layout.HorizontalAlignment.Right,
            Children = { copy, csv, preview },
        };
    }

    public static string ToMarkdown(IReadOnlyList<IReadOnlyList<string>> rows, bool hasHeader = true)
    {
        if (rows.Count == 0) return string.Empty;
        var width = rows.Max(row => row.Count);
        var padded = rows.Select(row => Enumerable.Range(0, width).Select(i => i < row.Count ? EscapeCell(row[i]) : "").ToArray()).ToArray();
        var lines = new List<string>
        {
            "| " + string.Join(" | ", (hasHeader ? padded[0] : Enumerable.Repeat("", width))) + " |",
            "| " + string.Join(" | ", padded[0].Select(_ => "---")) + " |",
        };
        for (var i = hasHeader ? 1 : 0; i < padded.Length; i++) lines.Add("| " + string.Join(" | ", padded[i]) + " |");
        return string.Join("\n", lines);
    }

    private static string EscapeCell(string text) => text.Replace("\\", "\\\\").Replace("|", "\\|").ReplaceLineEndings("<br>");

    public static string ToCsv(IReadOnlyList<IReadOnlyList<string>> rows)
    {
        return string.Join("\n", rows.Select(row => string.Join(",",
            row.Select(cell => cell.Contains(',') || cell.Contains('"') || cell.Contains('\n') || cell.Contains('\r')
                ? "\"" + cell.Replace("\"", "\"\"") + "\"" : cell))));
    }

}
