using System;
using System.Collections.Generic;
using System.Linq;
using Demos.Domain.Economy;
using Demos.Domain.Map;
using Demos.Domain.Politics;

namespace Demos.Application;

/// <summary>
/// Déplacer un bâtiment d'extraction (décidé le 29 novembre 2026) : un bâtiment public posé sur la carte change de place
/// dans sa commune, moyennant un coût de transfert : une part des matériaux de sa construction à taille égale
/// (<see cref="BalanceSettings.MoveMaterialShare"/>, 25 %), trouvés comme pour un chantier, et des jours d'arrêt sans
/// production, salaires payés (<see cref="BalanceSettings.MoveDays"/>, 10), plus le trajet des matériaux venus d'ailleurs.
/// Le nouvel emplacement suit les règles de la construction ; outils, réserve, lignes, taille et ouvriers le suivent.
/// </summary>
public sealed partial class Simulation
{
    /// <summary>Un bâtiment vient de finir son déménagement : il produit à partir du lendemain.</summary>
    public event Action<Structure>? BuildingMoved;

    /// <summary>Ce qui empêche de déplacer ce bâtiment, où que ce soit, ou null s'il peut l'être.</summary>
    public string? MoveProblem(string buildingId)
    {
        if (!World.Structures.TryGetValue(buildingId, out var building) || building.Kind != StructureKind.Building)
            return "ce bâtiment n'existe pas";
        if (!World.BuildingPositions.ContainsKey(buildingId) || !World.NeedsExtractionSite(building.TypeId, building.Production?.ProductId))
            return "seuls les bâtiments d'extraction posés sur la carte se déplacent";
        if (building.Ownership != Ownership.Public)
            return "seuls les bâtiments publics se déplacent : une entreprise privée ou une SCOP gère le sien";
        if (World.IsMoving(buildingId))
            return $"il déménage déjà (encore {World.Moves[buildingId]} jours)";
        return World.CommuneOf(building) is null ? "ce bâtiment n'a pas de commune" : null;
    }

    /// <summary>
    /// Ce qui empêche de déplacer ce bâtiment à cette position, ou null si c'est permis : les règles de la construction
    /// (zone qui convient, 20 km ou loi d'extension, place pour ses emplois sans compter sa place actuelle).
    /// </summary>
    public string? MoveSiteProblem(string buildingId, Point2D position)
    {
        if (MoveProblem(buildingId) is { } problem)
            return problem;
        var building = World.Structures[buildingId];
        var productId = building.Production?.ProductId;
        var communeId = World.CommuneOf(building)!;
        return World.ExtractionSiteProblem(building.TypeId, productId, communeId, position, exceptBuildingId: buildingId)
            ?? World.ZoneProblem(building.TypeId, productId, position, building.JobCapacity, exceptBuildingId: buildingId);
    }

    /// <summary>
    /// Le coût de transfert d'un bâtiment, sans rien dépenser : la part des matériaux de sa construction à sa taille, et d'où
    /// ils viendraient (comme pour un chantier). Null si le bâtiment ne peut pas être déplacé.
    /// </summary>
    public ConstructionPlan? PlanMove(string buildingId, PaymentMode mode = PaymentMode.StockFirst)
    {
        if (MoveProblem(buildingId) is not null)
            return null;
        var building = World.Structures[buildingId];
        var type = World.BuildingTypes[building.TypeId!];
        var size = type.Jobs > 0 ? (double)building.Jobs / type.Jobs : 1;
        var share = Balance.Current.MoveMaterialShare;
        var materials = type.ConstructionMaterials(size)
            .Select(m => m with { Quantity = Math.Round(m.Quantity * share) })
            .Where(m => m.Quantity > 0);
        return PlanMaterials(materials, World.CommuneOf(building)!, mode, MoveBuilderOf(building));
    }

    /// <summary>Qui paie le déménagement : le propriétaire du bâtiment, la commune ou l'État (décidé le 8 décembre 2026).</summary>
    private Builder MoveBuilderOf(Structure building)
    {
        var communeId = World.CommuneOf(building)!;
        return BuilderOf(communeId, PublicOwnership.IsStateRun(building, World.Structures, communeId));
    }

    /// <summary>Les jours d'arrêt d'un déménagement selon son plan : les jours fixés, plus le trajet des matériaux.</summary>
    public static int MoveDaysFor(ConstructionPlan plan) => Balance.Current.MoveDays + plan.TravelDays;

    /// <summary>
    /// Action du joueur : déplacer un bâtiment d'extraction public à cette position de sa commune. Le coût est payé tout
    /// de suite, le bâtiment prend sa nouvelle place et s'arrête le temps du déménagement.
    /// </summary>
    public ConstructionOutcome MoveBuilding(string buildingId, Point2D position, PaymentMode mode = PaymentMode.StockFirst)
    {
        if (MoveSiteProblem(buildingId, position) is { } problem)
            return new ConstructionOutcome(false, null, problem);

        var plan = PlanMove(buildingId, mode)!;
        if (!plan.Feasible)
            return new ConstructionOutcome(false, plan, plan.Missing > 1e-6
                ? $"il manque {plan.Missing:N0} matériaux, ici comme dans les communes avec lesquelles elle échange"
                : MoneyProblem(plan, MoveBuilderOf(World.Structures[buildingId]), World.CommuneOf(World.Structures[buildingId])!));

        var building = World.Structures[buildingId];
        var communeId = World.CommuneOf(building)!;
        PayConstruction(plan, communeId, MoveBuilderOf(building));
        World.SetBuildingPosition(buildingId, position);
        World.StartMove(buildingId, MoveDaysFor(plan));
        // Exploiter loin du village peut trahir La Promesse (« on ne creusera pas plus loin »), comme à la construction.
        if (IsBeyondCommune(communeId, position) && World.BuildingTypes.TryGetValue(building.TypeId!, out var type))
            NotePromiseAct(EngagementAct.FarExtraction, $"{type.Name} déplacé au-delà du ressort de la commune", typeId: type.Id);
        return new ConstructionOutcome(true, plan, null);
    }

    /// <summary>La production de la journée d'un bâtiment : nulle pendant son déménagement, sinon selon ses outils et l'état de sa terre.</summary>
    private double WorkEffectOf(Structure building) => World.IsMoving(building.Id) ? 0 : World.ToolEffectOf(building) * World.LandStateOf(building);

    /// <summary>Les déménagements finis en fin de journée : leurs bâtiments produisent dès le lendemain.</summary>
    private void AdvanceMoves()
    {
        foreach (var id in World.AdvanceMoves())
            if (World.Structures.TryGetValue(id, out var building))
                BuildingMoved?.Invoke(building);
    }
}
