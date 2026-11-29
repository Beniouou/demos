using System.Collections.Generic;
using System.Linq;
using Demos.Domain.Economy;
using Demos.Domain.Map;

namespace Demos.Application;

/// <summary>
/// Ce que l'interface montre pour déplacer un bâtiment d'extraction (décidé le 29 novembre 2026) : s'il peut l'être, sinon
/// pourquoi ; s'il déménage, les jours restants ; sinon le coût de transfert et la durée de l'arrêt.
/// </summary>
/// <param name="Problem">Pourquoi il ne se déplace pas (null s'il peut l'être).</param>
/// <param name="DaysLeft">Les jours de déménagement restants (0 s'il ne déménage pas).</param>
/// <param name="Cost">D'où viendraient les matériaux du transfert, en une ligne.</param>
/// <param name="Feasible">Les matériaux et l'argent suffisent.</param>
/// <param name="Days">Les jours d'arrêt : les jours fixés plus le trajet des matériaux.</param>
/// <param name="Zones">Les zones où il se pose (forêt, terre fertile…).</param>
/// <param name="CommuneId">Sa commune.</param>
/// <param name="TypeId">Son type.</param>
/// <param name="ProductId">Sa recette en cours.</param>
public sealed record BuildingMoveView(
    string? Problem, int DaysLeft, string Cost, bool Feasible, int Days,
    IReadOnlyList<string> Zones, string? CommuneId, string? TypeId, string? ProductId)
{
    public bool CanMove => Problem is null;

    /// <summary>Un bâtiment d'extraction posé sur la carte : la fiche montre sa section « Déplacer ».</summary>
    public bool OnMap => Zones.Count > 0;
}

public sealed partial class GameView
{
    /// <summary>Le déplacement d'un bâtiment, pour sa fiche (voir <see cref="BuildingMoveView"/>).</summary>
    public BuildingMoveView MoveOf(string buildingId)
    {
        var building = World.Structures.GetValueOrDefault(buildingId);
        var communeId = building is null ? null : World.CommuneOf(building);
        var zones = building is null || !World.BuildingPositions.ContainsKey(buildingId) ? []
            : ExtractionSites.ZonesFor(building.TypeId, building.Production?.ProductId);
        if (World.Moves.TryGetValue(buildingId, out var daysLeft))
            return new BuildingMoveView($"il déménage (encore {daysLeft} jours)", daysLeft, "", false, 0, zones, communeId,
                building?.TypeId, building?.Production?.ProductId);
        if (simulation.MoveProblem(buildingId) is { } problem || simulation.PlanMove(buildingId) is not { } plan)
            return new BuildingMoveView(simulation.MoveProblem(buildingId) ?? "il ne se déplace pas", 0, "", false, 0, zones,
                communeId, building?.TypeId, building?.Production?.ProductId);
        return new BuildingMoveView(null, 0, DescribePlan(plan), plan.Feasible, Simulation.MoveDaysFor(plan), zones, communeId,
            building!.TypeId, building.Production?.ProductId);
    }

    /// <summary>Les bâtiments en déménagement et leurs jours restants (une copie).</summary>
    public IReadOnlyDictionary<string, int> Moves() => World.Moves.ToDictionary(m => m.Key, m => m.Value);

    /// <summary>Ce qui empêche de déplacer ce bâtiment à cette position, ou null si c'est permis.</summary>
    public string? MoveSiteProblem(string buildingId, Point2D position) => simulation.MoveSiteProblem(buildingId, position);

    /// <summary>La part des matériaux de construction que coûte un déplacement (0,25) et ses jours d'arrêt (10).</summary>
    public (double MaterialShare, int Days) MoveRule => (Balance.Current.MoveMaterialShare, Balance.Current.MoveDays);
}
