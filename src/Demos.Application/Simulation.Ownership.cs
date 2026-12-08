using Demos.Domain.Economy;
using Demos.Domain.Politics;

namespace Demos.Application;

/// <summary>Ce qu'a donné un changement de propriétaire d'un bâtiment public.</summary>
public enum OwnerChangeOutcome
{
    Changed,
    NotPublic,
    AlreadyThere,
    NotInCommune,
    NotEnoughLegitimacy,
}

/// <summary>
/// Le propriétaire d'un bâtiment public (décidé le 8 décembre 2026) : la commune par défaut, ou l'État. Le passer de la
/// commune à l'État coûte de la légitimité collectiviste (CO), comme une nationalisation ; le rendre à la commune est
/// gratuit. Le stock déjà produit reste à l'ancien propriétaire.
/// </summary>
public sealed partial class Simulation
{
    /// <summary>Pôle d'un passage à l'État : collectiviste (CO), comme une nationalisation.</summary>
    public static readonly Orientation OwnerChangePole = NationalizationPole;

    /// <summary>Ce que coûte le passage de ce bâtiment communal à l'État, en légitimité CO (celui d'un rachat).</summary>
    public double OwnerChangeLegitimacyCostOf(Structure building) =>
        BuildingLegitimacyCost(Nationalization.LegitimacyCostOf(NationalizationMode.Buyout, struggling: false), building);

    /// <summary>
    /// Action du joueur : donner un bâtiment public à l'État (<paramref name="toState"/>) ou à sa commune. Ne change rien
    /// si c'est impossible.
    /// </summary>
    public OwnerChangeOutcome TrySetStateOwned(string buildingId, bool toState)
    {
        if (!World.Structures.TryGetValue(buildingId, out var building) || building.Kind != StructureKind.Building
            || building.Ownership != Ownership.Public)
            return OwnerChangeOutcome.NotPublic;
        if (building.StateOwned == toState)
            return OwnerChangeOutcome.AlreadyThere;
        if (World.CommuneOf(building) is null)
            return OwnerChangeOutcome.NotInCommune;
        if (toState && !World.Legitimacy.TrySpend(OwnerChangePole, OwnerChangeLegitimacyCostOf(building),
                LegitimacySpendingKind.OwnerChange, buildingId))
            return OwnerChangeOutcome.NotEnoughLegitimacy;

        World.UpdateStructure(building with { StateOwned = toState });
        return OwnerChangeOutcome.Changed;
    }
}
