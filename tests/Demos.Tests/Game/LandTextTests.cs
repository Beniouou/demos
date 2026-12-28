using Demos.Application;
using Demos.Game;

namespace Demos.Tests.Game;

/// <summary>Les textes de l'état des terres (28 décembre 2026) : fiche, carte, refus et alertes.</summary>
public class LandTextTests
{
    private static LandView Land(double state, double change = -0.014) =>
        new("ferme", "Ferme", "commune-1", "fertile", state, change, 0.48, ["Champ de lin"], null, null);

    [Fact]
    public void La_perte_par_an_se_lit_en_points()
    {
        Assert.Equal("−1,4 point par an", French(() => LandText.Change(-0.014)));
        Assert.Equal("+10 points par an", French(() => LandText.Change(0.1)));
        Assert.Equal("stable", LandText.Change(0));
    }

    [Fact]
    public void L_alerte_change_au_second_seuil()
    {
        Assert.StartsWith("Terre usée", LandText.Alert(Land(0.8), 0.6));
        Assert.StartsWith("Terre très usée", LandText.Alert(Land(0.6), 0.6));
    }

    [Fact]
    public void La_note_dit_le_cout_le_voisin_et_la_raison_d_un_refus()
    {
        var note = LandText.Note(Land(0.9), (10, 0.2, 2, 100), -95, "il faut 10 de légitimité EC");
        Assert.Contains("Champ de lin", note);
        Assert.Contains("10 de légitimité EC", note);
        Assert.Contains("Impossible pour l'instant", note);
        Assert.DoesNotContain("Impossible", LandText.Note(Land(0.9), (10, 0.2, 2, 100), 20, null));
    }

    [Fact]
    public void Le_survol_dit_l_etat_du_carre_et_la_regeneration()
    {
        var land = new AlteredLandView("fertile", new Demos.Domain.Map.Point2D(0, 0), 10, 0.74, false);
        Assert.StartsWith("terre fertile à 74,0", French(() => LandText.HoverLabel(land)));
        Assert.DoesNotContain("régénération", LandText.HoverLabel(land));
        Assert.EndsWith("en régénération", LandText.HoverLabel(land with { Regenerating = true }));
    }

    private static string French(Func<string> text)
    {
        var before = System.Globalization.CultureInfo.CurrentCulture;
        System.Globalization.CultureInfo.CurrentCulture = System.Globalization.CultureInfo.GetCultureInfo("fr-FR");
        try { return text(); }
        finally { System.Globalization.CultureInfo.CurrentCulture = before; }
    }
}
