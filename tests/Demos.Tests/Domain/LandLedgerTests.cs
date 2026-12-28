using Demos.Domain.Economy;
using Demos.Domain.Map;

namespace Demos.Tests.Domain;

/// <summary>L'usure, le repos et la régénération des carrés de terre (décidé le 28 décembre 2026).</summary>
public class LandLedgerTests
{
    private static readonly LandCell[] Field = [new("fertile", 0, 0), new("fertile", 1, 0)];

    private static void Run(LandLedger ledger, int days, params ExploitedLand[] lands)
    {
        for (var day = 0; day < days; day++)
            ledger.RunDaily(lands);
    }

    [Fact]
    public void Une_terre_pleine_perd_trois_points_par_an_et_une_terre_a_moitie_occupee_la_moitie()
    {
        var ledger = new LandLedger();
        LandCell[] half = [new("foret", 5, 5)];
        Run(ledger, 365, new ExploitedLand("a", Field, 1), new ExploitedLand("b", half, 0.5));

        Assert.Equal(1 - Balance.Current.LandYearlyWear, ledger.StateOf(Field), 9);
        Assert.Equal(1 - Balance.Current.LandYearlyWear / 2, ledger.StateOf(half), 9);
    }

    [Fact]
    public void L_etat_ne_descend_jamais_sous_le_plancher()
    {
        var ledger = new LandLedger();
        Run(ledger, 365 * 20, new ExploitedLand("a", Field, 1));

        Assert.Equal(Balance.Current.LandFloor, ledger.StateOf(Field), 9);
        Assert.Equal(0, ledger.YearlyChangeOf(Field, LandLedger.OccupancyByCell([new ExploitedLand("a", Field, 1)])), 9);
    }

    [Fact]
    public void Une_terre_sans_batiment_se_repose_sans_depasser_100_pour_cent()
    {
        var ledger = new LandLedger();
        Run(ledger, 365 * 2, new ExploitedLand("a", Field, 1));
        Run(ledger, 365);
        Assert.Equal(1 - 2 * Balance.Current.LandYearlyWear + Balance.Current.LandYearlyRest, ledger.StateOf(Field), 9);

        Run(ledger, 365 * 5);
        Assert.Equal(1, ledger.StateOf(Field), 9);
    }

    [Fact]
    public void Un_carre_partage_s_use_au_rythme_de_la_terre_la_plus_occupee_sans_additionner()
    {
        var ledger = new LandLedger();
        Run(ledger, 365, new ExploitedLand("a", [Field[0]], 0.4), new ExploitedLand("b", Field, 0.6));

        Assert.Equal(1 - 0.6 * Balance.Current.LandYearlyWear, ledger.StateOf([Field[0]]), 9);
        Assert.Equal(1 - 0.6 * Balance.Current.LandYearlyWear, ledger.StateOf(Field), 9);
    }

    [Fact]
    public void La_regeneration_rend_vingt_points_en_deux_ans_et_arrete_l_usure()
    {
        var ledger = new LandLedger();
        var land = new ExploitedLand("a", Field, 1);
        Run(ledger, 365 * 10, land);
        var before = ledger.StateOf(Field);

        ledger.Regenerate("a", "Ferme", Field);
        Run(ledger, 729, land);
        Assert.Single(ledger.Regenerations);
        Assert.Single(ledger.RunDaily([land]));

        Assert.Empty(ledger.Regenerations);
        Assert.Equal(before + Balance.Current.LandRegenerationGain, ledger.StateOf(Field), 9);
        // L'usure reprend ensuite.
        Run(ledger, 365, land);
        Assert.Equal(before + Balance.Current.LandRegenerationGain - Balance.Current.LandYearlyWear, ledger.StateOf(Field), 9);
    }

    [Fact]
    public void Les_carres_d_un_cercle_sont_dans_la_zone_et_dans_le_rayon()
    {
        // Un carré de 20 km de côté : le cercle de 5 km y tient entier (78,5 km²).
        var zone = new PolygonArea("Champs", "fertile", [new(0, 0), new(200, 0), new(200, 200), new(0, 200)]);
        var center = new Point2D(100, 100);
        Assert.InRange(LandLedger.CellsAround("fertile", center, [zone]).Count, 70, 88);
        // Au bord, la moitié ; une autre sorte de zone ne compte pas : il reste le carré du bâtiment.
        Assert.InRange(LandLedger.CellsAround("fertile", new Point2D(0, 100), [zone]).Count, 33, 46);
        Assert.Single(LandLedger.CellsAround("foret", center, [zone]));
    }
}
