using Demos.Domain.Population;

namespace Demos.Application;

/// <summary>La moyenne du mois en cours d'un besoin, son plus bas et le nombre de jours relevés.</summary>
public sealed record NeedMonthView(double Average, double Lowest, int Days);

/// <summary>
/// Le relevé des besoins du mois en cours (22 décembre 2026, Socle, « Données affichées, Société ») : chaque jour joué, la
/// part couverte de chaque besoin, pour la nation et chaque commune, pour chaque rang et tous rangs (null), pondérée par
/// les membres comme <see cref="Simulation.NeedCoverage"/>. Il donne la moyenne du mois, la mesure que la règle de
/// l'Athanor utilise (<c>RunActsMonthly</c>), et le plus bas du mois. Il repart de zéro au 1er du mois.
/// Sans effet sur la partie.
/// </summary>
public sealed class NeedMonthLedger
{
    private readonly Dictionary<(string? Commune, string Need, Rank? Rank), (double Sum, int Days, double Lowest)> _cells = [];
    private (int Year, int Month)? _month;
    private DateOnly? _lastDay;

    /// <summary>Le mois relevé (null avant le premier jour).</summary>
    public (int Year, int Month)? Month => _month;

    /// <summary>
    /// Relève un jour : la part couverte de chaque besoin, après la consommation du jour. Un autre mois efface le relevé ;
    /// un second relevé le même jour est ignoré.
    /// </summary>
    public void Record(DateOnly day, IEnumerable<SocialClass> classes)
    {
        if (_lastDay == day)
            return;
        _lastDay = day;
        if (_month != (day.Year, day.Month))
        {
            _month = (day.Year, day.Month);
            _cells.Clear();
        }

        // Membres concernés et membres couverts de chaque case, pour ce jour.
        var today = new Dictionary<(string?, string, Rank?), (double Covered, double Members)>();
        void Add((string?, string, Rank?) key, double coverage, double members)
        {
            var (covered, total) = today.GetValueOrDefault(key);
            today[key] = (covered + coverage * members, total + members);
        }

        foreach (var socialClass in classes)
        {
            if (socialClass.Population <= 0)
                continue;
            var members = (double)socialClass.Population;
            var commune = socialClass.CommuneId;
            foreach (var (need, record) in socialClass.NeedDetails)
            {
                Add((null, need, null), record.Coverage, members);
                Add((null, need, socialClass.Rank), record.Coverage, members);
                if (commune is null)
                    continue;
                Add((commune, need, null), record.Coverage, members);
                Add((commune, need, socialClass.Rank), record.Coverage, members);
            }
        }

        foreach (var (key, (covered, members)) in today)
        {
            if (members <= 0)
                continue;
            var coverage = covered / members;
            var (sum, days, lowest) = _cells.GetValueOrDefault(key, (0, 0, double.MaxValue));
            _cells[key] = (sum + coverage, days + 1, Math.Min(lowest, coverage));
        }
    }

    /// <summary>Une case : commune (null : la nation), besoin, rang (null : tous les rangs). Null sans relevé.</summary>
    public NeedMonthView? Of(string? communeId, string needId, Rank? rank)
    {
        if (!_cells.TryGetValue((communeId, needId, rank), out var cell) || cell.Days == 0)
            return null;
        return new NeedMonthView(cell.Sum / cell.Days, cell.Lowest, cell.Days);
    }

    /// <summary>Toutes les cases d'une commune (null : la nation), par besoin et rang.</summary>
    public IReadOnlyDictionary<(string Need, Rank? Rank), NeedMonthView> CellsOf(string? communeId) =>
        _cells.Where(c => c.Key.Commune == communeId && c.Value.Days > 0)
            .ToDictionary(c => (c.Key.Need, c.Key.Rank), c => new NeedMonthView(c.Value.Sum / c.Value.Days, c.Value.Lowest, c.Value.Days));
}
