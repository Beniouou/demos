using System.Collections.Generic;
using System.Linq;
using Demos.Application;

namespace Demos.Game;

/// <summary>
/// Les textes de l'usure et de la régénération des terres (décidé le 28 décembre 2026, Économie) : fiche du bâtiment,
/// carte, alertes. Sans Godot (testé dans Demos.Tests) ; aucun calcul du jeu ici.
/// </summary>
public static class LandText
{
    /// <summary>« forêt », « terre fertile ».</summary>
    public static string KindName(string kind) => kind == "foret" ? "forêt" : "terre fertile";

    /// <summary>« −1,4 point par an », « +10 points par an », « stable ».</summary>
    public static string Change(double yearly)
    {
        var points = System.Math.Round(yearly * 100, 1);
        return points == 0 ? "stable"
            : $"{(points > 0 ? "+" : "−")}{System.Math.Abs(points):0.#} point{(System.Math.Abs(points) >= 2 ? "s" : "")} par an";
    }

    /// <summary>L'état, arrondi sans jamais montrer 100 % pour une terre déjà usée.</summary>
    public static string State(double state) => $"{(state < 1 ? System.Math.Min(0.999, state) : 1):0.0 %}";

    /// <summary>La ligne de la fiche : état, perte de production, part occupée, rythme.</summary>
    public static string SheetLine(LandView land) =>
        $"Terre : {KindName(land.Kind)} à {State(land.State)} de son état"
        + (land.State < 0.9995 ? $" (production −{1 - land.State:0.0 %})" : "")
        + $" · occupée à {land.Occupancy:0 %} · {Change(land.YearlyChange)}";

    /// <summary>Sur la carte, après le nom du bâtiment : « terre 86 %, −1,4 point par an ».</summary>
    public static string MapLabel(LandView land) => $"terre {land.State:0 %}, {Change(land.YearlyChange)}";

    /// <summary>Au survol de la carte, un carré altéré : « terre fertile à 74,0 % de son état, en régénération ».</summary>
    public static string HoverLabel(AlteredLandView land) =>
        $"{KindName(land.Kind)} à {State(land.State)} de son état{(land.Regenerating ? ", en régénération" : "")}";

    /// <summary>La note de la section « Régénérer la terre » : la règle, la terre partagée, puis ce qui se passe ou la raison d'un refus.</summary>
    public static string Note(LandView land, (double Cost, double Gain, double Years, double MaxDebt) rule, double available, string? problem)
    {
        var lines = new List<string>
        {
            $"L'état de la terre multiplie la production. Une terre exploitée s'use selon sa part occupée ; sans bâtiment, elle se repose.",
        };
        if (land.SharedWith.Count > 0)
            lines.Add($"Terre en partie partagée avec : {string.Join(", ", land.SharedWith)}. Une régénération leur profite aussi.");
        lines.Add($"Régénérer : jusqu'à +{rule.Gain * 100:0.#} points en {rule.Years:0.#} ans, sans usure pendant ce temps ; le travail continue. "
            + $"Coûte {rule.Cost:0.#} de légitimité EC (disponible : {available:0.0} ; à crédit jusqu'à −{rule.MaxDebt:0.#}).");
        if (land.RegenerationEnd is { } end)
            lines.Add($"En régénération jusqu'au {end:d MMMM yyyy} (lancée pour {land.RegenerationBy}).");
        if (problem is not null)
            lines.Add($"Impossible pour l'instant : {problem}.");
        return string.Join("\n", lines);
    }

    public static string Started(string building, (double Cost, double Gain, double Years, double MaxDebt) rule) =>
        $"Régénération lancée : terre de {building}, jusqu'à +{rule.Gain * 100:0.#} points en {rule.Years:0.#} ans ({rule.Cost:0.#} de légitimité EC).";

    public static string Refused(string problem) => $"Régénération impossible : {problem}.";

    /// <summary>« Régénération terminée : terre de Ferme, à 96,3 % de son état. »</summary>
    public static string Finished(string building, double? state) =>
        $"Régénération terminée : terre de {building}{(state is { } value ? $", à {State(value)} de son état" : "")}. L'usure reprend si elle est exploitée.";

    /// <summary>« Terre usée : Ferme, 79 % » ; « Terre très usée » au second seuil.</summary>
    public static string Alert(LandView land, double veryWorn) =>
        $"Terre {(land.State <= veryWorn ? "très usée" : "usée")} : {land.BuildingName}, {land.State:0 %}";

    public static string AlertTooltip(LandView land, (double Worn, double VeryWorn) thresholds) =>
        $"La {KindName(land.Kind)} de {land.BuildingName} est à {State(land.State)} de son état : sa production baisse d'autant. "
        + $"Occupée à {land.Occupancy:0 %}, {Change(land.YearlyChange)}"
        + (land.RegenerationEnd is { } end ? $", en régénération jusqu'au {end:d MMMM yyyy}" : "")
        + $".\nAlerte à {thresholds.Worn:0 %}, puis à {thresholds.VeryWorn:0 %}.";
}
