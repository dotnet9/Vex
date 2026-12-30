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
using Vex.Services;

namespace Vex.Modules.Workspace.Views.Workbench;

public sealed partial class AiWindowView
{
    public WorkbenchViewModel Vm { get; set; } = null!;
    public Action? OpenSettingsRequested { get; set; }
    public Action? CloseRequested { get; set; }
    public string ThemeAttr { get; set; } = "light";
    public string PaletteAttr { get; set; } = "teal";
    public string CustomStyle { get; set; } = string.Empty;

    private readonly State<string> _input = new(string.Empty);
    private readonly State<bool> _modelMenu = new(false);
    private readonly State<bool> _modeMenu = new(false);
    private readonly State<bool> _keyRevealed = new(false);
    private readonly State<string> _probeText = new(string.Empty);
    private readonly Dictionary<string, DocumentMarkdownPipeline?> _pipelines = [];
    private AwAUI.Css.Cascade.CascadeStyleSheet? _typographySheet;
    private Ref<Element> _inputRef = new();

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

    private void ApplyTypographyStylesheet()
    {
        if (Root is not { } root || root.Pipeline is not RenderPipeline pipeline) return;
        if (_typographySheet is not null)
        {
            pipeline.RemoveStyleSheet(_typographySheet);
            _typographySheet = null;
        }
        var css = Vm.TypographyService.BuildBlockCss(Vm.TypographyKey);
        if (css.Length == 0) return;
        _typographySheet = pipeline.AddStyleSheet(css, "vex-ai-typography-" + Vm.TypographyKey);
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
        ApplyTypographyStylesheet();
        Vm.Ai.Changed += OnAiChanged;
        Vm.Ai.CatalogChanged += OnAiChanged;
        if (Root is { } root)
        {
            root.Input.PreviewKeyDown += OnInputKeyDown;
            var dispatcher = root.Host?.Dispatcher;
            dispatcher?.Post(() => ImeDiagnostics.LogSnapshot("ai-open", force: true));
            ScheduleImeSnapshot(TimeSpan.FromSeconds(5));
            ScheduleImeSnapshot(TimeSpan.FromSeconds(15));
        }
        Invalidate();
    }

    private void ScheduleImeSnapshot(TimeSpan delay)
    {
        var timer = new System.Threading.Timer(
            _ => RunOnUi(() => ImeDiagnostics.LogSnapshot("ai-open-later")),
            null,
            (long)delay.TotalMilliseconds,
            System.Threading.Timeout.Infinite);
        _imeTimers.Add(timer);
    }

    private readonly List<System.Threading.Timer> _imeTimers = [];

    private void DisposeImeTimers()
    {
        foreach (var timer in _imeTimers) timer.Dispose();
        _imeTimers.Clear();
    }

    protected override void OnUnmount()
    {
        DisposeImeTimers();
        Vm.Ai.Changed -= OnAiChanged;
        Vm.Ai.CatalogChanged -= OnAiChanged;
        if (Root is { } root) root.Input.PreviewKeyDown -= OnInputKeyDown;
        if (_typographySheet is not null && Root is { } root2 && root2.Pipeline is RenderPipeline pipeline)
        {
            pipeline.RemoveStyleSheet(_typographySheet);
            _typographySheet = null;
        }
        ClearPipelines();
    }

    private void OnInputKeyDown(KeyEvent e)
    {
        if (e.Target == _inputRef.Current) ImeDiagnostics.LogSnapshot("ai-input");
        if (e.Key != "Enter" || e.Target != _inputRef.Current) return;
        if (e.Modifiers.HasFlag(AwAUI.Platform.KeyModifiers.Shift)) return;
        e.StopPropagation();
        e.PreventDefault();
        Send();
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

    internal void SetInput(string value) => _input.Value = value;

    private async void Send()
    {
        var text = _input.Peek();
        _input.Value = string.Empty;
        try
        {
            await Vm.Ai.SendAsync(text);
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

    private void ToggleModelMenu()
    {
        if (!Vm.Ai.Providers.Any(p => p.Models.Any(m => m.Enabled)))
        {
            OpenAiSettings();
            return;
        }
        _modeMenu.Value = false;
        _modelMenu.Value = !_modelMenu.Peek();
    }

    private void ToggleModeMenu()
    {
        _modelMenu.Value = false;
        _modeMenu.Value = !_modeMenu.Peek();
    }

    private void PickMode(AiPermissionMode mode)
    {
        Vm.Ai.SetPermissionMode(mode);
        _modeMenu.Value = false;
        Invalidate();
    }

    private void TogglePlanMode()
    {
        Vm.Ai.SetPermissionMode(Vm.Ai.PermissionMode == AiPermissionMode.Plan ? AiPermissionMode.Auto : AiPermissionMode.Plan);
        _modeMenu.Value = false;
        Invalidate();
    }

    private static readonly (string Key, AiPermissionMode Value)[] ModeTable = new (string, AiPermissionMode)[]
    {
        ("ModePlan", AiPermissionMode.Plan),
        ("ModeConfirm", AiPermissionMode.ConfirmEach),
        ("ModeAuto", AiPermissionMode.Auto),
        ("ModeFull", AiPermissionMode.FullAccess)
    };

    private (string Key, AiPermissionMode Value)[] ModeChoices() => ModeTable;

    private string ModeNameKey(AiPermissionMode mode)
    {
        return mode switch
        {
            AiPermissionMode.Plan => Lang.AiWindow.ModePlan,
            AiPermissionMode.ConfirmEach => Lang.AiWindow.ModeConfirm,
            AiPermissionMode.FullAccess => Lang.AiWindow.ModeFull,
            _ => Lang.AiWindow.ModeAuto
        };
    }

    private string ModeDescKey(AiPermissionMode mode)
    {
        return mode switch
        {
            AiPermissionMode.Plan => Lang.AiWindow.ModePlanDesc,
            AiPermissionMode.ConfirmEach => Lang.AiWindow.ModeConfirmDesc,
            AiPermissionMode.FullAccess => Lang.AiWindow.ModeFullDesc,
            _ => Lang.AiWindow.ModeAutoDesc
        };
    }

    private string ModeNameKey() => ModeNameKey(Vm.Ai.PermissionMode);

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
