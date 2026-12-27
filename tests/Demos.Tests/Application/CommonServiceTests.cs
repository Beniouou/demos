using Demos.Application;
using Demos.Domain.Economy;
using Demos.Domain.Politics;
using Demos.Domain.Population;

namespace Demos.Tests.Application;

/// <summary>Le Service commun (décidé le 27 décembre 2026) : travail public partagé, biens gratuits, postes selon les besoins.</summary>
public class CommonServiceTests
{
    private const string Capital = PrototypeScenario.FirstCommuneId;

    private static Simulation Start(double service = 1, double share = 1, string level = Capital)
    {
        var simulation = PrototypeScenario.Create(GameData.Content());
        Assert.True(simulation.EnactAtStart(new Law("service", "Service commun", "travail", level,
        [
            new BrickSetting(Bricks.CommonService, LawSubject.Everyone, service),
            new BrickSetting(Bricks.FreeDistribution, LawSubject.Everyone, share),
        ])));
        return simulation;
    }

    private static double Money(World world) => world.Treasury.Balance + world.CommuneFundOf(Capital).Balance + world.Classes.Sum(c => c.Wealth)
        + world.Structures.Values.Where(Companies.HasCompanyFund).Sum(b => world.CompanyFundOf(b).Balance);

    private static SocialClass Group(string id, Rank rank, long population, double members, double wealth = 0)
    {
        var group = new SocialClass(id, id, rank, new Ideology(Pole.A, Pole.A, Pole.A), population) { Wealth = wealth, InCommonService = true, CommonServiceMembers = members };
        group.SetResidence("commune", 1);
        return group;
    }

    [Fact]
    public void Les_membres_sont_ceux_qui_n_ont_pas_d_emploi_dans_une_SCOP_ou_le_prive_et_aucun_n_est_chomeur()
    {
        var simulation = Start();
        simulation.AdvanceDay();
        var world = simulation.World;

        Assert.All(world.Classes, c =>
        {
            var outside = c.Employment.Where(j => world.Structures[j.Key].Ownership != Ownership.Public).Sum(j => j.Value);
            Assert.Equal(c.Population * (1 - outside), c.CommonServiceMembers, 6);
            Assert.Equal(0, c.UnemployedMembers);
        });
        Assert.InRange(world.Classes.Sum(c => c.CommonServiceMembers), 3000, 4500);
    }

    [Fact]
    public void Le_travail_public_n_a_plus_de_salaire_et_les_SCOP_gardent_le_leur()
    {
        var simulation = Start();
        simulation.AdvanceDay();
        var world = simulation.World;

        Assert.Equal(0, Staffing.WageBillPerJob(world.Structures["mine"]));
        Assert.True(Staffing.WageBillPerJob(world.Structures["ferme"]) > 0);
        Assert.Null(world.Wages.PaidShare("mine"));
        Assert.Equal(1, world.Wages.PaidShare("ferme"));
    }

    [Fact]
    public void Sans_distribution_la_loi_n_a_pas_d_effet_et_les_salaires_restent()
    {
        var simulation = Start(share: 0);
        simulation.AdvanceDay();

        Assert.Empty(simulation.World.CommonServiceDays);
        Assert.True(Staffing.WageBillPerJob(simulation.World.Structures["mine"]) > 0);
        Assert.True(simulation.World.Classes.Sum(c => c.UnemployedMembers) > 0);
    }

    [Fact]
    public void La_premiere_caisse_paie_d_abord_et_la_seconde_complete()
    {
        var (commune, state) = (new Treasury(), new Treasury());
        commune.Deposit(30);
        state.Deposit(100);
        var purse = new SharedPurse(commune, state);

        Assert.True(purse.TrySpend(20));
        Assert.Equal((10, 100), (commune.Balance, state.Balance));
        Assert.True(purse.TrySpend(50));
        Assert.Equal((0, 60), (commune.Balance, state.Balance));
        Assert.False(purse.TrySpend(61));
        Assert.Equal(60, state.Balance);
    }

    [Fact]
    public void Votee_par_l_Etat_la_commune_paie_puis_le_tresor_et_l_argent_ne_se_perd_pas()
    {
        var national = PrototypeScenario.Create(GameData.Content()).World.Structures.Values.Single(s => s.IsNational).Id;
        var simulation = Start(level: national);
        // Une caisse de commune vide : le trésor doit compléter.
        var fund = simulation.World.CommuneFundOf(Capital);
        Assert.True(fund.TrySpend(fund.Balance));
        var before = Money(simulation.World);
        for (var day = 0; day < 20; day++)
            simulation.AdvanceDay();

        Assert.True(simulation.World.CommonServiceDays[Capital].Bought > 0);
        Assert.True(simulation.World.Treasury.Ledger.Totals()[TreasuryFlow.CommonService].Out > 0);
        Assert.Equal(before, Money(simulation.World), 3);
    }

    [Fact]
    public void La_part_est_la_meme_pour_tous_les_rangs()
    {
        var (worker, executive) = (Group("ouvriers", Rank.Workers, 100, 100), Group("cadres", Rank.Executives, 100, 100));
        var products = GameData.Content().LoadProducts();
        var market = new Market(products);
        market.Offer("pain", 1000, "scop");
        var fund = new Treasury();
        fund.Deposit(1000);

        CommonService.Distribute([worker, executive], products, market, 1, [], fund);

        Assert.Equal(100, worker.Goods.QuantityOf("pain"), 6);
        Assert.Equal(100, executive.Goods.QuantityOf("pain"), 6);
        Assert.Equal(800, fund.Balance, 6);
    }

    [Fact]
    public void Quand_l_argent_manque_la_nourriture_passe_d_abord()
    {
        var group = Group("ouvriers", Rank.Workers, 100, 100);
        var products = GameData.Content().LoadProducts();
        var market = new Market(products);
        market.Offer("alcool", 1000, "scop");
        market.Offer("pain", 1000, "scop");
        var fund = new Treasury();
        fund.Deposit(100);

        var day = CommonService.Distribute([group], products, market, 1, [], fund);

        Assert.Equal(100, group.Goods.QuantityOf("pain"), 6);
        Assert.Equal(0, group.Goods.QuantityOf("alcool"), 6);
        Assert.True(day.Lacking > 0);
        Assert.True(day.Unfunded > 0);
    }

    [Fact]
    public void Quand_un_produit_manque_tous_sont_servis_au_prorata_et_le_stock_public_est_donne()
    {
        var (many, few) = (Group("a", Rank.Workers, 300, 300), Group("b", Rank.Intermediate, 100, 100));
        var products = GameData.Content().LoadProducts();
        var market = new Market(products);
        market.Offer("pain", 200, "commune:x");
        var fund = new Treasury();

        var day = CommonService.Distribute([many, few], products, market, 1, ["commune:x"], fund);

        Assert.Equal(150, many.Goods.QuantityOf("pain"), 6);
        Assert.Equal(50, few.Goods.QuantityOf("pain"), 6);
        Assert.Equal(0, day.Bought);
        Assert.Empty(market.CollectEarnings());
    }

    [Fact]
    public void Un_logement_libre_va_a_un_membre_et_personne_n_est_expulse()
    {
        var structures = new Dictionary<string, Structure>
        {
            ["etat"] = new("etat", "État", StructureKind.PoliticalEntity, null), ["commune"] = new("commune", "Commune", StructureKind.PoliticalEntity, "etat"),
            ["maison"] = new("maison", "Maison", StructureKind.Building, "commune", HousingPlaces: 60, DailyRent: 1),
        };
        // 50 membres et 50 autres ; 10 membres et 40 autres étaient logés : 10 places libres.
        var group = Group("ouvriers", Rank.Workers, 100, 50, wealth: 1000);
        group.HousingCoverage = 0.5;
        group.HousedOutsideCommonService = 40;
        var fund = new Treasury();

        Housing.RunDaily(structures, [group], fund);

        Assert.Equal(0.6, group.HousingCoverage, 6);
        Assert.Equal(40, group.HousedOutsideCommonService!.Value, 6);
        // Seuls les 40 autres paient.
        Assert.Equal(960, group.Wealth, 6);
        Assert.Equal(40, fund.Balance, 6);
    }

    [Fact]
    public void Les_postes_publics_suivent_les_besoins_et_le_surplus_choisi()
    {
        var products = GameData.Content().LoadProducts();
        var bakery = new Structure("four", "Four", StructureKind.Building, "commune", Jobs: 5, Capacity: 100,
            Production: new Production("pain", 10, [new RecipeInput("farine", 1)]), Laws: new AppliedLaws(CommonService: true));
        var mill = bakery with { Id = "moulin", Production = new Production("farine", 20, []) };
        var group = Group("ouvriers", Rank.Workers, 500, 500);

        List<Structure> Plan(double surplus) =>
            CommonService.PlanJobs([bakery, mill], [group], products, new Dictionary<string, double>(), _ => 1, surplus, _ => 1);

        Assert.Equal((50, 25), (Plan(0).Single(b => b.Id == "four").Jobs, Plan(0).Single(b => b.Id == "moulin").Jobs));
        Assert.Equal((60, 30), (Plan(0.2).Single(b => b.Id == "four").Jobs, Plan(0.2).Single(b => b.Id == "moulin").Jobs));
        Assert.Empty(CommonService.PlanJobs([bakery with { JobsSetByPlayer = true }], [group], products, new Dictionary<string, double>(), _ => 1, 0, _ => 1));
    }

    [Fact]
    public void Un_membre_ne_change_de_rang_que_s_il_manque_de_biens()
    {
        List<SocialClass> Season(double shortage)
        {
            var group = Group("cadres", Rank.Executives, 1000, 1000);
            group.WealthPerMemberLastSeason = 10;
            group.RecordMoneyShortfall(shortage);
            var structures = new Dictionary<string, Structure> { ["etat"] = new("etat", "État", StructureKind.PoliticalEntity, null), ["commune"] = new("commune", "Commune", StructureKind.PoliticalEntity, "etat") };
            return ClassTransitions.RunSeasonal([group], structures, new Dictionary<string, double> { ["commune"] = 10 });
        }

        Assert.Empty(Season(0).Where(c => c.Population > 0));
        Assert.All(Season(0.5), c => Assert.Equal(Rank.Intermediate, c.Rank));
        Assert.Equal(100, Season(0.5).Sum(c => c.Population));
    }

    [Fact]
    public void Le_surplus_reste_entre_zero_et_le_maximum()
    {
        var world = Start().World;
        Assert.Equal(0.1, world.CommonServiceSurplusOf(Capital), 6);
        world.SetCommonServiceSurplus(Capital, 3);
        Assert.Equal(0.5, world.CommonServiceSurplusOf(Capital), 6);
        world.SetCommonServiceSurplus(Capital, -1);
        Assert.Equal(0, world.CommonServiceSurplusOf(Capital), 6);
    }
}
