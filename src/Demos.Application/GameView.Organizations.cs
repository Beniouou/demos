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
    IReadOnlyList<OrganizationDecision> Decisions);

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

    /// <summary>Le coût d'un organisme avec ces bâtiments, sans rien dépenser.</summary>
    public OrganizationPlanView PlanOrganization(OrganizationDomain domain, string managerId, IReadOnlyCollection<string> buildingIds,
        OrganizationObjective objective = OrganizationObjective.Security)
    {
        var directors = Organizations.DirectorsFor(buildingIds.Count);
        var buildings = buildingIds.Select(id => World.Structures.GetValueOrDefault(id)).OfType<Structure>().ToList();
        var wages = 30 * directors * Balance.Current.OrganizationDirectorWage + buildings.Sum(MonthlyWagesOf);
        var sales = buildings.Sum(b => World.MonthlySalesOf(b.Id));
        return new OrganizationPlanView(Balance.Current.OrganizationLegitimacyCost, Simulation.OrganizationPole, directors, wages, sales,
            simulation.SuggestedOrganizationBudget(managerId, objective, buildingIds),
            simulation.OrganizationProblem(domain, managerId, buildingIds));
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
            buildings.Select(DescribeMember).ToList(), organization.Decisions.ToList());
    }

    private OrganizationBuildingView DescribeMember(Structure building) => new(building.Id, World.DisplayNameOf(building),
        World.CommuneOf(building) ?? "", building.Production?.ProductId, building.Jobs, building.JobCapacity, MonthlyWagesOf(building),
        World.MonthlySalesOf(building.Id));

    private static double MonthlyWagesOf(Structure structure) => 30 * structure.Jobs * Staffing.WageBillPerJob(structure);
}
