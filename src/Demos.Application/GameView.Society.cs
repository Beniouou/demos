using Demos.Domain.Economy;
using Demos.Domain.Population;

namespace Demos.Application;

/// <summary>Un besoin de la sortie de l'exil ce mois-ci : sa moyenne du mois et le seuil de la règle de l'Athanor.</summary>
public sealed record ExileNeedView(string NeedId, double Average, double Threshold)
{
    public bool Met => Average >= Threshold;
}

/// <summary>
/// Les lectures de la Société décidées le 22 décembre 2026 (Socle, « Données affichées, Société ») : taux de chômage,
/// moyenne du mois des besoins. Lecture seule.
/// </summary>
public sealed partial class GameView
{
    /// <summary>
    /// La part des membres sans emploi, dans la nation ou dans une commune (les groupes locaux de la commune). 0 sans
    /// habitant.
    /// </summary>
    public double UnemploymentRate(string? communeId = null)
    {
        double unemployed = 0, members = 0;
        foreach (var socialClass in World.Classes)
        {
            if (socialClass.Population <= 0 || (communeId is not null && socialClass.CommuneId != communeId))
                continue;
            unemployed += socialClass.UnemployedMembers;
            members += socialClass.Population;
        }
        return members > 0 ? unemployed / members : 0;
    }

    /// <summary>
    /// La moyenne du mois en cours et le plus bas du mois de chaque besoin, par rang (null : tous les rangs), pour la nation
    /// (<paramref name="communeId"/> null) ou une commune.
    /// </summary>
    public IReadOnlyDictionary<(string Need, Rank? Rank), NeedMonthView> NeedsThisMonth(string? communeId = null) =>
        simulation.NeedsThisMonth.CellsOf(communeId);

    /// <summary>
    /// Les besoins de la sortie de l'exil ce mois-ci, avec le seuil de la règle (<see cref="BalanceSettings.ExileCoverage"/>) :
    /// un mois ne compte que si les trois l'atteignent. Vide avant le premier jour.
    /// </summary>
    public IReadOnlyList<ExileNeedView> ExileNeedsThisMonth()
    {
        var threshold = Balance.Current.ExileCoverage;
        var cells = simulation.NeedsThisMonth.CellsOf(null);
        return Simulation.ExileNeeds
            .Where(need => cells.ContainsKey((need, null)))
            .Select(need => new ExileNeedView(need, cells[(need, null)].Average, threshold))
            .ToList();
    }
}
