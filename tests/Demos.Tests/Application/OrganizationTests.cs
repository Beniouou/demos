using Demos.Application;
using Demos.Domain.Economy;
using Demos.Domain.Politics;

namespace Demos.Tests.Application;

/// <summary>
/// Les organismes (décidé le 27 décembre 2026) : le joueur les crée et choisit leurs bâtiments ; ils ont leur caisse et leur
/// direction, et décident seuls une fois par mois selon leur objectif et leurs règles.
/// </summary>
public class OrganizationTests
{
    private const string Capital = PrototypeScenario.FirstCommuneId;
    private static readonly string[] EnergyBuildings = ["puits", "mine", "camp-forestier"];

    private static Simulation Start(double communeMoney = 1_000_000)
    {
        var simulation = PrototypeScenario.Create(GameData.Content());
        simulation.World.Legitimacy.Add(Simulation.OrganizationPole, 100);
        simulation.World.CommuneFundOf(Capital).Deposit(communeMoney);
        return simulation;
    }

    private static Organization Create(Simulation simulation, OrganizationSettings settings, string managerId = Capital, params string[] buildings)
    {
        var (organization, problem) = simulation.TryCreateOrganization(OrganizationDomain.Energy, managerId, "Énergie", buildings, settings);
        Assert.Null(problem);
        return organization!;
    }

    private static void AdvanceToNextMonth(Simulation simulation)
    {
        var month = simulation.Clock.Today.Month;
        while (simulation.Clock.Today.Month == month)
            simulation.AdvanceDay();
    }

    [Fact]
    public void Aucun_organisme_au_depart()
    {
        var simulation = Start();

        Assert.Empty(simulation.World.Organizations);
        Assert.Empty(new GameView(simulation).OrganizationList());
        Assert.DoesNotContain(simulation.World.Structures.Values, s => s.OrganizationId is not null);
    }

    [Fact]
    public void Creer_un_organisme_coute_de_la_legitimite_et_lui_verse_son_premier_budget()
    {
        var simulation = Start();
        var world = simulation.World;
        var legitimacy = world.Legitimacy[Simulation.OrganizationPole];
        var fund = world.CommuneFundOf(Capital).Balance;

        var organization = Create(simulation, new OrganizationSettings(MonthlyBudget: 5000), buildings: EnergyBuildings);

        Assert.Equal(legitimacy - Balance.Current.OrganizationLegitimacyCost, world.Legitimacy[Simulation.OrganizationPole], 6);
        Assert.Equal(5000, organization.Fund.Balance, 6);
        Assert.Equal(fund - 5000, world.CommuneFundOf(Capital).Balance, 6);
        Assert.Equal(1, world.Structures[organization.Id].Jobs);
        Assert.All(EnergyBuildings, id => Assert.Equal(organization.Id, world.Structures[id].OrganizationId));
        // Le bâtiment garde sa commune et son propriétaire.
        Assert.All(EnergyBuildings, id => Assert.Equal(Capital, world.CommuneOf(world.Structures[id])));
    }

    [Fact]
    public void Une_caisse_trop_pauvre_verse_ce_qui_lui_reste()
    {
        var simulation = Start(0);
        var available = simulation.World.CommuneFundOf(Capital).Balance;

        var organization = Create(simulation, new OrganizationSettings(MonthlyBudget: available + 1000));

        Assert.Equal(available, organization.Fund.Balance, 6);
        Assert.Equal(0, simulation.World.CommuneFundOf(Capital).Balance, 6);
    }

    [Fact]
    public void Un_refus_ne_depense_rien()
    {
        var simulation = Start();
        var world = simulation.World;
        world.AddStructure(new Structure("commune-2", "Autre", StructureKind.PoliticalEntity, PrototypeScenario.StateId));
        var before = world.Legitimacy[Simulation.OrganizationPole];

        string? Try(string manager, params string[] buildings) =>
            simulation.TryCreateOrganization(OrganizationDomain.Energy, manager, "Énergie", buildings, new OrganizationSettings()).Problem;

        Assert.NotNull(Try(Capital, "mine-de-fer"));
        Assert.NotNull(Try("commune-2", "puits"));
        Assert.NotNull(Try("inconnue"));
        Assert.Equal(before, world.Legitimacy[Simulation.OrganizationPole]);

        Create(simulation, new OrganizationSettings(), buildings: "puits");
        Assert.NotNull(Try(Capital));
        // Un bâtiment n'a qu'un organisme, même si le pays en crée un aussi.
        Assert.NotNull(Try(PrototypeScenario.StateId, "puits"));
        Assert.Null(Try(PrototypeScenario.StateId, "mine"));
    }

    [Fact]
    public void L_organisme_paie_sa_direction_et_les_salaires_de_ses_batiments()
    {
        var simulation = Start();
        var organization = Create(simulation, new OrganizationSettings(MonthlyBudget: 100_000), buildings: "puits");
        simulation.AdvanceDay();

        var world = simulation.World;
        Assert.Equal(1, world.OrganizationStaffingOf(organization.Id), 6);
        var workers = world.Workers["puits"];
        Assert.True(workers > 0);
        var well = world.Structures["puits"];
        var expected = Staffing.WageBillPerJob(well) * workers + Balance.Current.OrganizationDirectorWage;
        Assert.InRange(organization.Fund.Spent, expected * 0.9, expected * 1.5);
    }

    [Fact]
    public void Les_ventes_de_ses_batiments_vont_a_sa_caisse_et_l_argent_ne_se_cree_pas()
    {
        var simulation = Start();
        var organization = Create(simulation, new OrganizationSettings(MonthlyBudget: 100_000), buildings: EnergyBuildings);
        for (var day = 0; day < 10; day++)
            simulation.AdvanceDay();

        Assert.True(organization.SalesThisMonth > 0);
        Assert.Equal(100_000 + organization.SalesThisMonth - organization.Fund.Spent, organization.Fund.Balance, 3);
    }

    [Fact]
    public void Reprendre_un_batiment_ou_dissoudre_rend_tout_a_la_commune()
    {
        var simulation = Start();
        var world = simulation.World;
        world.UpdateStructure(world.Structures["mine"] with { JobsSetByPlayer = true });
        var organization = Create(simulation, new OrganizationSettings(MonthlyBudget: 5000), buildings: EnergyBuildings);

        Assert.True(simulation.RemoveFromOrganization("puits"));
        Assert.False(simulation.RemoveFromOrganization("puits"));
        Assert.Null(world.Structures["puits"].OrganizationId);
        Assert.False(world.Structures["puits"].JobsSetByPlayer);

        var fund = world.CommuneFundOf(Capital).Balance;
        Assert.True(simulation.DissolveOrganization(organization.Id));
        Assert.Equal(fund + 5000, world.CommuneFundOf(Capital).Balance, 6);
        Assert.Empty(world.Organizations);
        Assert.False(world.Structures.ContainsKey(organization.Id));
        Assert.Null(world.Structures["mine"].OrganizationId);
        // Les postes que le joueur avait fixés à la main le restent.
        Assert.True(world.Structures["mine"].JobsSetByPlayer);
        simulation.AdvanceDay();
    }

    [Fact]
    public void La_direction_grandit_avec_les_batiments()
    {
        Assert.Equal(1, Organizations.DirectorsFor(0));
        Assert.Equal(1, Organizations.DirectorsFor(4));
        Assert.Equal(2, Organizations.DirectorsFor(5));
    }

    [Fact]
    public void Un_batiment_confie_allege_la_commune_quand_la_direction_travaille()
    {
        var simulation = Start();
        var world = simulation.World;
        for (var i = 0; i < 6; i++)
            world.AddStructure(world.Structures["puits"] with { Id = $"puits-{i}", Name = $"Puits {i}" });
        simulation.AdvanceDay();
        var before = world.Extension.Loads[Capital];
        var ids = Enumerable.Range(0, 6).Select(i => $"puits-{i}").ToArray();
        Create(simulation, new OrganizationSettings(MonthlyBudget: 100_000), buildings: ids);

        // Pas encore de cadre au travail : l'organisme ne fait qu'ajouter sa propre charge.
        var load = world.Extension.Loads[Capital];
        Assert.Equal(6, load.OrganizedBuildings);
        Assert.Equal(1, load.Organizations);
        Assert.True(load.Charge > before.Charge);

        simulation.AdvanceDay();
        simulation.AdvanceDay();
        // Six bâtiments à moitié et l'organisme : 2 de moins sur 40.
        Assert.Equal(before.Charge - 2 / Balance.Current.ExtensionBuildingCapacity, world.Extension.Loads[Capital].Charge, 2);
    }

    [Fact]
    public void L_organisme_ferme_les_postes_en_trop_et_dit_pourquoi()
    {
        var simulation = Start();
        var organization = Create(simulation, new OrganizationSettings(OrganizationObjective.Cost, 100_000), buildings: "puits");
        var world = simulation.World;
        for (var i = 0; i < 3; i++)
            world.AddStructure(world.Structures["puits"] with { Id = $"puits-{i}", OrganizationId = null });
        AdvanceToNextMonth(simulation);

        var well = world.Structures["puits"];
        Assert.True(well.Jobs < 20);
        Assert.Equal(20, well.JobCapacity);
        var decision = organization.Decisions.First(d => d.Kind == OrganizationDecisionKind.Posts);
        Assert.Equal("puits", decision.BuildingId);
        Assert.Contains("postes", decision.Text);
    }

    [Fact]
    public void Sans_cadre_l_organisme_ne_decide_rien()
    {
        var simulation = Start();
        // Un organisme sans argent ne garde pas sa direction.
        var organization = Create(simulation, new OrganizationSettings(OrganizationObjective.Cost), buildings: "puits");
        var world = simulation.World;
        world.UpdateStructure(world.Structures[organization.Id] with { Wages = null });
        foreach (var group in world.Classes.Where(c => c.Rank == Demos.Domain.Population.Rank.Executives))
            group.TransferMembersTo(world.Classes.First(c => c.Rank == Demos.Domain.Population.Rank.Workers), group.Population);
        var posts = world.Structures["puits"].Jobs;
        AdvanceToNextMonth(simulation);

        Assert.Equal(posts, world.Structures["puits"].Jobs);
        Assert.Equal(OrganizationDecisionKind.NoDirection, Assert.Single(organization.Decisions).Kind);
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void Il_ne_construit_que_si_le_joueur_le_permet(bool allowed)
    {
        var simulation = Start();
        var world = simulation.World;
        world.MarketOf(Capital).Offer("materiaux-de-construction", 5000, "prive");
        // Un seul poste au puits : même au complet, l'eau manque.
        world.UpdateStructure(world.Structures["puits"] with { Jobs = 1, Capacity = 1 });
        var organization = Create(simulation, new OrganizationSettings(MonthlyBudget: 100_000, CanBuild: allowed), buildings: "puits");
        AdvanceToNextMonth(simulation);

        var sites = world.ConstructionSites.Where(s => s.Building.OrganizationId == organization.Id).ToList();
        if (!allowed)
        {
            Assert.Empty(sites);
            Assert.Contains(organization.Decisions, d => d.Kind == OrganizationDecisionKind.Blocked && d.Text.Contains("droit de construire"));
            return;
        }

        var site = Assert.Single(sites);
        Assert.Equal(Energy.Water, site.Building.Production!.Value.ProductId);
        Assert.Contains(organization.Decisions, d => d.Kind == OrganizationDecisionKind.Construction && d.BuildingId == site.Building.Id);
        while (world.ConstructionSites.Any(s => s.Building.Id == site.Building.Id))
            simulation.AdvanceDay();
        Assert.Equal(organization.Id, world.Structures[site.Building.Id].OrganizationId);
    }

    [Fact]
    public void Un_chantier_d_un_organisme_dissous_revient_a_la_commune()
    {
        var simulation = Start();
        var world = simulation.World;
        world.MarketOf(Capital).Offer("materiaux-de-construction", 5000, "prive");
        world.UpdateStructure(world.Structures["puits"] with { Jobs = 1, Capacity = 1 });
        var organization = Create(simulation, new OrganizationSettings(MonthlyBudget: 100_000, CanBuild: true), buildings: "puits");
        AdvanceToNextMonth(simulation);
        var id = world.ConstructionSites.Single(s => s.Building.OrganizationId == organization.Id).Building.Id;
        simulation.DissolveOrganization(organization.Id);
        while (world.ConstructionSites.Any(s => s.Building.Id == id))
            simulation.AdvanceDay();

        Assert.Null(world.Structures[id].OrganizationId);
        Assert.False(world.Structures[id].JobsSetByPlayer);
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void Il_choisit_le_combustible_le_moins_cher_des_batiments_qu_il_a_le_droit_de_regler(bool everywhere)
    {
        var simulation = Start();
        var world = simulation.World;
        world.MarketOf(Capital).Offer("charbon", 100_000, "prive");
        Create(simulation, new OrganizationSettings(OrganizationObjective.Cost, 100_000, ChoosesFuels: everywhere), buildings: EnergyBuildings);
        var school = world.Structures.Values.First(b => b.Kind == StructureKind.Building && b.Ownership == Ownership.Public
            && b.OrganizationId is null && world.TierOf(b) == 1 && Energy.UnitsOf(b) > 0).Id;
        var before = world.Structures[school].HeatingProductId;
        AdvanceToNextMonth(simulation);

        Assert.Equal("charbon", world.Structures["puits"].HeatingProductId);
        Assert.Equal(everywhere ? "charbon" : before, world.Structures[school].HeatingProductId);
    }

    [Fact]
    public void Il_quitte_un_combustible_qui_manque_et_ne_passe_pas_a_un_stock_trop_petit()
    {
        var simulation = Start();
        var world = simulation.World;
        world.MarketOf(Capital).Offer("charbon", 100_000, "prive");
        Create(simulation, new OrganizationSettings(OrganizationObjective.Pollution, 100_000), buildings: "puits");
        world.UpdateStructure(world.Structures["puits"] with { HeatingProductId = "charbon" });
        world.MarketOf(Capital).Keep("bois", 0);
        AdvanceToNextMonth(simulation);
        Assert.Equal("charbon", world.Structures["puits"].HeatingProductId);

        world.UpdateStructure(world.Structures["puits"] with { HeatingProductId = "bois" });
        world.FuelStockOf(world.Structures["puits"]).Keep("bois", 0);
        while (simulation.Clock.Today.AddDays(1).Day != 1)
        {
            world.MarketOf(Capital).Keep("bois", 0);
            world.FuelStockOf(world.Structures["puits"]).Keep("bois", 0);
            simulation.AdvanceDay();
        }
        world.MarketOf(Capital).Keep("bois", 0);
        world.FuelStockOf(world.Structures["puits"]).Keep("bois", 0);
        simulation.AdvanceDay();
        Assert.Equal("charbon", world.Structures["puits"].HeatingProductId);
    }

    [Fact]
    public void Au_premier_janvier_il_rend_son_surplus()
    {
        var simulation = Start();
        var organization = Create(simulation, new OrganizationSettings(MonthlyBudget: 20_000), buildings: "puits");
        while (simulation.Clock.Today is not { Month: 12, Day: 31 })
            simulation.AdvanceDay();
        // Le joueur baisse le budget : la caisse dépasse alors son plafond.
        simulation.SetOrganizationSettings(organization.Id, organization.Settings with { MonthlyBudget = 1000 });
        var before = organization.Fund.Balance;
        simulation.AdvanceDay();

        var surplus = organization.Decisions.FirstOrDefault(d => d.Kind == OrganizationDecisionKind.Surplus);
        Assert.NotNull(surplus);
        Assert.True(organization.Fund.Balance < before / 2);
        Assert.InRange(organization.Fund.Balance, organization.MonthlySpending * 2.5, organization.FundCeiling);
    }

    [Fact]
    public void Le_budget_s_arrete_au_plafond_de_la_caisse()
    {
        var simulation = Start();
        var organization = Create(simulation, new OrganizationSettings(MonthlyBudget: 20_000), buildings: "puits");
        for (var month = 0; month < 5; month++)
            AdvanceToNextMonth(simulation);

        // Le puits coûte bien moins que 20 000 par mois : la caisse reste à un mois de budget, au lieu d'en entasser six.
        Assert.True(organization.MonthlySpending * 3 < 20_000);
        Assert.Equal(20_000, organization.FundCeiling, 6);
        Assert.InRange(organization.Fund.Balance, 19_000, 20_000);
    }

    [Fact]
    public void Un_organisme_ruine_recoit_quand_meme_son_budget_et_rouvre_ses_postes()
    {
        var simulation = Start();
        var organization = Create(simulation, new OrganizationSettings(), buildings: "puits");
        AdvanceToNextMonth(simulation);
        AdvanceToNextMonth(simulation);
        Assert.Equal(0, simulation.World.Structures["puits"].Jobs);

        simulation.SetOrganizationSettings(organization.Id, organization.Settings with { MonthlyBudget = 20_000 });
        AdvanceToNextMonth(simulation);
        AdvanceToNextMonth(simulation);
        Assert.True(simulation.World.Structures["puits"].Jobs > 0);
    }

    [Fact]
    public void Le_joueur_ne_regle_pas_les_postes_d_un_batiment_confie()
    {
        var simulation = Start();
        var world = simulation.World;
        var organization = Create(simulation, new OrganizationSettings(), buildings: "puits");
        var well = world.Structures["puits"];

        simulation.UpdateBuilding(well with { Jobs = 2, HeatingProductId = "charbon", OrganizationId = null, Name = "Vieux puits" });

        Assert.Equal(well with { Name = "Vieux puits" }, world.Structures["puits"]);
        Assert.Equal(organization.Id, world.Structures["puits"].OrganizationId);
    }

    [Fact]
    public void Un_batiment_qui_n_est_plus_public_quitte_l_organisme()
    {
        var simulation = Start();
        var world = simulation.World;
        var organization = Create(simulation, new OrganizationSettings(), buildings: "mine");
        world.UpdateStructure(world.Structures["mine"] with { Ownership = Ownership.Cooperative });

        Assert.Null(world.Structures["mine"].OrganizationId);
        Assert.Empty(world.BuildingsOfOrganization(organization.Id));
    }

    [Fact]
    public void Un_organisme_du_pays_siege_dans_la_capitale_et_est_paye_par_le_tresor()
    {
        var simulation = Start();
        var world = simulation.World;
        world.Treasury.Deposit(100_000);
        var treasury = world.Treasury.Balance;
        var organization = Create(simulation, new OrganizationSettings(MonthlyBudget: 5000), PrototypeScenario.StateId, "puits");

        Assert.Equal(treasury - 5000, world.Treasury.Balance, 6);
        Assert.Equal(Capital, world.CommuneOf(world.Structures[organization.Id]));
        simulation.AdvanceDay();
        Assert.Equal(1, world.OrganizationStaffingOf(organization.Id), 6);
        Assert.Same(organization, world.OrganizationServing(Capital, OrganizationDomain.Energy));
    }

    [Fact]
    public void Servir_d_abord_change_l_ordre_quand_l_energie_manque()
    {
        var home = new Structure("maison", "Maison", StructureKind.Building, Capital, HousingPlaces: 100);
        var school = new Structure("ecole", "École", StructureKind.Building, Capital, SchoolPlaces: 100);

        Assert.Equal(0, Organizations.ServiceRank(OrganizationPriority.Housing, home));
        Assert.Equal(1, Organizations.ServiceRank(OrganizationPriority.Housing, school));
        Assert.Equal(0, Organizations.ServiceRank(OrganizationPriority.Schools, school));
        Assert.Equal(Organizations.ServiceRank(OrganizationPriority.None, home), Organizations.ServiceRank(OrganizationPriority.None, school));
    }

    [Fact]
    public void Les_logements_servis_d_abord_ont_plus_d_eau_quand_elle_manque()
    {
        double Share(OrganizationPriority priority)
        {
            var simulation = Start();
            var world = simulation.World;
            world.UpdateStructure(world.Structures["puits"] with { Jobs = 4, Capacity = 4 });
            Create(simulation, new OrganizationSettings(MonthlyBudget: 100_000, ServeFirst: priority), buildings: "puits");
            for (var day = 0; day < 20; day++)
                simulation.AdvanceDay();
            return world.Structures.Values.Where(s => s.HousingPlaces > 0 && world.TierOf(s) == 1).Average(world.EnergyShareOf);
        }

        Assert.True(Share(OrganizationPriority.Housing) > Share(OrganizationPriority.Production));
    }

    [Fact]
    public void Les_batiments_quittent_l_organisme_quand_leur_commune_sort_du_territoire()
    {
        var simulation = PrototypeScenario.Create(GameData.Content());
        var world = simulation.World;
        foreach (var id in new[] { "commune-2", "commune-3" })
            world.AddStructure(new Structure(id, id, StructureKind.PoliticalEntity, PrototypeScenario.StateId));
        world.AddStructure(world.Structures["puits"] with { Id = "puits-2", ParentId = "commune-2" });
        PrefectureTests.GivePrefectureMaterials(simulation, Capital);
        world.Legitimacy.Add(Simulation.OrganizationPole, 200);
        var prefecture = simulation.TryFoundPrefecture("Nord", PrototypeScenario.StateId, [Capital, "commune-2"], Capital,
            PaymentMode.StockFirst, Simulation.OrganizationPole)!;
        // Pas d'organisme tant que le siège n'est pas bâti.
        Assert.NotNull(simulation.OrganizationProblem(OrganizationDomain.Energy, prefecture.Id, []));
        while (world.ConstructionSites.Count > 0)
            simulation.AdvanceDay();
        var organization = Create(simulation, new OrganizationSettings(), prefecture.Id, "puits", "puits-2");

        Assert.True(simulation.TryAttach("commune-2", PrototypeScenario.StateId, Simulation.OrganizationPole));

        Assert.Equal("puits", Assert.Single(world.BuildingsOfOrganization(organization.Id)).Id);
    }

    [Fact]
    public void Le_budget_propose_est_juste_avant_meme_le_premier_jour()
    {
        var simulation = Start();
        double Suggested() => new GameView(simulation).PlanOrganization(OrganizationDomain.Energy, Capital, EnergyBuildings).SuggestedBudget;

        var before = Suggested();
        for (var day = 0; day < 5; day++)
            simulation.AdvanceDay();

        // Au premier jour, les ventes ne sont pas encore connues : un peu plus, jamais nettement moins.
        Assert.InRange(before, Suggested() * 0.95, Suggested() * 1.4);
    }

    [Theory]
    [InlineData(0)]
    [InlineData(3)]
    [InlineData(60)]
    public void Au_budget_propose_il_ne_signale_pas_de_faux_manque(int day)
    {
        var simulation = Start();
        for (var i = 0; i < day; i++)
            simulation.AdvanceDay();
        var budget = new GameView(simulation).PlanOrganization(OrganizationDomain.Energy, Capital, EnergyBuildings).SuggestedBudget;
        var organization = Create(simulation, new OrganizationSettings(MonthlyBudget: budget), buildings: EnergyBuildings);

        for (var month = 0; month < 8; month++)
            AdvanceToNextMonth(simulation);

        Assert.True(organization.CoverageLastMonth > 0.97);
        Assert.DoesNotContain(organization.Decisions, d => d.Kind == OrganizationDecisionKind.Blocked);
    }

    [Fact]
    public void Un_budget_trop_bas_est_toujours_signale()
    {
        var simulation = Start();
        var organization = Create(simulation, new OrganizationSettings(MonthlyBudget: 3_000), buildings: EnergyBuildings);

        AdvanceToNextMonth(simulation);
        AdvanceToNextMonth(simulation);

        Assert.Contains(organization.Decisions, d => d.Kind == OrganizationDecisionKind.Blocked && d.Text.Contains("sa caisse ne suffit pas"));
    }

    [Fact]
    public void Le_budget_propose_ne_paie_que_les_postes_necessaires()
    {
        var simulation = Start();
        for (var day = 0; day < 40; day++)
            simulation.AdvanceDay();
        var view = new GameView(simulation);
        double Budget(OrganizationObjective objective, params string[] buildings) =>
            view.PlanOrganization(OrganizationDomain.Energy, Capital, buildings, objective).SuggestedBudget;

        var plan = view.PlanOrganization(OrganizationDomain.Energy, Capital, EnergyBuildings);
        // La mine a plus de postes ouverts qu'il n'en faut : ils ne sont pas dans le budget.
        Assert.InRange(plan.SuggestedBudget, 1, plan.MonthlyWages * 1.1 - plan.MonthlySales - 1000);
        Assert.True(Budget(OrganizationObjective.Cost, EnergyBuildings) < plan.SuggestedBudget);

        // Un deuxième puits confié ne double pas les postes d'eau, ni donc le budget (les ventes comptées baissent, par prudence).
        var one = Budget(OrganizationObjective.Security, "puits");
        simulation.World.AddStructure(simulation.World.Structures["puits"] with { Id = "puits-2" });
        Assert.InRange(Budget(OrganizationObjective.Security, "puits", "puits-2"), one * 0.5, one * 1.6);
    }

    [Theory]
    [InlineData(OrganizationObjective.Security)]
    [InlineData(OrganizationObjective.Cost)]
    public void Le_budget_propose_suffit_a_fournir_l_energie(OrganizationObjective objective)
    {
        var simulation = Start();
        for (var day = 0; day < 40; day++)
            simulation.AdvanceDay();
        var budget = new GameView(simulation).PlanOrganization(OrganizationDomain.Energy, Capital, EnergyBuildings, objective).SuggestedBudget;
        var organization = Create(simulation, new OrganizationSettings(objective, budget), buildings: EnergyBuildings);
        for (var month = 0; month < 6; month++)
            AdvanceToNextMonth(simulation);

        Assert.True(organization.CoverageLastMonth > 0.97, $"{organization.CoverageLastMonth}");
    }

    [Fact]
    public void L_interface_lit_le_cout_les_batiments_possibles_et_l_organisme()
    {
        var simulation = Start();
        var view = new GameView(simulation);

        Assert.Equal(EnergyBuildings.Order(), view.BuildingsForOrganization(OrganizationDomain.Energy, Capital).Select(b => b.Id).Order());
        var plan = view.PlanOrganization(OrganizationDomain.Energy, Capital, EnergyBuildings);
        Assert.Null(plan.Problem);
        Assert.Equal(1, plan.Directors);
        Assert.True(plan.MonthlyWages > 0);

        var organization = Create(simulation, new OrganizationSettings(MonthlyBudget: 5000), buildings: EnergyBuildings);
        var read = Assert.Single(view.OrganizationList());
        Assert.Equal(plan.MonthlyWages, read.MonthlyWages, 6);
        Assert.Equal(3, read.Buildings.Count);
        Assert.Equal(5000, read.Fund, 6);
        Assert.Null(read.CoverageLastMonth);
        Assert.Empty(view.BuildingsForOrganization(OrganizationDomain.Energy, Capital));

        // Dans l'arbre des structures, ses bâtiments sont sous lui, une seule fois.
        var nodes = new List<StructureNode>();
        void Walk(StructureNode node) { nodes.Add(node); foreach (var child in node.Children) Walk(child); }
        foreach (var root in view.StructureTree())
            Walk(root);
        Assert.Equal(nodes.Count, nodes.Select(n => n.Id).Distinct().Count());
        Assert.Equal(3, nodes.Single(n => n.Id == organization.Id).Children.Count);
    }
}
