using Demos.Application;
using Demos.Domain.Economy;
using Demos.Domain.Map;
using Demos.Domain.Politics;

namespace Demos.Tests.Application;

/// <summary>Signer, faire tourner et rompre un accord entre communes dans une partie (décidé le 8 décembre 2026).</summary>
public class CommuneAccordsSimulationTests
{
    private const string Capital = PrototypeScenario.FirstCommuneId;
    private const string Second = "commune-2";
    private const string Wood = "bois";

    /// <summary>La partie de départ et une deuxième commune à 10 km de la capitale, qui a un bâtiment logistique.</summary>
    private static Simulation WithSecondCommune()
    {
        var simulation = PrototypeScenario.Create(GameData.Content());
        var world = simulation.World;
        world.AddStructure(new Structure(Second, "Deuxième commune", StructureKind.PoliticalEntity, PrototypeScenario.StateId));
        if (world.CommunePositions.TryGetValue(Capital, out var capital))
            world.SetCommunePosition(Second, new Point2D(capital.X + 100, capital.Y));
        return simulation;
    }

    [Fact]
    public void La_signature_coute_dans_le_pole_du_prix_et_rompre_est_gratuit()
    {
        var simulation = WithSecondCommune();
        var legitimacy = simulation.World.Legitimacy;
        var EG = Orientation.FromCode("EG");
        legitimacy.Add(EG, 500);
        var before = legitimacy[EG];
        var (pole, cost) = simulation.AccordCostOf(Capital, Wood, 50, AccordPrice.Gift);
        Assert.Equal(EG, pole);

        Assert.Equal(AccordOutcome.Signed, simulation.TrySignAccord(Capital, Second, Wood, 50, AccordPrice.Gift, out var id));
        Assert.Equal(before - cost, legitimacy[EG], 6);
        Assert.Equal(AccordOutcome.SameCommune, simulation.TrySignAccord(Capital, Capital, Wood, 50, AccordPrice.Gift, out _));
        Assert.Equal(AccordOutcome.InvalidQuantity, simulation.TrySignAccord(Capital, Second, Wood, 0, AccordPrice.Gift, out _));

        Assert.True(simulation.BreakAccord(id!));
        Assert.Equal(before - cost, legitimacy[EG], 6);
        Assert.Empty(simulation.World.CommuneAccords);
    }

    [Fact]
    public void Un_don_part_chaque_jour_du_stock_communal_vers_l_autre_commune()
    {
        var simulation = WithSecondCommune();
        var world = simulation.World;
        world.Legitimacy.Add(Orientation.FromCode("EG"), 500);
        world.MarketOf(Capital).Offer(Wood, 1_000, Market.CommuneSellerId(Capital));
        Assert.Equal(AccordOutcome.Signed, simulation.TrySignAccord(Capital, Second, Wood, 50, AccordPrice.Gift, out var id));

        simulation.AdvanceDay();

        Assert.Equal(50, world.AccordDeliveries.GetValueOrDefault(id!), 6);
        Assert.Contains(world.ShipmentsInTransit, s => s.Destination == Second && s.ProductId == Wood && s.SellerId == Market.CommuneSellerId(Second));
    }
}
