using Demos.Application;

namespace Demos.Tests.Application;

/// <summary>
/// Le volet « Ressources » de la barre du haut, Économie → Stocks et Économie → Statistiques lisent le même stock : au même
/// instant, les trois lectures de la vue donnent les mêmes quantités, par commune et par produit (22 décembre 2026, après
/// un écart signalé entre la barre du haut et le menu Économie).
/// </summary>
public class ResourceReadingsTests
{
    [Fact]
    public void Les_trois_lectures_du_stock_d_une_commune_concordent_le_meme_jour()
    {
        var simulation = PrototypeScenario.Create(GameData.Content());
        var view = new GameView(simulation);

        // Trois mois joués : production, achats, échanges et péremption ont bougé les stocks.
        for (var day = 0; day < 90; day++)
        {
            simulation.AdvanceDay();
            if (day % 30 == 29)
                AssertReadingsAgree(view);
        }
    }

    private static void AssertReadingsAgree(GameView view)
    {
        var flows = view.ProductFlows();
        foreach (var commune in view.Communes())
        {
            var resources = view.CommuneResources(commune.Id);
            var products = commune.Stock.Keys
                .Concat(resources.Products.Select(p => p.ProductId))
                .Concat(flows.Where(f => f.CommuneId == commune.Id).Select(f => f.ProductId))
                .Distinct();
            foreach (var productId in products)
            {
                var line = resources.Products.SingleOrDefault(p => p.ProductId == productId);
                var popup = line is null ? 0 : line.State + line.Commune + line.Private;
                var stocks = commune.Stock.GetValueOrDefault(productId);
                var statistics = flows.SingleOrDefault(f => f.CommuneId == commune.Id && f.ProductId == productId)?.Stock ?? 0;

                Assert.True(Math.Abs(popup - stocks) < 1e-6, $"{commune.Name}, {productId} : Ressources {popup}, Stocks {stocks}");
                Assert.True(Math.Abs(statistics - stocks) < 1e-6, $"{commune.Name}, {productId} : Statistiques {statistics}, Stocks {stocks}");
                if (line is not null)
                {
                    Assert.Equal(commune.StateStock.GetValueOrDefault(productId), line.State, 6);
                    Assert.Equal(commune.CommuneStock.GetValueOrDefault(productId), line.Commune, 6);
                }
            }
        }
    }
}
