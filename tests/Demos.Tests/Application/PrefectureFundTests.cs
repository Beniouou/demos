using Demos.Application;
using Demos.Domain.Economy;
using Demos.Domain.Map;
using Demos.Domain.Politics;

namespace Demos.Tests.Application;

/// <summary>
/// Des préfectures qui comptent (décidé le 27 décembre 2026) : le siège doit travailler, la préfecture a une caisse, paie
/// ses routes et peut aider les chantiers de ses communes.
/// </summary>
public class PrefectureFundTests
{
    private const string Capital = PrototypeScenario.FirstCommuneId;
    private const string Materials = "materiaux-de-construction";
    private static readonly Orientation LI = Orientation.FromCode("LI");

    private static (Simulation Simulation, string PrefectureId) Founded()
    {
        var simulation = PrototypeScenario.Create(GameData.Content());
        foreach (var id in new[] { "commune-2", "commune-3" })
            simulation.World.AddStructure(new Structure(id, id, StructureKind.PoliticalEntity, PrototypeScenario.StateId));
        PrefectureTests.GivePrefectureMaterials(simulation, Capital);
        simulation.World.Legitimacy.Add(LI, 100);
        simulation.World.Roads.Set(new RoadLink(Capital, "commune-2", RoadLevel.Trail, [], 10, 0, PrototypeScenario.StateId));
        var prefecture = simulation.TryFoundPrefecture("Nord", PrototypeScenario.StateId, [Capital, "commune-2"], Capital,
            PaymentMode.StockFirst, LI)!;
        return (simulation, prefecture.Id);
    }

    private static (Simulation Simulation, string PrefectureId) Working()
    {
        var (simulation, id) = Founded();
        while (simulation.World.ConstructionSites.Count > 0)
            simulation.AdvanceDay();
        // Le siège embauche le lendemain, et l'État s'en trouve soulagé le jour d'après.
        simulation.AdvanceDay();
        simulation.AdvanceDay();
        return (simulation, id);
    }

    [Fact]
    public void Une_prefecture_ne_soulage_l_Etat_que_quand_son_siege_travaille()
    {
        var (simulation, id) = Founded();
        var world = simulation.World;
        simulation.AdvanceDay();

        Assert.Equal(0, world.PrefectureStaffingOf(id));
        var residents = world.PrefectureResidents(id);
        Assert.Equal(residents, world.Extension.Loads[id].ReportedPopulation, residents * 0.01);

        (simulation, id) = Working();
        world = simulation.World;
        var staffing = world.PrefectureStaffingOf(id);
        Assert.True(staffing > 0);
        Assert.True(world.Extension.Loads[id].ReportedPopulation < world.PrefectureResidents(id) * 0.99);
    }

    [Fact]
    public void La_dotation_arrive_une_fois_par_mois_quand_le_siege_est_bati()
    {
        var (simulation, id) = Founded();
        simulation.AdvanceDay();
        Assert.Equal(0, simulation.World.PrefectureFundBalanceOf(id));

        (simulation, id) = Working();
        var world = simulation.World;
        var fund = world.PrefectureFundBalanceOf(id);
        var expected = world.Budget.Current[BudgetItem.Prefectures] / 12 * world.PrefectureResidents(id);
        Assert.Equal(expected, fund, expected * 0.05);
        Assert.Equal(fund, world.Budget.SpentOn(BudgetItem.Prefectures), 6);

        var month = simulation.Clock.Today.Month;
        simulation.AdvanceDay();
        if (simulation.Clock.Today.Month == month)
            Assert.Equal(fund, world.PrefectureFundBalanceOf(id), 6);
    }

    [Fact]
    public void Elle_paie_les_routes_entre_ses_communes_des_que_son_siege_est_bati()
    {
        var (simulation, id) = Founded();
        var world = simulation.World;
        // L'État payait le sentier ; la préfecture le reprend, mais l'État paie pour elle pendant le chantier du siège.
        Assert.Equal(id, world.Roads.Between(Capital, "commune-2")!.PayerId);
        Assert.IsType<BudgetEnvelope>(world.FundOf(id));

        (simulation, id) = Working();
        world = simulation.World;
        Assert.Same(world.PrefectureFundOf(id), world.FundOf(id));

        // Un chantier de route s'achète avec sa caisse, au marché, sans toucher au poste Routes.
        world.ConstructionReserveOf(Capital).Keep(Balance.Current.RoadMaterial, 0);
        world.MarketOf(Capital).Offer(Balance.Current.RoadMaterial, 50_000, Market.StateSellerId(Capital));
        world.PrefectureFundOf(id).Deposit(1_000_000);
        var roads = world.Budget.SpentOn(BudgetItem.Roads);
        var before = world.PrefectureFundBalanceOf(id);
        var plan = simulation.PlanRoad(Capital, "commune-2")!;
        Assert.True(plan.Money > 0);
        Assert.True(simulation.UpgradeRoad(Capital, "commune-2").Started);
        Assert.Equal(before - plan.Money, world.PrefectureFundBalanceOf(id), 3);
        Assert.Equal(roads, world.Budget.SpentOn(BudgetItem.Roads), 6);
    }

    [Fact]
    public void Une_commune_rattachee_ailleurs_rend_sa_route_a_l_Etat()
    {
        var (simulation, _) = Working();

        Assert.True(simulation.TryAttach("commune-2", PrototypeScenario.StateId, LI));

        Assert.Equal(PrototypeScenario.StateId, simulation.World.Roads.Between(Capital, "commune-2")!.PayerId);
    }

    [Fact]
    public void Elle_aide_le_chantier_d_une_de_ses_communes_a_la_place_de_l_Etat()
    {
        var (simulation, id) = Working();
        var world = simulation.World;
        world.ConstructionReserveOf(Capital).Keep(Materials, 0);
        world.MarketOf(Capital).Keep(Materials, 0);
        world.MarketOf(Capital).Offer(Materials, 5_000, Market.StateSellerId(Capital));
        var type = world.BuildingTypes["grenier"];
        var cost = simulation.PlanConstruction(type, Capital).Money;
        var commune = world.CommuneFundOf(Capital);
        commune.TrySpend(commune.Balance);
        commune.Deposit(cost * 0.3);
        world.PrefectureFundOf(id).Deposit(cost);
        var fund = world.PrefectureFundBalanceOf(id);
        var spent = world.Budget.SpentOn(BudgetItem.Construction);

        Assert.False(simulation.CanPrefectureAid(id, "commune-3"));
        Assert.True(simulation.CanPrefectureAid(id, Capital));
        var outcome = simulation.Build(type.Build("grenier-a", Capital), PaymentMode.StockFirst, projectGrantShare: 1, grantPrefectureId: id);

        Assert.True(outcome.Started, outcome.Problem);
        Assert.Equal(fund - cost * Simulation.ProjectGrantMaxShare, world.PrefectureFundBalanceOf(id), 3);
        Assert.Equal(spent, world.Budget.SpentOn(BudgetItem.Construction), 6);
    }

    [Fact]
    public void Une_prefecture_en_chantier_ou_sans_la_commune_ne_peut_pas_aider()
    {
        var (simulation, id) = Founded();
        var type = simulation.World.BuildingTypes["grenier"];

        Assert.False(simulation.CanPrefectureAid(id, Capital));
        var outcome = simulation.Build(type.Build("grenier-a", Capital), PaymentMode.StockFirst, projectGrantShare: 0.5, grantPrefectureId: id);

        Assert.False(outcome.Started);
        Assert.Contains("siège", outcome.Problem);
    }

    [Fact]
    public void L_interface_lit_la_caisse_et_les_postes_du_siege()
    {
        var (simulation, id) = Working();
        var view = Assert.Single(new GameView(simulation).Prefectures());

        Assert.Equal(simulation.World.PrefectureFundBalanceOf(id), view.Fund);
        Assert.Equal(simulation.World.PrefectureStaffingOf(id), view.Staffing);
        Assert.True(view.MonthlyGrant > 0);
        Assert.Single(new GameView(simulation).PrefecturesAiding(Capital));
        Assert.Empty(new GameView(simulation).PrefecturesAiding("commune-3"));
    }
}
