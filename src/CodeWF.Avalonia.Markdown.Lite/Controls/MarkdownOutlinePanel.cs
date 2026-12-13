using System.ComponentModel;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Controls.Metadata;
using Avalonia.Controls.Primitives;
using Avalonia.Data;
using Avalonia.Input;
using Avalonia.Interactivity;
using Avalonia.VisualTree;
using CodeWF.Avalonia.Markdown.Shared.Rendering;

namespace CodeWF.Avalonia.Markdown.Controls;

[TemplatePart(FilterPartName, typeof(TextBox))]
[TemplatePart(ListPartName, typeof(ListBox))]
[TemplatePart(EmptyStatePartName, typeof(StackPanel))]
[TemplatePart(NoMatchStatePartName, typeof(StackPanel))]
public sealed class MarkdownOutlinePanel : TemplatedControl
{
	private const string FilterPartName = "PART_Filter";
	private const string ListPartName = "PART_List";
	private const string EmptyStatePartName = "PART_EmptyState";
	private const string NoMatchStatePartName = "PART_NoMatch";

	public static readonly StyledProperty<bool> ShowNumbersProperty =
		AvaloniaProperty.Register<MarkdownOutlinePanel, bool>(nameof(ShowNumbers));

		public bool ShowNumbers
	{
		get => GetValue(ShowNumbersProperty);
		set => SetValue(ShowNumbersProperty, value);
	}

	public static readonly StyledProperty<string?> FilterWatermarkProperty =
		AvaloniaProperty.Register<MarkdownOutlinePanel, string?>(nameof(FilterWatermark));
	public string? FilterWatermark { get => GetValue(FilterWatermarkProperty); set => SetValue(FilterWatermarkProperty, value); }

		public static readonly StyledProperty<string?> EmptyTextProperty =
		AvaloniaProperty.Register<MarkdownOutlinePanel, string?>(nameof(EmptyText));
	public string? EmptyText { get => GetValue(EmptyTextProperty); set => SetValue(EmptyTextProperty, value); }

		public static readonly StyledProperty<string?> NoMatchTextProperty =
		AvaloniaProperty.Register<MarkdownOutlinePanel, string?>(nameof(NoMatchText));
	public string? NoMatchText { get => GetValue(NoMatchTextProperty); set => SetValue(NoMatchTextProperty, value); }

	public static readonly StyledProperty<OutlineRow?> SelectedRowProperty =
		AvaloniaProperty.Register<MarkdownOutlinePanel, OutlineRow?>(nameof(SelectedRow), defaultBindingMode: BindingMode.TwoWay);
	public OutlineRow? SelectedRow { get => GetValue(SelectedRowProperty); set => SetValue(SelectedRowProperty, value); }

	public static readonly StyledProperty<OutlineRow?> CurrentRowProperty =
		AvaloniaProperty.Register<MarkdownOutlinePanel, OutlineRow?>(nameof(CurrentRow));
	public OutlineRow? CurrentRow { get => GetValue(CurrentRowProperty); set => SetValue(CurrentRowProperty, value); }

	private TextBox? _filter;
	private ListBox? _list;
	private StackPanel? _emptyState;
	private StackPanel? _noMatchState;
	private readonly List<OutlineRow> _rows = [];
	
	
	
	
	private readonly System.Collections.ObjectModel.ObservableCollection<OutlineRow> _visibleRows = [];
	private bool _applyingSelection;

	public MarkdownOutlinePanel()
	{
		
		PropertyChanged += (_, e) =>
		{
			if (e.Property.Name == nameof(ShowNumbers)) Classes.Set("op-numbers", ShowNumbers);
			if (e.Property.Name == nameof(CurrentRow)) ApplyCurrentRow();
		};
	}

		public IReadOnlyList<OutlineRow> Rows => _rows;

		public IReadOnlyList<OutlineRow> VisibleRows => _visibleRows;

		public IReadOnlyList<OutlineRow> SetItems(IEnumerable<MarkdownOutlineItem> items)
	{
		_rows.Clear();
		_selectedRowInternal = null;
		foreach (var row in MarkdownOutlineNumbering.WithNumbers(items.ToArray()))
		{
			var outlineRow = new OutlineRow(row, row.Number);
			outlineRow.PropertyChanged += RowPropertyChanged;
			_rows.Add(outlineRow);
		}

		
		for (var i = 0; i < _rows.Count; i++)
		{
			_rows[i].HasChildren = i + 1 < _rows.Count && _rows[i + 1].Level > _rows[i].Level;
		}

		Refilter();
		return _rows;
	}

	private OutlineRow? _selectedRowInternal;

		public void RefreshRows() => Refilter();

		public event EventHandler<OutlineRow>? NavigateRequested;

		public event EventHandler<OutlineRow>? ExpandedChanged;

	protected override void OnApplyTemplate(TemplateAppliedEventArgs e)
	{
		base.OnApplyTemplate(e);
		_filter = e.NameScope.Find<TextBox>(FilterPartName);
		_list = e.NameScope.Find<ListBox>(ListPartName);
		_emptyState = e.NameScope.Find<StackPanel>(EmptyStatePartName);
		_noMatchState = e.NameScope.Find<StackPanel>(NoMatchStatePartName);
		if (_filter is not null)
		{
			_filter.TextChanged += (_, _) => ApplyFilter(_filter.Text);
		}

		if (_list is not null)
		{
			_list.KeyDown += ListKeyDown;
			_list.SelectionChanged += OnListSelectionChanged;
			_list.AddHandler(PointerReleasedEvent, ListPointerReleased, RoutingStrategies.Bubble, true);
		}

		if (e.NameScope.Find<Button>("PART_ClearFilter") is { } clear)
		{
			clear.Click += (_, _) => ApplyFilter(string.Empty);
		}

		Classes.Set("op-numbers", ShowNumbers);
		Refilter();
	}

		public void Navigate(OutlineRow row)
	{
		if (row is null || !_rows.Contains(row)) return;
		_applyingSelection = true;
		SetCurrentValue(SelectedRowProperty, row);
		if (_list is not null) _list.SelectedItem = row;
		_applyingSelection = false;
		NavigateRequested?.Invoke(this, row);
	}

	private void RowPropertyChanged(object? sender, PropertyChangedEventArgs e)
	{
		if (sender is not OutlineRow row) return;
		if (e.PropertyName == nameof(OutlineRow.IsExpanded))
		{
			Refilter();
			ExpandedChanged?.Invoke(this, row);
		}
	}

	private void ListPointerReleased(object? sender, PointerReleasedEventArgs e)
	{
		if (e.InitialPressMouseButton != MouseButton.Left) return;
		var container = (e.Source as Visual)?.GetSelfAndVisualAncestors().OfType<ListBoxItem>().FirstOrDefault();
		if (container?.DataContext is OutlineRow row)
		{
			NavigateRequested?.Invoke(this, row);
		}
	}

	private void ListKeyDown(object? sender, KeyEventArgs e)
	{
		if (SelectedRow is not { } row) return;
		if (e.Key is Key.Enter or Key.Space)
		{
			NavigateRequested?.Invoke(this, row);
			e.Handled = true;
			return;
		}

		if (e.Key is not (Key.Left or Key.Right) || !row.HasChildren) return;
		row.IsExpanded = e.Key == Key.Right; 
		e.Handled = true;
	}

		public void ApplyFilter(string? text)
	{
		_filterText = text ?? string.Empty;
		if (_filter is not null && _filter.Text != _filterText)
		{
			_filter.Text = _filterText; 
			return;
		}

		Refilter();
	}

	private string _filterText = string.Empty;

		private void Refilter()
	{
		var query = _filterText.Trim();
		_visibleRows.Clear();
		HashSet<OutlineRow>? matches = null;
		if (query.Length > 0)
		{
			matches = [];
			var ancestors = new List<OutlineRow>();
			foreach (var row in _rows)
			{
				while (ancestors.Count > 0 && ancestors[^1].Level >= row.Level) ancestors.RemoveAt(ancestors.Count - 1);
				if (row.Title.Contains(query, StringComparison.CurrentCultureIgnoreCase))
				{
					matches.Add(row);
					foreach (var parent in ancestors) matches.Add(parent);
				}

				ancestors.Add(row);
			}
		}

		var hiddenBelowLevel = int.MaxValue;
		foreach (var row in _rows)
		{
			if (matches is not null)
			{
				if (matches.Contains(row)) _visibleRows.Add(row);
				continue;
			}

			if (row.Level > hiddenBelowLevel) continue;
			hiddenBelowLevel = row.IsExpanded ? int.MaxValue : row.Level;
			_visibleRows.Add(row);
		}

		if (_list is not null && !ReferenceEquals(_list.ItemsSource, _visibleRows))
		{
			
			_applyingSelection = true;
			_list.ItemsSource = _visibleRows;
			_applyingSelection = false;
		}

		SyncSelection();
		UpdateStates();
	}

	private void SyncSelection()
	{
		_selectedRowInternal = SelectedRow is { } selected && _visibleRows.Contains(selected) ? selected : null;
		_applyingSelection = true;
		SetCurrentValue(SelectedRowProperty, _selectedRowInternal);
		_applyingSelection = false;
		if (_list is not null && _selectedRowInternal is not null)
		{
			_list.SelectedItem = _selectedRowInternal;
		}
	}

	private void UpdateStates()
	{
		var hasVisible = _visibleRows.Count > 0;
		if (_list is not null) _list.IsVisible = hasVisible;
		if (_emptyState is not null) _emptyState.IsVisible = _rows.Count == 0;
		if (_noMatchState is not null) _noMatchState.IsVisible = _rows.Count > 0 && !hasVisible;
	}

		private void ApplyCurrentRow()
	{
		var current = CurrentRow;
		foreach (var row in _rows)
		{
			row.IsCurrent = ReferenceEquals(row, current);
		}

		if (current is null || _list is null) return;
		if (_list.IsPointerOver || _list.IsKeyboardFocusWithin) return;
		var visible = _visibleRows.LastOrDefault(row => row.Line <= current.Line);
		if (visible is not null) _list.ScrollIntoView(visible);
	}

	private void OnListSelectionChanged(object? sender, SelectionChangedEventArgs e)
	{
		if (_applyingSelection) return;
		SetCurrentValue(SelectedRowProperty, _list?.SelectedItem as OutlineRow);
	}
}
