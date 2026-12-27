using Demos.Domain.Economy;
using Demos.Domain.Politics;

namespace Demos.Application;

/// <summary>Un bâtiment géré par un organisme, ou qui pourrait l'être.</summary>
/// <param name="MonthlyWages">Ses salaires pour 30 jours, à ses postes ouverts.</param>
/// <param name="MonthlySales">Ses ventes pour 30 jours, d'après les 30 derniers jours environ (0 le premier jour de la partie).</param>
public sealed record OrganizationBuildingView(string Id, string Name, string CommuneId, string? ProductId, int Jobs, int JobCapacity, double MonthlyWages, double MonthlySales);

/// <summary>Un organisme, pour la page Organisme (décidé le 27 décembre 2026).</summary>
/// <param name="Staffing">Part des cadres pourvus à sa direction (0 : il ne décide rien ; à partir de 0,75 : il décide chaque mois et prévoit).</param>
/// <param name="FundCeiling">Le plafond de sa caisse : au-dessus, son budget n'est plus versé.</param>
/// <param name="CoverageLastMonth">Part des besoins de son domaine couverte dans son territoire le mois fini ; null avant la fin du premier.</param>
/// <param name="MonthlyWages">Salaires de sa direction et de ses bâtiments pour 30 jours, à leurs postes ouverts.</param>
/// <param name="Decisions">Ses dernières décisions, la plus récente d'abord, avec leur raison.</param>
/// <param name="HousingFirstLaw">La loi qui sert les logements d'abord dans son territoire : elle remplace sa règle « Servir d'abord ». Null sans loi.</param>
public sealed record OrganizationView(
    string Id,
    string Name,
    OrganizationDomain Domain,
    string ManagerId,
    string ManagerName,
    OrganizationSettings Settings,
    double Fund,
    double FundCeiling,
    double SalesLastMonth,
    int Directors,
    double Staffing,
    double? CoverageThisMonth,
    double? CoverageLastMonth,
    double MonthlyWages,
    IReadOnlyList<OrganizationBuildingView> Buildings,
    IReadOnlyList<OrganizationDecision> Decisions,
    string? HousingFirstLaw = null);

/// <summary>Ce que les lois sur l'énergie imposent à un bâtiment, avec le nom de chaque loi (null sans loi).</summary>
/// <param name="Fuel">Le combustible qu'il utilise vraiment, lois comprises.</param>
/// <param name="BannedFuel">Le combustible interdit ; ne pas laisser le joueur le choisir.</param>
/// <param name="AvoidedFuel">Le combustible à éviter : il ne sert que de secours.</param>
/// <param name="BackupShare">Part du chauffage de la veille prise à ce combustible de secours.</param>
/// <param name="FreeWaterPayer">L'entité qui paie son eau.</param>
/// <param name="FreeWaterShare">La part de l'eau achetée que cette entité paie.</param>
public sealed record EnergyRulesView(string Fuel, string? BannedFuel, string? BannedFuelLaw, string? AvoidedFuel, string? AvoidedFuelLaw,
    double BackupShare, string? FreeWaterPayer, double FreeWaterShare, string? FreeWaterLaw, string? HousingFirstLaw);

/// <summary>Ce qu'il faut pour créer un organisme, avant de valider.</summary>
/// <param name="MonthlyWages">Salaires de sa direction et des bâtiments choisis pour 30 jours, à leurs postes ouverts aujourd'hui.</param>
/// <param name="MonthlySales">Ventes des bâtiments choisis pour 30 jours, d'après les 30 derniers jours environ.</param>
/// <param name="SuggestedBudget">Budget par mois à proposer pour cet objectif : il ne paie que les postes que l'organisme ouvrirait, ventes déduites.</param>
/// <param name="Problem">Ce qui empêche de le créer, ou null.</param>
public sealed record OrganizationPlanView(double LegitimacyCost, Orientation LegitimacyPole, int Directors, double MonthlyWages, double MonthlySales,
    double SuggestedBudget, string? Problem);

/// <summary>Les lectures du menu Organisme ; les actions sont dans <see cref="Simulation"/> (Simulation.Organizations.cs).</summary>
public sealed partial class GameView
{
    /// <summary>Les organismes de la partie ; aucun au départ.</summary>
    public IReadOnlyList<OrganizationView> OrganizationList() => World.Organizations.Values.Select(DescribeOrganization).ToList();

    public OrganizationView? OrganizationOf(string organizationId) =>
        World.Organizations.TryGetValue(organizationId, out var organization) ? DescribeOrganization(organization) : null;

    /// <summary>Les bâtiments que l'on peut confier à un organisme de ce domaine chez cette entité (ceux déjà pris n'y sont pas).</summary>
    public IReadOnlyList<OrganizationBuildingView> BuildingsForOrganization(OrganizationDomain domain, string managerId) =>
        World.Structures.Values
            .Where(b => b.OrganizationId is null && Organizations.Accepts(domain, b) && World.CommuneOf(b) is { } communeId
                && Demos.Domain.Politics.StructureTree.IsWithin(World.Structures[communeId], managerId, World.Structures))
            .Select(DescribeMember).ToList();

    /// <summary>Les objectifs à proposer pour ce domaine, celui par défaut d'abord.</summary>
    public IReadOnlyList<OrganizationObjective> ObjectivesFor(OrganizationDomain domain) => Organizations.ObjectivesFor(domain, World.Promise is not null);

    /// <summary>Les choix de « Servir d'abord » à proposer pour ce domaine.</summary>
    public IReadOnlyList<OrganizationPriority> PrioritiesFor(OrganizationDomain domain) => Organizations.PrioritiesFor(domain);

    /// <summary>Le coût d'un organisme avec ces bâtiments, sans rien dépenser.</summary>
    public OrganizationPlanView PlanOrganization(OrganizationDomain domain, string managerId, IReadOnlyCollection<string> buildingIds,
        OrganizationObjective objective = OrganizationObjective.Security)
    {
        var directors = Organizations.DirectorsFor(buildingIds.Count);
        var buildings = buildingIds.Select(id => World.Structures.GetValueOrDefault(id)).OfType<Structure>().ToList();
        var wages = 30 * directors * Balance.Current.OrganizationDirectorWage + buildings.Sum(MonthlyWagesOf);
        var sales = buildings.Sum(b => World.MonthlySalesOf(b.Id));
        return new OrganizationPlanView(Balance.Current.OrganizationLegitimacyCost, Simulation.OrganizationPole, directors, wages, sales,
            simulation.SuggestedOrganizationBudget(domain, managerId, Organizations.ObjectiveIn(domain, objective, World.Promise is not null), buildingIds),
            simulation.OrganizationProblem(domain, managerId, buildingIds));
    }

    /// <summary>Ce qu'un brouillon de loi changerait à l'énergie : à montrer avant le vote.</summary>
    public EnergyLawImpact EnergyImpactOf(string draftId) => simulation.EnergyImpactOf(draftId);

    /// <summary>Ce que les lois sur l'énergie imposent à ce bâtiment ; null s'il n'existe pas.</summary>
    public EnergyRulesView? EnergyRulesOf(string buildingId)
    {
        if (!World.Structures.TryGetValue(buildingId, out var building) || building.Kind != StructureKind.Building)
            return null;
        var book = World.LawBook;
        var ruled = building with { Laws = book.RulesFor(building) };
        var rules = ruled.Rules;
        return new EnergyRulesView(Energy.FuelOf(ruled), rules.BannedFuel,
            rules.BannedFuel is { } fuel ? simulation.LawForbiddingFuel(fuel, building)?.Name : null,
            rules.AvoidedFuel,
            rules.AvoidedFuel is { } avoided ? Simulation.DecidingLawFor(book, Bricks.HeatingWith(avoided), building)?.Name : null,
            World.BackupHeatingShares.GetValueOrDefault(buildingId),
            rules.FreeWaterPayerId is { } payerId ? World.Structures.GetValueOrDefault(payerId)?.Name : null,
            rules.FreeWaterShare,
            rules.FreeWaterPayerId is null ? null : Simulation.DecidingLawFor(book, Bricks.FreeWater, building)?.Name,
            rules.HousingFirst ? Simulation.DecidingLawFor(book, Bricks.HousingFirst, building)?.Name : null);
    }

    private OrganizationView DescribeOrganization(Organization organization)
    {
        var structure = World.Structures[organization.Id];
        var buildings = World.BuildingsOfOrganization(organization.Id).ToList();
        return new OrganizationView(
            organization.Id, structure.Name, organization.Domain, organization.ManagerId,
            World.Structures.GetValueOrDefault(organization.ManagerId)?.Name ?? organization.ManagerId,
            organization.Settings, organization.Fund.Balance, organization.FundCeiling, organization.SalesLastMonth,
            structure.Jobs, World.OrganizationStaffingOf(organization.Id),
            organization.CoverageThisMonth, organization.CoverageLastMonth,
            MonthlyWagesOf(structure) + buildings.Sum(MonthlyWagesOf),
            buildings.Select(DescribeMember).ToList(), organization.Decisions.ToList(),
            organization.Domain != OrganizationDomain.Energy ? null : World.Structures.Values.Where(b => b.Rules.HousingFirst && World.CommuneOf(b) is { } communeId
                    && World.OrganizationServing(communeId, organization.Domain) == organization)
                .Select(b => Simulation.DecidingLawFor(World.LawBook, Bricks.HousingFirst, b)?.Name).FirstOrDefault());
    }

    private OrganizationBuildingView DescribeMember(Structure building) => new(building.Id, World.DisplayNameOf(building),
        World.CommuneOf(building) ?? "", building.Production?.ProductId, building.Jobs, building.JobCapacity, MonthlyWagesOf(building),
        World.MonthlySalesOf(building.Id));

    private static double MonthlyWagesOf(Structure structure) => 30 * structure.Jobs * Staffing.WageBillPerJob(structure);
}
