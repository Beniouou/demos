using Demos.Application;
using Demos.Domain.Map;

namespace Demos.Game;

/// <summary>
/// Le bureau du joueur, déplacer un bâtiment d'extraction public (décidé le 29 novembre 2026) : la simulation vérifie le
/// nouvel emplacement et paie le transfert ; le résultat est dit en une phrase, pour une notification.
/// </summary>
public sealed partial class PlayerDesk
{
    public string Move(string buildingId, Point2D position)
    {
        var name = World.Structures.TryGetValue(buildingId, out var building) ? World.DisplayNameOf(building) : buildingId;
        var outcome = simulation.MoveBuilding(buildingId, position);
        var view = new GameView(simulation);
        if (outcome is { Started: true, Plan: { } plan })
            return $"Déménagement lancé : {name}, {Demos.Application.Simulation.MoveDaysFor(plan)} jours sans production (salaires payés). "
                + $"Matériaux : {view.DescribePlan(plan)}.";
        return outcome.Plan is { } refused
            ? $"Déplacement impossible : {outcome.Problem}. Matériaux : {view.DescribePlan(refused)}."
            : $"Déplacement impossible : {outcome.Problem}.";
    }
}
