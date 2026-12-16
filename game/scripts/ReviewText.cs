namespace Demos.Game;

/// <summary>
/// Les textes du retour au joueur (décidé le 16 décembre 2026) : lancement d'un chantier, notification de fin de mois,
/// lignes du bilan de l'année. Aucun calcul du jeu ici.
/// </summary>
public static class ReviewText
{
    private static readonly string[] MonthNames =
        ["janvier", "février", "mars", "avril", "mai", "juin", "juillet", "août", "septembre", "octobre", "novembre", "décembre"];

    /// <summary>« mars 1901 ».</summary>
    public static string Month(System.DateOnly date) => $"{MonthNames[date.Month - 1]} {date.Year}";

    /// <summary>Une variation signée : « +1 234 », « −120 », « 0 ».</summary>
    public static string Change(double change) => $"{change:+#,0;−#,0;0}";

    /// <summary>Une variation de points de pourcentage : « +3 pts », « −1 pt ».</summary>
    public static string PointsChange(double change)
    {
        var points = System.Math.Round(change * 100);
        return points == 0 ? "0" : $"{points:+0;−0} pt{(System.Math.Abs(points) > 1 ? "s" : "")}";
    }

    /// <summary>« Chantier lancé : Scierie (Première commune), 30 jours. »</summary>
    public static string ConstructionStarted(string name, string? communeName, int days) =>
        $"Chantier lancé : {name}{(communeName is null ? "" : $" ({communeName})")}, {days} jour{(days > 1 ? "s" : "")}.";

    /// <summary>
    /// « Fin de mars 1901 : trésor 12 345 (+1 234), caisse de Première commune 2 000 (−120), 1 234 habitants (+12). »
    /// </summary>
    public static string MonthEnded(PeriodSnapshot start, PeriodSnapshot end, string? communeId, string? communeName)
    {
        var fund = communeId is null
            ? ""
            : $", caisse de {communeName} {end.FundOf(communeId):N0} ({Change(end.FundOf(communeId) - start.FundOf(communeId))})";
        return $"Fin de {Month(start.Date)} : trésor {end.Treasury:N0} ({Change(end.Treasury - start.Treasury)}){fund}, "
            + $"{end.Residents:N0} habitants ({Change(end.Residents - start.Residents)}).";
    }
}
