using Demos.Application;
using Demos.Game;

namespace Demos.Tests.Game;

/// <summary>
/// Le tableau d'Économie → Statistiques (corrigé le 22 décembre 2026) : les flux du dernier mois fini, mais le stock du
/// jour. Avant, sa colonne « Stock » donnait le stock au 1er du mois, et ne concordait pas avec le volet « Ressources » de
/// la barre du haut, qui montre le stock du jour : l'écart grandissait jusqu'à la fin du mois.
/// </summary>
public class ProductionStatsTableTests
{
    [Fact]
    public void La_colonne_stock_du_tableau_est_celle_du_volet_ressources_en_fin_de_mois()
    {
        var simulation = PrototypeScenario.Create(GameData.Content());
        var view = new GameView(simulation);
        var history = new ProductionHistory();
        var communeId = PrototypeScenario.FirstCommuneId;

        // Comme l'interface : un relevé chaque jour joué, jusqu'à la veille de la fin d'un mois (deux mois finis au moins).
        history.Record(view);
        while (history.MonthStarts.Count < 3 || view.Today.AddDays(1).Day != 1)
        {
            simulation.AdvanceDay();
            history.Record(view);
        }

        // Ce que le tableau lit : le mois fini entre les deux derniers relevés du 1er, et les relevés du jour.
        var starts = history.MonthStarts;
        var monthEnd = starts[^1].Flows;
        var monthStart = starts[^2].Flows;
        var today = view.ProductFlows();
        var resources = view.CommuneResources(communeId);

        var differedBefore = false;
        foreach (var line in resources.Products)
        {
            var popup = line.State + line.Commune + line.Private;
            var table = ProductFigures.ForTable(monthEnd, monthStart, today, line.ProductId, communeId);
            Assert.True(Math.Abs(table.Stock - popup) < 1e-6, $"{line.ProductId} : tableau {table.Stock}, Ressources {popup}");

            // L'ancienne lecture (stock au 1er du mois) : l'écart signalé.
            var old = ProductFigures.Of(monthEnd, line.ProductId, communeId).Since(ProductFigures.Of(monthStart, line.ProductId, communeId));
            differedBefore |= Math.Abs(old.Stock - popup) > 1;
        }
        Assert.True(differedBefore, "Le scénario devrait montrer l'écart que l'ancienne lecture donnait.");
    }

    [Fact]
    public void Les_flux_du_tableau_restent_ceux_du_mois_fini()
    {
        var simulation = PrototypeScenario.Create(GameData.Content());
        var view = new GameView(simulation);
        var history = new ProductionHistory();
        var communeId = PrototypeScenario.FirstCommuneId;

        history.Record(view);
        while (history.MonthStarts.Count < 2 || view.Today.Day < 15)
        {
            simulation.AdvanceDay();
            history.Record(view);
        }

        var starts = history.MonthStarts;
        foreach (var productId in view.ProductFlows().Where(f => f.CommuneId == communeId).Select(f => f.ProductId))
        {
            var month = ProductFigures.Of(starts[^1].Flows, productId, communeId).Since(ProductFigures.Of(starts[^2].Flows, productId, communeId));
            var table = ProductFigures.ForTable(starts[^1].Flows, starts[^2].Flows, view.ProductFlows(), productId, communeId);
            Assert.Equal(month.Produced, table.Produced, 6);
            Assert.Equal(month.Used, table.Used, 6);
            Assert.Equal(month.Lost, table.Lost, 6);
        }
    }
}
