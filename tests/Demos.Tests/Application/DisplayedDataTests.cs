using Demos.Application;
using Demos.Domain.Economy;
using Demos.Domain.Population;

namespace Demos.Tests.Application;

/// <summary>
/// Les lectures ajoutées pour les données affichées (décidé le 22 décembre 2026, Socle, « Données affichées, Économie » et
/// « Société ») : le mois du trésor (Budget), la moyenne du mois des besoins, le taux de chômage.
/// </summary>
public class DisplayedDataTests
{
    private static TreasuryFlowsView Flows(int days, double income, double expense) =>
        new(new DateOnly(1900, 1, 1), days, [new TreasuryFlowView(TreasuryFlow.Taxes, income, 0), new TreasuryFlowView(TreasuryFlow.Grants, 0, expense)]);

    [Fact]
    public void Au_rythme_actuel_le_tresor_serait_vide_a_la_date_donnee_par_son_solde_par_jour()
    {
        var today = new DateOnly(1900, 1, 30);
        // 30 jours : +300 et −900, soit −20 par jour ; 1 000 au trésor : vide dans 50 jours.
        var outlook = new TreasuryOutlookView(Flows(30, 300, 900), 1_000, today);

        Assert.Equal(-600, outlook.Net);
        Assert.Equal(-20, outlook.DailyNet);
        Assert.False(outlook.Rising);
        Assert.Equal(today.AddDays(50), outlook.EmptyOn);
    }

    [Fact]
    public void Un_tresor_qui_monte_n_a_pas_de_date_ou_il_serait_vide()
    {
        var today = new DateOnly(1900, 1, 30);
        Assert.True(new TreasuryOutlookView(Flows(30, 900, 300), 1_000, today).Rising);
        Assert.Null(new TreasuryOutlookView(Flows(30, 900, 300), 1_000, today).EmptyOn);
        // Déjà vide et en baisse : aujourd'hui. Une baisse infime : pas de date avant un siècle.
        Assert.Equal(today, new TreasuryOutlookView(Flows(30, 0, 30), 0, today).EmptyOn);
        Assert.Null(new TreasuryOutlookView(Flows(30, 0, 0.003), 1_000_000, today).EmptyOn);
    }

    [Fact]
    public void Le_mois_du_tresor_reprend_le_releve_des_mouvements()
    {
        var simulation = PrototypeScenario.Create(GameData.Content());
        var view = new GameView(simulation);
        var before = view.TreasuryBalance;
        for (var day = 0; day < 10; day++)
            simulation.AdvanceDay();

        var outlook = view.TreasuryOutlook();
        Assert.Equal(view.TreasuryBalance - before, outlook.Net, precision: 3);
        Assert.Equal(view.TreasuryBalance, outlook.Balance);
        Assert.Equal(outlook.Net / outlook.Flows.Days, outlook.DailyNet, precision: 9);
    }

    [Fact]
    public void La_moyenne_du_mois_d_un_besoin_est_la_mesure_de_la_regle_de_l_Athanor()
    {
        var simulation = PrototypeScenario.Create(GameData.Content());
        var view = new GameView(simulation);
        var daily = Simulation.ExileNeeds.ToDictionary(need => need, _ => new List<double>());

        // Du 1er au 20 janvier : la règle fait la moyenne de NeedCoverage(besoin), jour après jour.
        for (var day = 0; day < 20; day++)
        {
            simulation.AdvanceDay();
            foreach (var need in Simulation.ExileNeeds)
                daily[need].Add(simulation.NeedCoverage(need));
        }

        var cells = view.NeedsThisMonth();
        foreach (var need in Simulation.ExileNeeds)
        {
            var cell = cells[(need, null)];
            Assert.Equal(daily[need].Count, cell.Days);
            Assert.Equal(daily[need].Average(), cell.Average, precision: 9);
            Assert.Equal(daily[need].Min(), cell.Lowest, precision: 9);
        }

        var exile = view.ExileNeedsThisMonth();
        Assert.Equal(Simulation.ExileNeeds, exile.Select(n => n.NeedId));
        Assert.All(exile, n => Assert.Equal(Balance.Current.ExileCoverage, n.Threshold));
    }

    [Fact]
    public void Le_releve_des_besoins_repart_au_premier_du_mois()
    {
        var simulation = PrototypeScenario.Create(GameData.Content());
        var view = new GameView(simulation);
        while (view.Today.Month == 1)
            simulation.AdvanceDay();
        simulation.AdvanceDay();

        // Les jours relevés sont ceux du mois en cours seulement.
        var commune = PrototypeScenario.FirstCommuneId;
        var cells = view.NeedsThisMonth(commune);
        Assert.NotEmpty(cells);
        Assert.All(cells.Values, c => Assert.True(c.Days <= view.Today.Day));
        Assert.All(cells.Values, c => Assert.True(c.Lowest <= c.Average + 1e-9));
    }

    [Fact]
    public void Le_taux_de_chomage_est_la_part_des_membres_sans_emploi()
    {
        var simulation = PrototypeScenario.Create(GameData.Content());
        var view = new GameView(simulation);
        simulation.AdvanceDay();
        var commune = PrototypeScenario.FirstCommuneId;

        var classes = simulation.World.Classes.Where(c => c.Population > 0 && c.CommuneId == commune).ToList();
        var expected = classes.Sum(c => c.UnemployedMembers) / classes.Sum(c => (double)c.Population);
        Assert.Equal(expected, view.UnemploymentRate(commune), precision: 9);
        Assert.InRange(view.UnemploymentRate(), 0, 1);
    }
}
