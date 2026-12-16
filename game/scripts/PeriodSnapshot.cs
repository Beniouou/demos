using System.Collections.Generic;
using System.Linq;
using Demos.Application;
using Orientation = Demos.Domain.Politics.Orientation;

namespace Demos.Game;

/// <summary>
/// Un relevé de la partie au début d'une période (1er du mois, 1er janvier), pour la notification du mois et le bilan de
/// l'année (décidé le 16 décembre 2026) : trésor, caisse de chaque commune, habitants, emplois, chômeurs, adhésion
/// moyenne, légitimité par pôle et jauge de La Promesse. Lu dans la vue, sans effet sur la partie.
/// </summary>
public sealed record PeriodSnapshot(
    System.DateOnly Date,
    double Treasury,
    IReadOnlyDictionary<string, double> CommuneFunds,
    double Residents,
    double JobsFilled,
    int Jobs,
    double Unemployed,
    double Adhesion,
    IReadOnlyDictionary<Orientation, double> Legitimacy,
    double? PromiseGauge)
{
    /// <summary>La somme des caisses des communes.</summary>
    public double CommuneFundsTotal => CommuneFunds.Values.Sum();

    /// <summary>La caisse d'une commune au relevé (0 si elle n'existait pas encore).</summary>
    public double FundOf(string communeId) => CommuneFunds.GetValueOrDefault(communeId);

    public static PeriodSnapshot Take(GameView view)
    {
        var stats = PopulationStats.Of(view.Communes());
        var promise = view.Promise();
        return new PeriodSnapshot(
            view.Today,
            view.TreasuryBalance,
            view.CommuneNames().ToDictionary(c => c.Id, c => view.CommuneFundOf(c.Id)),
            view.TotalResidents,
            stats.JobsFilled,
            stats.Jobs,
            stats.Unemployed,
            stats.Adhesion,
            Orientation.All.ToDictionary(pole => pole, view.LegitimacyOf),
            promise is { Torn: false } ? promise.Gauge : null);
    }
}
