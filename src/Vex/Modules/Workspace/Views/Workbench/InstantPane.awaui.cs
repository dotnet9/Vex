using System;
using System.Collections.Generic;
using System.ComponentModel;
using System.Linq;
using AwAUI;
using AwA.Arc;
using StreamMark.AwAUI;
using StreamMark.AwAUI.Extensions;
using AwAUI.Mvvm;
using AwAUI.UI;
using Vex.Modules.Workspace.ViewModels;

namespace Vex.Modules.Workspace.Views.Workbench;

public sealed partial class InstantPane
{
    public WorkbenchViewModel Vm { get; set; } = null!;

    private MarkdownServices Services { get; } = new();

    private readonly State<int> _activeIndex = new(-1);
    private readonly State<string> _draft = new(string.Empty);
    private int _activeStart;
    private int _activeEnd;
    private IReadOnlyList<InstantBlock> _blocks = Array.Empty<InstantBlock>();
    private int _blocksVersion = -1;

    protected override void OnMount()
    {
        Vm.PropertyChanged += OnVmPropertyChanged;
        Invalidate();
    }

    protected override void OnUnmount()
    {
        Vm.PropertyChanged -= OnVmPropertyChanged;
    }

    private void OnVmPropertyChanged(object? sender, PropertyChangedEventArgs e)
    {
        if (e.PropertyName == nameof(WorkbenchViewModel.MapVersion))
        {
            if (_activeIndex.Value >= 0)
            {
                _activeIndex.Value = -1;
                _draft.Value = string.Empty;
            }
            Invalidate();
        }
    }

    private IReadOnlyList<InstantBlock> Blocks()
    {
        var version = Vm.MapVersion;
        if (_blocksVersion != version)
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

    private string BlockTextClass(InstantBlock block) => block.Kind switch
    {
        "heading" => "instant-text-heading",
        _ => "instant-text",
    };

    private string BlockPreview(InstantBlock block)
    {
        if (block.Kind == "code")
        {
            return block.Raw;
        }
        if (block.Kind == "heading")
        {
            return new string('#', block.Level) + " " + block.Plain;
        }
        return block.Raw.Length > 0 ? block.Raw : block.Plain;
    }

    private void StartEdit(InstantBlock block)
    {
        _activeStart = block.Start;
        _activeEnd = block.End;
        _draft.Value = block.Raw;
        _activeIndex.Value = block.Index;
    }

    private void OnDraftInput(string value) => _draft.Value = value;

    private void OnEditorKeyDown(KeyEvent e)
    {
        if (e.Key == "Enter" && e.Modifiers.HasFlag(AwAUI.Platform.KeyModifiers.Control))
        {
            Vm.CommitInstantBlock(_activeStart, _activeEnd, _draft.Value);
            _activeIndex.Value = -1;
            _draft.Value = string.Empty;
            Invalidate();
            e.PreventDefault();
        }
        else if (e.Key == "Escape")
        {
            _activeIndex.Value = -1;
            _draft.Value = string.Empty;
            Invalidate();
            e.PreventDefault();
        }
    }

    private string T(string key) => Vm.T(key);
}
