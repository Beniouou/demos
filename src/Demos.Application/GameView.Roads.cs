using System.Collections.Generic;
using System.Linq;
using Demos.Domain.Map;

namespace Demos.Application;

/// <summary>
/// Ce que l'interface montre pour faire d'un sentier une route (décidé le 5 décembre 2026) : si c'est possible, sinon
/// pourquoi ; en chantier, les jours restants ; sinon le coût et la durée du chantier.
/// </summary>
/// <param name="A">Le premier des deux lieux reliés.</param>
/// <param name="B">Le second.</param>
/// <param name="Level">Le niveau actuel de la liaison.</param>
/// <param name="Problem">Pourquoi elle ne peut pas devenir une route (null si elle le peut).</param>
/// <param name="DaysLeft">Les jours de chantier restants (0 sans chantier).</param>
/// <param name="Cost">D'où viendraient les matériaux du chantier, en une ligne.</param>
/// <param name="Feasible">Les matériaux et l'argent suffisent.</param>
/// <param name="Days">La durée du chantier : les jours fixés plus le trajet des matériaux.</param>
/// <param name="PayerId">La structure qui paie le chantier et l'entretien.</param>
/// <param name="CommuneId">La commune qui fait le chantier (ses matériaux viennent de là).</param>
public sealed record RoadUpgradeView(
    string A, string B, RoadLevel Level, string? Problem, int DaysLeft, string Cost, bool Feasible, int Days, string PayerId,
    string? CommuneId)
{
    public bool CanUpgrade => Problem is null;

    public bool UnderConstruction => DaysLeft > 0;
}

public sealed partial class GameView
{
    /// <summary>Faire de la liaison entre ces deux lieux une route, pour la page Transport ou la carte ; null sans liaison.</summary>
    public RoadUpgradeView? RoadUpgradeOf(string a, string b)
    {
        if (World.Roads.Between(a, b) is not { } link)
            return null;
        var communeId = simulation.RoadWorksCommuneOf(link);
        var work = World.RoadWorks.FirstOrDefault(w => RoadLink.Key(w.A, w.B) == RoadLink.Key(a, b));
        if (work is not null)
            return new RoadUpgradeView(link.A, link.B, link.Level, $"une route y est en chantier (encore {work.DaysLeft} jours)",
                work.DaysLeft, "", false, 0, work.PayerId, communeId);
        if (simulation.RoadUpgradeProblem(a, b) is { } problem || simulation.PlanRoad(a, b) is not { } plan)
            return new RoadUpgradeView(link.A, link.B, link.Level, simulation.RoadUpgradeProblem(a, b) ?? "elle ne peut pas devenir une route",
                0, "", false, 0, link.PayerId, communeId);
        return new RoadUpgradeView(link.A, link.B, link.Level, null, 0, DescribePlan(plan), plan.Feasible, Simulation.RoadDaysFor(plan),
            link.PayerId, communeId);
    }

    /// <summary>Les chantiers de route en cours : les deux lieux et les jours restants.</summary>
    public IReadOnlyList<RoadWork> RoadWorks() => World.RoadWorks.ToList();
}
