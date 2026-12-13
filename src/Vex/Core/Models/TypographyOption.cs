namespace Vex.Core.Models;

public sealed record TypographyOption(string Name, string? Key)
{
    
    
    
    public CodeWF.Avalonia.Markdown.Themes.ArticleTypography Definition =>
        CodeWF.Avalonia.Markdown.Themes.ArticleTypographyResolver.Find(Key)
        ?? CodeWF.Avalonia.Markdown.Themes.ArticleTypographyResolver.Find("Simple")
        ?? CodeWF.Avalonia.Markdown.Themes.ArticleTypographyResolver.All.First();
    public string PurposeKey => "Vex.VexL.TypographyPurpose" + Key;
    public bool IsRecommended => Definition.Recommended;
    public string SwatchColor => Key switch
    {
        "OrangeHeart" => "#F59E7F", "ColorfulPurple" => "#9574CD",
        "TenderGreen" => "#62B78A", "RedScarlet" => "#E78294",
        "InkBlack" or "GeekBlack" => "#7C7C87", "Yamabuki" => "#D6AD54", "LanQing" => "#5AB5B4", _ => "#8E9DFB"
    };
    public string NameKey => "Vex.VexL.Typography" + Key;
}
