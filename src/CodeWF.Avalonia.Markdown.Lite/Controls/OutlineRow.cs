using System.ComponentModel;
using Avalonia;
using CodeWF.Avalonia.Markdown.Shared.Rendering;

namespace CodeWF.Avalonia.Markdown.Controls;

public sealed class OutlineRow : INotifyPropertyChanged
{
	public OutlineRow(MarkdownOutlineItem item, string number)
	{
		Item = item;
		Number = number;
		Level = Math.Clamp(item.Level, 1, 6);
		Title = item.Title;
		Line = item.Line;
		
		Indent = new Thickness(Math.Max(0, Level - 1) * 12, 0, 0, 0);
	}

	public MarkdownOutlineItem Item { get; }

	public int Level { get; }

	public string Title { get; }

	public int Line { get; }

		public string Number { get; }

	public bool IsTopLevel => Level == 1;

		public bool HasChildren { get; internal set; }

	public Thickness Indent { get; }

	private bool _isExpanded = true;

		public bool IsExpanded
	{
		get => _isExpanded;
		set
		{
			if (_isExpanded == value) return;
			_isExpanded = value;
			PropertyChanged?.Invoke(this, new(nameof(IsExpanded)));
		}
	}

	private bool _isCurrent;

		public bool IsCurrent
	{
		get => _isCurrent;
		set
		{
			if (_isCurrent == value) return;
			_isCurrent = value;
			PropertyChanged?.Invoke(this, new(nameof(IsCurrent)));
		}
	}

	public event PropertyChangedEventHandler? PropertyChanged;
}
