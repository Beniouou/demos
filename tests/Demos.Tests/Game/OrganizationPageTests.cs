using Demos.Application;
using Demos.Domain.Politics;
using Demos.Game;

namespace Demos.Tests.Game;

/// <summary>Politique → Organisme (27 décembre 2026) : le brouillon de la page, ses textes et ses messages au journal.</summary>
public class OrganizationPageTests
{
    private const string Capital = PrototypeScenario.FirstCommuneId;
    private static readonly System.DateOnly Day = new(1900, 3, 1);

    [Fact]
    public void Le_budget_suit_la_proposition_tant_que_le_joueur_n_y_touche_pas()
    {
        var draft = new OrganizationDraft();
        draft.Suggest(4_000);
        Assert.Equal(4_000, draft.Budget);
        draft.Suggest(5_000);
        Assert.Equal(5_000, draft.Budget);

        draft.SetBudget(3_000);
        draft.Suggest(6_000);
        Assert.Equal(3_000, draft.Budget);
        Assert.Equal(6_000, draft.Suggested);

        draft.UseSuggested();
        Assert.Equal(6_000, draft.Budget);
        draft.Suggest(7_000);
        Assert.Equal(7_000, draft.Budget);
    }

    [Fact]
    public void Changer_de_territoire_decoche_les_batiments_et_garde_un_nom_ecrit_par_le_joueur()
    {
        var draft = new OrganizationDraft();
        draft.SetManager("a", "Ville A");
        draft.Toggle("puits", true);
        draft.SetManager("a", "Ville A");
        Assert.Single(draft.Buildings);

        draft.SetManager("b", "Ville B");
        Assert.Empty(draft.Buildings);
        Assert.Contains("Ville B", draft.Name);

        draft.SetName("Les Eaux");
        draft.SetManager("a", "Ville A");
        Assert.Equal("Les Eaux", draft.Name);
    }

    [Fact]
    public void Les_reglages_d_un_organisme_passent_par_le_brouillon_sans_changer()
    {
        var settings = new OrganizationSettings(OrganizationObjective.Pollution, 1_234, OrganizationPriority.Schools, true, true);
        var draft = OrganizationDraft.Of(OrganizationDomain.Energy, settings);
        draft.Suggest(9_999);
        Assert.Equal(settings, draft.Settings);
    }

    [Fact]
    public void Enregistrer_un_autre_reglage_garde_le_chauffage_choisi()
    {
        var settings = new OrganizationSettings(OrganizationObjective.Graduates, 1_300, Heating: OrganizationHeating.Cleanest);
        var draft = OrganizationDraft.Of(OrganizationDomain.Education, settings);
        draft.CanBuild = true;
        Assert.Equal(settings with { CanBuild = true }, draft.Settings);

        draft.Heating = OrganizationHeating.Cheapest;
        Assert.Equal(OrganizationHeating.Cheapest, draft.Settings.Heating);
    }

    [Fact]
    public void Changer_de_domaine_remet_le_chauffage_au_moins_cher()
    {
        var draft = new OrganizationDraft();
        draft.SetDomain(OrganizationDomain.Education);
        Assert.Equal(OrganizationHeating.Cheapest, draft.Heating);
        draft.Heating = OrganizationHeating.Cleanest;

        draft.SetDomain(OrganizationDomain.Energy);
        Assert.Equal(OrganizationHeating.Cheapest, draft.Settings.Heating);
    }

    [Fact]
    public void Les_textes_du_chauffage_disent_que_l_organisme_choisit_et_que_le_combustible_se_paie()
    {
        Assert.Equal("Le moins cher", OrganizationText.Heating(OrganizationHeating.Cheapest));
        Assert.Equal("Le moins polluant", OrganizationText.Heating(OrganizationHeating.Cleanest));
        Assert.Contains("choisit son combustible", OrganizationText.ManagedNote);
        Assert.Contains("choisit son combustible", OrganizationText.LockedReason("Éducation"));
        Assert.Contains("prix du marché", OrganizationText.BudgetHint);
    }

    [Fact]
    public void Changer_de_domaine_repart_de_ses_propres_reglages_et_change_le_nom_propose()
    {
        var draft = new OrganizationDraft();
        draft.SetManager("a", "Ville A");
        draft.Toggle("puits", true);
        draft.SetBudget(3_000);
        draft.ServeFirst = OrganizationPriority.Housing;
        draft.ChoosesFuels = true;

        draft.SetDomain(OrganizationDomain.Education);
        draft.Offer(Organizations.ObjectivesFor(draft.Domain, false), Organizations.PrioritiesFor(draft.Domain));
        draft.Suggest(1_300);

        Assert.Equal("Éducation — Ville A", draft.Name);
        Assert.Empty(draft.Buildings);
        Assert.Equal(new OrganizationSettings(OrganizationObjective.Graduates, 1_300), draft.Settings);
    }

    [Fact]
    public void Sans_Promesse_un_organisme_qui_l_enseignait_revient_a_l_objectif_par_defaut()
    {
        var draft = OrganizationDraft.Of(OrganizationDomain.Education, new OrganizationSettings(OrganizationObjective.Promise, 500));
        draft.Offer(Organizations.ObjectivesFor(draft.Domain, true), Organizations.PrioritiesFor(draft.Domain));
        Assert.Equal(OrganizationObjective.Promise, draft.Objective);

        draft.Offer(Organizations.ObjectivesFor(draft.Domain, false), Organizations.PrioritiesFor(draft.Domain));
        Assert.Equal(OrganizationObjective.Graduates, draft.Objective);
    }

    [Theory]
    [InlineData(OrganizationDomain.Energy)]
    [InlineData(OrganizationDomain.Education)]
    public void Chaque_choix_d_un_domaine_a_son_propre_nom(OrganizationDomain domain)
    {
        var objectives = Organizations.ObjectivesFor(domain, true);
        Assert.Equal(objectives.Count, objectives.Select(OrganizationText.Objective).Distinct().Count());
        Assert.Equal(objectives.Count, objectives.Select(OrganizationText.ObjectiveHint).Distinct().Count());
        Assert.DoesNotContain(objectives, o => OrganizationText.Objective(o) == o.ToString());
        var priorities = Organizations.PrioritiesFor(domain);
        Assert.Equal(priorities.Count, priorities.Select(OrganizationText.Priority).Distinct().Count());
    }

    [Fact]
    public void Creer_un_organisme_de_l_education_previent_qu_il_fermera_des_postes()
    {
        var simulation = PrototypeScenario.Create(GameData.Content());
        simulation.AdvanceDay();
        var plan = new GameView(simulation).PlanOrganization(OrganizationDomain.Education, Capital, ["ecole", "universite"], OrganizationObjective.Graduates);

        Assert.Contains("fermera", OrganizationText.ClosesPosts(OrganizationDomain.Education, plan));
        Assert.Null(OrganizationText.ClosesPosts(OrganizationDomain.Energy, plan));
        Assert.Null(OrganizationText.ClosesPosts(OrganizationDomain.Education, plan with { SuggestedBudget = plan.MonthlyWages }));
    }

    [Fact]
    public void Les_places_ouvertes_d_une_ecole_suivent_son_personnel_et_son_energie()
    {
        Assert.Contains("40 sur 100", OrganizationText.OpenPlaces(100, 0.5, 0.8));
        Assert.Contains("aucun personnel", OrganizationText.OpenPlaces(100, 0, 1));
    }

    [Fact]
    public void L_alerte_vient_quand_le_budget_est_nettement_sous_celui_que_propose_le_moteur()
    {
        var view = new GameView(PrototypeScenario.Create(GameData.Content()));
        var suggested = view.PlanOrganization(OrganizationDomain.Energy, Capital, ["puits", "mine"], OrganizationObjective.Security).SuggestedBudget;

        Assert.Null(OrganizationText.LowBudget(suggested, suggested, true));
        Assert.Null(OrganizationText.LowBudget(suggested * 0.95, suggested, true));
        Assert.NotNull(OrganizationText.LowBudget(suggested * 0.85, suggested, true));
        Assert.Contains("puits compris", OrganizationText.LowBudget(0, suggested, true));
        Assert.DoesNotContain("puits", OrganizationText.LowBudget(0, suggested, false));
    }

    [Fact]
    public void Un_refus_montre_la_phrase_du_moteur()
    {
        var simulation = PrototypeScenario.Create(GameData.Content());
        simulation.World.Legitimacy.Add(Simulation.OrganizationPole, 100);
        Assert.Null(simulation.TryCreateOrganization(OrganizationDomain.Energy, Capital, "Énergie", ["puits"], new OrganizationSettings()).Problem);

        var problem = new GameView(simulation).PlanOrganization(OrganizationDomain.Energy, Capital, ["mine"]).Problem;

        Assert.NotNull(problem);
        Assert.Equal($"Impossible : {problem}.", OrganizationText.Refusal(problem));
    }

    [Fact]
    public void Un_organisme_dissous_garde_son_nom_dans_les_depenses_de_legitimite()
    {
        var simulation = PrototypeScenario.Create(GameData.Content());
        simulation.World.Legitimacy.Add(Simulation.OrganizationPole, 100);
        Organization Create(string name) =>
            simulation.TryCreateOrganization(OrganizationDomain.Energy, Capital, name, ["puits"], new OrganizationSettings()).Organization!;
        var first = Create("Les Eaux");
        simulation.DissolveOrganization(first.Id);
        // Le suivant reprend l'identifiant libéré, et porte le nom d'un identifiant de bâtiment : aucun ne doit changer les noms affichés.
        Assert.Equal(first.Id, Create("mine").Id);

        var spendings = new GameView(simulation).LegitimacyLedger().Spendings.Where(s => s.Kind == LegitimacySpendingKind.Organization);

        Assert.Equal(["Création de mine", "Création de Les Eaux"], spendings.Select(s => OrganizationText.Creation(s.Subject)));
    }

    [Fact]
    public void Les_decisions_courantes_vont_au_journal_seulement_les_blocages_en_notification()
    {
        var settings = new MessageSettings();
        Assert.Equal((true, false), settings.Route(new JournalEntry(Day, "Postes", Category: MessageCategory.Organizations, JournalOnly: true)));
        Assert.Equal((true, true), settings.Route(new JournalEntry(Day, "Bloqué", EventWeight.Important, Category: MessageCategory.Organizations)));
        Assert.Equal("Organismes", MessageSettings.Name(MessageCategory.Organizations));

        Assert.True(OrganizationText.IsAlert(OrganizationDecisionKind.Blocked));
        Assert.True(OrganizationText.IsAlert(OrganizationDecisionKind.NoDirection));
        Assert.False(OrganizationText.IsAlert(OrganizationDecisionKind.Posts));
    }
}
