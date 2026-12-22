using System.Collections.Generic;
using System.Linq;
using Demos.Application;
using Orientation = Demos.Domain.Politics.Orientation;

namespace Demos.Game;

/// <summary>
/// Les communes épinglées par le joueur (décidé le 17 décembre 2026, Socle « Lecture de la nation ») : en tête du comparatif
/// des communes et dans l'onglet « Suivi » du coin de la carte. Elles ne durent que la partie. Sans Godot.
/// </summary>
public sealed class CommunePins
{
    private readonly List<string> _ids = [];

    /// <summary>Les communes épinglées, dans l'ordre où elles l'ont été.</summary>
    public IReadOnlyList<string> Ids => _ids;

    public event System.Action? Changed;

    public bool IsPinned(string communeId) => _ids.Contains(communeId);

    /// <summary>Épingle la commune, ou la désépingle si elle l'est déjà.</summary>
    public void Toggle(string communeId)
    {
        if (!_ids.Remove(communeId))
            _ids.Add(communeId);
        Changed?.Invoke();
    }
}

/// <summary>Les colonnes du comparatif des communes, dans leur ordre (décidé le 17 décembre 2026 : « essentiel + politique »).</summary>
public enum ComparisonColumn { Name, Residents, Unemployment, Needs, FreeHousing, Fund, TaxRate, Storage, Adhesion, MainPole }

/// <summary>
/// Une commune dans le comparatif : habitants et leur écart sur 30 jours, chômage, besoins couverts, logements libres
/// (négatif : il en manque), caisse, impôt communal, stock et capacité, adhésion moyenne, et le pôle qui tire le plus de
/// légitimité de la commune sur les jours gardés (avec sa part).
/// </summary>
public sealed record CommuneRow(
    string Id,
    string Name,
    bool Pinned,
    double Residents,
    double? ResidentsChange,
    double Unemployment,
    double Needs,
    double FreeHousing,
    double Fund,
    double TaxRate,
    double Stored,
    int StorageCapacity,
    double Adhesion,
    Orientation? MainPole,
    double MainPoleShare)
{
    /// <summary>La part du stockage occupée, de 0 à 1 (0 sans stockage).</summary>
    public double StorageShare => StorageCapacity > 0 ? Stored / StorageCapacity : 0;
}

/// <summary>
/// Le comparatif des communes (Communes → Comparatif, décidé le 17 décembre 2026) : une ligne par commune, lue dans la vue,
/// triée par une colonne avec les communes épinglées en tête. Sans Godot (testé dans Demos.Tests) ; aucune règle du jeu ici.
/// </summary>
public static class CommuneComparison
{
    /// <param name="residentsChange">L'écart des habitants d'une commune sur 30 jours (null : pas encore de tendance).</param>
    /// <param name="gains">La légitimité produite (registre des 30 derniers jours), pour le pôle principal de chaque commune.</param>
    public static List<CommuneRow> Rows(
        IReadOnlyList<CommuneView> communes,
        CommunePins pins,
        System.Func<string, double, double?> residentsChange,
        IEnumerable<LegitimacyGainView> gains)
    {
        var mainPoles = MainPoles(gains);

        return communes.Select(commune =>
        {
            var stats = PopulationStats.Of([commune]);
            Orientation? pole = null;
            var share = 0.0;
            if (mainPoles.TryGetValue(commune.Id, out var main))
                (pole, share) = (main.Pole, main.Share);
            return new CommuneRow(commune.Id, commune.Name, pins.IsPinned(commune.Id), commune.Residents,
                residentsChange(commune.Id, commune.Residents), stats.UnemploymentRate(null), stats.Needs,
                commune.HousingPlaces - commune.Residents, commune.Fund, commune.TaxRate, commune.Stored,
                commune.StorageCapacity, stats.Adhesion, pole, share);
        }).ToList();
    }

    /// <summary>
    /// Le pôle qui tire le plus de légitimité de chaque commune, et sa part de la légitimité produite ; une commune qui n'en
    /// produit pas n'y est pas. Sert aussi au mode de carte Légitimité, vue « Pôle principal ».
    /// </summary>
    public static Dictionary<string, (Orientation Pole, double Share)> MainPoles(IEnumerable<LegitimacyGainView> gains) =>
        gains.Where(g => g.CommuneId is not null && g.Total > 0)
            .GroupBy(g => g.CommuneId!)
            .ToDictionary(g => g.Key, g =>
            {
                var best = g.GroupBy(x => x.Pole).Select(p => (Pole: p.Key, Value: p.Sum(x => x.Total)))
                    .OrderByDescending(p => p.Value).ThenBy(p => p.Pole.Code).First();
                return (best.Pole, best.Value / g.Sum(x => x.Total));
            });

    /// <summary>Les lignes triées par une colonne, les communes épinglées toujours en tête (dans le même ordre de tri).</summary>
    public static List<CommuneRow> Sort(IEnumerable<CommuneRow> rows, ComparisonColumn column, bool descending)
    {
        var pinnedFirst = rows.OrderByDescending(r => r.Pinned);
        if (column == ComparisonColumn.Name || column == ComparisonColumn.MainPole)
        {
            System.Func<CommuneRow, string> text = column == ComparisonColumn.Name ? r => r.Name : r => r.MainPole?.Code ?? "";
            return (descending
                ? pinnedFirst.ThenByDescending(text, System.StringComparer.CurrentCulture)
                : pinnedFirst.ThenBy(text, System.StringComparer.CurrentCulture)).ThenBy(r => r.Name).ToList();
        }
        System.Func<CommuneRow, double> key = column switch
        {
            ComparisonColumn.Residents => r => r.Residents,
            ComparisonColumn.Unemployment => r => r.Unemployment,
            ComparisonColumn.Needs => r => r.Needs,
            ComparisonColumn.FreeHousing => r => r.FreeHousing,
            ComparisonColumn.Fund => r => r.Fund,
            ComparisonColumn.TaxRate => r => r.TaxRate,
            ComparisonColumn.Storage => r => r.StorageShare,
            _ => r => r.Adhesion,
        };
        return (descending ? pinnedFirst.ThenByDescending(key) : pinnedFirst.ThenBy(key)).ThenBy(r => r.Name).ToList();
    }
}
