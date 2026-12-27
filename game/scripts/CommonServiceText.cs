using System.Collections.Generic;
using System.Linq;
using Demos.Application;

namespace Demos.Game;

/// <summary>
/// Les textes de la page Économie → Service commun (27 décembre 2026) : qui paie, le surplus, ce qui manque et pourquoi. Sans
/// Godot (testé dans Demos.Tests) ; les chiffres viennent du moteur.
/// </summary>
public static class CommonServiceText
{
    public const string PageTitle = "Service commun";

    public const string Rule = "Les travailleurs du public et les sans-emploi se partagent le travail public. Ils n'ont ni salaire ni allocation : "
        + "ils reçoivent chaque jour les biens dont un ouvrier a besoin, la même part pour tous, et les logements publics sans loyer. "
        + "Le stock public est donné ; le reste est acheté aux SCOP et au privé.";

    public const string SurplusHint = "Ce que les bâtiments publics produisent en plus des besoins. 0 % : le strict nécessaire. Plus de surplus fait des réserves, "
        + "mais demande plus de travail et de matières. Le choix prend effet au 1er du mois, quand les postes publics sont recalculés. "
        + "Un bâtiment dont vous ou un organisme fixez les postes ne suit pas ce réglage.";

    public const string ServedHint = "Ce que les membres ont reçu le dernier jour, sur ce que la loi leur promet, en valeur.";

    public const string FundDaysHint = "Combien de jours la caisse de la commune paierait les achats au rythme du dernier jour, sans nouvelle recette.";

    /// <summary>Sous cette part servie, la page alerte (réglage d'affichage, pas une règle).</summary>
    public const double ServedAlert = 0.95;

    public static string Payer(CommonServiceEntityView entity) => entity.TreasuryCompletes
        ? "La caisse de chaque commune paie d'abord, le trésor de l'État complète."
        : "La caisse de la commune paie les achats.";

    public static string Surplus(double surplus) => surplus < 0.005 ? "0 % (strict nécessaire)" : $"+{surplus * 100:0} %";

    /// <summary>« 120 jours », « plus d'un an », ou « rien à acheter ».</summary>
    public static string FundDays(CommonServiceCommuneView commune) => commune.DaysOfFund switch
    {
        null => "rien à acheter",
        > 365 => "plus d'un an",
        < 1 => "moins d'un jour",
        { } days => $"{System.Math.Floor(days):0} jour{(days >= 2 ? "s" : "")}",
    };

    /// <summary>L'alerte d'une commune mal servie : l'argent ou les produits manquent, et ce que le joueur peut faire. Null si tout va bien.</summary>
    public static string? Warning(CommonServiceEntityView entity, CommonServiceCommuneView commune)
    {
        if (!commune.HasDay || commune.Served >= ServedAlert)
            return null;
        var start = $"{commune.Name} : les membres ne reçoivent que {System.Math.Floor(commune.Served * 100):0} % de ce qui est promis. ";
        return start + (commune.Unfunded >= commune.Lacking / 2
            ? $"L'argent manque : remplissez {(entity.TreasuryCompletes ? "la caisse de la commune ou le trésor" : "la caisse de la commune")}, "
                + "produisez plus dans le public, ou baissez la part distribuée par une loi."
            : "Les produits manquent : augmentez leur production ou le surplus, ou baissez la part distribuée par une loi.");
    }

    /// <summary>« Votée : Service commun (État). Elle entre en vigueur le 1er mars 1900. »</summary>
    public static string? Voted(IReadOnlyList<LawDraftView> voted, string enactmentDay) => voted.Count == 0 ? null
        : $"Voté{(voted.Count > 1 ? "s" : "")} : {string.Join(", ", voted.Select(v => $"{v.Law.Name} ({v.Law.StructureName})"))}. Effet {enactmentDay}.";
}
