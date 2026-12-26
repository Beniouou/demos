using Demos.Domain.Population;

namespace Demos.Game;

/// <summary>Les textes de l'indicateur au choix de la barre du haut (décidé le 26 décembre 2026).</summary>
public static class IndicatorText
{
    /// <summary>Le nom court, dans la barre et en tête de colonne.</summary>
    public static string Name(BarIndicator indicator) => indicator switch
    {
        BarIndicator.Unemployment => "Chômage",
        BarIndicator.Needs => "Besoins",
        BarIndicator.FreeHousing => "Logements",
        BarIndicator.Adhesion => "Adhésion",
        _ => "Stockage",
    };

    /// <summary>Le nom entier, dans la liste et dans la bulle.</summary>
    public static string FullName(BarIndicator indicator) => indicator switch
    {
        BarIndicator.Unemployment => "Chômage",
        BarIndicator.Needs => "Besoins couverts",
        BarIndicator.FreeHousing => "Logements libres",
        BarIndicator.Adhesion => "Adhésion",
        _ => "Stockage occupé",
    };

    public static string Value(BarIndicator indicator, double value) => indicator == BarIndicator.FreeHousing
        ? $"{System.Math.Floor(value):#,0;−#,0;0}"
        : RateText.Percent(value);

    /// <summary>Le sens de la tendance : un taux compte à partir d'un demi-point, les logements comme les autres nombres.</summary>
    public static TrendText.Direction? Direction(BarIndicator indicator, double? change, double now) => change is not { } value ? null
        : indicator == BarIndicator.FreeHousing ? TrendText.DirectionOf(value, now) : TrendText.RateDirectionOf(value);

    /// <summary>« Chômage, Première commune : 12 % (+1,5 point en 30 jours) », ce que le chiffre mesure, et ce que fait le clic.</summary>
    public static string Tooltip(BarIndicator indicator, string place, double value, double? change, int days)
    {
        var trend = indicator == BarIndicator.FreeHousing ? TrendText.Over(change, days) : TrendText.OverPoints(change, days);
        return $"{FullName(indicator)}, {place} : {Value(indicator, value)} ({trend})\n{Meaning(indicator)}\n"
            + "Clic sur le chiffre : le comparatif des communes. Clic sur le nom : un autre indicateur.";
    }

    private static string Meaning(BarIndicator indicator) => indicator switch
    {
        BarIndicator.Unemployment => "Part des habitants des groupes sans emploi. Au-delà de "
            + $"{RateText.Percent(ClassTransitions.UnemploymentThreshold)} de chômeurs dans un groupe, une partie d'entre eux descend d'un rang chaque saison."
            + GlossaryText.Tooltip("chomage"),
        BarIndicator.Needs => "Part moyenne des besoins couverte au dernier jour." + GlossaryText.Tooltip("besoin"),
        BarIndicator.FreeHousing => "Places de logement moins habitants ; négatif : il manque des places.",
        BarIndicator.Adhesion => "Adhésion moyenne des classes." + GlossaryText.Tooltip("adhesion"),
        _ => "Part du stockage occupée.",
    };
}
