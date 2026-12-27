using Demos.Domain.Acts;
using Demos.Domain.Economy;
using Demos.Domain.Politics;
using Demos.Domain.Population;

namespace Demos.Application;

/// <summary>
/// Les trois actes et le Grand Œuvre (décidé du 21 au 30 novembre 2026, document des règles, Thème : l'exil et la promesse,
/// « Le Grand Œuvre ») : la sortie de l'exil, l'Athanor et sa recherche (points de pensée, questions, épreuves), les trois
/// voix, le choix de l'Œuvre, son chantier en œuvre commune, le renoncement, l'achèvement et l'épilogue composé. Rien ne
/// tourne tant que le contenu des actes n'est pas chargé (<see cref="LoadActs"/>) : les simulations d'équilibrage ne
/// changent pas.
/// </summary>
public sealed partial class Simulation
{
    /// <summary>Type du bâtiment de la recherche de l'acte II.</summary>
    public const string AthanorTypeId = "athanor";

    /// <summary>Type de l'université : elle compte pour sortir de l'exil et produit de la pensée.</summary>
    public const string UniversityTypeId = "universite";

    /// <summary>La faculté : une université moins efficace, bâtie dès l'acte I (1er décembre 2026).</summary>
    public const string FacultyTypeId = "faculte";

    private static readonly HashSet<string> LandTakingTypes = ["camp-forestier", "ferme", "entreprise-agricole"];

    private bool _actsLoaded;
    private HashSet<string> _knownCommunes = [];
    private PromiseState? _lastPromise;

    /// <summary>L'exil est derrière nous : l'Athanor peut être bâti.</summary>
    public event Action? ExileEnded;

    /// <summary>L'Athanor est achevé : l'acte II commence.</summary>
    public event Action? ResearchStarted;

    /// <summary>Une nouvelle question se pose (son rang, de 0 à 3).</summary>
    public event Action<int>? QuestionAsked;

    /// <summary>L'épreuve de la question en cours est faite.</summary>
    public event Action<TrialDefinition>? TrialCompleted;

    /// <summary>La recherche est finie : les trois voix ont proposé leurs Œuvres.</summary>
    public event Action? ResearchCompleted;

    /// <summary>Une étape du chantier est achevée (son rang, de 0 à 2).</summary>
    public event Action<int>? GreatWorkStageCompleted;

    /// <summary>Le Grand Œuvre est achevé.</summary>
    public event Action? GreatWorkCompleted;

    /// <summary>
    /// Charge le contenu des actes (game/data/grand-oeuvre.json) et commence à suivre la partie. Une seule fois ; le jeu
    /// l'appelle à la création de la partie.
    /// </summary>
    public void LoadActs(GreatWorkCatalogue catalogue)
    {
        World.GreatWorks = catalogue;
        if (_actsLoaded)
            return;

        _actsLoaded = true;
        World.Acts.StartedOn = Clock.Today;
        _knownCommunes = World.Communes.Select(c => c.Id).ToHashSet();
        _lastPromise = World.PromiseState;
        BuildingCompleted += NoteBuildingCompleted;
        BuildingMoved += _ => World.Acts.BuildingsMoved++;
        LawsEnacted += drafts =>
        {
            World.Acts.LawChanges += drafts.Count;
            World.Acts.LawRepeals += drafts.Count(d => d.Kind == LawChangeKind.Repeal);
        };
        PromiseBetrayed += (_, _) => World.Acts.Betrayals++;
    }

    private bool ActsRunning => _actsLoaded && World.GreatWorks.Works.Count > 0;

    private void NoteBuildingCompleted(Structure building)
    {
        var acts = World.Acts;
        acts.BuildingsCompleted++;
        if (building.TypeId is not { } typeId)
            return;

        acts.CompletedByType[typeId] = acts.CompletedByType.GetValueOrDefault(typeId) + 1;
        if (typeId == "port")
            acts.PortsBuilt++;
        if (LandTakingTypes.Contains(typeId))
            acts.LandTaken++;
        if (typeId == AthanorTypeId && acts.Act == Act.Exile)
            StartResearch();
    }

    // --- Acte I : sortir de l'exil ---

    /// <summary>Pourquoi on ne peut pas poser ce bâtiment pour la règle des actes, ou null : l'Athanor attend la fin de l'exil, et il est unique.</summary>
    public string? AthanorProblem(string typeId)
    {
        if (typeId != AthanorTypeId)
            return null;
        if (!ActsRunning || !World.Acts.ExileOver)
            return "l'Athanor ne se bâtit qu'une fois l'exil derrière vous";
        if (World.Structures.Values.Any(s => s.TypeId == AthanorTypeId) || World.ConstructionSites.Any(s => s.Building.TypeId == AthanorTypeId))
            return "l'Athanor est unique";
        return null;
    }

    /// <summary>Les conditions de la sortie de l'exil, chacune avec son texte et son état (pour l'annonce et la page).</summary>
    public IReadOnlyList<(string Text, bool Met)> ExileConditions()
    {
        var settings = Balance.Current;
        var conditions = new List<(string, bool)>
        {
            ($"Se nourrir, se loger, se distraire : {settings.ExileCoverage:P0} pendant {settings.ExileMonths} mois ({World.Acts.CoveredMonths} de suite)",
                World.Acts.CoveredMonths >= settings.ExileMonths),
            ($"{settings.ExilePrefectures} préfectures (siège bâti) et {settings.ExileCommunes} communes",
                World.Structures.Values.Count(s => s.IsPrefecture && World.PrefectureSeatOf(s.Id) is not null) >= settings.ExilePrefectures && World.Communes.Count() >= settings.ExileCommunes),
            ($"{settings.ExileUniversities} facultés ou universités", Count(FacultyTypeId) + Count(UniversityTypeId) >= settings.ExileUniversities),
        };
        if (World.PromiseState is not null)
            conditions.Add(("Le pacte intact", !World.PromiseState.Torn));
        return conditions;
    }

    private int Count(string typeId) => World.Structures.Values.Count(s => s.TypeId == typeId);

    private double Residents => World.Classes.Sum(c => (double)c.Population);

    /// <summary>La part d'un besoin couverte, pour toute la population (chaque classe pèse ses membres).</summary>
    public double NeedCoverage(string needId, Rank? rank = null)
    {
        double covered = 0, total = 0;
        foreach (var socialClass in World.Classes.Where(c => c.Population > 0 && (rank is null || c.Rank == rank)))
        {
            if (!socialClass.NeedDetails.TryGetValue(needId, out var record))
                continue;
            covered += record.Coverage * socialClass.Population;
            total += socialClass.Population;
        }

        return total > 0 ? covered / total : 1;
    }

    /// <summary>Les trois besoins que compte la sortie de l'exil (se nourrir, se loger, se distraire).</summary>
    public static IReadOnlyList<string> ExileNeeds { get; } = [NeedCategory.Food.Id, NeedCategory.Housing.Id, NeedCategory.Leisure.Id];

    // Couverture du mois en cours, jour par jour, des trois besoins de la sortie de l'exil.
    private readonly Dictionary<string, (double Sum, int Days)> _monthCoverage = [];

    private void RunActsMonthly()
    {
        if (!ActsRunning)
            return;

        var acts = World.Acts;
        var settings = Balance.Current;

        // La moyenne du mois de chaque besoin ; le mois compte s'ils sont tous au seuil.
        var covered = _monthCoverage.Count > 0 && _monthCoverage.Values.All(v => v.Days > 0 && v.Sum / v.Days >= settings.ExileCoverage);
        acts.CoveredMonths = covered ? acts.CoveredMonths + 1 : 0;
        _monthCoverage.Clear();

        acts.GaugeSum += PromiseGauge ?? SchoolShare();
        acts.GaugeMonths++;

        if (!acts.ExileOver && acts.Act == Act.Exile && ExileConditions().All(c => c.Met))
        {
            acts.ExileOver = true;
            ExileEnded?.Invoke();
        }

        if (CurrentStep is { TrialId: not null, TrialDone: false } step && TrialOf(step) is { } trial)
            for (var i = 0; i < trial.Conditions.Count; i++)
                if (trial.Conditions[i].Months > 0)
                    step.MonthsHeld[i] = Holds(step, trial.Conditions[i], i) ? step.MonthsHeld.GetValueOrDefault(i) + 1 : 0;
    }

    /// <summary>Sans Promesse : la part des communes qui ont une école (la trace du Livre des Lois).</summary>
    private double SchoolShare()
    {
        var communes = World.Communes.Select(c => c.Id).ToList();
        return communes.Count == 0 ? 0
            : (double)communes.Count(c => World.Structures.Values.Any(s => s.TypeId == "ecole" && World.CommuneOf(s) == c)) / communes.Count;
    }

    private void RunActsDaily()
    {
        if (!ActsRunning)
            return;

        var acts = World.Acts;
        var residents = Residents;

        // Les traces de l'histoire.
        acts.HungerDays += (1 - NeedCoverage(NeedCategory.Food.Id)) * residents;
        acts.ResidentDays += residents;
        foreach (var (buildingId, quantity) in World.Produced)
            if (World.Structures.TryGetValue(buildingId, out var building) && building.Production is { } production)
                acts.ProductionValue += quantity * World.PriceOf(production.ProductId);
        if (World.PollutionByCommune.Count > 0)
        {
            acts.PollutionSum += World.PollutionByCommune.Values.Average();
            acts.PollutionDays++;
        }
        acts.Traded += World.ShippingCapacityUsed.Values.Sum();
        foreach (var commune in World.Communes.Where(c => !_knownCommunes.Contains(c.Id)).ToList())
        {
            _knownCommunes.Add(commune.Id);
            acts.CommunesFounded++;
            acts.FoundedOn[commune.Id] = Clock.Today;
        }

        foreach (var need in ExileNeeds)
        {
            var (sum, days) = _monthCoverage.GetValueOrDefault(need);
            _monthCoverage[need] = (sum + NeedCoverage(need), days + 1);
        }

        NoteRefounding();

        switch (acts.Act)
        {
            case Act.Research:
                RunResearchDaily();
                break;
            case Act.GreatWork:
                RunGreatWorkDaily();
                break;
        }
    }

    /// <summary>Une refondation : notée pour l'épilogue ; l'Œuvre que la nouvelle Promesse exclut devient une ruine, sans le prix du renoncement.</summary>
    private void NoteRefounding()
    {
        var current = World.PromiseState;
        if (ReferenceEquals(current, _lastPromise))
            return;

        if (_lastPromise is { Torn: true } && current is not null)
            World.Acts.Refoundings.Add(Clock.Today);
        _lastPromise = current;

        if (World.Acts.ChosenWorkId is { } chosen && World.GreatWorks.Work(chosen) is { } work && work.IsExcludedBy(World.Promise))
            Abandon(work);
    }

    // --- Acte II : l'Athanor ---

    private void StartResearch()
    {
        var acts = World.Acts;
        acts.Act = Act.Research;
        acts.ResearchStarted = Clock.Today;
        ResearchStarted?.Invoke();
        AskNextQuestion();
    }

    /// <summary>La question en cours (la dernière posée), ou null.</summary>
    public ResearchStep? CurrentStep => World.Acts.Steps.Count > 0 ? World.Acts.Steps[^1] : null;

    /// <summary>La question d'une étape.</summary>
    public ResearchQuestion? QuestionOf(ResearchStep step) => World.GreatWorks.Questions.FirstOrDefault(q => q.Id == step.QuestionId);

    /// <summary>L'épreuve choisie d'une étape.</summary>
    public TrialDefinition? TrialOf(ResearchStep step) =>
        step.AnswerId is { } answerId && World.GreatWorks.Answer(answerId) is { } answer
            ? answer.Trials.FirstOrDefault(t => t.Id == step.TrialId)
            : null;

    /// <summary>Les points de pensée de toute la recherche.</summary>
    public static double ResearchTotal => Balance.Current.ResearchThought;

    /// <summary>Les points de pensée d'un jour, avant le plafond : l'Athanor, les universités et les facultés, selon les besoins et l'adhésion.</summary>
    public (double Base, double Needs, double Adhesion, double Cap) ThoughtRate()
    {
        var settings = Balance.Current;
        var athanor = Count(AthanorTypeId) > 0 ? settings.AthanorThought : 0;
        var baseRate = athanor + settings.UniversityThought * Count(UniversityTypeId) + settings.FacultyThought * Count(FacultyTypeId);
        var people = World.Classes.Where(c => c.Population > 0).ToList();
        var total = people.Sum(c => (double)c.Population);
        var needs = total > 0 ? people.Sum(c => c.NeedsSatisfaction * c.Population) / total : 1;
        var adhesion = total > 0 ? people.Sum(c => Math.Clamp(c.Adhesion, 0, 1) * c.Population) / total : 1;
        return (baseRate, needs, adhesion, settings.ResearchThought / Math.Max(1, settings.ResearchMinDays));
    }

    private void RunResearchDaily()
    {
        var acts = World.Acts;
        var (baseRate, needs, adhesion, cap) = ThoughtRate();
        acts.ThoughtToday = Math.Min(baseRate * needs * adhesion, cap);
        acts.Thought = Math.Min(ResearchTotal, acts.Thought + acts.ThoughtToday);

        if (CurrentStep is { } step && step.TrialId is not null && !step.TrialDone)
            CheckTrial(step);

        if (CurrentStep is { TrialDone: true })
        {
            if (acts.Steps.Count < World.GreatWorks.Questions.Count)
            {
                if (acts.Thought >= ResearchTotal * acts.Steps.Count / World.GreatWorks.Questions.Count)
                    AskNextQuestion();
            }
            else if (acts.Thought >= ResearchTotal && acts.Proposals.Count == 0)
            {
                ProposeWorks();
                ResearchCompleted?.Invoke();
            }
        }
    }

    private void AskNextQuestion()
    {
        var acts = World.Acts;
        if (acts.Steps.Count >= World.GreatWorks.Questions.Count)
            return;
        acts.Steps.Add(new ResearchStep(World.GreatWorks.Questions[acts.Steps.Count].Id));
        QuestionAsked?.Invoke(acts.Steps.Count - 1);
    }

    /// <summary>Les Œuvres qu'une réponse appelle et que La Promesse n'exclut pas.</summary>
    public IReadOnlyList<GreatWorkDefinition> WorksCalledBy(ResearchAnswer answer) =>
        answer.Works.Select(World.GreatWorks.Work).OfType<GreatWorkDefinition>().Where(w => !w.IsExcludedBy(World.Promise)).ToList();

    /// <summary>Pourquoi cette réponse est grisée, ou null : tous ses Œuvres sont exclus par La Promesse.</summary>
    public string? AnswerProblem(ResearchAnswer answer) =>
        WorksCalledBy(answer).Count == 0 ? "tous les Œuvres qu'elle appelle sont contraires à La Promesse" : null;

    /// <summary>Action du joueur : répondre à la question en cours. Renvoie ce qui ne va pas, ou null.</summary>
    public string? AnswerQuestion(string answerId)
    {
        if (CurrentStep is not { AnswerId: null } step || QuestionOf(step) is not { } question)
            return "aucune question n'attend de réponse";
        if (question.Answers.FirstOrDefault(a => a.Id == answerId) is not { } answer)
            return "cette réponse n'est pas celle de la question en cours";
        if (AnswerProblem(answer) is { } problem)
            return problem;

        step.AnswerId = answerId;
        return null;
    }

    /// <summary>Action du joueur : choisir l'épreuve de la réponse donnée. Renvoie ce qui ne va pas, ou null.</summary>
    public string? ChooseTrial(string trialId)
    {
        if (CurrentStep is not { AnswerId: { } answerId, TrialId: null } step || World.GreatWorks.Answer(answerId) is not { } answer)
            return "aucune épreuve n'est à choisir";
        if (answer.Trials.FirstOrDefault(t => t.Id == trialId) is not { } trial)
            return "cette épreuve n'est pas celle de la réponse donnée";

        step.TrialId = trialId;
        step.Started = Clock.Today;
        TakeBaseline(step, trial);
        CheckTrial(step);
        return null;
    }

    private void TakeBaseline(ResearchStep step, TrialDefinition trial)
    {
        var acts = World.Acts;
        step.Baseline.Clear();
        step.Baseline["population"] = Residents;
        step.Baseline["sites"] = acts.BuildingsCompleted;
        step.Baseline["repeals"] = acts.LawRepeals;
        step.Baseline["betrayals"] = acts.Betrayals;
        step.Baseline["traded"] = acts.Traded;
        step.Baseline["tradeDay"] = Clock.Today.DayNumber;
        foreach (var condition in trial.Conditions)
        {
            if (condition.Kind == TrialKind.Produce && condition.Target is { } product)
                step.Baseline["produced:" + product] = ProducedTotal(product);
            if (condition.Kind == TrialKind.Build && condition.Target is { } type)
                step.Baseline["built:" + type] = acts.CompletedByType.GetValueOrDefault(type);
        }
    }

    private double ProducedTotal(string productId) =>
        World.Communes.Sum(c => World.ProducedTotalsOf(c.Id).GetValueOrDefault(productId));

    private void CheckTrial(ResearchStep step)
    {
        if (TrialOf(step) is not { } trial)
            return;

        var done = true;
        for (var i = 0; i < trial.Conditions.Count; i++)
        {
            var condition = trial.Conditions[i];
            if (condition.Kind == TrialKind.Deliver)
                DeliverForTrial(step, condition, i);
            if (condition.Kind == TrialKind.Trade && !Holds(step, condition, i)
                && Clock.Today.DayNumber - step.Baseline.GetValueOrDefault("tradeDay") > condition.Months * 30)
            {
                // Le compte des échanges repart : il faut tout faire circuler dans la durée.
                step.Baseline["traded"] = World.Acts.Traded;
                step.Baseline["tradeDay"] = Clock.Today.DayNumber;
            }

            done &= condition.Months > 0 && condition.Kind != TrialKind.Trade
                ? step.MonthsHeld.GetValueOrDefault(i) >= condition.Months
                : Holds(step, condition, i);
        }

        if (!done)
            return;
        step.TrialDone = true;
        TrialCompleted?.Invoke(trial);
    }

    private void DeliverForTrial(ResearchStep step, TrialCondition condition, int index)
    {
        if (World.CapitalId is not { } capital || condition.Target is not { } productId)
            return;
        var missing = condition.Amount - step.Delivered.GetValueOrDefault(index);
        var taken = TakeForState(capital, productId, missing);
        if (taken <= 0)
            return;
        step.Delivered[index] = step.Delivered.GetValueOrDefault(index) + taken;
    }

    /// <summary>Vrai si la condition tient aujourd'hui (pour une condition sur des mois : ce jour-là).</summary>
    public bool Holds(ResearchStep step, TrialCondition condition, int index)
    {
        var acts = World.Acts;
        var target = condition.Target ?? "";
        var types = target.Split('|', StringSplitOptions.RemoveEmptyEntries);
        var amount = condition.Amount;
        bool IsOfType(Structure s) => s.TypeId is { } t && types.Contains(t);

        switch (condition.Kind)
        {
            case TrialKind.Produce:
                return ProducedTotal(target) - step.Baseline.GetValueOrDefault("produced:" + target) >= amount;
            case TrialKind.Deliver:
                return step.Delivered.GetValueOrDefault(index) >= amount - 1e-6;
            case TrialKind.Build:
                return acts.CompletedByType.GetValueOrDefault(target) - step.Baseline.GetValueOrDefault("built:" + target) >= Math.Max(1, amount);
            case TrialKind.Own:
                return World.Structures.Values.Count(IsOfType) >= Math.Max(1, amount);
            case TrialKind.BuildInEveryCommune:
                return World.Communes.All(c => World.Structures.Values.Any(s => IsOfType(s) && World.CommuneOf(s) == c.Id));
            case TrialKind.BuildInEveryPrefecture:
            {
                var prefectures = World.Structures.Values.Where(s => s.IsPrefecture).ToList();
                return prefectures.Count > 0 && prefectures.All(p =>
                {
                    var communes = Domain.Politics.Communes.Within(p, World.Structures).Select(c => c.Id).ToHashSet();
                    return World.Structures.Values.Any(s => IsOfType(s) && World.CommuneOf(s) is { } c && communes.Contains(c));
                });
            }
            case TrialKind.BuildInCommunes:
                return World.Structures.Values.Where(IsOfType).Select(World.CommuneOf).OfType<string>().Distinct().Count() >= amount;
            case TrialKind.FoodReserve:
            {
                var food = World.Products.Where(p => p.Need == NeedCategory.Food).Select(p => p.Id).ToHashSet();
                var stock = World.Communes.Sum(c => World.StockOf(c.Id).Where(kv => food.Contains(kv.Key)).Sum(kv => kv.Value));
                return stock >= amount * Residents;
            }
            case TrialKind.NeedCoverage:
                return NeedCoverage(target) >= amount;
            case TrialKind.WorkerNeeds:
            {
                var workers = World.Classes.Where(c => c.Rank == Rank.Workers && c.Population > 0 && c.NeedDetails.Count > 0).ToList();
                var total = workers.Sum(c => (double)c.Population);
                return total > 0 && workers.Sum(c => c.NeedDetails.Values.Average(r => r.Coverage) * c.Population) / total >= amount;
            }
            case TrialKind.CompleteSites:
                return acts.BuildingsCompleted - step.Baseline.GetValueOrDefault("sites") >= amount;
            case TrialKind.Gauge:
                return (PromiseGauge ?? 1) >= amount;
            case TrialKind.FreeHousing:
                return World.Communes.Sum(c => World.HousingPlaces(c.Id) - World.Residents(c.Id)) >= amount;
            case TrialKind.PopulationGrowth:
                return Residents >= step.Baseline.GetValueOrDefault("population") * (1 + amount);
            case TrialKind.PollutionBelow:
                return World.PollutionByCommune.Values.All(p => p < amount);
            case TrialKind.FoundFar:
                return World.CapitalId is { } capital && World.CommunePositions.TryGetValue(capital, out var origin)
                    && acts.FoundedOn.Any(f => f.Value >= step.Started && World.CommunePositions.TryGetValue(f.Key, out var place)
                        && Domain.Map.MapScale.KmBetween(origin, place) > amount);
            case TrialKind.PopulateNewCommune:
                return acts.FoundedOn.Any(f => acts.ResearchStarted is { } started && f.Value >= started && World.Residents(f.Key) >= amount);
            case TrialKind.Trade:
                return acts.Traded - step.Baseline.GetValueOrDefault("traded") >= amount;
            case TrialKind.Repeal:
                return acts.LawRepeals - step.Baseline.GetValueOrDefault("repeals") >= amount;
            case TrialKind.NoLawOfDomains:
                return !World.Laws.Any(l => types.Contains(l.Domain));
            case TrialKind.NoBetrayal:
                return acts.Betrayals <= step.Baseline.GetValueOrDefault("betrayals");
            default:
                return false;
        }
    }

    // --- Les trois voix ---

    /// <summary>Les Œuvres possibles : ni exclus par La Promesse, ni abandonnés.</summary>
    public IReadOnlyList<GreatWorkDefinition> PossibleWorks() =>
        World.GreatWorks.Works.Where(w => !w.IsExcludedBy(World.Promise) && !World.Acts.Renounced.Contains(w.Id)).ToList();

    /// <summary>L'appel de l'histoire pour un Œuvre, de 0 à 1 : sa trace divisée par sa référence.</summary>
    public double HistoryAppeal(GreatWorkDefinition work) =>
        work.TraceReference > 0 ? Math.Min(1, World.Acts.TraceValue(work.Trace, Residents) / work.TraceReference) : 0;

    /// <summary>Le nombre de réponses données qui appellent un Œuvre.</summary>
    public int ThoughtVotes(GreatWorkDefinition work) =>
        World.Acts.Steps.Count(s => s.AnswerId is { } a && World.GreatWorks.Answer(a) is { } answer && answer.Works.Contains(work.Id));

    /// <summary>Les classes qui rejettent un Œuvre (un de leurs pôles l'exclut).</summary>
    public IReadOnlyList<SocialClass> RejectersOf(GreatWorkDefinition work) =>
        World.Classes.Where(c => c.Population > 0 && work.IsRejectedBy(c.Ideology)).ToList();

    private void ProposeWorks()
    {
        var acts = World.Acts;
        acts.Proposals.Clear();
        var possible = PossibleWorks();
        if (possible.Count == 0)
            return;

        var rankings = new Dictionary<Voice, List<GreatWorkDefinition>>
        {
            [Voice.History] = possible.OrderByDescending(HistoryAppeal).ToList(),
            [Voice.Thought] = possible.OrderByDescending(ThoughtVotes).ThenByDescending(HistoryAppeal).ToList(),
            [Voice.People] = possible.OrderBy(w => RejectersOf(w).Sum(c => c.Population)).ThenByDescending(HistoryAppeal).ToList(),
        };

        var cards = new List<(GreatWorkDefinition Work, List<Voice> Voices)>();
        foreach (var (voice, ranking) in rankings)
        {
            var best = ranking[0];
            if (cards.FirstOrDefault(c => c.Work.Id == best.Id) is { Work: not null } shared)
            {
                // Deux voix sur le même Œuvre : il est proposé une fois, et cette voix en propose un autre.
                shared.Voices.Add(voice);
                best = ranking.FirstOrDefault(w => cards.All(c => c.Work.Id != w.Id))!;
                if (best is null)
                    continue;
            }
            cards.Add((best, [voice]));
        }

        foreach (var (work, voices) in cards)
            acts.Proposals.Add(new WorkProposal(work.Id, voices, ReasonFor(work, voices[0])));
    }

    private string ReasonFor(GreatWorkDefinition work, Voice voice)
    {
        switch (voice)
        {
            case Voice.History:
                return string.Format(System.Globalization.CultureInfo.GetCultureInfo("fr-FR"), work.TraceText,
                    World.Acts.TraceValue(work.Trace, Residents));
            case Voice.Thought:
                var votes = ThoughtVotes(work);
                return votes == 0 ? "Vos réponses ne l'ont pas appelé, mais rien de mieux n'y répond."
                    : $"Vos réponses l'ont appelé {votes} fois.";
            default:
                var rejected = RejectersOf(work).Sum(c => c.Population);
                return rejected == 0 ? "Personne ne le rejette." : $"C'est celui que le moins d'habitants rejettent ({rejected:N0}).";
        }
    }

    // --- Acte III : le Grand Œuvre ---

    /// <summary>Le Grand Œuvre choisi, ou null.</summary>
    public GreatWorkDefinition? ChosenWork => World.Acts.ChosenWorkId is { } id ? World.GreatWorks.Work(id) : null;

    /// <summary>Action du joueur : choisir un des Œuvres proposés. Les classes qui le rejettent perdent de l'adhésion.</summary>
    public string? ChooseGreatWork(string workId)
    {
        var acts = World.Acts;
        if (acts.Proposals.Count == 0 || acts.ChosenWorkId is not null || acts.Completed is not null)
            return "aucun Grand Œuvre n'est à choisir";
        if (acts.Proposals.All(p => p.WorkId != workId) || acts.Renounced.Contains(workId) || World.GreatWorks.Work(workId) is not { } work)
            return "cet Œuvre n'est pas proposé";
        if (work.IsExcludedBy(World.Promise))
            return "cet Œuvre est contraire à La Promesse";

        foreach (var socialClass in RejectersOf(work))
            socialClass.Distrust += Balance.Current.GreatWorkRejectionLoss;
        acts.ChosenWorkId = workId;
        acts.Act = Act.GreatWork;
        ResetStage(0);
        return null;
    }

    private void ResetStage(int stage)
    {
        var acts = World.Acts;
        acts.Stage = stage;
        acts.Delivered.Clear();
        acts.StageContributors.Clear();
        acts.StageShares.Clear();
    }

    /// <summary>
    /// Action du joueur : renoncer à l'Œuvre, pacte intact (décidé le 30 novembre 2026). Les classes qui l'avaient accepté
    /// perdent de l'adhésion, la jauge est blessée, ce qui est bâti reste en ruine ; on choisit parmi les autres Œuvres proposés.
    /// </summary>
    public string? RenounceGreatWork()
    {
        if (ChosenWork is not { } work || World.Acts.Completed is not null)
            return "aucun Grand Œuvre n'est en chantier";

        var settings = Balance.Current;
        foreach (var socialClass in World.Classes.Where(c => c.Population > 0 && !work.IsRejectedBy(c.Ideology)))
            socialClass.Distrust += settings.GreatWorkRenounceLoss;
        World.PromiseState?.Wound($"renoncement au Grand Œuvre « {work.Name} »", Clock.Today, settings.GreatWorkRenounceWound);
        Abandon(work);
        return null;
    }

    /// <summary>Ce qui est bâti reste en ruine ; on choisit parmi les autres Œuvres proposés, ou les voix sont réentendues.</summary>
    private void Abandon(GreatWorkDefinition work)
    {
        var acts = World.Acts;
        if (acts.Stage > 0 || acts.Delivered.Count > 0)
            acts.Ruins.Add(work.Id);
        acts.Renounced.Add(work.Id);
        acts.ChosenWorkId = null;
        ResetStage(0);
        var left = acts.Proposals.Where(p => !acts.Renounced.Contains(p.WorkId) && World.GreatWorks.Work(p.WorkId) is { } w && !w.IsExcludedBy(World.Promise)).ToList();
        if (left.Count > 0)
        {
            acts.Proposals.RemoveAll(p => !left.Contains(p));
            return;
        }

        // Plus aucun Œuvre proposé possible : les trois voix sont réentendues aussitôt, sans refaire la recherche.
        ProposeWorks();
    }

    private void RunGreatWorkDaily()
    {
        var acts = World.Acts;
        if (ChosenWork is not { } work || acts.Completed is not null || acts.Stage >= work.Stages.Count)
            return;
        // Pacte déchiré : l'Œuvre attend.
        if (World.PromiseState is { Torn: true })
            return;

        var stage = work.Stages[acts.Stage];
        if (!stage.IsDefined)
            return;

        foreach (var (productId, needed) in stage.Products!)
        {
            var cap = needed / Math.Max(1, stage.Communes);
            foreach (var commune in World.Communes.Select(c => c.Id).ToList())
            {
                var missing = needed - acts.Delivered.GetValueOrDefault(productId);
                if (missing <= 1e-9)
                    break;
                var key = commune + "|" + productId;
                var room = cap - acts.StageShares.GetValueOrDefault(key);
                var taken = TakeForState(commune, productId, Math.Min(missing, room));
                if (taken <= 1e-9)
                    continue;
                acts.StageShares[key] = acts.StageShares.GetValueOrDefault(key) + taken;
                acts.Delivered[productId] = acts.Delivered.GetValueOrDefault(productId) + taken;
                acts.StageContributors[commune] = acts.StageContributors.GetValueOrDefault(commune) + taken;
                acts.Contributors.Add(commune);
            }
        }

        var complete = stage.Products!.All(p => acts.Delivered.GetValueOrDefault(p.Key) >= p.Value - 1e-6)
            && acts.StageContributors.Count(c => c.Value > 0) >= stage.Communes;
        if (!complete)
            return;

        var finished = acts.Stage;
        ResetStage(finished + 1);
        GreatWorkStageCompleted?.Invoke(finished);
        if (acts.Stage < work.Stages.Count)
            return;
        acts.Completed = Clock.Today;
        GreatWorkCompleted?.Invoke();
    }

    // --- L'épilogue composé ---

    /// <summary>L'an de l'exil d'une date (l'an I la première année).</summary>
    public int ExileYearOf(DateOnly date) => date.Year - World.Acts.StartedOn.Year + 1;

    /// <summary>
    /// L'épilogue composé (décidé le 30 novembre 2026, textes en brouillon) : l'Œuvre, la promesse selon la jauge, le peuple
    /// selon l'adhésion, l'État (l'Autorité n'est pas encore codée), puis les traces de la partie. En bac à sable, une
    /// chronique, sans le morceau de la promesse. Null si l'Œuvre n'est pas achevé.
    /// </summary>
    public IReadOnlyList<(string Part, string Text)>? Epilogue()
    {
        var acts = World.Acts;
        if (ChosenWork is not { } work || acts.Completed is not { } completed)
            return null;

        var settings = Balance.Current;
        var texts = World.GreatWorks.Epilogue;
        var people = World.PromiseState?.PeopleName is { Length: > 0 } name ? name : "l'exil";
        string Fill(string text) => text.Replace("{an}", ExileYearOf(completed).ToString()).Replace("{peuple}", people);
        var parts = new List<(string, string)> { ("L'Œuvre", Fill(work.Epilogue)) };

        if (texts is not null)
        {
            if (World.PromiseState is not null && PromiseGauge is { } gauge)
            {
                var tier = gauge >= settings.EpilogueHighGauge ? 0 : gauge >= settings.EpilogueLowGauge ? 1 : 2;
                if (tier < texts.Promise.Count)
                    parts.Add(("La promesse", Fill(texts.Promise[tier])));
            }

            var classes = World.Classes.Where(c => c.Population > 0).ToList();
            var total = classes.Sum(c => (double)c.Population);
            var adhesion = total > 0 ? classes.Sum(c => Math.Clamp(c.Adhesion, 0, 1) * c.Population) / total : 1;
            var peopleTier = adhesion >= settings.EpilogueAdhesion ? 0 : 1;
            if (peopleTier < texts.People.Count)
                parts.Add(("Le peuple", Fill(texts.People[peopleTier])));
        }

        var traces = new List<string>();
        var names = acts.Contributors.Select(id => World.Structures.TryGetValue(id, out var s) ? s.Name : null).OfType<string>().ToList();
        if (names.Count > 0)
            traces.Add($"Bâti par {JoinFrench(names)}.");
        foreach (var ruin in acts.Ruins)
            if (World.GreatWorks.Work(ruin) is { } ruined)
                traces.Add($"Les ruines de {ruined.Name} restent debout.");
        foreach (var date in acts.Refoundings)
            traces.Add($"Refondé en l'an {ExileYearOf(date)}.");
        if (traces.Count > 0)
            parts.Add(("Traces", string.Join(" ", traces)));
        return parts;
    }

    private static string JoinFrench(IReadOnlyList<string> items) =>
        items.Count <= 1 ? string.Join("", items) : string.Join(", ", items.Take(items.Count - 1)) + " et " + items[^1];
}
