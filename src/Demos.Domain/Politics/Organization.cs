using Demos.Domain.Economy;

namespace Demos.Domain.Politics;

/// <summary>Le domaine qu'un organisme gère. L'énergie (eau et chauffage) ou l'éducation (écoles et universités).</summary>
public enum OrganizationDomain
{
    Energy,
    Education,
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

    /// <summary>Éducation : former autant de monde qu'il peut en monter de rang chaque année, sans places inutiles.</summary>
    Graduates,

    /// <summary>Éducation : former selon les emplois libres du rang au-dessus.</summary>
    FreeJobs,

    /// <summary>Éducation : ouvrir toutes les places, pour enseigner La Promesse.</summary>
    Promise,
}

/// <summary>Qui un organisme sert d'abord : quand l'eau ou le combustible manque, ou, pour l'éducation, quand l'argent manque.</summary>
public enum OrganizationPriority
{
    None,
    Housing,
    Schools,
    Production,

    /// <summary>Éducation : les écoles et les lycées.</summary>
    BasicSchools,

    /// <summary>Éducation : les universités et les facultés.</summary>
    Universities,
}

/// <summary>Le combustible qu'un organisme préfère pour ses propres bâtiments. Pour l'énergie, c'est son objectif qui décide.</summary>
public enum OrganizationHeating
{
    /// <summary>Le moins cher au marché.</summary>
    Cheapest,

    /// <summary>Celui dont la production pollue le moins.</summary>
    Cleanest,
}

/// <summary>
/// Ce que le joueur fixe à un organisme, au menu et gratuitement : son objectif, son budget et ses règles de fonctionnement.
/// </summary>
/// <param name="MonthlyBudget">Versé chaque mois à sa caisse par l'entité qui l'a créé.</param>
/// <param name="ServeFirst">Qui servir d'abord en cas de manque.</param>
/// <param name="CanBuild">Il peut construire seul, avec sa caisse.</param>
/// <param name="ChoosesFuels">Il choisit aussi le combustible des bâtiments publics qu'il ne gère pas (énergie seulement).</param>
/// <param name="Heating">Le combustible qu'il préfère pour ses bâtiments ; sans effet pour l'énergie, dont l'objectif décide.</param>
public sealed record OrganizationSettings(
    OrganizationObjective Objective = OrganizationObjective.Security,
    double MonthlyBudget = 0,
    OrganizationPriority ServeFirst = OrganizationPriority.None,
    bool CanBuild = false,
    bool ChoosesFuels = false,
    OrganizationHeating Heating = OrganizationHeating.Cheapest);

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
            OrganizationDomain.Education => building.SchoolPlaces > 0,
            _ => false,
        };

    /// <summary>Les objectifs possibles d'un domaine, celui par défaut d'abord. Enseigner La Promesse demande d'en avoir une.</summary>
    public static IReadOnlyList<OrganizationObjective> ObjectivesFor(OrganizationDomain domain, bool hasPromise) => domain switch
    {
        OrganizationDomain.Education when hasPromise => [OrganizationObjective.Graduates, OrganizationObjective.FreeJobs, OrganizationObjective.Promise],
        OrganizationDomain.Education => [OrganizationObjective.Graduates, OrganizationObjective.FreeJobs],
        _ => [OrganizationObjective.Security, OrganizationObjective.Cost, OrganizationObjective.Pollution],
    };

    /// <summary>Qui un organisme de ce domaine peut servir d'abord.</summary>
    public static IReadOnlyList<OrganizationPriority> PrioritiesFor(OrganizationDomain domain) => domain == OrganizationDomain.Education
        ? [OrganizationPriority.None, OrganizationPriority.BasicSchools, OrganizationPriority.Universities]
        : [OrganizationPriority.None, OrganizationPriority.Housing, OrganizationPriority.Schools, OrganizationPriority.Production];

    /// <summary>L'objectif demandé s'il existe dans ce domaine, sinon celui par défaut.</summary>
    public static OrganizationObjective ObjectiveIn(OrganizationDomain domain, OrganizationObjective objective, bool hasPromise) =>
        ObjectivesFor(domain, hasPromise) is var possible && possible.Contains(objective) ? objective : possible[0];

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
