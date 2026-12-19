using System;
using System.Collections.Generic;
using System.ComponentModel;
using System.Linq;
using AwAUI;
using AwA.Arc;
using StreamMark.AwAUI;
using StreamMark.AwAUI.Extensions;
using System.Threading.Tasks;
using AwAUI.Mvvm;
using AwAUI.UI;
using Vex.Modules.Workspace.ViewModels;
using Vex.Modules.Workspace.Services;
using StreamMark.AwAUI.Rendering;
using StreamMark.Mermaid;
using CodeWF.Toolkit.EventBus;
using Vex.Core.Messaging;

namespace Vex.Modules.Workspace.Views.Workbench;

public sealed partial class InstantPane
{
    public WorkbenchViewModel Vm { get; set; } = null!;

    public bool Reader { get; set; }
    public int LanguageVersion { get; set; }
    private readonly State<DocumentTable?> _table = new((DocumentTable?)null);

    private string BodyStyle()
    {
        var theme = Vm.TypographyService.Find(Vm.TypographyKey);
        var accent = Vm.ThemeService.IsDark ? theme?.DarkColor : theme?.LightColor;
        var decoration = Vm.TypographyService.Decoration(Vm.TypographyKey, Vm.ThemeService.IsDark);
        return FormattableString.Invariant($"font-size:{_size.Value}px;line-height:{_leading.Value}px;--type-decoration:{decoration};--typography-accent:{accent};");
    }
    private DocumentMarkdownPipeline Pipeline { get; } = new();
    private readonly Ref<Element> _scroll = new();
    private readonly State<double> _size = new(16);
    private readonly State<double> _leading = new(30);

    private readonly State<int> _activeIndex = new(-1);
    private readonly State<string> _draft = new(string.Empty);
    private InstantEditSession? _edit;
    private bool _typing;
    private IReadOnlyList<InstantBlock> _blocks = Array.Empty<InstantBlock>();
    private int _blocksVersion = -1;

    protected override void OnMount()
    {
        ApplyTypography();
        Pipeline.Update(Vm.FilePath);
        Vm.PropertyChanged += OnVmPropertyChanged;
        Vm.ThemeService.ThemeChanged += RefreshTypography;
        Vm.OutlineNavigated += ScrollToHeading;
        Vm.InlineStyleApplied += SelectStyledText;
        EventBus.Default.Subscribe(this);
        Invalidate();
    }

    protected override void OnUnmount()
    {
        Vm.PropertyChanged -= OnVmPropertyChanged;
        Vm.ThemeService.ThemeChanged -= RefreshTypography;
        Vm.OutlineNavigated -= ScrollToHeading;
        Vm.InlineStyleApplied -= SelectStyledText;
        Pipeline.Dispose();
        EventBus.Default.Unsubscribe(this);
    }

    private void PreviewTable(DocumentTable table) => _table.Value = table;

    private readonly State<Vex.Modules.Workspace.ViewModels.InstantBlock?> _blockMenu = new((Vex.Modules.Workspace.ViewModels.InstantBlock?)null);
    private readonly State<float> _blockMenuX = new(0f);
    private readonly State<float> _blockMenuY = new(0f);

    private void OnBlockPointerDown(PointerEvent e, Vex.Modules.Workspace.ViewModels.InstantBlock block)
    {
        if (e.Button != AwAUI.Platform.PointerButtons.Right) return;
        e.PreventDefault();
        e.StopPropagation();
        _blockMenuX.Value = Math.Max(8f, Math.Min(e.Position.X, Root?.ViewportSize.Width ?? e.Position.X) - 220f);
        _blockMenuY.Value = Math.Max(8f, e.Position.Y - 100f);
        _blockMenu.Value = block;
    }

    private void CloseBlockMenu() => _blockMenu.Value = null;

    private void ReplaceBlockRange(Vex.Modules.Workspace.ViewModels.InstantBlock block, string replacement)
    {
        var current = Vm.Markdown;
        if (block.Start < 0 || block.End > current.Length || block.Start >= block.End) return;
        Vm.Markdown = current[..block.Start] + replacement + current[block.End..];
    }

    private void ApplyTableAction(Vex.Modules.Workspace.ViewModels.InstantBlock block, int row, int column, TableAction action)
    {
        var gridBlock = Blocks().FirstOrDefault(candidate => candidate.Index == block.Index);
        if (gridBlock?.Table is not { } source) return;
        var mutation = DocumentTableOperations.Apply(source, action, row, column);
        if (mutation is null) return;
        var serialized = DocumentTableOperations.Serialize(
            new DocumentTable(source.Markdown, mutation.Rows, mutation.ColumnStyles));
        ReplaceBlockRange(gridBlock, serialized);
    }

    private void ConvertBlock(Vex.Modules.Workspace.ViewModels.InstantBlock block, string kind)
    {
        CloseBlockMenu();
        var fresh = Blocks().FirstOrDefault(candidate => candidate.Index == block.Index);
        if (fresh is null) return;
        ReplaceBlockRange(fresh, ConvertBlockRaw(fresh, kind));
    }

    private static string ConvertBlockRaw(Vex.Modules.Workspace.ViewModels.InstantBlock block, string kind)
    {
        var lines = block.Raw.Replace("\r\n", "\n").Split('\n');
        var content = lines.Select(line => System.Text.RegularExpressions.Regex
            .Replace(line, "^\\s*(?:#{1,6}\\s+|>\\s?|(?:[-+*]|\\d+[.)])\\s+(?:\\[[ xX]\\]\\s*)?)", "")).ToArray();
        if (kind.StartsWith("heading", StringComparison.Ordinal))
        {
            return new string('#', kind[^1] - '0') + " " + string.Join(" ", content).Trim();
        }
        if (kind == "paragraph")
        {
            return string.Join("\n", content);
        }
        return string.Join("\n", content.Select((line, index) => kind switch
        {
            "quote" => "> " + line,
            "list" => "- " + line,
            "ordered" => $"{index + 1}. " + line,
            "task" => "- [ ] " + line,
            _ => line,
        }));
    }

    private async void CopyBlock(Vex.Modules.Workspace.ViewModels.InstantBlock block)
    {
        CloseBlockMenu();
        if (Root?.Host?.Window.Clipboard is not { } clipboard) return;
        try
        {
            await clipboard.SetTextAsync(block.Raw);
            Vm.SetStatus(Vm.T(VexL.WorkbenchCopied));
        }
        catch (Exception error)
        {
            CodeWF.Toolkit.Logging.Logger.Warn($"[InstantPane] {error}", error);
        }
    }

    private void DeleteBlock(Vex.Modules.Workspace.ViewModels.InstantBlock block)
    {
        CloseBlockMenu();
        var current = Vm.Markdown;
        if (block.Start < 0 || block.End > current.Length || block.Start > block.End) return;
        var replacement = string.Empty;
        if (block.End < current.Length && current[block.End] == '\n')
        {
            replacement = "\n";
        }
        Vm.Markdown = current[..block.Start] + replacement + current[(block.End + 1)..];
    }
    private void CloseTable() => _table.Value = null;

    [CodeWF.Toolkit.EventBus.EventHandler]
    private void Handle(NavigateToLineCommand command)
    {
        var text = Vm.Markdown;
        var offset = 0;
        for (var i = 1; i < command.Line; i++)
        {
            var end = text.IndexOf('\n', offset);
            if (end < 0) break;
            offset = end + 1;
        }
        RevealBlock(offset, ScrollAlignment.Nearest);
    }

    private void RefreshTypography()
    {
        ApplyTypography();
        Invalidate();
    }

    private void ApplyTypography()
    {
        var (size, leading) = Vm.TypographyService.ReadingMetrics(Vm.TypographyKey, Vm.ThemeService.Density);
        if (Reader) size *= Vm.ReadingZoom / 100;
        Reactive.Batch(() =>
        {
            _size.Value = size;
            _leading.Value = size * leading;
        });
    }

    private void OnBlockLinkClicked(LinkClickedEventArgs args)
    {
        if (string.IsNullOrWhiteSpace(args.Url)) return;
        args.Handled = true;
        Vm.OpenMarkdownLink(args.Url);
    }

    private void OnMarkdownReady(Markdown markdown)
    {
        if (markdown.View is { } view)
        {
            view.Theme = Vm.TypographyService.ReadingTheme(Vm.TypographyKey, Vm.ThemeService.IsDark);
        }
    }

    private void ScrollToHeading(int offset) => RevealBlock(offset, ScrollAlignment.Start);

    private void RevealBlock(int offset, ScrollAlignment alignment)
    {
        if (_scroll.Current is not { } scroll) return;
        var heading = Blocks().FirstOrDefault(block => block.Start <= offset && block.End >= offset);
        if (heading is not null && heading.Index < scroll.Children.Count)
        {
            _ = scroll.ScrollController.ScrollIntoView(scroll.Children[heading.Index], alignment);
        }
    }

    private void OnVmPropertyChanged(object? sender, PropertyChangedEventArgs e)
    {
        if (e.PropertyName == nameof(WorkbenchViewModel.CurrentMatch))
            Root?.RequestAfterLayout(RevealFindMatch);
        if (e.PropertyName == nameof(WorkbenchViewModel.FilePath))
        {
            Pipeline.Update(Vm.FilePath);
            Invalidate();
        }
        if (e.PropertyName is nameof(WorkbenchViewModel.TypographyKey) or nameof(WorkbenchViewModel.ReadingZoom) or nameof(WorkbenchViewModel.TypographyThemes))
        {
            ApplyTypography();
            Invalidate();
        }
        if (!_typing && e.PropertyName == nameof(WorkbenchViewModel.MapVersion))
        {
            _table.Value = null;
            if (_edit is not null || _activeIndex.Peek() >= 0)
            {
                ResetEditor();
            }
            Invalidate();
        }
    }

    private Element? _located;

    private void RevealFindMatch()
    {
        _located?.SetAttributeOverride("data-located", null);
        _located = null;
        if (!Vm.FindBarVisible || Vm.CurrentMatch is not { } match || _scroll.Current is not { } scroll) return;
        var block = Blocks().FirstOrDefault(item => item.Start <= match.Start && item.End >= match.Start);
        if (block is null || block.Index >= scroll.Children.Count) return;
        _located = scroll.Children[block.Index];
        _located.SetAttributeOverride("data-located", "true");
        _ = scroll.ScrollController.ScrollIntoView(_located, ScrollAlignment.Center);
    }

    private IReadOnlyList<InstantBlock> Blocks()
    {
        var version = Vm.MapVersion;
        if (_edit is null && _blocksVersion != version)
        {
            _blocks = Vm.InstantBlocks();
            _blocksVersion = version;
        }
        return _blocks;
    }

    private bool IsFrontMatterBlock(InstantBlock block) =>
        block.Index == 0
        && Vm.FrontMatterEntries.Count > 0
        && block.Raw.TrimStart().StartsWith("---", StringComparison.Ordinal);

    private string BlockClass(InstantBlock block) => block.Kind switch
    {
        "heading" => "instant-block instant-block-heading",
        "code" => "instant-block instant-block-code",
        "quote" or "alert" => "instant-block instant-block-quote",
        _ => "instant-block",
    };

    private void ResetEditor()
    {
        _edit = null;
        Reactive.Batch(() =>
        {
            _activeIndex.Value = -1;
            _draft.Value = string.Empty;
        });
    }

    private void StartEdit(InstantBlock block)
    {
        if (Reader) return;
        if (_activeIndex.Peek() == block.Index) return;
        var start = _edit?.Translate(block.Start, Vm.Markdown.Length) ?? block.Start;
        _blocksVersion = -1;
        _blocks = Vm.InstantBlocks();
        var current = _blocks.FirstOrDefault(candidate => candidate.Start == start);
        if (current is null)
        {
            ResetEditor();
            return;
        }
        _edit = new InstantEditSession(Vm.Markdown, current.Start, current.End);
        Reactive.Batch(() =>
        {
            _draft.Value = current.Raw;
            _activeIndex.Value = current.Index;
        });
        Root?.RequestAfterLayout(FocusDraft);
    }

    private void FocusDraft() => DraftInput()?.Focus();

    private void SelectStyledText(int start, int length)
    {
        if (Reader) return;
        var block = Blocks().FirstOrDefault(item => item.Start <= start && item.End >= start + length);
        if (block is null || block.Index < 0) return;
        StartEdit(block);
        Root?.RequestAfterLayout(() =>
        {
            if (DraftInput() is not { } input || _edit?.Start != block.Start) return;
            input.Focus();
            input.SetSelectionRange(start - block.Start, start - block.Start + length);
        });
    }

    private InputElement? DraftInput()
    {
        if (Reader || _scroll.Current is not { } scroll) return null;
        foreach (var child in scroll.Children)
        {
            if (child.Classes.Contains("editing") || child.Classes.Contains("empty-block"))
                return FindInput(child);
        }
        return null;
    }

    private static InputElement? FindInput(Element container)
    {
        if (container is InputElement input) return input;
        foreach (var child in container.Children)
        {
            if (FindInput(child) is { } nested) return nested;
        }
        return null;
    }

    [CodeWF.Toolkit.EventBus.EventHandler]
    private void Handle(EditorSelectionQuery query)
    {
        if (query.Owner is not null && query.Owner != Vm) return;
        if (DraftInput() is not { } input) return;
        var start = (_edit?.Start ?? 0) + input.SelectionStart;
        query.Result = new EditorSelectionInfo(input.SelectedText, start, input.SelectionEnd - input.SelectionStart);
    }

    private void OnDraftInput(string value)
    {
        _edit ??= new InstantEditSession(Vm.Markdown, 0, Vm.Markdown.Length);
        _typing = true;
        try
        {
            if (value.Length > 0 && value[^1] == '/' && (value.Length == 1 || char.IsWhiteSpace(value[^2])))
            {
                OpenSlashMenu(value.Length);
            }
            else if (_slashVisible.Peek())
            {
                _slashQuery.Value = value[_slashInsertOffset..];
            }
            _draft.Value = value;
            Vm.Markdown = _edit.Update(value);
        }
        finally
        {
            _typing = false;
        }
    }

    private readonly State<bool> _slashVisible = new(false);
    private readonly State<string> _slashQuery = new(string.Empty);
    private int _slashInsertOffset;

    private async Task HandleImagePasteAsync()
    {
        if (Vm.ImagePasteMode == "skip") return;
        var clipboard = Root?.Input?.Clipboard;
        if (clipboard is null) return;
        try
        {
            var text = await clipboard.GetTextAsync();
            if (!string.IsNullOrWhiteSpace(text)) return;
            var image = await clipboard.GetImageAsync();
            if (image is null) return;
            var bytes = AwAUI.Imaging.PngCodec.Encode(image);
            if (Vm.ImagePasteMode == "file" && Vm.HasPath)
            {
                var relative = await Vm.SaveImageAttachmentAsync(bytes);
                if (relative is not null)
                {
                    AppendToDocument("![](" + relative + ")");
                    return;
                }
            }
            AppendToDocument("![](data:image/png;base64," + Convert.ToBase64String(bytes) + ")");
        }
        catch (Exception error)
        {
            CodeWF.Toolkit.Logging.Logger.Warn($"[ImagePaste] {error}", error);
        }
    }

    private void AppendToDocument(string markdown)
    {
        var current = Vm.Markdown;
        Vm.Markdown = current.Length == 0 ? markdown : current.TrimEnd() + "\n\n" + markdown + "\n";
    }

    private void OnEditorKeyDown(KeyEvent e)
    {
        if ((e.Key == "V" || e.Key == "v") && e.Modifiers.HasFlag(AwAUI.Platform.KeyModifiers.Control))
        {
            _ = HandleImagePasteAsync();
        }
        if (_slashVisible.Peek())
        {
            if (e.Key == "Escape")
            {
                CloseSlashMenu();
                e.PreventDefault();
                return;
            }
            if (e.Key == "Enter" && !e.Modifiers.HasFlag(AwAUI.Platform.KeyModifiers.Control))
            {
                ApplySlash();
                e.PreventDefault();
                return;
            }
        }
        if (_slashVisible.Peek())
        {
            if (e.Key is "ArrowDown") { MoveSlashIndex(1); e.PreventDefault(); return; }
            if (e.Key is "ArrowUp") { MoveSlashIndex(-1); e.PreventDefault(); return; }
            if (e.Key == "Escape") { CloseSlashMenu(); e.PreventDefault(); return; }
            if (e.Key == "Enter" && !e.Modifiers.HasFlag(AwAUI.Platform.KeyModifiers.Control))
            {
                ApplySlash();
                e.PreventDefault();
                return;
            }
        }
        if (e.Key == "Enter" && e.Modifiers.HasFlag(AwAUI.Platform.KeyModifiers.Control))
        {
            ResetEditor();
            Invalidate();
            e.PreventDefault();
        }
        else if (e.Modifiers.HasFlag(AwAUI.Platform.KeyModifiers.Control) &&
                 e.Key is "b" or "B" or "i" or "I" && DraftInput() is { } input)
        {
            Vm.WrapSelection((_edit?.Start ?? 0) + input.SelectionStart,
                input.SelectionEnd - input.SelectionStart, e.Key is "b" or "B" ? "**" : "*");
            e.PreventDefault();
        }
        else if (e.Key == "Escape")
        {
            if (_edit is { } session) Vm.SetMarkdown(session.Original);
            ResetEditor();
            Invalidate();
            e.PreventDefault();
        }
    }

    private string T(string key) => Vm.T(key);

    private void OpenSlashMenu(int offset)
    {
        _slashInsertOffset = offset;
        _slashQuery.Value = string.Empty;
        _slashVisible.Value = true;
        Invalidate();
    }

    private void CloseSlashMenu()
    {
        _slashVisible.Value = false;
        _slashQuery.Value = string.Empty;
        Invalidate();
    }

    private void ApplySlash()
    {
        var items = FilteredSlashItems();
        if (_slashIndex >= items.Count) _slashIndex = 0;
        var insert = items.Count > 0 ? items[_slashIndex].Insert : string.Empty;
        CloseSlashMenu();
        if (insert.Length == 0) return;
        var value = _draft.Value;
        var caret = Math.Min(_slashInsertOffset, value.Length);
        _draft.Value = value[..caret] + insert + value[caret..];
        Vm.Markdown = _edit.Update(_draft.Value);
    }

    private int _slashIndex;

    private void MoveSlashIndex(int delta)
    {
        var items = FilteredSlashItems();
        if (items.Count == 0) return;
        _slashIndex = ((_slashIndex + delta) % items.Count + items.Count) % items.Count;
        Invalidate();
    }

    private System.Collections.Generic.IReadOnlyList<Vex.Core.Paste.SlashMenuItem> FilteredSlashItems()
    {
        var query = _slashQuery.Value;
        return query.Length == 0
            ? Vex.Core.Paste.SlashMenuItems.Default
            : Vex.Core.Paste.SlashMenuItems.Default.Where(item => item.Label.Contains(query, StringComparison.OrdinalIgnoreCase)).ToArray();
    }
}
