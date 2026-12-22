using System.Collections.Generic;
using System.Linq;
using Demos.Application;
using Demos.Domain.Population;

namespace Demos.Game;

/// <summary>
/// Les cas des alertes de la Société (décidé le 22 décembre 2026, Socle, « Données affichées, Société »), sans Godot pour
/// être testés : chômage au-dessus du seuil de la règle dans une commune, besoin dont la moyenne du mois est en creux.
/// <see cref="NationStatus"/> en fait des alertes avec leurs textes.
/// </summary>
public static class SocietyAlerts
{
    /// <summary>
    /// Sous cette moyenne du mois, un besoin est « en creux » dans une commune (proposition, 22 décembre 2026 : comme
    /// l'alerte de faim).
    /// </summary>
    public const double NeedDipThreshold = 0.8;

    /// <summary>Une commune au-dessus du seuil de chômage.</summary>
    public sealed record UnemploymentCase(string CommuneId, string CommuneName, double Rate);

    /// <summary>Un besoin en creux dans une commune : sa moyenne du mois et son plus bas.</summary>
    public sealed record NeedDipCase(string CommuneId, string CommuneName, string NeedId, NeedMonthView Month);

    /// <summary>
    /// Les communes où la part de chômeurs dépasse le seuil où la règle fait descendre des chômeurs d'un rang
    /// (<see cref="ClassTransitions.UnemploymentThreshold"/>, lu, pas recopié).
    /// </summary>
    public static IReadOnlyList<UnemploymentCase> Unemployment(GameView view) =>
        view.CommuneNames()
            .Select(c => new UnemploymentCase(c.Id, c.Name, view.UnemploymentRate(c.Id)))
            .Where(c => c.Rate > ClassTransitions.UnemploymentThreshold)
            .ToList();

    /// <summary>
    /// Les besoins dont la moyenne du mois (tous les rangs) est sous <see cref="NeedDipThreshold"/> dans une commune, du plus
    /// bas au plus haut. <paramref name="skip"/> écarte un cas déjà dit par une autre alerte (la faim).
    /// </summary>
    public static IReadOnlyList<NeedDipCase> NeedDips(GameView view, System.Func<string, string, bool>? skip = null)
    {
        var cases = new List<NeedDipCase>();
        foreach (var (communeId, name) in view.CommuneNames())
        {
            foreach (var ((need, rank), month) in view.NeedsThisMonth(communeId))
            {
                if (rank is not null || month.Average >= NeedDipThreshold || skip?.Invoke(communeId, need) == true)
                    continue;
                cases.Add(new NeedDipCase(communeId, name, need, month));
            }
        }
        return cases.OrderBy(c => c.Month.Average).ToList();
    }
}
