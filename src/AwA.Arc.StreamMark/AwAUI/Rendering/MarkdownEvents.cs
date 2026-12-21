using StreamMark.AwAUI.Extensions;
using StreamMark.Core.Model;

namespace StreamMark.AwAUI.Rendering;

/// <summary>链接被点击时的事件参数。</summary>
public sealed class LinkClickedEventArgs(string url, string? text = null, LinkDecision decision = LinkDecision.Allow) : EventArgs
{
    public string Url { get; } = url;
    public string? Text { get; } = text;
    public LinkDecision Decision { get; } = decision;
    public bool RequiresConfirmation => Decision == LinkDecision.Confirm;
    public bool Handled { get; set; }
}

/// <summary>指针进入或离开链接时的事件参数。</summary>
public sealed class LinkHoveredEventArgs(string? url, string? text = null) : EventArgs
{
    public string? Url { get; } = url;
    public string? Text { get; } = text;
}

/// <summary>已加载的图片被点击时的事件参数。</summary>
public sealed class ImageClickedEventArgs(string url, string? alt = null) : EventArgs
{
    public string Url { get; } = url;
    public string? Alt { get; } = alt;
    public bool Handled { get; set; }
}

/// <summary>可点击的行内组件（如 &lt;Citation id&gt; / &lt;cite&gt;）被点击时的事件参数。</summary>
public sealed class ComponentClickedEventArgs(string name, ComponentAttributes attributes, string? text = null) : EventArgs
{
    public string Name { get; } = name;
    public ComponentAttributes Attributes { get; } = attributes;
    public string? Text { get; } = text;
    public bool Handled { get; set; }
}
