using System.Collections.Generic;
using System.Linq;
using Demos.Application;
using Demos.Domain.Politics;

namespace Demos.Game;

/// <summary>
/// Les textes des lois sur l'énergie (27 décembre 2026) : la valeur d'une brique, l'alerte avant le vote, et la loi qui s'applique
/// dans la fiche d'un bâtiment ou d'un organisme. Sans Godot (testé dans Demos.Tests) ; les chiffres viennent du moteur.
/// </summary>
public static class EnergyLawText
{
    public const string Domain = "energie";

    public const string NoFuelLeft = "Impossible : des bâtiments n'auraient plus aucun combustible permis.";

    /// <summary>La valeur d'une brique : « à éviter » pour une position du milieu, « 50 % » pour l'eau gratuite, sinon selon sa famille.</summary>
    public static string Value(BrickDefinition? definition, double value) => definition switch
    {
        { Middle: { } middle } when value > definition.Min && value < definition.Max => middle,
        { Id: Bricks.FreeWater } => Percent(value),
        _ => Value(definition?.Family ?? BrickFamily.Parameter, value),
    };

    /// <summary>La valeur d'un curseur selon la famille de la brique : « autorisé », « +20 % », « 2,1 ».</summary>
    public static string Value(BrickFamily family, double value) => family switch
    {
        BrickFamily.Permission => value >= 0.5 ? "autorisé" : "interdit",
        BrickFamily.Modifier => $"{value * 100:+0;−0;0} %",
        _ => $"{value:0.##}",
    };

    /// <summary>Les positions d'une brique à trois positions, de « interdit » à « autorisé ».</summary>
    public static IReadOnlyList<(string Label, double Value)> Positions(BrickDefinition definition) =>
        new[] { definition.Min, definition.MiddleValue, definition.Max }.Select(v => (Value(definition, v), v)).ToList();

    /// <summary>Le besoin, la production et le manque d'un combustible : « Bois à Port-Neuf : besoin 12 → 40 par jour, … ».</summary>
    public static string Fuel(FuelImpact fuel) =>
        $"{Capitalized(fuel.ProductName)}, {fuel.CommuneName} : besoin {fuel.NeedNow:N0} → {fuel.NeedAfter:N0} par jour, production au plus {fuel.MaxOutput:N0}"
        + (fuel.Missing >= 0.5 ? $", manque {fuel.Missing:N0}" : "");

    /// <summary>
    /// Ce qui mérite une alerte avant le vote : le vote impossible, et chaque combustible que la loi ferait manquer sans que l'autre
    /// le remplace (loi « à éviter »). Un manque que la loi n'aggrave pas n'alerte pas.
    /// </summary>
    public static IReadOnlyList<string> Warnings(EnergyLawImpact impact)
    {
        var warnings = impact.Fuels
            .Where(f => Uncovered(f) > MissingNow(f) + 0.5)
            .Select(f => $"Il manquerait {Uncovered(f):N0} {f.ProductName.ToLowerInvariant()} par jour à {f.CommuneName} "
                + $"(besoin {f.NeedAfter:N0}, production au plus {f.MaxOutput:N0}{(MissingNow(f) >= 0.5 ? $" ; il en manque {MissingNow(f):N0} aujourd'hui" : "")}). Sans chauffage, les bâtiments tournent au ralenti.")
            .ToList();
        if (impact.NoFuelLeft)
            warnings.Insert(0, NoFuelLeft);
        return warnings;
    }

    /// <summary>Ce qu'il faut savoir sans que ce soit une alerte : le secours de l'autre combustible, et les limites de l'estimation.</summary>
    public static IReadOnlyList<string> Notes(EnergyLawImpact impact, bool bansFuel)
    {
        var notes = impact.Fuels
            .Where(f => f.CoveredByBackup >= 0.5)
            .Select(f => $"{Capitalized(f.ProductName)}, {f.CommuneName} : l'autre combustible servira de secours pour {f.CoveredByBackup:N0} par jour.")
            .ToList();
        if (impact.Fuels.Count > 0)
            notes.Add("Moyenne sur l'année, sans compter les stocks ni les achats aux autres communes.");
        if (bansFuel && Warnings(impact).Count == 0)
            notes.Add("L'absence d'alerte ne garantit rien : le calcul prend la production au complet, tous les postes pourvus, sans les réserves à remplir.");
        return notes;
    }

    /// <summary>
    /// La part de l'estimation qui vient de cette loi : le moteur compte aussi les lois déjà votées, et une loi sur l'eau n'a pas à annoncer le
    /// bois que fera manquer une autre. Une modification garde tout : elle a pu retirer une brique.
    /// </summary>
    public static EnergyLawImpact Own(EnergyLawImpact impact, LawChangeKind kind, IReadOnlyList<BrickView> bricks, IReadOnlyList<BrickDefinition> catalogue)
    {
        if (kind == LawChangeKind.Amend)
            return impact;
        var heating = bricks.Any(b => catalogue.FirstOrDefault(d => d.Id == b.Id)?.Middle is not null);
        return new EnergyLawImpact(heating ? impact.Fuels : [], bricks.Any(b => b.Id == Bricks.FreeWater) ? impact.FreeWaterMonthlyCost : 0, heating && impact.NoFuelLeft);
    }

    /// <summary>Le coût de l'eau gratuite par mois ; null si la loi n'y change rien.</summary>
    /// <param name="payer">« la caisse de Port-Neuf » ou « le trésor de l'État ».</param>
    public static string? FreeWater(EnergyLawImpact impact, string payer) => impact.FreeWaterMonthlyCost switch
    {
        >= 0.5 => $"Eau gratuite : environ {impact.FreeWaterMonthlyCost:N0} ¤ de plus par mois, payés par {payer}.",
        <= -0.5 => $"Eau gratuite : environ {-impact.FreeWaterMonthlyCost:N0} ¤ de moins par mois à payer.",
        _ => null,
    };

    /// <summary>Vrai si la loi interdit un combustible (une brique à trois positions, à son minimum).</summary>
    public static bool BansFuel(IEnumerable<BrickView> bricks, IReadOnlyList<BrickDefinition> catalogue) =>
        bricks.Any(b => catalogue.FirstOrDefault(d => d.Id == b.Id) is { Middle: not null } definition && b.Value <= definition.Min);

    /// <summary>« Interdit par la loi « … » » : la raison d'un combustible grisé.</summary>
    public static string Banned(EnergyRulesView rules) => $"Interdit par la loi « {rules.BannedFuelLaw} »";

    /// <summary>Sous le choix du combustible d'un bâtiment : ce que les lois en font. Vide sans loi.</summary>
    public static string Heating(EnergyRulesView rules)
    {
        var lines = new List<string>();
        if (rules.BannedFuel is { } banned)
            lines.Add($"{Capitalized(banned)} : {Lowered(Banned(rules))}.");
        if (rules.AvoidedFuel is { } avoided)
            lines.Add($"{Capitalized(avoided)} : à éviter d'après la loi « {rules.AvoidedFuelLaw} », il ne sert que de secours. "
                + $"Hier, il a fourni {Percent(rules.BackupShare)} du chauffage.");
        return string.Join("\n", lines);
    }

    /// <summary>Les lignes de la fiche d'un bâtiment sur l'eau gratuite et les logements servis d'abord.</summary>
    public static IReadOnlyList<string> BuildingLines(EnergyRulesView rules)
    {
        var lines = new List<string>();
        if (rules.FreeWaterPayer is { } payer && rules.FreeWaterShare > 0)
            lines.Add($"Eau gratuite : {payer} paie {Percent(rules.FreeWaterShare)} de l'eau qu'il achète (loi « {rules.FreeWaterLaw} »)");
        if (rules.HousingFirstLaw is { } law)
            lines.Add($"Énergie rare : servi avant les autres bâtiments (loi « {law} »)");
        return lines;
    }

    /// <summary>La raison du réglage « Servir d'abord » grisé d'un organisme.</summary>
    public static string HousingFirst(string law) => $"Imposé par la loi « {law} » : les logements d'abord.";

    private static double Uncovered(FuelImpact fuel) => fuel.Missing - fuel.CoveredByBackup;

    // Le manque d'avant la loi, avec la même production au complet.
    private static double MissingNow(FuelImpact fuel) => System.Math.Max(0, fuel.NeedNow - fuel.MaxOutput);

    private static string Percent(double share) => $"{share * 100:0} %";

    private static string Capitalized(string text) => text.Length == 0 ? text : char.ToUpperInvariant(text[0]) + text[1..];

    private static string Lowered(string text) => char.ToLowerInvariant(text[0]) + text[1..];
}
