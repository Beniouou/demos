using Demos.Application;
using Demos.Domain.Economy;
using Demos.Domain.Map;

namespace Demos.Tests.Application;

/// <summary>
/// Routes des bâtiments (décidé le 12 novembre 2026) : un bâtiment posé sur la carte fait du trafic avec sa commune, qui
/// ouvre un sentier, gratuit ; le joueur peut en faire une route, payée par la commune (décidé le 5 décembre 2026).
/// </summary>
public class BuildingRoadsTests
{
    private static readonly string[] Extraction = ["camp-forestier", "ferme", "champ-de-lin", "carriere", "mine"];

    private static void AdvanceDays(Simulation simulation, int days)
    {
        for (var day = 0; day < days; day++)
            simulation.AdvanceDay();
    }

    [Fact]
    public void Ce_que_produit_un_batiment_pose_fait_une_route_vers_sa_commune_payee_par_elle()
    {
        var simulation = PrototypeScenario.Create(GameData.Content());

        AdvanceDays(simulation, 62);

        var links = simulation.World.Roads.Links
            .Where(l => Extraction.Contains(l.A) || Extraction.Contains(l.B))
            .ToList();
        Assert.NotEmpty(links);
        Assert.All(links, link =>
        {
            Assert.Contains(PrototypeScenario.FirstCommuneId, new[] { link.A, link.B });
            Assert.Equal(PrototypeScenario.FirstCommuneId, link.PayerId);
        });
    }

    [Fact]
    public void Le_trafic_d_un_batiment_n_est_pas_un_echange_entre_communes()
    {
        var simulation = PrototypeScenario.Create(GameData.Content());
        AdvanceDays(simulation, 5);

        Assert.Contains(simulation.World.RoadTraffic.ThisMonth.Keys, k => Extraction.Contains(k.Item1) || Extraction.Contains(k.Item2));
        Assert.DoesNotContain(new GameView(simulation).TradeFlows(), f => Extraction.Contains(f.A) || Extraction.Contains(f.B));
    }

    /// <summary>Une deuxième commune, et un sentier de 10 km (payé par l'État) vers la première.</summary>
    private static RoadLink TrailToSecondCommune(Simulation simulation)
    {
        simulation.World.AddStructure(new Demos.Domain.Politics.Structure("commune-2", "Deuxième commune",
            Demos.Domain.Politics.StructureKind.PoliticalEntity, PrototypeScenario.StateId));
        var trail = new RoadLink(PrototypeScenario.FirstCommuneId, "commune-2", RoadLevel.Trail, [new(0, 0), new(100, 0)], 10, 0,
            simulation.World.RoadPayerOf(PrototypeScenario.FirstCommuneId, "commune-2")!);
        simulation.World.Roads.Set(trail);
        return trail;
    }

    [Fact]
    public void Un_sentier_vers_un_batiment_ne_devient_pas_une_route()
    {
        var simulation = PrototypeScenario.Create(GameData.Content());
        AdvanceDays(simulation, 62);
        var trail = simulation.World.Roads.Links.First(l => Extraction.Contains(l.A) || Extraction.Contains(l.B));

        Assert.NotNull(simulation.RoadUpgradeProblem(trail.A, trail.B));
        Assert.False(simulation.UpgradeRoad(trail.A, trail.B).Started);
    }

    [Fact]
    public void Le_joueur_fait_d_un_sentier_une_route_par_un_chantier_paye_en_pierre()
    {
        var simulation = PrototypeScenario.Create(GameData.Content());
        var trail = TrailToSecondCommune(simulation);
        var communeId = PrototypeScenario.FirstCommuneId;
        var reserve = simulation.World.ConstructionReserveOf(communeId);
        var needed = Roads.RoadMaterials(trail, Balance.Current).Quantity;
        Assert.True(needed > 0, $"{trail.A} – {trail.B} : {trail.Length} km");
        reserve.Add("pierre", needed);
        var before = reserve.QuantityOf("pierre");
        var completed = new List<RoadLink>();
        simulation.RoadCompleted += completed.Add;

        var plan = simulation.PlanRoad(trail.A, trail.B);
        Assert.NotNull(plan);
        var days = Simulation.RoadDaysFor(plan);
        var outcome = simulation.UpgradeRoad(trail.A, trail.B);

        // Les pierres sont prises tout de suite ; la liaison reste un sentier pendant le chantier.
        Assert.True(outcome.Started, outcome.Problem);
        Assert.Equal(before - needed, reserve.QuantityOf("pierre"), 6);
        Assert.Equal(RoadLevel.Trail, simulation.World.Roads.LevelBetween(trail.A, trail.B));
        Assert.Single(simulation.World.RoadWorks);
        Assert.False(simulation.UpgradeRoad(trail.A, trail.B).Started);
        Assert.Equal(days, new GameView(simulation).RoadUpgradeOf(trail.A, trail.B)!.DaysLeft);

        AdvanceDays(simulation, days - 1);
        Assert.Equal(RoadLevel.Trail, simulation.World.Roads.LevelBetween(trail.A, trail.B));
        simulation.AdvanceDay();
        Assert.Equal(RoadLevel.Road, simulation.World.Roads.LevelBetween(trail.A, trail.B));
        Assert.Empty(simulation.World.RoadWorks);
        Assert.Equal([RoadLink.Key(trail.A, trail.B)], completed.Select(r => RoadLink.Key(r.A, r.B)));
    }

    [Fact]
    public void Sans_pierre_ni_argent_aucun_chantier_de_route_ne_demarre()
    {
        var simulation = PrototypeScenario.Create(GameData.Content());
        var trail = TrailToSecondCommune(simulation);
        // La commune n'a plus d'argent pour acheter la pierre qui lui manque.
        var fund = simulation.World.FundOf(trail.PayerId);
        fund.TrySpend(fund.Balance);
        // Ni pierre en réserve de chantier, ni dans le stock de l'État.
        var market = simulation.World.MarketOf(PrototypeScenario.FirstCommuneId);
        var state = Market.StateSellerId(PrototypeScenario.FirstCommuneId);
        market.TryWithdraw("pierre", market.QuantityOf("pierre", state), state);
        var reserve = simulation.World.ConstructionReserveOf(PrototypeScenario.FirstCommuneId);
        reserve.TryRemove("pierre", reserve.QuantityOf("pierre"));

        var view = new GameView(simulation).RoadUpgradeOf(trail.A, trail.B);
        Assert.NotNull(view);
        Assert.True(view.CanUpgrade);
        Assert.False(view.Feasible);
        Assert.False(simulation.UpgradeRoad(trail.A, trail.B).Started);
        Assert.Empty(simulation.World.RoadWorks);
    }
}
