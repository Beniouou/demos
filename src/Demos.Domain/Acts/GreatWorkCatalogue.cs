using Demos.Domain.Politics;
using Demos.Domain.Population;

namespace Demos.Domain.Acts;

/// <summary>
/// Les trois actes de la partie (décidé du 21 au 30 novembre 2026, document des règles, Thème : l'exil et la promesse,
/// « Le Grand Œuvre ») : I. l'œuvre au noir (l'exil), II. l'œuvre au blanc (la recherche dans l'Athanor),
/// III. l'œuvre au rouge (le chantier du Grand Œuvre).
/// </summary>
public enum Act
{
    Exile = 1,
    Research = 2,
    GreatWork = 3,
}

/// <summary>La trace de la partie qu'écoute un Œuvre : la voix de l'histoire (décidé le 30 novembre 2026).</summary>
public enum HistoryTrace
{
    /// <summary>Habitant-jours de faim (part non couverte de « se nourrir » × habitants, chaque jour).</summary>
    Hunger,

    /// <summary>Camps de bûcheron et fermes bâtis : la terre entamée.</summary>
    LandTaken,

    /// <summary>Jauge de la promesse moyenne, mois par mois (sans Promesse : la part des communes qui ont une école).</summary>
    Gauge,

    /// <summary>Bâtiments achevés.</summary>
    Buildings,

    /// <summary>Ports bâtis (en attendant de compter les communes fondées au bord de l'eau).</summary>
    Ports,

    /// <summary>Lois votées, changées ou abrogées.</summary>
    LawChanges,

    /// <summary>Valeur produite par habitant et par jour, en moyenne.</summary>
    Production,

    /// <summary>Pollution moyenne par habitant des communes.</summary>
    Pollution,

    /// <summary>Produits envoyés d'une commune à l'autre.</summary>
    Trade,

    /// <summary>Habitants.</summary>
    Population,

    /// <summary>Communes fondées et bâtiments déplacés.</summary>
    Wandering,
}

/// <summary>Une étape du chantier : ses produits (vides tant que leurs chaînes n'existent pas) et le nombre de communes qui doivent y contribuer.</summary>
public sealed record GreatWorkStage(string Name, int Communes, IReadOnlyDictionary<string, double>? Products = null)
{
    /// <summary>Vrai si les produits de l'étape sont connus ; sinon elle attend les chaînes de haut niveau.</summary>
    public bool IsDefined => Products is { Count: > 0 };
}

/// <summary>
/// Un Grand Œuvre (décidé le 30 novembre 2026) : il n'est lié à aucun pôle, il est exclu par certains ; son ombre ; la
/// trace de l'histoire qui l'appelle et sa valeur de référence (appel 1) ; ses étapes ; sa phrase d'épilogue.
/// </summary>
public sealed record GreatWorkDefinition(
    string Id,
    string Name,
    IReadOnlyList<string> ExcludedBy,
    string Why,
    string Shadow,
    HistoryTrace Trace,
    double TraceReference,
    string TraceText,
    string Epilogue,
    IReadOnlyList<GreatWorkStage> Stages,
    string? SandboxName = null)
{
    /// <summary>Les pôles qui l'excluent.</summary>
    public IReadOnlyList<Orientation> Exclusions => ExcludedBy.Select(Orientation.FromCode).ToList();

    /// <summary>Vrai si La Promesse l'exclut : un de ses pôles est parmi ceux qui l'excluent. Sans Promesse, jamais.</summary>
    public bool IsExcludedBy(PromiseDefinition? promise) =>
        promise is not null && promise.Orientations.Any(p => Exclusions.Contains(p));

    /// <summary>Vrai si cette idéologie le rejette : un de ses pôles l'exclut.</summary>
    public bool IsRejectedBy(Ideology ideology) => Exclusions.Any(p => ideology[p.Axis] == p.Pole);

    /// <summary>Son nom dans la partie : en bac à sable, le Livre de la Promesse devient le Livre des Lois.</summary>
    public string NameIn(bool sandbox) => sandbox && SandboxName is { } other ? other : Name;
}

/// <summary>
/// Une condition d'épreuve. Les quantités « depuis le début » se comptent depuis le choix de l'épreuve ; <see cref="Months"/>
/// demande que la condition tienne autant de mois de suite.
/// </summary>
public sealed record TrialCondition(TrialKind Kind, string? Target = null, double Amount = 0, int Months = 0);

/// <summary>Ce que vérifie une condition d'épreuve (décidé le 30 novembre 2026).</summary>
public enum TrialKind
{
    /// <summary>Produire <c>Amount</c> de ce produit depuis le début.</summary>
    Produce,

    /// <summary>Livrer <c>Amount</c> de ce produit à la capitale (pris dans le stock de l'État).</summary>
    Deliver,

    /// <summary>Achever <c>Amount</c> bâtiments de ce type depuis le début.</summary>
    Build,

    /// <summary>Un bâtiment de ce type dans chaque commune.</summary>
    BuildInEveryCommune,

    /// <summary>Un bâtiment de ce type dans chaque préfecture.</summary>
    BuildInEveryPrefecture,

    /// <summary>Des bâtiments d'un de ces types (séparés par « | ») dans <c>Amount</c> communes.</summary>
    BuildInCommunes,

    /// <summary>Des vivres en stock : <c>Amount</c> par habitant.</summary>
    FoodReserve,

    /// <summary>Un besoin (« Food », « Comfort »…) couvert à <c>Amount</c> au moins, pour toute la population.</summary>
    NeedCoverage,

    /// <summary>Tous les besoins des ouvriers couverts à <c>Amount</c> au moins.</summary>
    WorkerNeeds,

    /// <summary>Achever <c>Amount</c> chantiers depuis le début.</summary>
    CompleteSites,

    /// <summary>Jauge de la promesse à <c>Amount</c> au moins.</summary>
    Gauge,

    /// <summary><c>Amount</c> places de logement libres.</summary>
    FreeHousing,

    /// <summary>Population en hausse de <c>Amount</c> (part) depuis le début.</summary>
    PopulationGrowth,

    /// <summary>Pollution par habitant sous <c>Amount</c> dans toutes les communes.</summary>
    PollutionBelow,

    /// <summary>Une commune fondée depuis le début à plus de <c>Amount</c> km de la capitale.</summary>
    FoundFar,

    /// <summary>Une commune fondée pendant l'acte II qui compte <c>Amount</c> habitants.</summary>
    PopulateNewCommune,

    /// <summary><c>Amount</c> produits envoyés entre communes, en <c>Months</c> mois au plus (le compte repart sinon).</summary>
    Trade,

    /// <summary>Abroger <c>Amount</c> lois depuis le début.</summary>
    Repeal,

    /// <summary>Aucune loi de ces domaines (séparés par « | ») en vigueur.</summary>
    NoLawOfDomains,

    /// <summary>Aucune trahison de La Promesse depuis le début.</summary>
    NoBetrayal,

    /// <summary>Compter <c>Amount</c> bâtiments de ce type en tout.</summary>
    Own,
}

/// <summary>Une épreuve : ce qu'elle demande, en clair, et ses conditions, toutes à tenir.</summary>
public sealed record TrialDefinition(string Id, string Text, IReadOnlyList<TrialCondition> Conditions);

/// <summary>Une réponse : les Œuvres qu'elle appelle et ses deux épreuves au choix.</summary>
public sealed record ResearchAnswer(string Id, string Text, IReadOnlyList<string> Works, IReadOnlyList<TrialDefinition> Trials);

/// <summary>Une question de la recherche, posée à un palier.</summary>
public sealed record ResearchQuestion(string Id, string Text, IReadOnlyList<ResearchAnswer> Answers);

/// <summary>Les textes de l'épilogue composé (décidé le 30 novembre 2026, textes en brouillon).</summary>
/// <param name="Promise">La promesse selon la jauge : haute, moyenne, basse.</param>
/// <param name="People">Le peuple selon l'adhésion : toute la nation, une partie.</param>
public sealed record EpilogueTexts(IReadOnlyList<string> Promise, IReadOnlyList<string> People, string State);

/// <summary>Le contenu des trois actes (game/data/grand-oeuvre.json).</summary>
public sealed record GreatWorkCatalogue(
    IReadOnlyList<GreatWorkDefinition> Works,
    IReadOnlyList<ResearchQuestion> Questions,
    EpilogueTexts? Epilogue = null)
{
    public static GreatWorkCatalogue Empty { get; } = new([], []);

    public GreatWorkDefinition? Work(string id) => Works.FirstOrDefault(w => w.Id == id);

    public ResearchAnswer? Answer(string answerId) =>
        Questions.SelectMany(q => q.Answers).FirstOrDefault(a => a.Id == answerId);
}
