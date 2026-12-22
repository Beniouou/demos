using Demos.Domain.Acts;
using Demos.Domain.Economy;

namespace Demos.Application;

/// <summary>Une réponse à une question de l'Athanor : les Œuvres appelés (exclus barrés), ses épreuves, et pourquoi elle est grisée.</summary>
public sealed record AnswerView(string Id, string Text, IReadOnlyList<(string Name, bool Excluded, string? ExcludedBy)> Works,
    IReadOnlyList<TrialDefinition> Trials, string? Problem);

/// <summary>Une question posée : son texte, ses réponses, la réponse donnée, l'épreuve choisie et son état.</summary>
public sealed record QuestionView(int Rank, string Text, IReadOnlyList<AnswerView> Answers, string? AnswerId, TrialView? Trial);

/// <summary>Une épreuve choisie : son texte, ses conditions en clair (tenue ou non), faite ou non.</summary>
public sealed record TrialView(string Id, string Text, IReadOnlyList<(string Text, bool Held)> Conditions, bool Done);

/// <summary>Un Œuvre proposé : ses voix, la raison, son ombre, les classes qui le rejettent (nom, habitants).</summary>
public sealed record ProposalView(string WorkId, string Name, IReadOnlyList<Voice> Voices, string Reason, string Why, string Shadow,
    IReadOnlyList<string> ExcludedBy, IReadOnlyList<(string ClassName, long Population)> Rejecters);

/// <summary>Une étape du chantier : son nom, ses communes, ses produits (livré, demandé), son état.</summary>
public sealed record StageView(string Name, int Communes, IReadOnlyList<(string ProductName, double Delivered, double Needed)> Products,
    bool Defined, bool Done, bool Current);

/// <summary>Le Grand Œuvre en chantier.</summary>
public sealed record GreatWorkView(string Id, string Name, string Shadow, IReadOnlyList<StageView> Stages, int Stage,
    IReadOnlyList<(string CommuneName, double Delivered)> Contributors, bool Waiting, bool Completed, IReadOnlyList<string> Ruins);

/// <summary>Les trois actes en lecture (décidé le 30 novembre 2026).</summary>
public sealed record ActsView(
    bool Loaded,
    Act Act,
    bool ExileOver,
    IReadOnlyList<(string Text, bool Met)> ExileConditions,
    double Thought,
    double ThoughtTotal,
    double ThoughtToday,
    (double Base, double Needs, double Adhesion, double Cap) Rate,
    IReadOnlyList<QuestionView> Questions,
    int QuestionCount,
    IReadOnlyList<(string Name, int Votes)> ThoughtVoice,
    IReadOnlyList<ProposalView> Proposals,
    GreatWorkView? Work,
    int Universities,
    bool AthanorBuilt);

public sealed partial class GameView
{
    /// <summary>Où en est la partie dans ses trois actes.</summary>
    public ActsView Acts()
    {
        var acts = World.Acts;
        var catalogue = World.GreatWorks;
        var sandbox = World.PromiseState is null;
        string NameOf(GreatWorkDefinition work) => work.NameIn(sandbox);

        var questions = acts.Steps.Select((step, rank) =>
        {
            var question = simulation.QuestionOf(step);
            var answers = question?.Answers.Select(a => new AnswerView(a.Id, a.Text,
                a.Works.Select(catalogue.Work).OfType<GreatWorkDefinition>()
                    .Select(w => (NameOf(w), w.IsExcludedBy(World.Promise),
                        w.IsExcludedBy(World.Promise) ? string.Join(", ", w.ExcludedBy.Where(c => World.Promise!.Poles.Contains(c))) : null))
                    .ToList(),
                a.Trials, simulation.AnswerProblem(a))).ToList() ?? [];
            TrialView? trial = null;
            if (simulation.TrialOf(step) is { } chosen)
                trial = new TrialView(chosen.Id, chosen.Text,
                    chosen.Conditions.Select((c, i) => (DescribeCondition(step, c, i), step.TrialDone || simulation.Holds(step, c, i))).ToList(),
                    step.TrialDone);
            return new QuestionView(rank, question?.Text ?? step.QuestionId, answers, step.AnswerId, trial);
        }).ToList();

        var thoughtVoice = simulation.PossibleWorks().Select(w => (NameOf(w), simulation.ThoughtVotes(w)))
            .Where(v => v.Item2 > 0).OrderByDescending(v => v.Item2).ToList();

        var proposals = acts.Proposals.Select(p => catalogue.Work(p.WorkId) is { } work
            ? new ProposalView(work.Id, NameOf(work), p.Voices, p.Reason, work.Why, work.Shadow, work.ExcludedBy,
                simulation.RejectersOf(work).GroupBy(c => c.Name).Select(g => (g.Key, g.Sum(c => c.Population))).ToList())
            : null).OfType<ProposalView>().ToList();

        GreatWorkView? chantier = null;
        if (simulation.ChosenWork is { } chosenWork)
        {
            var stages = chosenWork.Stages.Select((s, i) => new StageView(s.Name, s.Communes,
                (s.Products ?? new Dictionary<string, double>()).Select(p => (ProductName(p.Key),
                    i < acts.Stage ? p.Value : i == acts.Stage ? acts.Delivered.GetValueOrDefault(p.Key) : 0, p.Value)).ToList(),
                s.IsDefined, i < acts.Stage, i == acts.Stage)).ToList();
            var contributors = acts.StageContributors.Select(c => (World.Structures.TryGetValue(c.Key, out var s) ? s.Name : c.Key, c.Value)).ToList();
            chantier = new GreatWorkView(chosenWork.Id, NameOf(chosenWork), chosenWork.Shadow, stages, acts.Stage, contributors,
                World.PromiseState is { Torn: true }, acts.Completed is not null,
                acts.Ruins.Select(catalogue.Work).OfType<GreatWorkDefinition>().Select(NameOf).ToList());
        }

        return new ActsView(
            catalogue.Works.Count > 0,
            acts.Act,
            acts.ExileOver,
            simulation.ExileConditions(),
            acts.Thought,
            Simulation.ResearchTotal,
            acts.ThoughtToday,
            simulation.ThoughtRate(),
            questions,
            catalogue.Questions.Count,
            thoughtVoice,
            proposals,
            chantier,
            World.Structures.Values.Count(s => s.TypeId == Simulation.UniversityTypeId),
            World.Structures.Values.Any(s => s.TypeId == Simulation.AthanorTypeId));
    }

    /// <summary>L'épilogue composé, ou null avant l'achèvement.</summary>
    public IReadOnlyList<(string Part, string Text)>? Epilogue() => simulation.Epilogue();

    /// <summary>L'acte où en est la partie, sans le reste de <see cref="Acts"/> (lu à chaque image par les menus grisés).</summary>
    public Act CurrentAct => World.Acts.Act;

    /// <summary>L'an de l'exil d'une date.</summary>
    public int ExileYearOf(DateOnly date) => simulation.ExileYearOf(date);

    private string ProductName(string productId) => World.Products.FirstOrDefault(p => p.Id == productId)?.Name ?? productId;

    /// <summary>Une condition d'épreuve en clair, avec où elle en est.</summary>
    private string DescribeCondition(ResearchStep step, TrialCondition condition, int index)
    {
        var progress = condition.Kind switch
        {
            TrialKind.Deliver => $"{step.Delivered.GetValueOrDefault(index):N0} / {condition.Amount:N0} livrés",
            TrialKind.Produce => $"{ProductName(condition.Target ?? "")}",
            _ => null,
        };
        var months = condition.Months > 0 ? $" — {Math.Min(step.MonthsHeld.GetValueOrDefault(index), condition.Months)} mois sur {condition.Months}" : "";
        var kind = condition.Kind switch
        {
            TrialKind.Produce => $"Produire {condition.Amount:N0} {progress}",
            TrialKind.Deliver => $"Livrer {ProductName(condition.Target ?? "")} à la capitale : {progress}",
            TrialKind.Build => $"Achever {Math.Max(1, condition.Amount):N0} {TypeName(condition.Target)}",
            TrialKind.Own => $"Compter {condition.Amount:N0} {TypeName(condition.Target)}",
            TrialKind.BuildInEveryCommune => $"{TypeName(condition.Target)} dans chaque commune",
            TrialKind.BuildInEveryPrefecture => $"{TypeName(condition.Target)} dans chaque préfecture",
            TrialKind.BuildInCommunes => $"{TypeName(condition.Target)} dans {condition.Amount:N0} communes",
            TrialKind.FoodReserve => $"Des vivres en stock : {condition.Amount:N0} par habitant",
            TrialKind.NeedCoverage => $"Besoin couvert à {condition.Amount:P0} (aujourd'hui {simulation.NeedCoverage(condition.Target ?? ""):P0})",
            TrialKind.WorkerNeeds => $"Besoins des ouvriers couverts à {condition.Amount:P0}",
            TrialKind.CompleteSites => $"Achever {condition.Amount:N0} chantiers ({World.Acts.BuildingsCompleted - step.Baseline.GetValueOrDefault("sites"):N0} faits)",
            TrialKind.Gauge => $"Jauge de la promesse à {condition.Amount:0.0#} au moins",
            TrialKind.FreeHousing => $"{condition.Amount:N0} places de logement libres",
            TrialKind.PopulationGrowth => $"Population en hausse de {condition.Amount:P0}",
            TrialKind.PollutionBelow => $"Pollution sous {condition.Amount:0.0#} par habitant dans toutes les communes",
            TrialKind.FoundFar => $"Une commune fondée à plus de {condition.Amount:N0} km de la capitale",
            TrialKind.PopulateNewCommune => $"Une commune fondée pendant l'acte II avec {condition.Amount:N0} habitants",
            TrialKind.Trade => $"{condition.Amount:N0} produits échangés ({World.Acts.Traded - step.Baseline.GetValueOrDefault("traded"):N0})",
            TrialKind.Repeal => $"Abroger {condition.Amount:N0} lois ({World.Acts.LawRepeals - step.Baseline.GetValueOrDefault("repeals"):N0})",
            TrialKind.NoLawOfDomains => "Aucune loi de police ni pénale en vigueur",
            TrialKind.NoBetrayal => "Aucune trahison de La Promesse",
            _ => condition.Kind.ToString(),
        };
        return kind + months;
    }

    private string TypeName(string? typeIds) =>
        string.Join(" ou ", (typeIds ?? "").Split('|', StringSplitOptions.RemoveEmptyEntries)
            .Select(id => World.BuildingTypes.TryGetValue(id, out var type) ? type.Name.ToLowerInvariant() : id));
}
