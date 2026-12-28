using System.Collections.Generic;
using System.Linq;
using Demos.Application;
using Demos.Domain.Population;
using Orientation = Demos.Domain.Politics.Orientation;

namespace Demos.Game;

/// <summary>Où mène un clic sur une alerte ou une ligne du suivi.</summary>
public enum StatusLinkKind
{
    /// <summary>Un onglet du menu Communes, sur la commune <see cref="StatusLink.Id"/>.</summary>
    CommuneTab,
    /// <summary>Un onglet d'un menu (<see cref="StatusLink.Menu"/>, <see cref="StatusLink.Tab"/>).</summary>
    MenuTab,
    /// <summary>Économie → Unités de production sur un bâtiment.</summary>
    Building,
    /// <summary>Un chantier : la carte se centre sur lui et le fait pulser.</summary>
    Site,
}

public sealed record StatusLink(StatusLinkKind Kind, string? Id = null, string? Menu = null, string? Tab = null);

/// <summary>Les sortes d'alertes, dans l'ordre des logos (un logo par sorte, avec le nombre de cas ; 16 décembre 2026 ; chômage et besoin en creux le 22 décembre 2026 ; terre usée le 28 décembre 2026).</summary>
public enum AlertKind { Hunger, Unemployment, NeedDip, EmptyTreasury, EmptyFund, BlockedLine, WornLand, PoleDebt, PromiseGauge }

/// <summary>Une alerte : un problème en cours, qui reste tant qu'il dure (sa clé le suit d'un relevé à l'autre).</summary>
/// <param name="Pole">Pour une dette : le pôle (son insigne sert de logo).</param>
public sealed record NationAlert(AlertKind Kind, string Key, string Text, string Tooltip, StatusLink Link, Orientation? Pole = null);

/// <summary>Les sections de la liste du suivi, dans leur ordre (communes épinglées en tête, 17 décembre 2026).</summary>
public enum TrackedSection { PinnedCommunes, Construction, Laws, Budget, BlockedLines, Deadlines }

/// <summary>Une ligne de la liste du suivi.</summary>
public sealed record TrackedItem(TrackedSection Section, string Text, string Tooltip, StatusLink? Link, double? Progress = null);

/// <summary>
/// L'état de la nation (décidé le 16 décembre 2026, Socle, « Lecture de la nation ») : les alertes (logos en haut à droite de la
/// carte) et les lignes de la liste du suivi, lues dans la vue. Elles disent ce qui se passe, jamais quoi faire.
/// Aucune règle du jeu ici : les seuils sont des seuils d'affichage.
/// </summary>
public static class NationStatus
{
    /// <summary>Le besoin « Se nourrir » (identifiant de <c>besoins.json</c>).</summary>
    public const string FoodNeed = "Food";

    /// <summary>Sous cette part couverte du besoin « Se nourrir », une commune a faim (proposition, 16 décembre 2026).</summary>
    public const double HungerThreshold = 0.8;

    /// <summary>
    /// Les alertes retenues le 16 décembre 2026 : faim dans une commune, caisse de commune à zéro, ligne bloquée, pôle en
    /// dette, jauge de La Promesse sous le seuil.
    /// </summary>
    public static IReadOnlyList<NationAlert> Alerts(GameView view)
    {
        var alerts = new List<NationAlert>();
        var communes = view.Communes();

        foreach (var commune in communes)
        {
            var stats = PopulationStats.Of([commune]);
            if (stats.Members > 0 && stats.NeedCells.TryGetValue((FoodNeed, null), out var food) && food.Coverage < HungerThreshold)
                alerts.Add(new NationAlert(AlertKind.Hunger, $"faim:{commune.Id}", StatusText.Hunger(commune.Name, food.Coverage),
                    StatusText.HungerTooltip(commune.Name, food, HungerThreshold),
                    new StatusLink(StatusLinkKind.CommuneTab, commune.Id, Tab: "Habitants")));
        }

        // Le chômage au-dessus du seuil de la règle et les besoins en creux (22 décembre 2026, Socle, « Données affichées, Société »).
        foreach (var unemployment in SocietyAlerts.Unemployment(view))
            alerts.Add(new NationAlert(AlertKind.Unemployment, $"chomage:{unemployment.CommuneId}",
                StatusText.Unemployment(unemployment.CommuneName, unemployment.Rate),
                StatusText.UnemploymentTooltip(unemployment.CommuneName, unemployment.Rate, ClassTransitions.UnemploymentThreshold),
                new StatusLink(StatusLinkKind.CommuneTab, unemployment.CommuneId, Tab: "Habitants")));
        var hungry = alerts.Where(a => a.Kind == AlertKind.Hunger).Select(a => a.Link.Id).ToHashSet();
        foreach (var dip in SocietyAlerts.NeedDips(view, (communeId, need) => need == FoodNeed && hungry.Contains(communeId)))
            alerts.Add(new NationAlert(AlertKind.NeedDip, $"creux:{dip.CommuneId}:{dip.NeedId}",
                StatusText.NeedDip(dip.CommuneName, dip.NeedId, dip.Month.Average),
                StatusText.NeedDipTooltip(dip.CommuneName, dip.NeedId, dip.Month, SocietyAlerts.NeedDipThreshold),
                new StatusLink(StatusLinkKind.MenuTab, Menu: MainMenu.SocietyMenu, Tab: "Besoins")));

        foreach (var commune in view.CommuneNames())
        {
            var fund = view.CommuneFundOf(commune.Id);
            if (fund <= 0)
                alerts.Add(new NationAlert(AlertKind.EmptyFund, $"caisse:{commune.Id}", StatusText.EmptyFund(commune.Name, fund), StatusText.EmptyFundTooltip,
                    new StatusLink(StatusLinkKind.MenuTab, Menu: MainMenu.EconomyMenu, Tab: "Budget")));
        }

        // Le trésor vide (26 décembre 2026) : la barre du haut ne le montre plus quand elle est sur une commune.
        if (view.TreasuryBalance <= 0)
            alerts.Add(new NationAlert(AlertKind.EmptyTreasury, "tresor", StatusText.EmptyTreasury(view.TreasuryBalance), StatusText.EmptyTreasuryTooltip,
                new StatusLink(StatusLinkKind.MenuTab, Menu: MainMenu.EconomyMenu, Tab: "Budget")));

        foreach (var line in view.SupplyLines().Where(l => l.MissingLogistics))
            alerts.Add(new NationAlert(AlertKind.BlockedLine, $"ligne:{line.Id}", StatusText.BlockedLine(line), StatusText.BlockedLineTooltip(line),
                new StatusLink(StatusLinkKind.Building, line.ClientId)));

        // Les terres usées (28 décembre 2026) : à 80 %, puis « très usée » à 60 % (réglages).
        var worn = view.LandAlertThresholds;
        foreach (var land in view.Lands().Where(l => l.State <= worn.Worn).OrderBy(l => l.State))
            alerts.Add(new NationAlert(AlertKind.WornLand, $"terre:{land.BuildingId}", LandText.Alert(land, worn.VeryWorn), LandText.AlertTooltip(land, worn),
                new StatusLink(StatusLinkKind.Building, land.BuildingId)));

        foreach (var pole in Orientation.All)
        {
            var stock = view.LegitimacyOf(pole);
            if (stock < 0)
                alerts.Add(new NationAlert(AlertKind.PoleDebt, $"dette:{pole.Code}", StatusText.PoleInDebt(pole, stock), StatusText.PoleInDebtTooltip,
                    new StatusLink(StatusLinkKind.MenuTab, Menu: MainMenu.PoliticsMenu, Tab: MainMenu.NationLegitimacyPage), pole));
        }

        if (view.Promise() is { Torn: false } promise && promise.Gauge < promise.RuptureThreshold)
            alerts.Add(new NationAlert(AlertKind.PromiseGauge, "jauge", StatusText.GaugeBelow(promise.Gauge, promise.RuptureThreshold),
                StatusText.GaugeBelowTooltip(promise.MonthsBelowThreshold, promise.RuptureMonths),
                new StatusLink(StatusLinkKind.MenuTab, Menu: MainMenu.PoliticsMenu, Tab: "La Promesse")));

        return alerts;
    }

    /// <summary>
    /// La liste du suivi : communes épinglées (17 décembre 2026), chantiers, lois votées en attente du 1er du mois, budget voté,
    /// lignes bloquées, échéances.
    /// </summary>
    public static IReadOnlyList<TrackedItem> Tracked(GameView view, CommunePins? pins = null)
    {
        var items = new List<TrackedItem>();
        if (pins is { Ids.Count: > 0 })
        {
            var pinned = view.Communes().Where(c => pins.IsPinned(c.Id)).ToList();
            foreach (var row in CommuneComparison.Rows(pinned, pins, (_, _) => null, [])
                         .OrderBy(r => pins.Ids.ToList().IndexOf(r.Id)))
                items.Add(new TrackedItem(TrackedSection.PinnedCommunes, ComparisonText.Pinned(row), ComparisonText.PinnedTooltip(row),
                    new StatusLink(StatusLinkKind.CommuneTab, row.Id, Tab: "Habitants")));
        }
        var communeNames = view.CommuneNames().ToDictionary(c => c.Id, c => c.Name);
        var nextMonth = new System.DateOnly(view.Today.Year, view.Today.Month, 1).AddMonths(1);

        foreach (var site in view.ConstructionSites().OrderBy(s => s.DaysLeft))
        {
            var commune = site.CommuneId is { } id ? communeNames.GetValueOrDefault(id) : null;
            items.Add(new TrackedItem(TrackedSection.Construction, StatusText.Site(site), StatusText.SiteTooltip(site, commune),
                new StatusLink(StatusLinkKind.Site, site.BuildingId), site.Progress));
        }

        foreach (var law in view.VotedLawChanges())
            items.Add(new TrackedItem(TrackedSection.Laws, StatusText.VotedLaw(law), StatusText.EntersInForce(nextMonth),
                new StatusLink(StatusLinkKind.MenuTab, Menu: MainMenu.PoliticsMenu, Tab: "Éditeur de lois")));

        var budget = view.Budget();
        if (budget.Pending is not null)
            items.Add(new TrackedItem(TrackedSection.Budget, StatusText.PendingBudget, StatusText.EntersInForce(nextMonth),
                new StatusLink(StatusLinkKind.MenuTab, Menu: MainMenu.EconomyMenu, Tab: "Budget")));

        foreach (var line in view.SupplyLines().Where(l => l.MissingLogistics))
            items.Add(new TrackedItem(TrackedSection.BlockedLines, StatusText.BlockedLineShort(line), StatusText.BlockedLineTooltip(line),
                new StatusLink(StatusLinkKind.Building, line.ClientId)));

        // Les échéances : ce que le calendrier apporte (1er du mois, bilan de l'année), les aides qui finissent, la jauge.
        if (view.VotedLawChanges().Count > 0 || budget.Pending is not null)
            items.Add(new TrackedItem(TrackedSection.Deadlines, StatusText.MonthStart(nextMonth, view.Today), StatusText.MonthStartTooltip, null));
        var newYear = new System.DateOnly(view.Today.Year + 1, 1, 1);
        items.Add(new TrackedItem(TrackedSection.Deadlines, StatusText.YearReview(newYear, view.Today), StatusText.YearReviewTooltip, null));
        foreach (var commune in budget.Communes)
        {
            if (commune.Supplement is { } supplement)
                items.Add(new TrackedItem(TrackedSection.Deadlines, StatusText.SupplementEnds(commune.Name, supplement.MonthsLeft), StatusText.SupplementTooltip,
                    new StatusLink(StatusLinkKind.MenuTab, Menu: MainMenu.EconomyMenu, Tab: "Budget")));
            if (commune.Loan is { } loan)
                items.Add(new TrackedItem(TrackedSection.Deadlines, StatusText.LoanOwed(commune.Name, loan.Owed), StatusText.LoanTooltip(loan),
                    new StatusLink(StatusLinkKind.MenuTab, Menu: MainMenu.EconomyMenu, Tab: "Budget")));
        }
        if (view.Promise() is { Torn: false, MonthsBelowThreshold: > 0 } promise)
            items.Add(new TrackedItem(TrackedSection.Deadlines, StatusText.PactCountdown(promise.RuptureMonths - promise.MonthsBelowThreshold),
                StatusText.GaugeBelowTooltip(promise.MonthsBelowThreshold, promise.RuptureMonths),
                new StatusLink(StatusLinkKind.MenuTab, Menu: MainMenu.PoliticsMenu, Tab: "La Promesse")));

        return items;
    }
}
