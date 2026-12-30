using System;
using System.Collections.Generic;
using AwAUI;
using AwAUI.Platform;
using AwAUI.UI;
using Vex.Modules.Workspace.ViewModels;

namespace Vex.Modules.Workspace.Views.Workbench;

public sealed partial class SettingsWindowView
{
    public WorkbenchViewModel Vm { get; set; } = null!;
    public Action? CloseRequested { get; set; }
    public Action? McpToggleRequested { get; set; }
    public Action? OpenAiAssistantRequested { get; set; }
    public Func<IReadOnlyList<Vex.Modules.Mcp.Services.McpAuditEntry>>? AuditProvider { get; set; }
    public string ThemeAttr { get; set; } = "light";
    public string PaletteAttr { get; set; } = "graphite";
    public string CustomStyle { get; set; } = string.Empty;

    private Window? CurrentWindow => Root?.Host?.TopLevel;

    private string T(string key) => Vm.T(key);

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

    private void OnWindowPointerDown(PointerEvent e)
    {
        if (e.Button != AwAUI.Platform.PointerButtons.Left) return;
        var inHead = false;
        for (var target = e.Target; target is not null; target = target.Parent)
        {
            var cls = target.GetAttribute("class") ?? string.Empty;
            if (cls.Contains("settings-close")) return;
            if (cls.Contains("settings-head"))
            {
                inHead = true;
                break;
            }
        }
        if (!inHead) return;
        CurrentWindow?.BeginDragMove();
    }

    private void OnPaneClosed() => CloseRequested?.Invoke();

    private void OnMcpToggle() => McpToggleRequested?.Invoke();

    private void OnOpenAiAssistant() => OpenAiAssistantRequested?.Invoke();

    private IReadOnlyList<Vex.Modules.Mcp.Services.McpAuditEntry> OnAudit()
        => AuditProvider is { } provider ? provider() : [];

    protected override void OnMount()
    {
        ApplyThemeAttributes();
        Vm.ThemeService.ThemeChanged += OnThemeChanged;
        Invalidate();
    }

    protected override void OnUnmount()
    {
        Vm.ThemeService.ThemeChanged -= OnThemeChanged;
    }

    private void OnThemeChanged()
    {
        var theme = Vm.ThemeService;
        ApplyTheme(theme.Theme, theme.Palette, theme.CurrentCustom?.Colors(theme.IsDark).Styles() ?? string.Empty);
    }
}
