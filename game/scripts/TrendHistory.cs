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
        PlaceFigures Nation,
        IReadOnlyDictionary<Orientation, double> Legitimacy,
        IReadOnlyDictionary<string, PlaceFigures> Communes);

    private readonly List<Snapshot> _snapshots = [];

    /// <summary>Relève les chiffres ; un second relevé le même jour remplace le premier. Oublie ce qui a plus de 30 jours.</summary>
    public void Record(GameView view)
    {
        var communes = view.Communes();
        var snapshot = new Snapshot(
            view.Today,
            view.TreasuryBalance,
            view.CommuneNames().ToDictionary(c => c.Id, c => view.CommuneFundOf(c.Id)),
            PlaceFigures.Of(communes),
            Orientation.All.ToDictionary(pole => pole, view.LegitimacyOf),
            communes.ToDictionary(c => c.Id, c => PlaceFigures.Of([c])));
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

    /// <summary>L'écart des habitants d'un lieu (null : la nation) ; null s'il n'existait pas au plus ancien relevé.</summary>
    public double? ResidentsChange(string? communeId, double now) => Then(communeId) is { } then ? now - then.Residents : null;

    /// <summary>L'écart d'un indicateur de la barre du haut dans un lieu (null : la nation ; 26 décembre 2026).</summary>
    public double? IndicatorChange(string? communeId, BarIndicator indicator, double now) =>
        Then(communeId) is { } then ? now - then.Of(indicator) : null;

    private PlaceFigures? Then(string? communeId) =>
        communeId is null ? Oldest?.Nation : Oldest?.Communes.GetValueOrDefault(communeId);

    /// <summary>L'écart de la caisse d'une commune ; null si elle n'existait pas au plus ancien relevé.</summary>
    public double? CommuneFundChange(string communeId, double now) =>
        Oldest is { } oldest && oldest.CommuneFunds.TryGetValue(communeId, out var then) ? now - then : null;

    /// <summary>
    /// L'écart des habitants d'une commune (comparatif des communes, 17 décembre 2026) ; null si elle n'existait pas au plus
    /// ancien relevé.
    /// </summary>
    public double? CommuneResidentsChange(string communeId, double now) => ResidentsChange(communeId, now);

    public double? LegitimacyChange(Orientation pole, double now) =>
        Oldest is { } oldest && oldest.Legitimacy.TryGetValue(pole, out var then) ? now - then : null;
}
