using System;
using System.Collections.Generic;
using System.Linq;
using Demos.Domain.Economy;
using Demos.Domain.Map;
using Demos.Domain.Politics;

namespace Demos.Application;

/// <summary>
/// Faire d'un sentier une route (décidé le 5 décembre 2026) : le trafic crée les sentiers, gratuits ; le joueur choisit
/// d'en faire des routes. Le chantier demande des matériaux par km de longueur comptée avec la montée
/// (<see cref="BalanceSettings.RoadMaterial"/>, <see cref="BalanceSettings.RoadMaterialPerKm"/>), trouvés comme pour un
/// bâtiment dans la commune qui fait le chantier, et dure <see cref="BalanceSettings.RoadDays"/> jours, plus le trajet
/// des matériaux venus d'ailleurs. Les achats sont payés par la structure qui paie la route (sa commune, sinon l'enveloppe
/// Routes de l'État), qui paiera aussi son entretien.
/// </summary>
public sealed partial class Simulation
{
    /// <summary>Un chantier de route vient de finir : la liaison est une route à partir du lendemain.</summary>
    public event Action<RoadLink>? RoadCompleted;

    /// <summary>
    /// Ce qui empêche de faire une route entre ces deux lieux, ou null si c'est possible. Seule une liaison entre deux
    /// communes peut devenir une route : vers un bâtiment posé sur la carte, il n'y a ni perte de transport ni durée de
    /// trajet, une route n'y changerait rien.
    /// </summary>
    public string? RoadUpgradeProblem(string a, string b) =>
        Roads.UpgradeProblem(World.Roads.Between(a, b), World.RoadWorks)
        ?? (!IsCommune(a) || !IsCommune(b) ? "vers un bâtiment, il n'y a pas de perte de transport : une route n'y changerait rien" : null)
        ?? (RoadWorksCommuneOf(World.Roads.Between(a, b)!) is null ? "aucune commune ne peut faire ce chantier" : null);

    private bool IsCommune(string id) => World.Structures.TryGetValue(id, out var structure) && structure.IsCommune;

    /// <summary>
    /// La commune qui fait le chantier d'une route (ses matériaux viennent de là) : la commune qui la paie, sinon la commune
    /// du premier des deux lieux.
    /// </summary>
    public string? RoadWorksCommuneOf(RoadLink link)
    {
        if (World.Structures.TryGetValue(link.PayerId, out var payer) && payer.IsCommune)
            return payer.Id;
        return new[] { link.A, link.B }
            .Select(id => World.Structures.GetValueOrDefault(id))
            .Select(place => place is null ? null : World.CommuneOf(place))
            .FirstOrDefault(id => id is not null);
    }

    /// <summary>
    /// Le chantier d'une route, sans rien dépenser : ses matériaux, d'où ils viendraient, et si le payeur peut acheter ce
    /// qui manque. Null si cette liaison ne peut pas devenir une route.
    /// </summary>
    public ConstructionPlan? PlanRoad(string a, string b, PaymentMode mode = PaymentMode.StockFirst)
    {
        if (RoadUpgradeProblem(a, b) is not null)
            return null;
        var link = World.Roads.Between(a, b)!;
        return PlanMaterials([Roads.RoadMaterials(link, Balance.Current)], RoadWorksCommuneOf(link)!, mode, RoadBuilderOf(link));
    }

    /// <summary>
    /// Qui paie une route : une commune (sa caisse et son stock) ou l'État (le poste Routes et son stock ; décidé le
    /// 8 décembre 2026), ou une préfecture au siège bâti (décidé le 27 décembre 2026) : elle n'a pas de stock à elle, elle achète
    /// tous les matériaux avec sa caisse.
    /// </summary>
    private Builder RoadBuilderOf(RoadLink link) =>
        World.Structures.TryGetValue(link.PayerId, out var payer) && payer.IsCommune
            ? new Builder(false, payer.Id, World.FundOf(link.PayerId))
            : new Builder(!World.PaysFromPrefectureFund(link.PayerId), null, World.FundOf(link.PayerId));

    /// <summary>La durée d'un chantier de route selon son plan : les jours fixés, plus le trajet des matériaux.</summary>
    public static int RoadDaysFor(ConstructionPlan plan) => Roads.RoadDays(Balance.Current) + plan.TravelDays;

    /// <summary>
    /// Action du joueur : faire de ce sentier une route. Les matériaux sont pris et payés tout de suite ; la liaison reste
    /// un sentier jusqu'à la fin du chantier.
    /// </summary>
    public ConstructionOutcome UpgradeRoad(string a, string b, PaymentMode mode = PaymentMode.StockFirst)
    {
        if (RoadUpgradeProblem(a, b) is { } problem)
            return new ConstructionOutcome(false, null, problem);

        var plan = PlanRoad(a, b, mode)!;
        var link = World.Roads.Between(a, b)!;
        if (!plan.Feasible)
            return new ConstructionOutcome(false, plan, plan.Missing > 1e-6
                ? $"il manque {plan.Missing:N0} {Balance.Current.RoadMaterial}, ici comme dans les communes avec lesquelles elle échange"
                : $"il faut {plan.Money:N0} à {World.Structures.GetValueOrDefault(link.PayerId)?.Name ?? link.PayerId} pour acheter les matériaux");

        PayConstruction(plan, RoadWorksCommuneOf(link)!, RoadBuilderOf(link));
        World.AddRoadWork(new RoadWork(link.A, link.B, RoadDaysFor(plan), link.PayerId));
        return new ConstructionOutcome(true, plan, null);
    }
}
