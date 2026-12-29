using System.Linq;
using Vex.Core.Parsing;
using Xunit;

namespace Vex.Tests.Services;

[Collection("VexSequential")]
public sealed class ChemistryFormulaTests
{
    [Fact]
    public void Water_Formula_SubscriptsDigitsAfterElement()
    {
        var inlines = ChemistryFormula.Parse("H2O");
        Assert.Equal(
        [
            (ChemInlineKind.Text, "H"),
            (ChemInlineKind.Subscript, "2"),
            (ChemInlineKind.Text, "O"),
        ], inlines.Select(inline => (inline.Kind, inline.Text)).ToList());
        Assert.Equal("H2O", ChemistryFormula.ToPlainText("H2O"));
    }

    [Fact]
    public void LeadingDigits_StaysPlainText()
    {
        var inlines = ChemistryFormula.Parse("2H2O");
        Assert.Equal(ChemInlineKind.Text, inlines[0].Kind);
        Assert.StartsWith("2", inlines[0].Text);
        Assert.Equal(ChemInlineKind.Subscript, inlines[1].Kind);
    }

    [Fact]
    public void Charge_SuperscriptAtTokenEnd()
    {
        var inlines = ChemistryFormula.Parse("SO4^2-");
        Assert.Contains(inlines, inline => inline.Kind == ChemInlineKind.Subscript && inline.Text == "4");
        Assert.Contains(inlines, inline => inline.Kind == ChemInlineKind.Superscript && inline.Text == "2-");
    }

    [Fact]
    public void Arrow_WithLabel_RendersArrowAndSuperscriptLabel()
    {
        var inlines = ChemistryFormula.Parse("A ->[H2O] B");
        Assert.Contains(inlines, inline => inline.Kind == ChemInlineKind.Superscript && inline.Text == "H2O");
        Assert.Equal("A \u2192H2O B", ChemistryFormula.ToPlainText("A ->[H2O] B"));
    }

    [Fact]
    public void EquilibriumArrow_AndCdot_AreMapped()
    {
        Assert.Equal("A \u21cc B \u00b7 C", ChemistryFormula.ToPlainText("A <-> B \\cdot C"));
    }

    [Fact]
    public void BraceScriptValue_ExtractsWholeContent()
    {
        var inlines = ChemistryFormula.Parse("Fe^{3+}");
        Assert.Contains(inlines, inline => inline.Kind == ChemInlineKind.Superscript && inline.Text == "3+");
    }

    [Fact]
    public void AdjacentSameKinds_Merge()
    {
        var inlines = ChemistryFormula.Parse("C12H22O11");
        Assert.Equal(1, inlines.Count(inline => inline.Kind == ChemInlineKind.Subscript && inline.Text == "12"));
        Assert.True(inlines.All(inline => inline.Text.Length > 0));
    }
}
