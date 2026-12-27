using Demos.Domain.Population;

namespace Demos.Domain.Politics;

/// <summary>
/// Ce que les lois en vigueur imposent à un bâtiment, recalculé chaque jour à partir des lois qui le couvrent (voir
/// <see cref="LawBook.RulesFor"/>). Les calculs de l'économie le lisent sans connaître les lois.
/// </summary>
/// <param name="MinimumWages">Salaire minimum par jour de chaque rang, quand une loi en fixe un.</param>
/// <param name="WageFactors">Niveau des salaires de chaque rang (1,2 = +20 %), quand une loi le change.</param>
/// <param name="ProductionFactor">Production du bâtiment (0,8 = −20 %).</param>
/// <param name="PollutionFactor">Pollution du bâtiment.</param>
/// <param name="LayoffFactor">Part de ses emplois qu'il peut licencier chaque mois, par rapport à la limite de son statut.</param>
/// <param name="MaximumRent">Loyer maximum d'une place par jour, quand une loi en fixe un.</param>
/// <param name="PaidInKind">Vrai si le travail peut être payé avec les produits du bâtiment.</param>
/// <param name="CompanyTaxFactor">Impôt (TVA) de l'entreprise, par rapport au taux de base (0 = exonérée).</param>
/// <param name="MayRefusePrivate">Vrai si le bâtiment (public) peut refuser d'acheter aux entreprises privées (brique « Choix des fournisseurs publics »).</param>
/// <param name="MayRefuseCooperative">De même pour les SCOP.</param>
/// <param name="BannedFuel">Le combustible qu'une loi interdit pour son chauffage : il prend l'autre. Null si les deux sont permis, ou si des lois interdisent les deux.</param>
/// <param name="AvoidedFuel">Le combustible qu'une loi demande d'éviter : il sert de secours quand l'autre manque. Null si une interdiction ou une même demande sur l'autre l'annule.</param>
/// <param name="FreeWaterPayerId">L'entité dont une loi rend l'eau gratuite pour ce bâtiment : elle la paie. Null sans loi.</param>
/// <param name="FreeWaterShare">La part de l'eau achetée que cette entité paie.</param>
/// <param name="HousingFirst">Vrai si une loi le fait servir d'abord quand l'énergie manque (logements seulement).</param>
/// <param name="CommonService">Vrai pour un bâtiment public du Service commun : ses travailleurs n'ont pas de salaire, ils reçoivent leurs biens.</param>
public sealed record AppliedLaws(
    IReadOnlyDictionary<Rank, double>? MinimumWages = null,
    IReadOnlyDictionary<Rank, double>? WageFactors = null,
    double ProductionFactor = 1,
    double PollutionFactor = 1,
    double LayoffFactor = 1,
    double? MaximumRent = null,
    bool PaidInKind = false,
    double CompanyTaxFactor = 1,
    bool MayRefusePrivate = true,
    bool MayRefuseCooperative = true,
    string? BannedFuel = null,
    string? AvoidedFuel = null,
    string? FreeWaterPayerId = null,
    double FreeWaterShare = 0,
    bool HousingFirst = false,
    bool CommonService = false)
{
    public static readonly AppliedLaws None = new();

    /// <summary>Un salaire une fois les lois appliquées : son niveau, puis le salaire minimum s'il est plus haut ; aucun dans le Service commun.</summary>
    public double WageFor(Rank rank, double wage)
    {
        if (CommonService)
            return 0;
        wage *= WageFactors?.GetValueOrDefault(rank, 1) ?? 1;
        return MinimumWages is not null && MinimumWages.TryGetValue(rank, out var minimum) ? Math.Max(wage, minimum) : wage;
    }

    /// <summary>Un loyer une fois le loyer maximum appliqué.</summary>
    public double RentFor(double rent) => MaximumRent is { } maximum ? Math.Min(rent, maximum) : rent;
}
