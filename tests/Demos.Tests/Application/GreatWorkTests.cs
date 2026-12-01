using Demos.Application;
using Demos.Domain.Acts;
using Demos.Domain.Economy;
using Demos.Domain.Politics;

namespace Demos.Tests.Application;

/// <summary>Les trois actes et le Grand Œuvre (décidé le 30 novembre 2026).</summary>
public class GreatWorkTests
{
    private static readonly GreatWorkCatalogue Catalogue = GameData.Content().LoadGreatWorks();

    private static Simulation NewGame()
    {
        var simulation = PrototypeScenario.Create(GameData.Content());
        simulation.LoadActs(Catalogue);
        return simulation;
    }

    /// <summary>Achève l'Athanor en un jour, comme si l'exil était derrière nous.</summary>
    private static void BuildAthanor(Simulation simulation)
    {
        var world = simulation.World;
        world.Acts.ExileOver = true;
        var commune = world.Communes.First().Id;
        world.AddConstructionSite(new ConstructionSite(
            new Structure("athanor-1", "Athanor", StructureKind.Building, commune, TypeId: Simulation.AthanorTypeId), 1));
        simulation.AdvanceDay();
    }

    [Fact]
    public void Le_contenu_des_actes_se_charge_douze_Oeuvres_et_quatre_questions()
    {
        Assert.Equal(12, Catalogue.Works.Count);
        Assert.Equal(4, Catalogue.Questions.Count);
        Assert.All(Catalogue.Questions, q => Assert.Equal(3, q.Answers.Count));
        Assert.All(Catalogue.Questions.SelectMany(q => q.Answers), a => Assert.Equal(2, a.Trials.Count));
        Assert.All(Catalogue.Works, w => Assert.Equal(3, w.Stages.Count));
        Assert.Equal(["SE", "EC"], Catalogue.Work("cite-sans-travail")!.ExcludedBy);
        Assert.Empty(Catalogue.Work("caveau")!.ExcludedBy);
    }

    [Fact]
    public void Chaque_Oeuvre_est_appele_par_deux_ou_trois_reponses()
    {
        var answers = Catalogue.Questions.SelectMany(q => q.Answers).ToList();
        foreach (var work in Catalogue.Works)
            Assert.InRange(answers.Count(a => a.Works.Contains(work.Id)), 2, 3);
        Assert.All(answers.SelectMany(a => a.Works), id => Assert.NotNull(Catalogue.Work(id)));
    }

    [Fact]
    public void Les_produits_et_les_batiments_du_contenu_existent()
    {
        var content = GameData.Content();
        var products = content.LoadProducts().Select(p => p.Id).ToHashSet();
        var buildings = content.LoadBuildingTypes().Select(b => b.Id).ToHashSet();
        Assert.Contains(Simulation.AthanorTypeId, buildings);
        foreach (var stage in Catalogue.Works.SelectMany(w => w.Stages).Where(s => s.IsDefined))
            Assert.All(stage.Products!.Keys, p => Assert.Contains(p, products));

        var conditions = Catalogue.Questions.SelectMany(q => q.Answers).SelectMany(a => a.Trials).SelectMany(t => t.Conditions).ToList();
        foreach (var condition in conditions.Where(c => c.Kind is TrialKind.Produce or TrialKind.Deliver))
            Assert.Contains(condition.Target!, products);
        foreach (var condition in conditions.Where(c => c.Kind is TrialKind.Build or TrialKind.Own or TrialKind.BuildInEveryCommune
                     or TrialKind.BuildInEveryPrefecture or TrialKind.BuildInCommunes))
            Assert.All(condition.Target!.Split('|'), t => Assert.Contains(t, buildings));
    }

    [Fact]
    public void L_Athanor_ne_se_batit_qu_une_fois_l_exil_derriere_nous()
    {
        var simulation = NewGame();
        Assert.NotNull(simulation.AthanorProblem(Simulation.AthanorTypeId));
        Assert.Null(simulation.AthanorProblem("ecole"));

        simulation.World.Acts.ExileOver = true;
        Assert.Null(simulation.AthanorProblem(Simulation.AthanorTypeId));
    }

    [Fact]
    public void La_sortie_de_l_exil_demande_deux_prefectures_trois_communes_et_deux_universites()
    {
        var simulation = NewGame();
        var conditions = simulation.ExileConditions();

        Assert.Equal(3, conditions.Count); // bac à sable : pas de condition du pacte
        Assert.False(conditions[1].Met);
        Assert.False(conditions[2].Met);
    }

    [Fact]
    public void Une_faculte_compte_pour_la_sortie_de_l_exil_et_pense_moins_qu_une_universite()
    {
        var simulation = NewGame();
        var world = simulation.World;
        var before = simulation.ThoughtRate().Base;
        var universities = world.Structures.Values.Count(s => s.TypeId == Simulation.UniversityTypeId);
        for (var i = universities; i < Balance.Current.ExileUniversities; i++)
            world.AddStructure(new Structure($"faculte-{i}", "Faculté", StructureKind.Building, world.Communes.First().Id, TypeId: Simulation.FacultyTypeId));

        Assert.True(simulation.ExileConditions()[2].Met);
        Assert.Contains("facultés ou universités", simulation.ExileConditions()[2].Text);
        var faculties = Balance.Current.ExileUniversities - universities;
        Assert.Equal(before + faculties * Balance.Current.FacultyThought, simulation.ThoughtRate().Base, 6);
        Assert.True(Balance.Current.FacultyThought < Balance.Current.UniversityThought);
    }

    [Fact]
    public void L_Athanor_acheve_ouvre_l_acte_II_et_pose_la_premiere_question()
    {
        var simulation = NewGame();
        BuildAthanor(simulation);

        Assert.Equal(Act.Research, simulation.World.Acts.Act);
        Assert.Equal("durer", Assert.Single(simulation.World.Acts.Steps).QuestionId);
    }

    [Fact]
    public void La_pensee_avance_chaque_jour_sous_le_plafond_de_vitesse()
    {
        var simulation = NewGame();
        BuildAthanor(simulation);
        simulation.AdvanceDay();

        var acts = simulation.World.Acts;
        Assert.True(acts.ThoughtToday > 0);
        Assert.True(acts.ThoughtToday <= Balance.Current.ResearchThought / Balance.Current.ResearchMinDays + 1e-9);
    }

    [Fact]
    public void Une_reponse_appelle_une_epreuve_qui_ouvre_la_question_suivante()
    {
        var simulation = NewGame();
        BuildAthanor(simulation);

        Assert.NotNull(simulation.ChooseTrial("memoire-sculptures"));
        Assert.Null(simulation.AnswerQuestion("memoire"));
        Assert.NotNull(simulation.AnswerQuestion("terre"));
        Assert.Null(simulation.ChooseTrial("memoire-sculptures"));

        // Les sculptures sont livrées à la capitale, prises dans le stock de l'État.
        var capital = simulation.World.CapitalId!;
        simulation.World.MarketOf(capital).Offer("sculpture", 100, Market.StateSellerId(capital));
        simulation.AdvanceDay();
        var step = simulation.World.Acts.Steps[0];
        Assert.True(step.TrialDone);

        // La question suivante attend le quart des points de pensée.
        simulation.World.Acts.Thought = Simulation.ResearchTotal / 4;
        simulation.AdvanceDay();
        Assert.Equal(2, simulation.World.Acts.Steps.Count);
    }

    [Fact]
    public void Une_reponse_dont_tous_les_Oeuvres_sont_contraires_a_La_Promesse_est_grisee()
    {
        var simulation = NewGame();
        var promises = GameData.Content().LoadPromises();
        var engagements = GameData.Content().LoadEngagements();
        // Les Pairs (EG, LI) : l'Horloge, le Recensement et la Ville qui Marche sont exclus.
        var promise = promises.Single(p => p.Id == "eg-li");
        var chosen = promise.Orientations.Select(o => engagements.First(e => e.Orientation == o && e.Kept)).ToList();
        Assert.Null(simulation.ChoosePromise(promise, chosen));

        var answers = Catalogue.Questions.SelectMany(q => q.Answers).ToList();
        Assert.Null(simulation.AnswerProblem(answers.Single(a => a.Id == "memoire")));
        Assert.Equal(["graine", "vaisseau"], simulation.WorksCalledBy(answers.Single(a => a.Id == "naitront")).Select(w => w.Id));
    }

    [Fact]
    public void Les_trois_voix_proposent_trois_Oeuvres_differents_et_le_choix_coute_aux_classes_qui_le_rejettent()
    {
        var simulation = NewGame();
        BuildAthanor(simulation);
        var acts = simulation.World.Acts;
        foreach (var (question, answer, trial) in new[]
                 {
                     ("durer", "terre", "terre-nourrir"), ("notres", "naitront", "naitront-population"),
                     ("rester", "reparer", "reparer-pollution"), ("libere", "besoin", "besoin-confort"),
                 })
        {
            var step = acts.Steps[^1];
            Assert.Equal(question, step.QuestionId);
            Assert.Null(simulation.AnswerQuestion(answer));
            step.TrialId = trial;
            step.TrialDone = true;
            acts.Thought = Simulation.ResearchTotal;
            simulation.AdvanceDay();
        }

        Assert.Equal(3, acts.Proposals.Count);
        Assert.Equal(3, acts.Proposals.Select(p => p.WorkId).Distinct().Count());
        Assert.Contains(acts.Proposals, p => p.WorkId == "graine" && p.Voices.Contains(Voice.Thought));

        var history = acts.Proposals.First(p => p.Voices.Contains(Voice.History));
        var work = Catalogue.Work(history.WorkId)!;
        var rejecters = simulation.RejectersOf(work).ToList();
        var before = rejecters.Select(c => c.Distrust).ToList();
        Assert.Null(simulation.ChooseGreatWork(work.Id));
        Assert.Equal(Act.GreatWork, acts.Act);
        for (var i = 0; i < rejecters.Count; i++)
            Assert.Equal(before[i] + Balance.Current.GreatWorkRejectionLoss, rejecters[i].Distrust, precision: 9);
    }

    [Fact]
    public void Le_chantier_est_une_oeuvre_commune_et_renoncer_laisse_une_ruine()
    {
        var simulation = NewGame();
        var acts = simulation.World.Acts;
        acts.Proposals.Add(new WorkProposal("caveau", [Voice.People], ""));
        acts.Proposals.Add(new WorkProposal("graine", [Voice.Thought], ""));
        Assert.Null(simulation.ChooseGreatWork("caveau"));

        // Une seule commune ne peut pas livrer plus de la moitié de l'étape 1 (2 communes).
        var capital = simulation.World.Communes.First().Id;
        var market = simulation.World.MarketOf(capital);
        foreach (var product in new[] { "lingot-fer", "ciment", "materiaux-de-construction-technique" })
            market.Offer(product, 1_000, Market.StateSellerId(capital));
        simulation.AdvanceDay();
        Assert.Equal(0, acts.Stage);
        Assert.Equal(150, acts.Delivered["ciment"], precision: 6);

        Assert.Null(simulation.RenounceGreatWork());
        Assert.Null(acts.ChosenWorkId);
        Assert.Equal(["caveau"], acts.Ruins);
        Assert.Equal("graine", Assert.Single(acts.Proposals).WorkId);
        Assert.NotNull(simulation.ChooseGreatWork("caveau"));
        Assert.Null(simulation.ChooseGreatWork("graine"));
    }

    [Fact]
    public void L_epilogue_se_compose_quand_l_Oeuvre_est_acheve()
    {
        var simulation = NewGame();
        var acts = simulation.World.Acts;
        acts.Proposals.Add(new WorkProposal("graine", [Voice.Thought], ""));
        Assert.Null(simulation.ChooseGreatWork("graine"));
        Assert.Null(simulation.Epilogue());

        acts.Contributors.Add(simulation.World.Communes.First().Id);
        acts.Stage = 3;
        acts.Completed = simulation.Clock.Today;
        var parts = simulation.Epilogue()!;

        Assert.Equal("L'Œuvre", parts[0].Part);
        Assert.Contains("an 1", parts[0].Text);
        Assert.DoesNotContain(parts, p => p.Part == "La promesse"); // bac à sable : une chronique
        Assert.Contains(parts, p => p.Part == "Traces" && p.Text.StartsWith("Bâti par"));
    }
}
