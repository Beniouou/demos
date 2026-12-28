using Demos.Domain.Economy;

namespace Demos.Domain.Map;

/// <summary>Un carré de terre : la sorte de zone (« foret » ou « fertile ») et sa place dans la grille de la carte.</summary>
public readonly record struct LandCell(string Kind, int X, int Y);

/// <summary>Une terre qu'un bâtiment exploite : ses carrés, et la part occupée (emplois posés ÷ emplois possibles, 1 au plus).</summary>
public readonly record struct ExploitedLand(string BuildingId, IReadOnlyList<LandCell> Cells, double Occupancy);

/// <summary>
/// Une régénération en cours (décidé le 28 décembre 2026) : elle reste attachée aux carrés, même si le bâtiment qui l'a
/// demandée est démoli ou déplacé.
/// </summary>
public sealed class LandRegeneration(string buildingId, string name, IEnumerable<LandCell> cells, int days)
{
    public string BuildingId { get; } = buildingId;

    /// <summary>Le nom du bâtiment au lancement, pour l'interface.</summary>
    public string Name { get; } = name;

    public IReadOnlySet<LandCell> Cells { get; } = cells.ToHashSet();
    public int DaysLeft { get; internal set; } = days;
}

/// <summary>
/// L'usure et la régénération des terres (décidé le 28 décembre 2026) : les forêts et les terres fertiles s'usent quand on
/// les exploite. L'état est gardé par carrés sur la carte, sorte par sorte : il reste attaché au lieu, même quand le
/// bâtiment est démoli ou déplacé. L'état de la terre d'un bâtiment est la moyenne de ses carrés. Un carré exploité par
/// plusieurs bâtiments s'use au rythme de la terre la plus occupée, sans les additionner : la part occupée compte déjà
/// les emplois des voisins.
/// </summary>
public sealed class LandLedger
{
    private const double DaysPerYear = 365;

    // Ce que chaque carré a perdu (0,2 = état à 80 %) ; un carré absent est intact.
    private readonly Dictionary<LandCell, double> _loss = [];
    private readonly List<LandRegeneration> _regenerations = [];

    public IReadOnlyList<LandRegeneration> Regenerations => _regenerations;

    /// <summary>Les sortes de zone qui s'usent ; les gisements ne s'usent pas pour l'instant.</summary>
    public static bool Wears(string kind) => kind is "foret" or "fertile";

    /// <summary>
    /// Les carrés d'une sorte de zone à moins du rayon de ce point : ceux dont le centre est dans une telle zone. Si la zone
    /// est trop petite pour en contenir un, le carré du point lui-même.
    /// </summary>
    public static IReadOnlyList<LandCell> CellsAround(string kind, Point2D center, IEnumerable<PolygonArea> zones)
    {
        var side = MapScale.ToUnits(Balance.Current.LandCellSize);
        var radius = MapScale.ToUnits(Balance.Current.ZoneRadius);
        var near = zones.Where(z => z.Kind == kind
            && z.Boundary.Min(p => p.X) <= center.X + radius && z.Boundary.Max(p => p.X) >= center.X - radius
            && z.Boundary.Min(p => p.Y) <= center.Y + radius && z.Boundary.Max(p => p.Y) >= center.Y - radius).ToList();
        int Index(double value) => (int)Math.Floor(value / side);

        var cells = new List<LandCell>();
        for (var x = Index(center.X - radius); x <= Index(center.X + radius); x++)
        {
            for (var y = Index(center.Y - radius); y <= Index(center.Y + radius); y++)
            {
                var middle = new Point2D((x + 0.5) * side, (y + 0.5) * side);
                if (middle.DistanceTo(center) <= radius && near.Any(z => ExtractionSites.Contains(z, middle)))
                    cells.Add(new LandCell(kind, x, y));
            }
        }

        if (cells.Count == 0)
            cells.Add(new LandCell(kind, Index(center.X), Index(center.Y)));
        return cells;
    }

    /// <summary>L'état moyen de ces carrés, de 1 (intact) au plancher ; 1 sans carré.</summary>
    public double StateOf(IReadOnlyList<LandCell> cells) =>
        cells.Count == 0 || _loss.Count == 0 ? 1 : 1 - cells.Sum(c => _loss.GetValueOrDefault(c)) / cells.Count;

    /// <summary>
    /// Les carrés altérés, pour la carte : ceux qui ont perdu de leur état, exploités ou non, et ceux en régénération.
    /// Lecture seule.
    /// </summary>
    public IReadOnlyList<(LandCell Cell, double State, bool Regenerating)> AlteredCells()
    {
        var regenerating = _regenerations.SelectMany(r => r.Cells).ToHashSet();
        return _loss.Keys.Union(regenerating)
            .Select(c => (c, 1 - _loss.GetValueOrDefault(c), regenerating.Contains(c))).ToList();
    }

    /// <summary>La première régénération en cours qui touche un de ces carrés, ou null.</summary>
    public LandRegeneration? RegenerationOn(IReadOnlyList<LandCell> cells) =>
        _regenerations.FirstOrDefault(r => cells.Any(r.Cells.Contains));

    /// <summary>Lance une régénération sur ces carrés ; l'appelant a vérifié qu'aucune autre ne les touche.</summary>
    public LandRegeneration Regenerate(string buildingId, string name, IReadOnlyList<LandCell> cells)
    {
        var regeneration = new LandRegeneration(buildingId, name, cells,
            Math.Max(1, (int)Math.Round(Balance.Current.LandRegenerationYears * DaysPerYear)));
        _regenerations.Add(regeneration);
        return regeneration;
    }

    /// <summary>La part occupée la plus forte sur chaque carré exploité.</summary>
    public static Dictionary<LandCell, double> OccupancyByCell(IEnumerable<ExploitedLand> lands)
    {
        var occupancy = new Dictionary<LandCell, double>();
        foreach (var land in lands)
            foreach (var cell in land.Cells)
                occupancy[cell] = Math.Max(occupancy.GetValueOrDefault(cell), land.Occupancy);
        return occupancy;
    }

    /// <summary>
    /// Ce que l'état de ces carrés gagne ou perd en un an au rythme d'aujourd'hui (−0,014 = −1,4 point par an).
    /// </summary>
    public double YearlyChangeOf(IReadOnlyList<LandCell> cells, IReadOnlyDictionary<LandCell, double> occupancy) =>
        cells.Count == 0 ? 0 : cells.Sum(c => YearlyChange(c, occupancy, _regenerations.Any(r => r.Cells.Contains(c)))) / cells.Count;

    private double YearlyChange(LandCell cell, IReadOnlyDictionary<LandCell, double> occupancy, bool regenerating)
    {
        var settings = Balance.Current;
        var loss = _loss.GetValueOrDefault(cell);
        if (regenerating)
            return loss > 0 ? settings.LandRegenerationGain / settings.LandRegenerationYears : 0;
        if (occupancy.TryGetValue(cell, out var share))
            return loss < 1 - settings.LandFloor ? -settings.LandYearlyWear * share : 0;
        return loss > 0 ? settings.LandYearlyRest : 0;
    }

    /// <summary>
    /// Une journée : les carrés exploités s'usent, ceux sans bâtiment se reposent, ceux en régénération regagnent leur état
    /// sans s'user. Renvoie les régénérations finies ce jour.
    /// </summary>
    public IReadOnlyList<LandRegeneration> RunDaily(IReadOnlyList<ExploitedLand> lands)
    {
        var occupancy = OccupancyByCell(lands);
        var regenerating = _regenerations.SelectMany(r => r.Cells).ToHashSet();
        var maximumLoss = 1 - Balance.Current.LandFloor;
        foreach (var cell in occupancy.Keys.Concat(_loss.Keys).ToHashSet())
        {
            var loss = _loss.GetValueOrDefault(cell) - YearlyChange(cell, occupancy, regenerating.Contains(cell)) / DaysPerYear;
            if (loss <= 1e-12)
                _loss.Remove(cell);
            else
                _loss[cell] = Math.Min(loss, maximumLoss);
        }

        foreach (var regeneration in _regenerations)
            regeneration.DaysLeft--;
        var finished = _regenerations.Where(r => r.DaysLeft <= 0).ToList();
        _regenerations.RemoveAll(r => r.DaysLeft <= 0);
        return finished;
    }
}
