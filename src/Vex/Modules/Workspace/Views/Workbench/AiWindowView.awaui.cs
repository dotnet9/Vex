using System;
using System.Collections.Generic;
using System.Linq;
using AwA.Arc;
using AwAUI;
using AwAUI.Mvvm;
using AwAUI.UI;
using StreamMark.AwAUI;
using StreamMark.AwAUI.Extensions;
using StreamMark.AwAUI.Rendering;
using StreamMark.Mermaid;
using CodeWF.Toolkit.EventBus;
using Vex.Core.Ai;
using Vex.Core.Messaging;
using Vex.Modules.Workspace.Services;
using Vex.Modules.Workspace.ViewModels;

namespace Vex.Modules.Workspace.Views.Workbench;

public sealed partial class AiWindowView
{
    public WorkbenchViewModel Vm { get; set; } = null!;
    public Action? OpenSettingsRequested { get; set; }
    public Action? CloseRequested { get; set; }
    public string ThemeAttr { get; set; } = "light";
    public string PaletteAttr { get; set; } = "teal";
    public string CustomStyle { get; set; } = string.Empty;

    private readonly State<AiContextMode> _context = new(AiContextMode.Document);
    private readonly State<string> _input = new(string.Empty);
    private readonly State<bool> _modelMenu = new(false);
    private readonly State<bool> _keyRevealed = new(false);
    private readonly State<string> _probeText = new(string.Empty);
    private readonly Dictionary<string, DocumentMarkdownPipeline?> _pipelines = [];
    private static readonly AiContextMode[] ContextChoices = [AiContextMode.Selection, AiContextMode.Document, AiContextMode.None];
    private static readonly string[] QuickKinds = ["polish", "translate", "continue", "summarize"];

    private string T(string key) => Vm.T(key);

    private Window? CurrentWindow => Root?.Host?.TopLevel;

    private void CloseWindow() => CloseRequested?.Invoke();

    public void ApplyTheme(string theme, string palette, string customStyle)
    {
        ThemeAttr = theme;
        PaletteAttr = palette;
        CustomStyle = customStyle;
        ApplyThemeAttributes();
    }

    private void ApplyThemeAttributes()
    {
        if (Root is not { } root) return;
        root.RootElement.SetAttributeOverride("data-theme", ThemeAttr);
        root.RootElement.SetAttributeOverride("data-palette", PaletteAttr);
        root.RootElement.SetAttributeOverride("style", CustomStyle);
    }

    private void OnTitlebarPointerDown(PointerEvent e)
    {
        if (e.Button != AwAUI.Platform.PointerButtons.Left) return;
        for (var target = e.Target; target is not null; target = target.Parent)
        {
            if (target.GetAttribute("class")?.Contains("ai-titlebar-close") == true) return;
        }
        CurrentWindow?.BeginDragMove();
    }

    protected override void OnMount()
    {
        ApplyThemeAttributes();
        Vm.Ai.Changed += OnAiChanged;
        Vm.Ai.CatalogChanged += OnAiChanged;
        Invalidate();
    }

    protected override void OnUnmount()
    {
        Vm.Ai.Changed -= OnAiChanged;
        Vm.Ai.CatalogChanged -= OnAiChanged;
        ClearPipelines();
    }

    private void OnAiChanged()
    {
        RunOnUi(Invalidate);
    }

    private void RunOnUi(Action action)
    {
        var dispatcher = Root?.Host?.Dispatcher;
        if (dispatcher is null)
        {
            action();
            return;
        }
        dispatcher.Post(action);
    }

    private DocumentMarkdownPipeline? PipelineFor(string id)
    {
        if (_pipelines.TryGetValue(id, out var pipeline)) return pipeline;
        DocumentMarkdownPipeline? created = null;
        try
        {
            created = new DocumentMarkdownPipeline();
        }
        catch (Exception error)
        {
            CodeWF.Toolkit.Logging.Logger.Warn($"[AiWindow.Pipeline] {error.Message}", error);
        }
        _pipelines[id] = created;
        return created;
    }

    private void ClearPipelines()
    {
        foreach (var pipeline in _pipelines.Values) pipeline?.Dispose();
        _pipelines.Clear();
    }

    private string ContextChipClass(AiContextMode mode) => _context.Value == mode ? "ai-chip on" : "ai-chip";

    private string ContextLabelKey(AiContextMode mode)
    {
        return mode switch
        {
            AiContextMode.Selection => Lang.AiWindow.ContextSelection,
            AiContextMode.Document => Lang.AiWindow.ContextDocument,
            _ => Lang.AiWindow.ContextNone
        };
    }

    private void SetContext(AiContextMode mode) => _context.Value = mode;

    private string QuickLabel(string kind)
    {
        return kind switch
        {
            "polish" => T(Lang.AiWindow.QuickPolish),
            "translate" => T(Lang.AiWindow.QuickTranslate),
            "continue" => T(Lang.AiWindow.QuickContinue),
            "summarize" => T(Lang.AiWindow.QuickSummarize),
            _ => kind
        };
    }

    private async void RunQuick(string kind)
    {
        try
        {
            await Vm.Ai.RunQuickActionAsync(kind, _context.Peek());
        }
        catch (Exception error)
        {
            CodeWF.Toolkit.Logging.Logger.Warn($"[AiWindow.Quick] {error.Message}", error);
        }
    }

    internal void SetInput(string value) => _input.Value = value;

    private async void Send()
    {
        var text = _input.Peek();
        _input.Value = string.Empty;
        try
        {
            await Vm.Ai.SendAsync(text, _context.Peek());
        }
        catch (Exception error)
        {
            CodeWF.Toolkit.Logging.Logger.Warn($"[AiWindow.Send] {error.Message}", error);
        }
    }

    private void StopStream() => Vm.Ai.Stop();

    private void ClearChat()
    {
        Vm.Ai.ClearConversation();
        ClearPipelines();
        Invalidate();
    }

    private void CopyResult(string text)
    {
        var clipboard = Root?.Input?.Clipboard;
        if (clipboard is null) return;
        _ = clipboard.SetTextAsync(text);
        Vm.SetStatus(T(Lang.AiWindow.CopiedStatus));
    }

    private void ReplaceSelection(string text)
    {
        if (!Vm.Ai.ReplaceSelectionWith(text)) Vm.SetStatus(T(Lang.AiWindow.NoSelection));
    }

    private void InsertResult(string text) => Vm.Ai.InsertAtDocumentEnd(text);

    private string ActionLabel(string kind)
    {
        var action = AiViewModel.KnownActions.FirstOrDefault(item => item.Kind == kind);
        return action is null ? kind : T(action.Label);
    }

    private void ExecuteOp(string kind)
    {
        if (!Vm.Ai.ExecuteAction(kind)) return;
        Vm.SetStatus(T(Lang.AiWindow.OpDonePrefix) + " " + ActionLabel(kind));
    }

    private void ToggleModelMenu() => _modelMenu.Value = !_modelMenu.Peek();

    private void PickModel(AiProvider provider, AiModelOption model)
    {
        Vm.Ai.Activate(provider.Id, model.Id);
        _modelMenu.Value = false;
        Invalidate();
    }

    private string ActiveModelLabel()
    {
        var provider = Vm.Ai.ActiveProvider();
        var model = Vm.Ai.ActiveModel();
        return provider is not null && model is not null ? provider.Name + " · " + model.Name : T(Lang.AiWindow.NoModels);
    }

    private IEnumerable<(AiProvider Provider, AiModelOption Model)> PickableModels()
    {
        return Vm.Ai.Providers
            .Where(provider => provider.Models.Any(model => model.Enabled))
            .SelectMany(provider => provider.Models.Where(model => model.Enabled), (provider, model) => (provider, model));
    }

    private void OpenAiSettings() => OpenSettingsRequested?.Invoke();

    private void OnBubbleLinkClicked(LinkClickedEventArgs args)
    {
        args.Handled = true;
        Vm.OpenMarkdownLink(args.Url, args.Text, args.RequiresConfirmation, Vm.FilePath);
    }
}
