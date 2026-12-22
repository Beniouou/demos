using System.Collections.Generic;
using System.Linq;
using Demos.Application;
using Orientation = Demos.Domain.Politics.Orientation;

namespace Demos.Game;

/// <summary>
/// Le relevé des chiffres de la barre du haut, pris chaque jour joué, gardé sur 30 jours (décidé le 16 décembre 2026,
/// Socle, « Lecture de la nation ») : trésor, caisse de chaque commune, habitants, légitimité de chaque pôle, habitants de chaque commune (17 décembre 2026, pour le comparatif). Il donne la
/// tendance de chaque chiffre : l'écart entre aujourd'hui et le plus ancien relevé des 30 derniers jours. Sans effet sur
/// la partie ; il ne dure que la partie.
/// </summary>
public sealed class TrendHistory
{
    public const int Days = 30;

    private sealed record Snapshot(
        System.DateOnly Date,
        double Treasury,
        IReadOnlyDictionary<string, double> CommuneFunds,
        double Residents,
        IReadOnlyDictionary<Orientation, double> Legitimacy,
        IReadOnlyDictionary<string, double> CommuneResidents,
        double Unemployment);

    private readonly List<Snapshot> _snapshots = [];

    /// <summary>Relève les chiffres ; un second relevé le même jour remplace le premier. Oublie ce qui a plus de 30 jours.</summary>
    public void Record(GameView view)
    {
        var snapshot = new Snapshot(
            view.Today,
            view.TreasuryBalance,
            view.CommuneNames().ToDictionary(c => c.Id, c => view.CommuneFundOf(c.Id)),
            view.TotalResidents,
            Orientation.All.ToDictionary(pole => pole, view.LegitimacyOf),
            view.Communes().ToDictionary(c => c.Id, c => c.Residents),
            view.UnemploymentRate());
        if (_snapshots.Count > 0 && _snapshots[^1].Date == snapshot.Date)
            _snapshots[^1] = snapshot;
        else
            _snapshots.Add(snapshot);
        _snapshots.RemoveAll(s => s.Date.DayNumber < view.Today.DayNumber - Days);
    }

    /// <summary>Le plus ancien relevé gardé, ou null tant qu'il n'y en a pas deux (pas encore de tendance).</summary>
    private Snapshot? Oldest => _snapshots.Count >= 2 ? _snapshots[0] : null;

    /// <summary>Le nombre de jours sur lesquels la tendance est mesurée (0 sans tendance).</summary>
    public int SpanDays(System.DateOnly today) => Oldest is { } oldest ? today.DayNumber - oldest.Date.DayNumber : 0;

    public double? TreasuryChange(double now) => Oldest is { } oldest ? now - oldest.Treasury : null;

    public double? ResidentsChange(double now) => Oldest is { } oldest ? now - oldest.Residents : null;

    /// <summary>L'écart du taux de chômage de la nation (22 décembre 2026), en part (0,02 = 2 points).</summary>
    public double? UnemploymentChange(double now) => Oldest is { } oldest ? now - oldest.Unemployment : null;

    /// <summary>L'écart de la caisse d'une commune ; null si elle n'existait pas au plus ancien relevé.</summary>
    public double? CommuneFundChange(string communeId, double now) =>
        Oldest is { } oldest && oldest.CommuneFunds.TryGetValue(communeId, out var then) ? now - then : null;

    /// <summary>
    /// L'écart des habitants d'une commune (comparatif des communes, 17 décembre 2026) ; null si elle n'existait pas au plus
    /// ancien relevé.
    /// </summary>
    public double? CommuneResidentsChange(string communeId, double now) =>
        Oldest is { } oldest && oldest.CommuneResidents.TryGetValue(communeId, out var then) ? now - then : null;

    public double? LegitimacyChange(Orientation pole, double now) =>
        Oldest is { } oldest && oldest.Legitimacy.TryGetValue(pole, out var then) ? now - then : null;
}
