using System.Collections.Generic;
using System.Linq;
using Demos.Application;
using Demos.Domain.Economy;
using Demos.Domain.Map;
using Demos.Domain.Politics;

namespace Demos.Game;

/// <summary>
/// Ce que coûte un camp de base (fonder une commune) et qui le paie : l'État, et les communes associées (décidé le 28 décembre
/// 2026).
/// </summary>
/// <param name="Plan">Le partage de la dotation et l'origine des matériaux.</param>
/// <param name="LegitimacyCost">Légitimité PO à payer (fonder dégrade la terre), après le défrichement voté.</param>
/// <param name="LegitimacyAvailable">Légitimité PO disponible.</param>
/// <param name="InvestmentLeft">Ce qui reste pour la dotation au poste Investissements du budget (et au trésor).</param>
/// <param name="WorksLeft">Ce qui reste pour les matériaux au poste Chantiers du budget (et au trésor).</param>
/// <param name="MaxSettlers">Les habitants que le camp de base peut accueillir en tout.</param>
/// <param name="Problem">Ce qui empêche de fonder (<see cref="Simulation.FoundingProblem"/>), ou null si c'est permis.</param>
public sealed record FoundingOffer(
    string MaterialName,
    double MaterialQuantity,
    double Grant,
    FoundingPlan Plan,
    double LegitimacyCost,
    double LegitimacyAvailable,
    double InvestmentLeft,
    double WorksLeft,
    int MaxSettlers,
    string? Problem);

/// <summary>
/// Le bureau du joueur, fondation d'une commune : un camp de base, payé par l'État avec les communes associées, posé sur la
/// carte là où la règle le permet (ni l'eau, ni une falaise, ni un glacier, ni trop près d'une autre commune).
/// </summary>
public sealed partial class PlayerDesk
{
    /// <summary>Le coût d'un camp de base avec ces communes associées, et ce que l'État a pour le régler.</summary>
    public FoundingOffer? FoundingOfferWith(IReadOnlyList<FoundingPartner> partners)
    {
        var camp = World.BuildingTypes.GetValueOrDefault(Simulation.BaseCampTypeId);
        if (camp?.Construction is not { ProductId: not null } cost)
            return null;
        return new FoundingOffer(ProductName(cost.ProductId), cost.Quantity, Simulation.FoundingGrantOf(camp), Simulation.PlanFounding(partners),
            Simulation.FoundingLegitimacyCost, World.Legitimacy[Simulation.FoundingPole],
            World.EnvelopeOf(BudgetItem.Investment).Balance, World.EnvelopeOf(BudgetItem.Construction).Balance,
            Simulation.FoundingMaxSettlers, Simulation.FoundingProblem(partners));
    }

    /// <summary>Ce qu'une commune peut apporter aujourd'hui à une fondation, avec cette charte.</summary>
    public FoundingPartnerLimits FoundingLimitsOf(string communeId, Orientation charter) => Simulation.FoundingLimitsOf(communeId, charter);

    /// <summary>Ce qui empêche de fonder une commune à cette position, ou null si c'est permis.</summary>
    public string? CommuneSiteProblem(Point2D position) => World.CommuneSiteProblem(position);

    /// <summary>Le nom proposé pour la prochaine commune.</summary>
    public string NextCommuneName() => $"Commune {World.Communes.Count() + 1}";

    /// <summary>
    /// Fonde une commune à cette position : l'État paie la légitimité PO (fonder dégrade la terre), la dotation et les
    /// matériaux, moins ce qu'apportent les communes associées ; la charte est le pôle choisi. Il faut une loi d'extension de
    /// l'État.
    /// </summary>
    public DeskAnswer FoundCommune(string name, IReadOnlyList<FoundingPartner> partners, Orientation pole, Point2D position)
    {
        if (string.IsNullOrWhiteSpace(name))
            return new("Donnez un nom à la commune.");
        if (World.CommuneSiteProblem(position) is { } problem)
            return new($"Impossible de fonder ici : {problem}.");
        if (Simulation.FoundingProblem(partners) is { } blocked)
            return new($"Fondation impossible : {blocked}.");
        if (Simulation.TryFoundCommune(name.Trim(), pole, partners, position) is not { } commune)
            return new("La fondation a été refusée.");

        var settlers = partners.Sum(p => p.Settlers);
        return new($"{commune.Name} fondée, charte {WorldText.PoleName(pole)} ({pole.Code}), caisse de {World.CommuneFundOf(commune.Id).Balance:N0} ; "
            + "son camp de base est en chantier." + (settlers > 0 ? $" {settlers:N0} habitants promis arriveront à la fin du chantier." : ""), commune.Id);
    }
}
