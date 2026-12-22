namespace Vex.Modules.Workspace.Views.Workbench;

public sealed partial class LanguageManagerRow
{
    public LanguageManagerPane.LanguageRow Row { get; set; } = null!;
    public System.Collections.Generic.IReadOnlyList<string> Cultures { get; set; } = System.Array.Empty<string>();
    public string Columns { get; set; } = string.Empty;
    public LanguageManagerPane Pane { get; set; } = null!;
}
