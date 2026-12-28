using System;
using System.Linq;
using Demos.Domain.Economy;
using Demos.Domain.Map;
using Demos.Domain.Politics;
using Demos.Domain.Population;

namespace Demos.Application;

/// <summary>
/// L'usure et la régénération des terres (décidé le 28 décembre 2026) : chaque soir, les terres exploitées s'usent et les
/// autres se reposent (<see cref="LandLedger"/>) ; le joueur peut régénérer la terre d'un bâtiment en payant de la
/// légitimité écologiste, à crédit s'il le faut.
/// </summary>
public sealed partial class Simulation
{
    /// <summary>Pôle qui paie une régénération : écologiste (EC).</summary>
    public static readonly Orientation LandPole = new(IdeologicalAxis.Production, Pole.B);

    /// <summary>Une régénération vient de finir.</summary>
    public event Action<LandRegeneration>? LandRegenerated;

    /// <summary>
    /// Ce qui empêche de régénérer la terre de ce bâtiment, ou null si c'est permis. Le crédit va jusqu'à la dette permise,
    /// même si le pôle est déjà en dette.
    /// </summary>
    public string? LandRegenerationProblem(string buildingId)
    {
        if (!World.Structures.TryGetValue(buildingId, out var building) || World.LandKindOf(building) is null)
            return "ce bâtiment n'exploite ni forêt ni terre fertile";
        var cells = World.LandCellsOf(building);
        if (World.Land.RegenerationOn(cells) is { } current)
        {
            var until = $"jusqu'au {Clock.Today.AddDays(current.DaysLeft):d MMMM yyyy}";
            return current.BuildingId == buildingId
                ? $"une régénération est déjà en cours sur cette terre, {until}"
                : $"une partie de cette terre est déjà en régénération ({current.Name}), {until}";
        }
        if (World.Land.StateOf(cells) >= 1 - 1e-9)
            return "cette terre est intacte";

        var (cost, maxDebt) = (Balance.Current.LandRegenerationCost, Balance.Current.LegitimacyMaxDebt);
        return World.Legitimacy.CanSpendOnCredit(LandPole, cost, maxDebt)
            ? null
            : $"il faut {cost:0.#} de légitimité {LandPole.Code} : le pôle est à {World.Legitimacy[LandPole]:0.0} et ne peut pas descendre sous −{maxDebt:0.#}";
    }

    /// <summary>Action du joueur : régénérer la terre d'un bâtiment. Renvoie la raison d'un refus, ou null si c'est lancé.</summary>
    public string? RegenerateLand(string buildingId)
    {
        if (LandRegenerationProblem(buildingId) is { } problem)
            return problem;
        var building = World.Structures[buildingId];
        World.Legitimacy.TrySpendOnCredit(LandPole, Balance.Current.LandRegenerationCost, Balance.Current.LegitimacyMaxDebt,
            LegitimacySpendingKind.LandRegeneration, buildingId);
        World.Land.Regenerate(buildingId, World.DisplayNameOf(building), World.LandCellsOf(building));
        return null;
    }

    private void RunLandDaily()
    {
        foreach (var finished in World.Land.RunDaily(World.ExploitedLands()))
            LandRegenerated?.Invoke(finished);
    }
}
