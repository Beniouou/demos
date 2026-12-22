namespace Demos.Game;

/// <summary>Les textes du comparatif des communes (Communes → Comparatif, 17 décembre 2026) et des communes épinglées.</summary>
public static class ComparisonText
{
    public static string Title(ComparisonColumn column) => column switch
    {
        ComparisonColumn.Name => "Commune",
        ComparisonColumn.Residents => "Habitants",
        ComparisonColumn.Unemployment => "Chômage",
        ComparisonColumn.Needs => "Besoins",
        ComparisonColumn.FreeHousing => "Logements",
        ComparisonColumn.Fund => "Caisse",
        ComparisonColumn.TaxRate => "Impôt",
        ComparisonColumn.Storage => "Stock",
        ComparisonColumn.Adhesion => "Adhésion",
        _ => "Légitimité surtout",
    };

    /// <summary>La bulle de l'en-tête : ce que dit la colonne (et le mot du glossaire, s'il y en a un).</summary>
    public static string Tooltip(ComparisonColumn column) => column switch
    {
        ComparisonColumn.Name => "★ : commune épinglée, en tête du tableau et dans l'onglet « Suivi » du coin de la carte. Clic sur ★ : épingler ou non.",
        ComparisonColumn.Residents => "Habitants aujourd'hui, et leur écart sur 30 jours." + GlossaryText.Tooltip("commune"),
        ComparisonColumn.Unemployment => "Part des membres des classes de la commune sans emploi." + GlossaryText.Tooltip("chomage"),
        ComparisonColumn.Needs => "Part moyenne des besoins couverte au dernier jour." + GlossaryText.Tooltip("besoin"),
        ComparisonColumn.FreeHousing => "Logements libres : places de logement moins habitants ; négatif : il manque des places.",
        ComparisonColumn.Fund => "Caisse de la commune." + GlossaryText.Tooltip("caisse"),
        ComparisonColumn.TaxRate => "Impôt communal, par jour (il se change par une loi).",
        ComparisonColumn.Storage => "Part du stockage de la commune occupée (le détail au survol de la case).",
        ComparisonColumn.Adhesion => "Adhésion moyenne des classes de la commune." + GlossaryText.Tooltip("adhesion"),
        _ => "Légitimité surtout : le pôle qui tire le plus de légitimité de la commune sur les 30 derniers jours, et sa part de la légitimité produite (nommée ainsi le 22 décembre 2026 pour ne pas la confondre avec la part des habitants par pôle)." + GlossaryText.Tooltip("legitimite"),
    };

    public static string Residents(CommuneRow row) =>
        row.ResidentsChange is { } change && System.Math.Abs(change) >= 0.5
            ? $"{row.Residents:N0} ({change:+#,0;−#,0})"
            : $"{row.Residents:N0}";

    public static string FreeHousing(CommuneRow row) => $"{System.Math.Floor(row.FreeHousing):#,0;−#,0;0}";

    public static string Storage(CommuneRow row) => $"{row.StorageShare:P0}";

    public static string StorageTooltip(CommuneRow row) => $"Stockage {row.Stored:N0} / {row.StorageCapacity:N0}";

    public static string MainPole(CommuneRow row) =>
        row.MainPole is { } pole ? $"{pole.Code} {row.MainPoleShare:P0}" : "–";

    public static string MainPoleTooltip(CommuneRow row) =>
        row.MainPole is { } pole
            ? $"{pole.Code} : pôle {WorldText.PoleName(pole)}, {row.MainPoleShare:P0} de la légitimité produite dans {row.Name} sur 30 jours"
            : $"{row.Name} n'a pas produit de légitimité sur les 30 derniers jours";

    public const string PinTooltip = "Épingler : en tête du tableau et dans l'onglet « Suivi » du coin de la carte";
    public const string UnpinTooltip = "Désépingler";

    public const string Intro =
        "Toutes les communes côte à côte. Clic sur un en-tête : trier (un second clic inverse) ; clic sur ★ : épingler ; double-clic sur une ligne : les pages de la commune.";

    /// <summary>La ligne d'une commune épinglée dans l'onglet « Suivi ».</summary>
    public static string Pinned(CommuneRow row) =>
        $"{row.Name} : {row.Residents:N0} hab.";

    public static string PinnedTooltip(CommuneRow row) =>
        $"{row.Name}\nHabitants {Residents(row)}\nChômage {row.Unemployment:P0}   besoins couverts {row.Needs:P0}\n"
        + $"Caisse {row.Fund:N0}   adhésion {row.Adhesion:P0}\nClic : les pages de la commune";
}
