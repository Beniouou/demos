using System.Collections.Generic;
using System.Linq;
using Demos.Application;
using Demos.Domain.Politics;
using Demos.Domain.Population;
using Orientation = Demos.Domain.Politics.Orientation;

namespace Demos.Game;

/// <summary>
/// Les messages des événements de la simulation pour le journal et les notifications : chantier terminé, entreprises nationalisées par
/// la loi, nouvelle saison, bilan de l'année ; et la charte de fondation d'une commune.
/// </summary>
public static class EventText
{
    /// <summary>« Chantier terminé : Scierie (Première commune), en service demain. »</summary>
    public static string BuildingCompleted(GameView view, Structure building)
    {
        var commune = view.CommuneOf(building.Id) is { } communeId ? $" ({view.NameOf(communeId)})" : "";
        return $"Chantier terminé : {view.NameOf(building.Id)}{commune}, en service demain.";
    }

    /// <summary>« Déménagement terminé : Camp de bûcheron (Première commune), en service demain. » (29 novembre 2026)</summary>
    public static string BuildingMoved(GameView view, Structure building)
    {
        var commune = view.CommuneOf(building.Id) is { } communeId ? $" ({view.NameOf(communeId)})" : "";
        return $"Déménagement terminé : {view.NameOf(building.Id)}{commune}, en service demain.";
    }

    /// <summary>« Commune 2 : 120 habitants arrivés de Première commune (150 promis, il manquait des volontaires). » (28 décembre 2026)</summary>
    public static string SettlersArrived(GameView view, string communeId, IReadOnlyList<SettlerArrival> arrivals) =>
        $"{view.NameOf(communeId)} : " + string.Join(", ", arrivals.Select(a => $"{a.Arrived:N0} habitants arrivés de {view.NameOf(a.CommuneId)}"
            + (a.Arrived < a.Promised ? $" ({a.Promised:N0} promis, il manquait des volontaires)" : ""))) + ".";

    /// <summary>« Route terminée : Première commune – Mine (Charbon), en service demain. » (5 décembre 2026)</summary>
    public static string RoadCompleted(GameView view, Demos.Domain.Map.RoadLink road) =>
        $"Route terminée : {RoadText.Link(view, road)}, en service demain.";

    /// <summary>Les entreprises privées que les lois interdisent, reprises par l'État sans indemnité.</summary>
    public static string NationalizedByLaw(GameView view, IReadOnlyList<Structure> buildings) =>
        $"Les lois interdisent ces entreprises privées : l'État les reprend sans indemnité ({string.Join(", ", buildings.Select(b => view.NameOf(b.Id)))}).";

    public static string SeasonStarted(GameView view) =>
        $"{WorldText.SeasonName(view.Season)} {view.Today.Year} : nouvelle saison (migrations et évolutions lentes).";

    /// <summary>Le bilan d'une année : trésor et habitants, et leur variation depuis le 1er janvier.</summary>
    public static string YearEnded(GameView view, int year, double treasuryAtStart, double residentsAtStart) =>
        $"Bilan de {year} : trésor {view.TreasuryBalance:N0} ({view.TreasuryBalance - treasuryAtStart:+#,0;−#,0;0}), "
        + $"{view.TotalResidents:N0} habitants ({view.TotalResidents - residentsAtStart:+#,0;−#,0;0}).";

    /// <summary>La ligne de la charte d'une commune dans sa fiche (BBCode), avec sa bulle d'aide.</summary>
    public static string Charter(Orientation? charter)
    {
        if (charter is not { } pole)
            return $"Charte de fondation : {SheetText.Muted("aucune (commune de départ)", "Seule une commune fondée par un camp de base a une charte : le pôle payé à sa fondation.")}";

        var opposite = pole.Opposite;
        var hint = $"Le pôle payé à la fondation de la commune. Dans les migrations, les classes {pole.Code} ({WorldText.PoleName(pole)}) "
            + $"comptent ses emplois libres ×{Migration.SamePoleAttraction:0.##} : elles y viennent plus volontiers ; les classes "
            + $"{opposite.Code} ({WorldText.PoleName(opposite)}) les comptent ×{Migration.OppositePoleAttraction:0.##}.";
        return $"{SheetText.Hint("Charte de fondation", hint)} : {SheetText.Chip(pole)} {pole.Code} — {WorldText.PoleName(pole)}";
    }
}
