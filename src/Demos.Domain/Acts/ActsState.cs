namespace Demos.Domain.Acts;

/// <summary>Une voix qui propose un Œuvre à la fin de l'acte II (décidé le 30 novembre 2026).</summary>
public enum Voice
{
    History,
    Thought,
    People,
}

/// <summary>Un Œuvre proposé : par quelle(s) voix, et pourquoi (en clair).</summary>
public sealed record WorkProposal(string WorkId, IReadOnlyList<Voice> Voices, string Reason);

/// <summary>
/// Une question posée par la recherche : la réponse donnée, l'épreuve choisie, et ce que l'épreuve a relevé à son début
/// (pour compter « depuis le début ») et les mois de suite où ses conditions ont tenu.
/// </summary>
public sealed class ResearchStep(string questionId)
{
    public string QuestionId { get; } = questionId;
    public string? AnswerId { get; set; }
    public string? TrialId { get; set; }
    public bool TrialDone { get; set; }

    /// <summary>Les relevés au choix de l'épreuve (clé libre : « produit:pain », « population »…).</summary>
    public Dictionary<string, double> Baseline { get; } = [];

    /// <summary>Par condition (son rang), les mois de suite où elle a tenu.</summary>
    public Dictionary<int, int> MonthsHeld { get; } = [];

    /// <summary>Ce qui a été livré pour une condition « Livrer » (son rang).</summary>
    public Dictionary<int, double> Delivered { get; } = [];

    /// <summary>La date du début de l'épreuve.</summary>
    public DateOnly Started { get; set; }
}

/// <summary>
/// Où en est la partie dans ses trois actes : la sortie de l'exil, la recherche de l'Athanor, les voix, l'Œuvre choisi,
/// son chantier, ses ruines, son achèvement ; et les compteurs de la voix de l'histoire.
/// </summary>
public sealed class ActsState
{
    public Act Act { get; set; } = Act.Exile;

    /// <summary>Les mois de suite où se nourrir, se loger et se distraire ont été couverts au seuil.</summary>
    public int CoveredMonths { get; set; }

    /// <summary>Vrai une fois l'exil derrière nous : l'Athanor peut être bâti (cela reste vrai ensuite).</summary>
    public bool ExileOver { get; set; }

    /// <summary>La date où l'acte II a commencé (l'Athanor achevé).</summary>
    public DateOnly? ResearchStarted { get; set; }

    /// <summary>Les points de pensée accumulés.</summary>
    public double Thought { get; set; }

    /// <summary>Les points de pensée du dernier jour.</summary>
    public double ThoughtToday { get; set; }

    /// <summary>Les questions posées, dans l'ordre.</summary>
    public List<ResearchStep> Steps { get; } = [];

    /// <summary>Les Œuvres proposés à la fin de la recherche ; vide avant.</summary>
    public List<WorkProposal> Proposals { get; } = [];

    /// <summary>L'Œuvre choisi ; null avant le choix ou après un renoncement.</summary>
    public string? ChosenWorkId { get; set; }

    /// <summary>L'étape en cours (0 pour la première) ; égale au nombre d'étapes une fois l'Œuvre achevé.</summary>
    public int Stage { get; set; }

    /// <summary>Ce qui a été livré pour l'étape en cours, produit par produit.</summary>
    public Dictionary<string, double> Delivered { get; } = [];

    /// <summary>Ce que chaque commune a livré pour l'étape en cours.</summary>
    public Dictionary<string, double> StageContributors { get; } = [];

    /// <summary>Ce que chaque commune a livré de chaque produit pour l'étape en cours (clé « commune|produit »).</summary>
    public Dictionary<string, double> StageShares { get; } = [];

    /// <summary>Le premier jour de la partie suivi par les actes (pour compter les ans de l'exil).</summary>
    public DateOnly StartedOn { get; set; }

    /// <summary>Toutes les communes qui ont contribué à l'Œuvre, pour l'épilogue.</summary>
    public HashSet<string> Contributors { get; } = [];

    /// <summary>Les Œuvres abandonnés, restés en ruine.</summary>
    public List<string> Ruins { get; } = [];

    /// <summary>Les Œuvres auxquels on a renoncé : ils ne sont plus proposés.</summary>
    public HashSet<string> Renounced { get; } = [];

    /// <summary>La date de l'achèvement de l'Œuvre ; null avant.</summary>
    public DateOnly? Completed { get; set; }

    /// <summary>Les dates des refondations, pour l'épilogue.</summary>
    public List<DateOnly> Refoundings { get; } = [];

    // La voix de l'histoire : compteurs depuis le début de la partie.

    public double HungerDays { get; set; }
    public int LandTaken { get; set; }
    public double GaugeSum { get; set; }
    public int GaugeMonths { get; set; }
    public int BuildingsCompleted { get; set; }
    public int PortsBuilt { get; set; }
    public int LawChanges { get; set; }
    public int LawRepeals { get; set; }
    public int Betrayals { get; set; }
    public double ProductionValue { get; set; }
    public double ResidentDays { get; set; }
    public double PollutionSum { get; set; }
    public int PollutionDays { get; set; }
    public double Traded { get; set; }
    public int CommunesFounded { get; set; }
    public int BuildingsMoved { get; set; }

    /// <summary>Par type de bâtiment, ceux achevés depuis le début (pour les épreuves).</summary>
    public Dictionary<string, int> CompletedByType { get; } = [];

    /// <summary>Les communes fondées, avec leur date (pour les épreuves).</summary>
    public Dictionary<string, DateOnly> FoundedOn { get; } = [];

    /// <summary>La valeur de la trace d'un Œuvre (avant division par sa référence).</summary>
    public double TraceValue(HistoryTrace trace, double population) => trace switch
    {
        HistoryTrace.Hunger => HungerDays,
        HistoryTrace.LandTaken => LandTaken,
        HistoryTrace.Gauge => GaugeMonths > 0 ? GaugeSum / GaugeMonths : 0,
        HistoryTrace.Buildings => BuildingsCompleted,
        HistoryTrace.Ports => PortsBuilt,
        HistoryTrace.LawChanges => LawChanges,
        HistoryTrace.Production => ResidentDays > 0 ? ProductionValue / ResidentDays : 0,
        HistoryTrace.Pollution => PollutionDays > 0 ? PollutionSum / PollutionDays : 0,
        HistoryTrace.Trade => Traded,
        HistoryTrace.Population => population,
        HistoryTrace.Wandering => CommunesFounded + BuildingsMoved,
        _ => 0,
    };
}
