using System;
using System.Collections.Generic;
using System.Linq;
using Demos.Domain.Economy;
using Demos.Domain.Map;

namespace Demos.Application;

/// <summary>La terre d'un bâtiment, pour sa fiche, la carte et les alertes (décidé le 28 décembre 2026).</summary>
/// <param name="Kind">« foret » ou « fertile ».</param>
/// <param name="State">Son état, qui multiplie la production (1 = intacte).</param>
/// <param name="YearlyChange">Ce que l'état gagne ou perd en un an au rythme d'aujourd'hui (−0,014 = −1,4 point).</param>
/// <param name="Occupancy">La part occupée : emplois posés ÷ emplois possibles.</param>
/// <param name="SharedWith">Les bâtiments qui exploitent une partie de la même terre.</param>
/// <param name="RegenerationEnd">La fin de la régénération qui touche cette terre, ou null.</param>
/// <param name="RegenerationBy">Le nom du bâtiment pour lequel elle a été lancée.</param>
public sealed record LandView(string BuildingId, string BuildingName, string? CommuneId, string Kind, double State, double YearlyChange,
    double Occupancy, IReadOnlyList<string> SharedWith, DateOnly? RegenerationEnd, string? RegenerationBy);

/// <summary>Un carré de terre altéré, pour la carte (28 décembre 2026).</summary>
/// <param name="Kind">« foret » ou « fertile ».</param>
/// <param name="Corner">Son coin en haut à gauche, en unités de la carte.</param>
/// <param name="Side">Son côté, en unités de la carte.</param>
/// <param name="State">Son état (1 = intact).</param>
/// <param name="Regenerating">Vrai si une régénération est en cours dessus.</param>
public readonly record struct AlteredLandView(string Kind, Point2D Corner, double Side, double State, bool Regenerating);

public sealed partial class GameView
{
    /// <summary>Les carrés de forêt et de terre fertile usés ou en régénération, même sans bâtiment (une copie).</summary>
    public IReadOnlyList<AlteredLandView> AlteredLands()
    {
        var side = MapScale.ToUnits(Balance.Current.LandCellSize);
        return World.Land.AlteredCells()
            .Select(c => new AlteredLandView(c.Cell.Kind, new Point2D(c.Cell.X * side, c.Cell.Y * side), side, c.State, c.Regenerating)).ToList();
    }

    /// <summary>Le nombre de régénérations en cours : la carte relit les terres altérées quand il change.</summary>
    public int LandRegenerationCount => World.Land.Regenerations.Count;

    /// <summary>La terre de chaque bâtiment qui exploite une forêt ou une terre fertile (une copie).</summary>
    public IReadOnlyList<LandView> Lands()
    {
        var lands = World.ExploitedLands();
        var occupancy = LandLedger.OccupancyByCell(lands);
        return lands.Select(land =>
        {
            var building = World.Structures[land.BuildingId];
            var cells = land.Cells.ToHashSet();
            var regeneration = World.Land.RegenerationOn(land.Cells);
            return new LandView(building.Id, World.DisplayNameOf(building), World.CommuneOf(building), World.LandKindOf(building)!,
                World.Land.StateOf(land.Cells), World.Land.YearlyChangeOf(land.Cells, occupancy), land.Occupancy,
                lands.Where(o => o.BuildingId != land.BuildingId && o.Cells.Any(cells.Contains))
                    .Select(o => World.DisplayNameOf(World.Structures[o.BuildingId])).ToList(),
                regeneration is null ? null : Today.AddDays(regeneration.DaysLeft), regeneration?.Name);
        }).ToList();
    }

    /// <summary>La terre d'un bâtiment, ou null s'il n'exploite ni forêt ni terre fertile.</summary>
    public LandView? LandOf(string buildingId) => Lands().FirstOrDefault(l => l.BuildingId == buildingId);

    /// <summary>Ce qui empêche de régénérer la terre de ce bâtiment, ou null si c'est permis.</summary>
    public string? LandRegenerationProblem(string buildingId) => simulation.LandRegenerationProblem(buildingId);

    /// <summary>Le coût d'une régénération en légitimité EC, l'état regagné, sa durée en années et la dette permise.</summary>
    public (double Cost, double Gain, double Years, double MaxDebt) LandRegenerationRule =>
        (Balance.Current.LandRegenerationCost, Balance.Current.LandRegenerationGain, Balance.Current.LandRegenerationYears, Balance.Current.LegitimacyMaxDebt);

    /// <summary>Les états sous lesquels une terre donne une alerte : usée (80 %), très usée (60 %).</summary>
    public (double Worn, double VeryWorn) LandAlertThresholds => (Balance.Current.LandAlertThreshold, Balance.Current.LandCriticalThreshold);
}
