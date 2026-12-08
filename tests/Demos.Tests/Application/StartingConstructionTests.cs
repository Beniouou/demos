using Demos.Application;
using Demos.Domain.Economy;
using Demos.Domain.Politics;
using Demos.Domain.Population;

namespace Demos.Tests.Application;

/// <summary>
/// Les chantiers du début de partie (décidé le 28 novembre 2026) : un chantier peut demander plusieurs matières ou aucune,
/// et le logement de fortune ne couvre que la moitié du besoin « se loger ».
/// </summary>
public class StartingConstructionTests
{
    [Fact]
    public void Le_camp_de_bucheron_se_construit_sans_matiere()
    {
        var simulation = PrototypeScenario.Create(GameData.Content());
        var type = simulation.World.BuildingTypes["camp-forestier"];

        var plan = simulation.PlanConstruction(type, PrototypeScenario.FirstCommuneId);

        Assert.True(type.CanBeBuilt);
        Assert.Empty(plan.Parts);
        Assert.True(plan.Feasible);
    }

    [Fact]
    public void L_atelier_demande_du_bois_et_de_la_pierre_et_attend_les_deux()
    {
        var simulation = PrototypeScenario.Create(GameData.Content());
        var world = simulation.World;
        var commune = PrototypeScenario.FirstCommuneId;
        var type = world.BuildingTypes["atelier"];
        var state = Market.CommuneSellerId(commune);
        foreach (var productId in new[] { "bois", "pierre" })
        {
            var market = world.MarketOf(commune);
            market.TryWithdraw(productId, market.QuantityOf(productId, state), state);
        }

        // Du bois mais pas de pierre de l'État : il manque la pierre (sauf ce qui est en vente ailleurs).
        world.MarketOf(commune).Offer("bois", 500, state);
        var plan = simulation.PlanConstruction(type, commune);

        Assert.Equal(["bois", "pierre"], plan.Parts.Select(p => p.ProductId));
        Assert.Equal(200, plan.Parts[0].Quantity);
        Assert.Equal(100, plan.Parts[1].Quantity);
        Assert.Equal(200, plan.Parts[0].FromState, 6);

        world.MarketOf(commune).Offer("pierre", 500, state);
        var started = simulation.Build(type.Build("atelier-neuf", commune), PaymentMode.StockFirst);

        Assert.True(started.Started, started.Problem);
        Assert.Equal(300, world.MarketOf(commune).QuantityOf("bois", state), 6);
        Assert.Equal(400, world.MarketOf(commune).QuantityOf("pierre", state), 6);
    }

    [Fact]
    public void Un_logement_de_fortune_ne_couvre_que_la_moitie_du_besoin_et_les_vrais_logements_passent_d_abord()
    {
        var structures = new[]
        {
            new Structure("etat", "État", StructureKind.PoliticalEntity, null),
            new Structure("commune", "Commune", StructureKind.PoliticalEntity, "etat"),
            new Structure("logements", "Logements", StructureKind.Building, "commune", HousingPlaces: 50),
            new Structure("abris", "Abris", StructureKind.Building, "commune", HousingPlaces: 100, HousingQuality: 0.5),
        }.ToDictionary(s => s.Id);
        var workers = new SocialClass("ouvriers", "Ouvriers", Rank.Workers, new Ideology(Pole.A, Pole.A, Pole.A), 100) { Wealth = 1_000 };
        workers.SetResidence("commune", 1);

        Housing.RunDaily(structures, [workers], new Treasury());

        // Tous logés : 50 dans les logements (qualité 1), 50 dans les abris (qualité 0,5) → 75 % du besoin.
        Assert.Equal(1, workers.HousingCoverage, 6);
        Assert.Equal(0.75, workers.HousingSatisfaction, 6);
    }
}
