namespace Vex.Modules.Templates;

public sealed record TemplateItem(
    string Group,
    string Name,
    string Standard,
    string Description,
    IReadOnlyList<string> Tags,
    string Body,
    bool IsBuiltin)
{
        public string Identity => Group + "/" + Name;

    public bool HasStandard => !string.IsNullOrEmpty(Standard);
    public bool HasDescription => !string.IsNullOrEmpty(Description);
    public bool HasTags => Tags.Count > 0;
}
