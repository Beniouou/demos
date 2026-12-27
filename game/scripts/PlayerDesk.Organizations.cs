using System.Collections.Generic;
using Demos.Domain.Politics;

namespace Demos.Game;

/// <summary>
/// Les organismes au bureau du joueur (27 décembre 2026) : les créer, leur confier ou leur reprendre des bâtiments, les régler et
/// les dissoudre. Chaque refus rend la phrase du moteur.
/// </summary>
public sealed partial class PlayerDesk
{
    /// <summary>Crée un organisme : son identifiant et le message, ou null et la raison du refus (rien n'est dépensé).</summary>
    public (string? Id, string Message) CreateOrganization(OrganizationDomain domain, string managerId, string name,
        IReadOnlyCollection<string> buildingIds, OrganizationSettings settings)
    {
        var (organization, problem) = Simulation.TryCreateOrganization(domain, managerId, name, buildingIds, settings);
        return organization is null
            ? (null, OrganizationText.Refusal(problem ?? "création refusée"))
            : (organization.Id, $"{name.Trim()} est créé. Il prendra ses premières décisions le mois prochain.");
    }

    public string AddToOrganization(string organizationId, string buildingId) =>
        Simulation.AddToOrganization(organizationId, buildingId) is { } problem
            ? OrganizationText.Refusal(problem)
            : $"{BuildingName(buildingId)} est confié à l'organisme.";

    public string RemoveFromOrganization(string buildingId) => Simulation.RemoveFromOrganization(buildingId)
        ? $"{BuildingName(buildingId)} est repris : son propriétaire paie de nouveau ses salaires et touche ses ventes."
        : "Ce bâtiment n'est dans aucun organisme.";

    public string SetOrganizationSettings(string organizationId, OrganizationSettings settings) =>
        Simulation.SetOrganizationSettings(organizationId, settings)
            ? "Réglages appliqués. Le budget compte au mois suivant."
            : "Cet organisme n'existe plus.";

    public string DissolveOrganization(string organizationId)
    {
        var name = World.Structures.GetValueOrDefault(organizationId)?.Name;
        return Simulation.DissolveOrganization(organizationId)
            ? $"{name} est dissous : ses bâtiments et sa caisse sont rendus."
            : "Cet organisme n'existe plus.";
    }

    /// <summary>L'organisme qui gère ce bâtiment (identifiant et nom), ou null.</summary>
    private (string Id, string Name, OrganizationDomain Domain)? ManagerOf(Structure building) =>
        building.OrganizationId is { } id && World.Structures.TryGetValue(id, out var structure) && World.Organizations.TryGetValue(id, out var organization)
            ? (id, structure.Name, organization.Domain) : null;

    private string BuildingName(string buildingId) =>
        World.Structures.TryGetValue(buildingId, out var building) ? World.DisplayNameOf(building) : "Ce bâtiment";
}
