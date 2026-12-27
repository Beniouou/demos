using Demos.Domain.Economy;

namespace Demos.Domain.Politics;

/// <summary>Le domaine qu'un organisme gère. L'énergie d'abord (eau et chauffage) ; l'éducation viendra ensuite.</summary>
public enum OrganizationDomain
{
    Energy,
}

/// <summary>Ce que le joueur demande à un organisme.</summary>
public enum OrganizationObjective
{
    /// <summary>Ne jamais manquer : il garde de la marge et des réserves.</summary>
    Security,

    /// <summary>Dépenser le moins possible : il suit la demande de près et prend le combustible le moins cher.</summary>
    Cost,

    /// <summary>Polluer le moins possible : il prend le combustible dont la production pollue le moins.</summary>
    Pollution,
}

/// <summary>Qui un organisme sert d'abord quand l'eau ou le combustible manque.</summary>
public enum OrganizationPriority
{
    None,
    Housing,
    Schools,
    Production,
}

/// <summary>
/// Ce que le joueur fixe à un organisme, au menu et gratuitement : son objectif, son budget et ses règles de fonctionnement.
/// </summary>
/// <param name="MonthlyBudget">Versé chaque mois à sa caisse par l'entité qui l'a créé.</param>
/// <param name="ServeFirst">Qui servir d'abord en cas de manque.</param>
/// <param name="CanBuild">Il peut construire seul, avec sa caisse.</param>
/// <param name="ChoosesFuels">Il choisit aussi le combustible des bâtiments publics qu'il ne gère pas.</param>
public sealed record OrganizationSettings(
    OrganizationObjective Objective = OrganizationObjective.Security,
    double MonthlyBudget = 0,
    OrganizationPriority ServeFirst = OrganizationPriority.None,
    bool CanBuild = false,
    bool ChoosesFuels = false);

/// <summary>
/// Les organismes (décidé le 27 décembre 2026) : une entité politique gère un territoire, un organisme gère un domaine dans
/// ce territoire. Le joueur le crée, y met et en retire des bâtiments publics, et fixe son objectif et ses règles ; l'organisme
/// décide seul du reste. Un organisme est une <see cref="Structure"/> dont le parent est l'entité qui l'a créé et dont les
/// emplois sont des cadres, sa direction ; ses bâtiments portent son identifiant (<see cref="Structure.OrganizationId"/>)
/// et gardent leur commune, leur propriétaire et leur stock.
/// </summary>
public static class Organizations
{
    /// <summary>Vrai si ce bâtiment peut rejoindre un organisme de ce domaine : public, et utile au domaine.</summary>
    public static bool Accepts(OrganizationDomain domain, Structure building) =>
        building.Kind == StructureKind.Building && building.Ownership == Ownership.Public && domain switch
        {
            OrganizationDomain.Energy => building.Production is { } production && IsEnergyProduct(production.ProductId)
                || building.StorageCapacity > 0 && building.StorageProductId == Energy.Water,
            _ => false,
        };

    /// <summary>L'eau et les combustibles du chauffage.</summary>
    public static bool IsEnergyProduct(string productId) => productId == Energy.Water || Energy.HeatingFuels.Contains(productId);

    /// <summary>Les cadres qu'il faut à la direction : un par tranche de bâtiments gérés (réglage), au moins un.</summary>
    public static int DirectorsFor(int buildings) =>
        Math.Max(1, (int)Math.Ceiling(buildings / (double)Math.Max(1, Balance.Current.OrganizationBuildingsPerDirector)));

    /// <summary>Le rang de service d'un bâtiment quand l'énergie manque : les plus petits d'abord.</summary>
    public static int ServiceRank(OrganizationPriority priority, Structure building) => priority switch
    {
        OrganizationPriority.Housing when building.HousingPlaces > 0 => 0,
        OrganizationPriority.Schools when building.SchoolPlaces > 0 => 0,
        OrganizationPriority.Production when building.Production is not null => 0,
        _ => 1,
    };
}
