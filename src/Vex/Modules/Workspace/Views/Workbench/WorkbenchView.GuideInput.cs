using System.Linq;
using AwAUI.Platform;
using AwAUI.UI;

namespace Vex.Modules.Workspace.Views.Workbench;

public sealed partial class WorkbenchView
{
    private void GuidePointerDown(PointerEvent e)
    {
        _blockedGuideClick = false;
        if (!Vm.IsGuiding) return;
        for (var node = e.Target as Element; node is not null; node = node.Parent)
        {
            if (node.Classes.Contains("guide-card")) return;
            if (Vm.GuideMode == "live" && e.Button == PointerButtons.Left && _guideControl is { } control && node.Classes.Contains(control))
            {
                if (node.Classes.Contains("type-add")) break;
                _guideActivated = true;
                return;
            }
        }
        e.StopPropagation();
        e.PreventDefault();
        _blockedGuideClick = true;
        Root?.RootElement.SetPointerCapture(e.PointerId);
        if (_guideHint.Peek() is { } key) ShowToast(Vm.T(Lang.WorkbenchView.GuideGateWrongFormat, T(key)));
    }

    private void GuidePointerUp(PointerEvent e)
    {
        if (!_blockedGuideClick) return;
        _blockedGuideClick = false;
        Root?.RootElement.ReleasePointerCapture(e.PointerId);
        e.PreventDefault();
        e.StopPropagation();
    }

    private bool GuideKey(KeyEvent e)
    {
        if (Root is not { } root || FindByClass(root.RootElement, "guide-card") is not { } card) return false;
        if (e.Key == "Escape" || e.PhysicalKey == PhysicalKey.F6 && Vm.IsPresenting)
        {
            if (Vm.IsPresenting) { _guideActivated = true; Vm.ExitPresentation(); }
            else Vm.ExitGuide();
        }
        else if (e.Key == "Tab")
        {
            var items = root.FocusManager.GetTabOrder(card).ToList();
            if (_guideControl is { } control && FindByClass(root.RootElement, control) is { } target)
                items.Add(target);
            var index = items.IndexOf(root.FocusManager.FocusedElement!);
            var backwards = e.Modifiers.HasFlag(KeyModifiers.Shift);
            if (items.Count > 0)
                items[index < 0 ? (backwards ? items.Count - 1 : 0) : (index + (backwards ? -1 : 1) + items.Count) % items.Count].Focus();
        }
        else if (e.Key is "Enter" or " ")
        {
            for (var node = root.FocusManager.FocusedElement; node is not null; node = node.Parent)
            {
                if (node == card) return false;
                if (_guideControl is { } control && node.Classes.Contains(control))
                {
                    _guideActivated = true;
                    return false;
                }
            }
        }
        else if (e.PhysicalKey == PhysicalKey.F6 && Vm.GuideStep == 4 && Vm.GuideMode == "live")
        {
            Vm.PresentDocument();
            WaitForPresentationExit();
        }
        e.PreventDefault();
        e.StopPropagation();
        return true;
    }
}
