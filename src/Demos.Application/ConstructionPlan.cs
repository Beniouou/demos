namespace Demos.Application;

/// <summary>
/// D'où vient une matière d'un chantier (décidé le 20 novembre 2026) : la réserve de chantier et le stock de l'État de sa
/// commune, un achat à son marché, puis, s'il en manque, le stock de l'État d'une autre commune (envoyé, avec la perte en
/// route et la durée du trajet) et un achat à son marché. <see cref="Missing"/> &gt; 0 : il en manque.
/// </summary>
public sealed record MaterialPlan(
    string ProductId,
    double Quantity,
    double FromReserve,
    double FromState,
    double BoughtHere,
    string? OtherCommuneId,
    double FromOtherState,
    double BoughtThere,
    double LostOnTheWay,
    int TravelDays,
    double Money,
    double Missing)
{
    /// <summary>Ce qui part de l'autre commune (avant la perte en route).</summary>
    public double SentFromOther => FromOtherState + BoughtThere;
}

/// <summary>
/// Le plan des matières d'un chantier : une part par matière (décidé le 28 novembre 2026 : un chantier peut en demander
/// plusieurs, ou aucune). Le chantier commence quand la dernière matière venue d'ailleurs arrive ; il ne peut démarrer que
/// s'il ne manque rien et que le poste Chantiers du budget paie tous les achats.
/// </summary>
public sealed record ConstructionPlan(IReadOnlyList<MaterialPlan> Parts, bool EnoughMoney)
{
    public double Money => Parts.Sum(p => p.Money);

    public double Missing => Parts.Sum(p => p.Missing);

    public int TravelDays => Parts.Count == 0 ? 0 : Parts.Max(p => p.TravelDays);

    /// <summary>La commune d'où vient une matière, s'il en vient d'ailleurs (la première).</summary>
    public string? OtherCommuneId => Parts.FirstOrDefault(p => p.OtherCommuneId is not null && p.SentFromOther > 0)?.OtherCommuneId;

    public double SentFromOther => Parts.Sum(p => p.SentFromOther);

    public double LostOnTheWay => Parts.Sum(p => p.LostOnTheWay);

    public bool Feasible => Missing <= 1e-6 && EnoughMoney;
}

/// <summary>Le résultat d'un lancement de chantier : lancé ou non, le plan des matériaux, et la raison d'un refus.</summary>
public sealed record ConstructionOutcome(bool Started, ConstructionPlan? Plan, string? Problem);
