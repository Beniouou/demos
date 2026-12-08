using Demos.Domain.Politics;

namespace Demos.Domain.Economy;

/// <summary>
/// Qui possède un bâtiment public (décidé le 8 décembre 2026) : sa commune, par défaut, ou l'État. Le propriétaire paie
/// les salaires et les matières, touche les ventes et garde la production dans son stock, au marché de la commune.
/// </summary>
/// <remarks>
/// Un bâtiment public est tenu par l'État quand il lui appartient (<see cref="Structure.StateOwned"/>), quand il n'est
/// dans aucune commune, ou quand une préfecture le gère (ses bâtiments sont payés par le trésor).
/// </remarks>
public static class PublicOwnership
{
    /// <summary>Vrai si l'État tient ce bâtiment public : le trésor le paie et son stock est celui de l'État.</summary>
    public static bool IsStateRun(Structure building, IReadOnlyDictionary<string, Structure> structures, string? communeId) =>
        building.StateOwned
        || string.IsNullOrEmpty(communeId)
        || Extension.ManagerOf(building, structures) is { } managerId && structures.GetValueOrDefault(managerId)?.IsPrefecture == true;

    /// <summary>Le nom de vendeur d'un bâtiment public au marché de sa commune : l'État ou la commune.</summary>
    public static string SellerOf(Structure building, IReadOnlyDictionary<string, Structure> structures, string? communeId) =>
        IsStateRun(building, structures, communeId) ? Market.StateSellerId(communeId ?? "") : Market.CommuneSellerId(communeId!);

    /// <summary>Le nom de vendeur d'un propriétaire public dans une commune.</summary>
    public static string SellerOf(bool stateRun, string communeId) =>
        stateRun || communeId == "" ? Market.StateSellerId(communeId) : Market.CommuneSellerId(communeId);
}
