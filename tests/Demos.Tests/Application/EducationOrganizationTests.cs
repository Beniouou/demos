using Demos.Application;
using Demos.Domain.Economy;
using Demos.Domain.Politics;
using Demos.Domain.Population;

namespace Demos.Tests.Application;

/// <summary>
/// L'éducation (décidé le 27 décembre 2026) : le personnel d'une école ouvre ses places, les points ne s'entassent plus, et un
/// organisme règle les postes des écoles et des universités selon son objectif.
/// </summary>
public class EducationOrganizationTests
{
    private const string Capital = PrototypeScenario.FirstCommuneId;
    private static readonly string[] Schools = ["ecole", "universite"];

    private static Simulation Start(double communeMoney = 1_000_000, int days = 3)
    {
        var simulation = PrototypeScenario.Create(GameData.Content());
        simulation.World.Legitimacy.Add(Simulation.OrganizationPole, 100);
        simulation.World.CommuneFundOf(Capital).Deposit(communeMoney);
        for (var day = 0; day < days; day++)
            simulation.AdvanceDay();
        return simulation;
    }

    private static Organization Create(Simulation simulation, OrganizationSettings settings, params string[] buildings)
    {
        var (organization, problem) = simulation.TryCreateOrganization(
            OrganizationDomain.Education, Capital, "Éducation", buildings.Length > 0 ? buildings : Schools, settings);
        Assert.Null(problem);
        return organization!;
    }

    private static void AdvanceMonths(Simulation simulation, int months)
    {
        for (var i = 0; i < months; i++)
        {
            var month = simulation.Clock.Today.Month;
            while (simulation.Clock.Today.Month == month)
                simulation.AdvanceDay();
        }
    }

    private static void SetPosts(Simulation simulation, string id, int posts)
    {
        var building = simulation.World.Structures[id];
        simulation.UpdateBuilding(building with { Jobs = posts, Capacity = building.JobCapacity, JobsSetByPlayer = true });
    }

    private static double PointsOfTheDay(Simulation simulation, Rank rank)
    {
        double Points() => simulation.World.Classes.Where(c => c.Rank == rank).Sum(c => c.EducationPoints + c.AdvancedEducationPoints);
        var before = Points();
        simulation.AdvanceDay();
        return Points() - before;
    }

    private static double Budget(Simulation simulation, OrganizationObjective objective) =>
        new GameView(simulation).PlanOrganization(OrganizationDomain.Education, Capital, Schools, objective).SuggestedBudget;

    [Theory]
    [InlineData(25, 1.0)]
    [InlineData(10, 0.4)]
    [InlineData(0, 0.0)]
    public void Les_places_d_une_ecole_suivent_ses_postes_pourvus(int posts, double share)
    {
        var simulation = Start();
        SetPosts(simulation, "ecole", posts);

        var points = PointsOfTheDay(simulation, Rank.Workers);

        var energy = simulation.World.EnergyEffectOf(simulation.World.Structures["ecole"]);
        Assert.Equal(500 * share * energy, points, 3);
    }

    [Fact]
    public void Une_classe_ne_garde_que_quelques_annees_de_promotions()
    {
        var simulation = Start(days: 0);
        var workers = simulation.World.Classes.First(c => c.Rank == Rank.Workers);
        workers.EducationPoints = 1_000_000;

        simulation.AdvanceDay();

        Assert.Equal(2 * 0.02 * 365 * workers.Population, workers.EducationPoints, 3);
        // Les élèves de la saison restent comptés : ils apprennent toujours La Promesse.
        Assert.True(workers.SeasonPupils > 0);
    }

    [Fact]
    public void Il_n_accepte_que_les_etablissements_publics()
    {
        var simulation = Start();
        var view = new GameView(simulation);

        Assert.Equal(Schools, view.BuildingsForOrganization(OrganizationDomain.Education, Capital).Select(b => b.Id).Order());
        Assert.NotNull(simulation.OrganizationProblem(OrganizationDomain.Education, Capital, ["puits"]));
        Assert.NotNull(simulation.OrganizationProblem(OrganizationDomain.Energy, Capital, ["ecole"]));
    }

    [Fact]
    public void Un_organisme_de_chaque_domaine_peut_servir_la_meme_commune()
    {
        var simulation = Start();
        Create(simulation, new OrganizationSettings(MonthlyBudget: 2_000));

        Assert.Null(simulation.OrganizationProblem(OrganizationDomain.Energy, Capital, ["puits"]));
        Assert.NotNull(simulation.OrganizationProblem(OrganizationDomain.Education, Capital, []));
    }

    [Fact]
    public void Les_reglages_restent_ceux_de_son_domaine()
    {
        var simulation = Start();
        var organization = Create(simulation, new OrganizationSettings(OrganizationObjective.Pollution, 2_000, OrganizationPriority.Housing, false, true));

        Assert.Equal(OrganizationObjective.Graduates, organization.Settings.Objective);
        Assert.Equal(OrganizationPriority.None, organization.Settings.ServeFirst);
        Assert.False(organization.Settings.ChoosesFuels);
        // Sans Promesse, pas d'objectif « Enseigner La Promesse ».
        Assert.DoesNotContain(OrganizationObjective.Promise, new GameView(simulation).ObjectivesFor(OrganizationDomain.Education));
        simulation.SetOrganizationSettings(organization.Id, new OrganizationSettings(OrganizationObjective.Promise, 2_000));
        Assert.Equal(OrganizationObjective.Graduates, organization.Settings.Objective);
    }

    [Fact]
    public void Le_personnel_en_place_est_paye_jusqu_a_sa_premiere_decision()
    {
        var simulation = Start();
        var fund = simulation.World.CommuneFundOf(Capital).Balance;
        var organization = Create(simulation, new OrganizationSettings(MonthlyBudget: Budget(simulation, OrganizationObjective.Graduates)));

        Assert.True(organization.Fund.Balance > organization.Settings.MonthlyBudget);
        Assert.Equal(fund - organization.Fund.Balance, simulation.World.CommuneFundOf(Capital).Balance, 6);
        var month = simulation.Clock.Today.Month;
        while (simulation.Clock.Today.Month == month)
        {
            simulation.AdvanceDay();
            Assert.True(organization.Fund.Balance > 0);
        }
    }

    [Fact]
    public void Sans_budget_il_ne_recoit_rien()
    {
        var simulation = Start();

        Assert.Equal(0, Create(simulation, new OrganizationSettings()).Fund.Balance, 6);
    }

    [Fact]
    public void Former_le_plus_possible_ferme_les_places_inutiles_sans_perdre_de_promotions()
    {
        var simulation = Start();
        var budget = Budget(simulation, OrganizationObjective.Graduates);
        var organization = Create(simulation, new OrganizationSettings(OrganizationObjective.Graduates, budget));

        AdvanceMonths(simulation, 8);

        var world = simulation.World;
        Assert.InRange(world.Structures["ecole"].Jobs, 4, 7);
        Assert.InRange(world.Structures["universite"].Jobs, 3, 7);
        Assert.True(organization.CoverageLastMonth > 0.98, $"{organization.CoverageLastMonth}");
        Assert.DoesNotContain(organization.Decisions, d => d.Kind == OrganizationDecisionKind.Blocked);
        Assert.Contains(organization.Decisions, d => d.Text.Contains("promotions visées par an"));

        // Une année entière à ce rythme fait toujours monter la limite de 2 %.
        AdvanceMonths(simulation, 4);
        AdvanceMonths(simulation, 11);
        var workers = world.Classes.Where(c => c.Rank == Rank.Workers).ToList();
        Assert.True(workers.Sum(c => c.EducationPoints) >= workers.Sum(c => c.Population) * 0.02 * 365 * 0.95);
    }

    [Theory]
    [InlineData(OrganizationObjective.Graduates)]
    [InlineData(OrganizationObjective.FreeJobs)]
    public void Au_budget_propose_il_ne_signale_pas_de_faux_manque(OrganizationObjective objective)
    {
        var simulation = Start();
        var organization = Create(simulation, new OrganizationSettings(objective, Budget(simulation, objective)));
        for (var month = 0; month < 24; month++)
        {
            AdvanceMonths(simulation, 1);
            Assert.DoesNotContain(organization.Decisions, d => d.Kind == OrganizationDecisionKind.Blocked);
        }
    }

    [Fact]
    public void Suivre_les_emplois_forme_moins_quand_les_emplois_manquent()
    {
        int Posts(OrganizationObjective objective)
        {
            var simulation = Start();
            Create(simulation, new OrganizationSettings(objective, 10_000));
            AdvanceMonths(simulation, 6);
            return simulation.World.Structures["ecole"].Jobs;
        }

        // Les professions intermédiaires ont déjà du chômage au départ : il garde le quart.
        Assert.InRange(Posts(OrganizationObjective.FreeJobs), 1, 2);
        Assert.True(Posts(OrganizationObjective.Graduates) > 2);
    }

    [Fact]
    public void Suivre_les_emplois_forme_a_la_limite_quand_les_emplois_abondent()
    {
        var simulation = Start();
        var world = simulation.World;
        world.AddStructure(world.Structures["ferme"] with { Id = "ferme-2", StaffRatios = new Dictionary<Rank, double> { [Rank.Intermediate] = 5 } });
        var view = new GameView(simulation);

        double Suggest(OrganizationObjective objective) =>
            view.PlanOrganization(OrganizationDomain.Education, Capital, ["ecole"], objective).SuggestedBudget;

        Assert.Equal(Suggest(OrganizationObjective.Graduates), Suggest(OrganizationObjective.FreeJobs));
    }

    [Fact]
    public void Enseigner_la_Promesse_garde_toutes_les_places()
    {
        var simulation = Start();
        simulation.World.PromiseState = new PromiseState(new PromiseDefinition("eg-co", "La Table Commune", ["EG", "CO"]), [], founded: simulation.Clock.Today);
        var budget = Budget(simulation, OrganizationObjective.Promise);
        Assert.True(budget > 3 * Budget(simulation, OrganizationObjective.Graduates));
        var organization = Create(simulation, new OrganizationSettings(OrganizationObjective.Promise, budget));

        AdvanceMonths(simulation, 4);

        Assert.Equal(OrganizationObjective.Promise, organization.Settings.Objective);
        Assert.Equal(25, simulation.World.Structures["ecole"].Jobs);
        Assert.Equal(40, simulation.World.Structures["universite"].Jobs);

        // La Promesse abandonnée, il revient à son objectif par défaut.
        simulation.ContinueWithoutPromise();
        AdvanceMonths(simulation, 4);
        Assert.True(simulation.World.Structures["ecole"].Jobs < 12);
    }

    [Theory]
    [InlineData(OrganizationPriority.BasicSchools)]
    [InlineData(OrganizationPriority.Universities)]
    public void Quand_l_argent_manque_il_sert_d_abord_ce_que_le_joueur_a_choisi(OrganizationPriority priority)
    {
        var simulation = Start();
        var organization = Create(simulation, new OrganizationSettings(OrganizationObjective.Graduates, 720, priority));

        AdvanceMonths(simulation, 4);

        var (school, university) = (simulation.World.Structures["ecole"].Jobs, simulation.World.Structures["universite"].Jobs);
        if (priority == OrganizationPriority.BasicSchools)
            Assert.True(school >= 5 && university < 4, $"{school} {university}");
        else
            Assert.True(university >= 4 && school < 5, $"{school} {university}");
        Assert.Contains(organization.Decisions, d => d.Kind == OrganizationDecisionKind.Blocked && d.Text.Contains("sa caisse ne suffit pas"));
    }

    [Fact]
    public void Les_autres_ecoles_de_la_commune_comptent()
    {
        var simulation = Start();
        simulation.World.AddStructure(simulation.World.Structures["ecole"] with { Id = "ecole-2" });
        simulation.AdvanceDay();
        Create(simulation, new OrganizationSettings(OrganizationObjective.Graduates, 5_000), "ecole");

        AdvanceMonths(simulation, 6);

        // L'autre école, à la charge du pays, forme déjà bien assez.
        Assert.Equal(0, simulation.World.Structures["ecole"].Jobs);
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void Il_construit_une_ecole_ou_il_n_y_en_a_pas_s_il_en_a_le_droit(bool canBuild)
    {
        var simulation = Start();
        var world = simulation.World;
        simulation.UpdateBuilding(world.Structures["ecole"] with { SchoolPlaces = 0 });
        var organization = Create(simulation, new OrganizationSettings(OrganizationObjective.Graduates, 60_000, CanBuild: canBuild), "universite");

        AdvanceMonths(simulation, 5);

        var built = world.Structures.Values.Concat(world.ConstructionSites.Select(s => s.Building))
            .Where(b => b.OrganizationId == organization.Id && b.SchoolLevel == EducationLevel.Basic && b.SchoolPlaces > 0).ToList();
        if (canBuild)
        {
            // À la taille du besoin, et une seule fois.
            Assert.InRange(Assert.Single(built).SchoolPlaces, 50, 200);
            Assert.Single(organization.Decisions, d => d.Kind == OrganizationDecisionKind.Construction);
        }
        else
        {
            Assert.Empty(built);
            // Noté une seule fois, pas chaque mois.
            Assert.Single(organization.Decisions, d => d.Text.Contains("pas le droit de construire"));
        }
    }

    [Fact]
    public void Dissous_il_rend_ses_ecoles_et_sa_caisse()
    {
        var simulation = Start();
        var organization = Create(simulation, new OrganizationSettings(MonthlyBudget: 5_000));
        var total = simulation.World.CommuneFundOf(Capital).Balance + organization.Fund.Balance;

        Assert.True(simulation.DissolveOrganization(organization.Id));

        Assert.Equal(total, simulation.World.CommuneFundOf(Capital).Balance, 6);
        Assert.All(Schools, id => Assert.Null(simulation.World.Structures[id].OrganizationId));
    }
}
