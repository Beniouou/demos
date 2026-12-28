using System;
using System.Collections.Generic;
using System.Linq;
using Demos.Domain.Map;
using Demos.Domain.Politics;

namespace Demos.Application;

/// <summary>L'état des terres exploitées (décidé le 28 décembre 2026, voir <see cref="LandLedger"/>).</summary>
public sealed partial class World
{
    /// <summary>L'état des forêts et des terres fertiles, attaché au lieu.</summary>
    public LandLedger Land { get; } = new();

    // La surface autour d'un point ne change qu'avec la carte ou les réglages : mesurée une fois (elle parcourt une grille).
    private readonly Dictionary<(string Kind, Point2D Position), (IReadOnlyList<LandCell> Cells, double Capacity)> _landAreas = [];
    private (IReadOnlyList<PolygonArea> Zones, object Settings)? _landAreasFor;

    private (IReadOnlyList<LandCell> Cells, double Capacity) LandAreaAt(string kind, Point2D position)
    {
        var settings = Domain.Economy.Balance.Current;
        if (_landAreasFor is not { } known || !ReferenceEquals(known.Zones, MapZones) || !ReferenceEquals(known.Settings, settings))
        {
            _landAreas.Clear();
            _landAreasFor = (MapZones, settings);
        }
        if (!_landAreas.TryGetValue((kind, position), out var area))
            _landAreas[(kind, position)] = area = (LandLedger.CellsAround(kind, position, MapZones), ZoneCapacity.CapacityAt([kind], position, MapZones));
        return area;
    }

    /// <summary>La sorte de terre qu'exploite un bâtiment posé sur la carte (« foret », « fertile »), ou null s'il n'en use pas.</summary>
    public string? LandKindOf(Structure building) =>
        building.Kind == StructureKind.Building && MapZones.Count > 0 && _buildingPositions.ContainsKey(building.Id)
            ? ExtractionSites.ZonesFor(building.TypeId, building.Production?.ProductId).FirstOrDefault(LandLedger.Wears)
            : null;

    /// <summary>Les carrés de terre qu'exploite un bâtiment ; vide s'il n'en use pas.</summary>
    public IReadOnlyList<LandCell> LandCellsOf(Structure building) =>
        LandKindOf(building) is { } kind ? LandAreaAt(kind, _buildingPositions[building.Id]).Cells : [];

    /// <summary>L'état de la terre d'un bâtiment, qui multiplie sa production (1 s'il n'use pas de terre).</summary>
    public double LandStateOf(Structure building) => Land.StateOf(LandCellsOf(building));

    /// <summary>
    /// Les terres exploitées et leur part occupée : les emplois posés à moins du rayon sur la même sorte de terre, divisés
    /// par ceux qu'elle supporte (1 au plus). Un chantier n'use pas encore la terre.
    /// </summary>
    public IReadOnlyList<ExploitedLand> ExploitedLands()
    {
        var placed = _structures.Values
            .Select(b => (Building: b, Kind: LandKindOf(b)))
            .Where(b => b.Kind is not null)
            .Select(b => (b.Building.Id, Position: _buildingPositions[b.Building.Id], Jobs: b.Building.JobCapacity, Kind: b.Kind!))
            .ToList();
        var jobs = placed.Select(p => (p.Position, p.Jobs, (IReadOnlyList<string>)[p.Kind])).ToList();
        return placed.Select(p =>
        {
            var (cells, capacity) = LandAreaAt(p.Kind, p.Position);
            var used = ZoneCapacity.UsedAt([p.Kind], p.Position, jobs);
            return new ExploitedLand(p.Id, cells, used <= 0 ? 0 : capacity > 0 ? Math.Min(1, used / capacity) : 1);
        }).ToList();
    }
}
