namespace StreamMark.AwAUI.Plugins;

public enum PluginDiagnosticKind
{
    /// <summary>后登记的插件覆盖了同名登记。</summary>
    Replaced,

    /// <summary>文档的方言与显示它的视图所用服务的方言不是同一个。</summary>
    ProfileMismatch,
}

public sealed record PluginDiagnostic(PluginDiagnosticKind Kind, string Message, string? Key = null, string? Plugin = null, string? Previous = null);

public sealed class PluginConfigurationException(string pluginName, Exception inner)
    : Exception($"Markdown plugin '{pluginName}' failed to configure: {inner.Message}", inner)
{
    public string PluginName { get; } = pluginName;
}
