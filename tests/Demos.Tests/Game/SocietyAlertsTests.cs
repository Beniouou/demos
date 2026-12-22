using Demos.Application;
using Demos.Domain.Politics;
using Demos.Domain.Population;
using Demos.Game;

namespace Demos.Tests.Game;

/// <summary>
/// Les alertes de la Société (décidé le 22 décembre 2026) : chômage au-dessus du seuil de la règle dans une commune,
/// besoin dont la moyenne du mois passe sous 80 % (proposition). Et les jours de réserve d'Économie → Stocks.
/// </summary>
public class SocietyAlertsTests
{
    /// <summary>Le besoin « Se nourrir » (comme NationStatus.FoodNeed).</summary>
    private const string Food = "Food";

    /// <summary>Une commune où arrivent d'un coup bien plus de membres qu'il n'y a d'emplois et de pain.</summary>
    private static (Simulation Simulation, GameView View, string Commune) Crowded()
    {
        var simulation = PrototypeScenario.Create(GameData.Content());
        var commune = PrototypeScenario.FirstCommuneId;
        var newcomers = new SocialClass("nouveaux", "Ouvriers nouveaux", Rank.Workers, new Ideology(Pole.A, Pole.A, Pole.A), 60_000);
        newcomers.SetResidence(commune, 1);
        simulation.World.AddClass(newcomers);
        return (simulation, new GameView(simulation), commune);
    }

    [Fact]
    public void Sans_chomage_massif_aucune_commune_n_est_signalee()
    {
        var simulation = PrototypeScenario.Create(GameData.Content());
        var view = new GameView(simulation);
        simulation.AdvanceDay();

        // Le seuil est celui de la règle, lu dans ClassTransitions : chaque cas le dépasse, les autres non.
        var cases = SocietyAlerts.Unemployment(view);
        foreach (var (id, _) in view.CommuneNames())
            Assert.Equal(view.UnemploymentRate(id) > ClassTransitions.UnemploymentThreshold, cases.Any(c => c.CommuneId == id));
    }

    [Fact]
    public void Une_commune_au_dessus_du_seuil_de_chomage_de_la_regle_est_signalee()
    {
        var (simulation, view, commune) = Crowded();
        simulation.AdvanceDay();

        var rate = view.UnemploymentRate(commune);
        Assert.True(rate > ClassTransitions.UnemploymentThreshold);
        var alert = Assert.Single(SocietyAlerts.Unemployment(view), c => c.CommuneId == commune);
        Assert.Equal(rate, alert.Rate, precision: 9);
    }

    [Fact]
    public void Un_besoin_dont_la_moyenne_du_mois_passe_sous_80_pour_cent_est_signale()
    {
        var (simulation, view, commune) = Crowded();
        for (var day = 0; day < 3; day++)
            simulation.AdvanceDay();

        var food = view.NeedsThisMonth(commune)[(Food, null)];
        Assert.True(food.Average < SocietyAlerts.NeedDipThreshold);
        var dips = SocietyAlerts.NeedDips(view);
        Assert.Contains(dips, d => d.CommuneId == commune && d.NeedId == Food);
        Assert.All(dips, d => Assert.True(d.Month.Average < SocietyAlerts.NeedDipThreshold));
        // Du plus bas au plus haut.
        Assert.Equal(dips.OrderBy(d => d.Month.Average).Select(d => d.Month.Average), dips.Select(d => d.Month.Average));

        // Un cas déjà dit par une autre alerte (la faim) peut être écarté.
        Assert.DoesNotContain(SocietyAlerts.NeedDips(view, (c, need) => c == commune && need == Food),
            d => d.CommuneId == commune && d.NeedId == Food);
    }

    [Fact]
    public void Les_jours_de_reserve_divisent_le_stock_par_la_consommation_moins_la_production_sur_30_jours()
    {
        var simulation = PrototypeScenario.Create(GameData.Content());
        var view = new GameView(simulation);
        var history = new ProductionHistory();
        history.Record(view);
        Assert.Null(history.DailyUse("pain"));
        Assert.Null(history.DailyProduction("pain"));

        for (var day = 0; day < 40; day++)
        {
            simulation.AdvanceDay();
            history.Record(view);
        }

        // Les moyennes se prennent entre le plus ancien relevé des 30 derniers jours et le dernier.
        var last = history.Snapshots[^1];
        var first = history.Snapshots.First(s => s.Date.DayNumber >= last.Date.DayNumber - ProductionHistory.UseDays);
        var days = last.Date.DayNumber - first.Date.DayNumber;
        Assert.Equal(ProductionHistory.UseDays, days);
        var product = view.ProductFlows().Where(f => f.Used > 0 && f.Produced > 0).GroupBy(f => f.ProductId).First().Key;
        var used = ProductFigures.Of(last.Flows, product, null).Used - ProductFigures.Of(first.Flows, product, null).Used;
        var produced = ProductFigures.Of(last.Flows, product, null).Produced - ProductFigures.Of(first.Flows, product, null).Produced;
        Assert.Equal(used / days, history.DailyUse(product)!.Value, precision: 9);
        Assert.Equal(produced / days, history.DailyProduction(product)!.Value, precision: 9);

        var stock = view.Communes().Sum(c => c.Stock.GetValueOrDefault(product));
        var net = (used - produced) / days;
        var reserve = ProductionHistory.ReserveDays(stock, history.DailyUse(product), history.DailyProduction(product));
        if (net > 0)
            Assert.Equal(stock / net, reserve!.Value, precision: 6);
        else
            Assert.Null(reserve);

        // Consommation moins production : 10 par jour consommés, 6 produits → 4 nets, 100 en stock → 25 jours.
        Assert.Equal(25, ProductionHistory.ReserveDays(100, 10, 6)!.Value, precision: 9);
        Assert.Equal("25", ProductionHistory.ReserveText(100, 10, 6));
        Assert.Equal(10, ProductionHistory.ReserveDays(100, 10, null)!.Value, precision: 9);
        // La production couvre la consommation : pas de nombre de jours.
        Assert.Null(ProductionHistory.ReserveDays(100, 10, 10));
        Assert.Equal("stock stable", ProductionHistory.ReserveText(100, 10, 10));
        Assert.Equal("monte", ProductionHistory.ReserveText(100, 10, 12));
        Assert.Equal("stock stable", ProductionHistory.ReserveText(100, 0, 0));
        Assert.Equal("–", ProductionHistory.ReserveText(100, null, null));
        Assert.Equal("> 999", ProductionHistory.ReserveText(100_000, 10, 9.9));
    }
}
