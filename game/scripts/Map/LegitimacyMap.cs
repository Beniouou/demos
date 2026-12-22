using System.Collections.Generic;
using System.Linq;
using Demos.Application;

namespace Demos.Game.Map;

/// <summary>Les trois vues du mode de carte Légitimité, une seule à la fois.</summary>
public enum LegitimacyMapView
{
    /// <summary>L'adhésion moyenne des habitants : où le joueur est soutenu.</summary>
    Adhesion,
    /// <summary>La légitimité produite par mois, tous pôles : quelles communes en rapportent.</summary>
    Production,
    /// <summary>Le pôle qui tire le plus de légitimité de la commune.</summary>
    MainPole,
}

/// <summary>
/// Le mode de carte Légitimité en trois vues (décidé le 22 décembre 2026, Socle, « Lecture de la nation ») : leurs noms, leurs
/// bulles et la production par mois. Sans Godot, pour les tests ; aucune règle du jeu ici.
/// </summary>
public static class LegitimacyMap
{
    /// <summary>Un mois compte 30 jours, comme les relevés (<c>RateText</c>).</summary>
    private const int MonthDays = 30;

    public static readonly IReadOnlyList<(LegitimacyMapView View, string Name, string Tooltip)> All =
    [
        (LegitimacyMapView.Adhesion, "Adhésion", "L'adhésion moyenne des habitants de chaque commune : plus la couleur est franche, mieux vos lois y sont acceptées."),
        (LegitimacyMapView.Production, "Production", "La légitimité que chaque commune produit par mois, tous pôles, en moyenne sur les 30 derniers jours : la plus franche pour celle qui en produit le plus."),
        (LegitimacyMapView.MainPole, "Pôle principal", "Le pôle qui tire le plus de légitimité de chaque commune sur les 30 derniers jours, dans sa couleur ; gris si elle n'en produit pas."),
    ];

    public static string NameOf(LegitimacyMapView view) => All.First(v => v.View == view).Name;

    /// <summary>La vue de ce nom, ou null.</summary>
    public static LegitimacyMapView? ViewOf(string name) =>
        All.Where(v => v.Name == name).Select(v => (LegitimacyMapView?)v.View).FirstOrDefault();

    /// <summary>La légitimité produite par mois dans chaque commune, tous pôles (les jours relevés ramenés à un mois).</summary>
    public static Dictionary<string, double> ProductionPerMonth(LegitimacyLedgerView ledger) =>
        ledger.Gains.Where(g => g.CommuneId is not null)
            .GroupBy(g => g.CommuneId!)
            .ToDictionary(g => g.Key, g => g.Sum(x => x.Total) / System.Math.Max(1, ledger.Days) * MonthDays);
}
