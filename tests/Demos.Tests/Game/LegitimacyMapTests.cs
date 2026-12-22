using Demos.Application;
using Demos.Domain.Politics;
using Demos.Game;
using Demos.Game.Map;

namespace Demos.Tests.Game;

/// <summary>
/// Le mode de carte Légitimité en trois vues (décidé le 22 décembre 2026) : adhésion, production par mois, pôle principal.
/// </summary>
public class LegitimacyMapTests
{
    private static Orientation Pole(string code) => Orientation.All.First(p => p.Code == code);

    private static LegitimacyGainView Gain(string? commune, string pole, double total) =>
        new(Pole(pole), "loi", "Loi", "classe", "Classe", commune, 0, total);

    [Fact]
    public void La_premiere_vue_est_l_adhesion()
    {
        Assert.Equal(["Adhésion", "Production", "Pôle principal"], LegitimacyMap.All.Select(v => v.Name));
        Assert.Equal(default, LegitimacyMap.All[0].View);
    }

    [Fact]
    public void Une_vue_se_retrouve_par_son_nom()
    {
        Assert.All(LegitimacyMap.All, v => Assert.Equal(v.View, LegitimacyMap.ViewOf(v.Name)));
        Assert.Null(LegitimacyMap.ViewOf("Légitimité"));
    }

    [Fact]
    public void La_production_est_ramenee_a_un_mois_tous_poles()
    {
        var ledger = new LegitimacyLedgerView(10, [Gain("a", "EG", 1), Gain("a", "LI", 2), Gain("b", "EG", 0.5), Gain(null, "EG", 9)], []);

        var produced = LegitimacyMap.ProductionPerMonth(ledger);

        Assert.Equal(9, produced["a"], 6);
        Assert.Equal(1.5, produced["b"], 6);
        Assert.Equal(2, produced.Count);
    }

    [Fact]
    public void Sans_jour_joue_la_production_est_vide()
    {
        Assert.Empty(LegitimacyMap.ProductionPerMonth(new LegitimacyLedgerView(0, [], [])));
    }

    [Fact]
    public void Le_pole_principal_est_celui_qui_tire_le_plus_de_la_commune()
    {
        var poles = CommuneComparison.MainPoles([Gain("a", "EG", 1), Gain("a", "LI", 2), Gain("a", "EG", 2), Gain("b", "CO", 0)]);

        Assert.Equal(Pole("EG"), poles["a"].Pole);
        Assert.Equal(0.6, poles["a"].Share, 6);
        Assert.False(poles.ContainsKey("b"));
    }
}
