using Demos.Application;
using Demos.Domain.Economy;
using Demos.Domain.Politics;

namespace Demos.Tests.Application;

/// <summary>
/// Les bâtiments publics appartiennent à leur commune (par défaut) ou à l'État (décidé le 8 décembre 2026) : le
/// propriétaire paie les salaires, touche les ventes et garde la production dans son stock ; l'État achète au prix du
/// marché ce qu'il prend au stock d'une commune ; passer un bâtiment communal à l'État coûte de la légitimité CO.
/// </summary>
public class CommunalStockTests
{
    private const string Capital = PrototypeScenario.FirstCommuneId;

    /// <summary>
    /// Un bâtiment public de la capitale qui a produit hier, sans matière, un produit que les habitants n'achètent pas
    /// pour leurs besoins et qui se stocke (il reste donc au stock).
    /// </summary>
    private static Structure Producer(Simulation simulation) =>
        simulation.World.Structures.Values.First(s => s.Kind == StructureKind.Building && s.Ownership == Ownership.Public
            && s.Production is { Materials.Count: 0 } production && simulation.World.Produced.GetValueOrDefault(s.Id) > 0
            && simulation.World.CommuneOf(s) == Capital
            && simulation.World.Products.First(p => p.Id == production.ProductId) is { Need: null, Stockable: true });

    [Fact]
    public void Un_batiment_communal_range_sa_production_au_stock_de_la_commune()
    {
        var simulation = PrototypeScenario.Create(GameData.Content());
        simulation.AdvanceDay();
        var producer = Producer(simulation);
        Assert.False(producer.StateOwned);

        var productId = producer.Production!.Value.ProductId;
        Assert.True(simulation.World.CommuneQuantityOf(Capital, productId) > 0);
        Assert.Equal(0, simulation.World.StateQuantityOf(Capital, productId));
    }

    [Fact]
    public void Un_batiment_de_l_Etat_range_sa_production_au_stock_de_l_Etat()
    {
        var simulation = PrototypeScenario.Create(GameData.Content());
        simulation.AdvanceDay();
        var producer = Producer(simulation);
        var productId = producer.Production!.Value.ProductId;
        simulation.UpdateBuilding(producer with { StateOwned = true });
        var before = simulation.World.StateQuantityOf(Capital, productId);

        simulation.AdvanceDay();

        Assert.True(simulation.World.Produced.GetValueOrDefault(producer.Id) > 0);
        Assert.True(simulation.World.StateQuantityOf(Capital, productId) > before);
    }

    [Fact]
    public void Un_chantier_de_l_Etat_achete_au_stock_de_la_commune_au_prix_du_marche()
    {
        var simulation = PrototypeScenario.Create(GameData.Content());
        var world = simulation.World;
        const string product = "materiaux-de-construction";
        world.ConstructionReserveOf(Capital).Keep(product, 0);
        world.MarketOf(Capital).Keep(product, 0);
        world.MarketOf(Capital).Offer(product, 500, Market.CommuneSellerId(Capital));
        var envelope = world.EnvelopeOf(BudgetItem.Construction);
        var before = envelope.Balance;

        var outcome = simulation.Build(world.BuildingTypes["grenier"].Build("grenier-etat", Capital) with { StateOwned = true }, PaymentMode.StockFirst);

        Assert.True(outcome.Started, outcome.Problem);
        var bought = outcome.Plan!.Parts.Single(p => p.ProductId == product).BoughtHere;
        Assert.True(bought > 0);
        Assert.Equal(500 - bought, world.CommuneQuantityOf(Capital, product), 6);
        Assert.Equal(before - bought * world.PriceOf(product), envelope.Balance, 6);
    }

    [Fact]
    public void Un_chantier_communal_prend_le_stock_de_la_commune_sans_payer()
    {
        var simulation = PrototypeScenario.Create(GameData.Content());
        var world = simulation.World;
        const string product = "materiaux-de-construction";
        world.ConstructionReserveOf(Capital).Keep(product, 0);
        world.MarketOf(Capital).Keep(product, 0);
        world.MarketOf(Capital).Offer(product, 500, Market.CommuneSellerId(Capital));
        var fund = world.CommuneFundOf(Capital).Balance;
        var envelope = world.EnvelopeOf(BudgetItem.Construction).Balance;

        var outcome = simulation.Build(world.BuildingTypes["grenier"].Build("grenier-commune", Capital), PaymentMode.StockFirst);

        Assert.True(outcome.Started, outcome.Problem);
        Assert.Equal(0, outcome.Plan!.Money, 6);
        Assert.True(world.CommuneQuantityOf(Capital, product) < 500);
        Assert.Equal(fund, world.CommuneFundOf(Capital).Balance, 6);
        Assert.Equal(envelope, world.EnvelopeOf(BudgetItem.Construction).Balance, 6);
    }

    [Fact]
    public void Passer_un_batiment_communal_a_l_Etat_coute_de_la_legitimite_CO_et_le_rendre_est_gratuit()
    {
        var simulation = PrototypeScenario.Create(GameData.Content());
        simulation.AdvanceDay();
        var world = simulation.World;
        var producer = Producer(simulation);
        var cost = simulation.OwnerChangeLegitimacyCostOf(producer);
        world.Legitimacy.Add(Simulation.OwnerChangePole, cost + 10);
        var stock = world.Legitimacy[Simulation.OwnerChangePole];

        Assert.Equal(OwnerChangeOutcome.Changed, simulation.TrySetStateOwned(producer.Id, toState: true));
        Assert.True(world.Structures[producer.Id].StateOwned);
        Assert.Equal(stock - cost, world.Legitimacy[Simulation.OwnerChangePole], 6);

        Assert.Equal(OwnerChangeOutcome.Changed, simulation.TrySetStateOwned(producer.Id, toState: false));
        Assert.False(world.Structures[producer.Id].StateOwned);
        Assert.Equal(stock - cost, world.Legitimacy[Simulation.OwnerChangePole], 6);
    }

    [Fact]
    public void Sans_legitimite_CO_le_batiment_reste_a_la_commune()
    {
        var simulation = PrototypeScenario.Create(GameData.Content());
        simulation.AdvanceDay();
        var world = simulation.World;
        var producer = Producer(simulation);
        var stock = world.Legitimacy[Simulation.OwnerChangePole];
        if (stock > 0)
            Assert.True(world.Legitimacy.TrySpend(Simulation.OwnerChangePole, stock, LegitimacySpendingKind.Erosion, ""));

        Assert.Equal(OwnerChangeOutcome.NotEnoughLegitimacy, simulation.TrySetStateOwned(producer.Id, toState: true));
        Assert.False(world.Structures[producer.Id].StateOwned);
    }
}
