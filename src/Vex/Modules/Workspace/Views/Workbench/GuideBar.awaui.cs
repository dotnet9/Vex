using System;
using System.ComponentModel;
using System.Linq;
using AwAUI.Mvvm;
using AwAUI.UI;
using Vex.Modules.Workspace.ViewModels;
using Vex.Services;

namespace Vex.Modules.Workspace.Views.Workbench;

public sealed partial class GuideBar
{
    public sealed record GuideCardSpot(float X, float Y);

    public sealed record GuideTipSpot(float X, float Y);

    private const int DemoEditorStep = 0;
    private static readonly TimeSpan TypeInterval = TimeSpan.FromMilliseconds(28);
    private static readonly TimeSpan TipDelay = TimeSpan.FromMilliseconds(1500);

    public WorkbenchViewModel Vm { get; set; } = null!;
    public GuideCardSpot? Spot { get; set; }
    public int LanguageVersion { get; set; }

    private readonly State<bool> _tipVisible = new(false);
    private readonly State<GuideTipSpot?> _tipSpot = new((GuideTipSpot?)null);
    private IDisposable? _typeTimer;
    private IDisposable? _tipTimer;
    private string _demoTarget = string.Empty;
    private int _demoLength;
    private int _demoRun;
    private bool _demoActive;

    protected override void OnMount()
    {
        Vm.PropertyChanged += OnGuidePropertyChanged;
        SyncDemo();
    }

    protected override void OnUnmount()
    {
        Vm.PropertyChanged -= OnGuidePropertyChanged;
        CancelTimers();
        _demoActive = false;
    }

    private int[] DotIndexes => Enumerable.Range(0, Math.Max(0, Vm.GuideStepCount)).ToArray();

    private string T(string key) => Vm.T(key);

    private string TitleKey => Vm.GuideMode is "intro"
        ? VexL.GuideIntroTitle
        : WorkbenchViewModel.GuideSteps[Math.Max(0, Math.Min(Vm.GuideStep, Vm.GuideStepCount - 1))][0];

    private string DescriptionKey => Vm.GuideMode switch
    {
        "intro" => VexL.GuideIntroText,
        "result" or "final" => WorkbenchViewModel.GuideSteps[Math.Max(0, Math.Min(Vm.GuideStep, Vm.GuideStepCount - 1))][2],
        _ => WorkbenchViewModel.GuideSteps[Math.Max(0, Math.Min(Vm.GuideStep, Vm.GuideStepCount - 1))][1],
    };

    private string TipKey => Vm.GuideStep switch
    {
        0 => VexL.GuideGateLayout,
        1 => VexL.GuideGateOutline,
        2 => VexL.GuideGateTypography,
        4 => VexL.GuideAct5Step2,
        5 => VexL.GuideAct6Menu,
        _ => string.Empty,
    };

    private string? TipStyle() => _tipSpot.Value is { } spot
        ? $"left:{spot.X.ToString(System.Globalization.CultureInfo.InvariantCulture)}px; top:{spot.Y.ToString(System.Globalization.CultureInfo.InvariantCulture)}px;"
        : null;

    private void OnGuidePropertyChanged(object? sender, PropertyChangedEventArgs e)
    {
        if (e.PropertyName is not (nameof(WorkbenchViewModel.GuideStep) or nameof(WorkbenchViewModel.GuideMode) or nameof(WorkbenchViewModel.IsGuiding))) return;
        SyncDemo();
    }

    private void SyncDemo()
    {
        var live = Vm.IsGuiding && Vm.GuideMode is "live" && Root?.Clock is not null;
        var typing = live && Vm.GuideStep == DemoEditorStep;
        if (typing && _demoActive) return;
        if (typing)
        {
            _demoActive = true;
            StartTyping();
        }
        else
        {
            _demoActive = false;
            FinishTyping();
        }
        if (live) ArmTip();
        else DismissTip();
    }

    private void StartTyping()
    {
        CancelTyping();
        _demoRun++;
        var run = _demoRun;
        _demoTarget = Vm.Markdown;
        _demoLength = 0;
        if (_demoTarget.Length == 0 || Root?.Clock is null) return;
        Vm.Markdown = string.Empty;
        _typeTimer = Root.Clock.Schedule(TypeInterval, () => TypeTick(run));
    }

    private void TypeTick(int run)
    {
        _typeTimer = null;
        if (run != _demoRun || _demoTarget.Length == 0 || Root is null) return;
        if (Vm.IsGuiding is false || Vm.GuideMode is not "live" || Vm.GuideStep != DemoEditorStep) return;
        if (_demoLength >= _demoTarget.Length) return;
        _demoLength++;
        Vm.Markdown = _demoTarget[.._demoLength];
        if (_demoLength < _demoTarget.Length) _typeTimer = Root.Clock.Schedule(TypeInterval, () => TypeTick(run));
    }

    private void FinishTyping()
    {
        CancelTyping();
        _demoRun++;
        if (_demoTarget.Length == 0) return;
        if (_demoLength < _demoTarget.Length && Vm.IsGuiding && Vm.Markdown.Length < _demoTarget.Length)
        {
            Vm.Markdown = _demoTarget;
        }
        _demoTarget = string.Empty;
        _demoLength = 0;
    }

    private void CancelTyping()
    {
        _typeTimer?.Dispose();
        _typeTimer = null;
    }

    private void ArmTip()
    {
        _tipTimer?.Dispose();
        _tipTimer = null;
        if (TipKey.Length == 0 || Root?.Clock is null) return;
        _tipTimer = Root.Clock.Schedule(TipDelay, ShowTip);
    }

    private void ShowTip()
    {
        _tipTimer = null;
        if (TipKey.Length == 0 || Vm.IsGuiding is false || Vm.GuideMode is not "live" || Root is null) return;
        Reactive.Batch(() =>
        {
            _tipSpot.Value = null;
            _tipVisible.Value = true;
        });
        Root.RequestAfterLayout(PlaceTip);
    }

    private void PlaceTip()
    {
        if (_tipVisible.Peek() is false || Root is null) return;
        var ring = FindByClass(Root.RootElement, "guide-ring");
        var tip = FindByClass(Root.RootElement, "guide-light-tip");
        if (ring is null || tip is null) return;
        var frame = Root.RootElement.GetBoundingClientRect();
        var hole = ring.BoundingRect;
        var size = tip.BoundingRect;
        var width = size.Width > 0 ? size.Width : 240f;
        var height = size.Height > 0 ? size.Height : 32f;
        var x = Math.Clamp(hole.X + (hole.Width - width) / 2, frame.X + 12, Math.Max(frame.X + 12, frame.X + frame.Width - width - 12));
        var y = hole.Y - height - 12;
        if (y < frame.Y + 12) y = hole.Y + hole.Height + 12;
        y = Math.Clamp(y, frame.Y + 12, Math.Max(frame.Y + 12, frame.Y + frame.Height - height - 12));
        _tipSpot.Value = new GuideTipSpot((float)Math.Round(x), (float)Math.Round(y));
    }

    private void DismissTip()
    {
        _tipTimer?.Dispose();
        _tipTimer = null;
        if (_tipVisible.Peek() is false) return;
        Reactive.Batch(() =>
        {
            _tipVisible.Value = false;
            _tipSpot.Value = null;
        });
    }

    private void CancelTimers()
    {
        CancelTyping();
        _tipTimer?.Dispose();
        _tipTimer = null;
    }

    private static Element? FindByClass(Element element, string cls)
    {
        foreach (var tag in element.Classes)
        {
            if (string.Equals(tag, cls, StringComparison.Ordinal))
            {
                return element;
            }
        }
        foreach (var child in element.Children)
        {
            var found = FindByClass(child, cls);
            if (found is not null)
            {
                return found;
            }
        }
        return null;
    }
}
