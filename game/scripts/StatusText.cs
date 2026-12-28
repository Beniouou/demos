using Demos.Application;
using Demos.Domain.Economy;
using Demos.Domain.Population;
using Orientation = Demos.Domain.Politics.Orientation;

namespace Demos.Game;

/// <summary>
/// Les textes de l'état de la nation (décidé le 16 décembre 2026, Socle, « Lecture de la nation ») : logos d'alerte,
/// liste du suivi, modes de carte. Ils disent ce qui se passe, jamais quoi faire. Aucun calcul du jeu ici.
/// </summary>
public static class StatusText
{
    // ---- Alertes (onglet du coin de la carte, 17 décembre 2026) ---------------------------------------------------------

    /// <summary>Une ligne de la bulle de l'onglet Alertes : « Faim dans 3 communes ».</summary>
    public static string KindSummary(AlertKind kind, int count) => kind switch
    {
        AlertKind.Hunger => $"Faim dans {Communes(count)}",
        AlertKind.Unemployment => $"Chômage élevé dans {Communes(count)}",
        AlertKind.NeedDip => count > 1 ? $"{count} besoins en creux ce mois-ci" : "Un besoin en creux ce mois-ci",
        AlertKind.EmptyTreasury => "Trésor vide",
        AlertKind.EmptyFund => count > 1 ? $"Caisse vide dans {Communes(count)}" : "Caisse vide dans une commune",
        AlertKind.BlockedLine => count > 1 ? $"{count} lignes d'approvisionnement bloquées" : "Une ligne d'approvisionnement bloquée",
        AlertKind.WornLand => count > 1 ? $"{count} terres usées" : "Une terre usée",
        AlertKind.PoleDebt => count > 1 ? $"{count} pôles en dette" : "Un pôle en dette",
        _ => "Jauge de La Promesse sous le seuil",
    };

    /// <summary>Le titre d'une sorte d'alerte dans l'onglet Alertes.</summary>
    public static string KindTitle(AlertKind kind) => kind switch
    {
        AlertKind.Hunger => "Faim",
        AlertKind.Unemployment => "Chômage",
        AlertKind.NeedDip => "Besoins en creux",
        AlertKind.EmptyTreasury => "Trésor vide",
        AlertKind.EmptyFund => "Caisses vides",
        AlertKind.BlockedLine => "Lignes bloquées",
        AlertKind.WornLand => "Terres usées",
        AlertKind.PoleDebt => "Pôles en dette",
        _ => "La Promesse",
    };

    /// <summary>Le signe provisoire de la jauge de La Promesse, tant que le menu La Promesse n'a pas d'icône.</summary>
    public const string PromiseGlyph = "§";

    public const string AlertOpen = "Voir";

    private static string Communes(int count) => count > 1 ? $"{count} communes" : "une commune";

    /// <summary>« Faim à Première commune : 62 % ».</summary>
    public static string Hunger(string commune, double coverage) => $"Faim à {commune} : {coverage:P0}";

    public static string HungerTooltip(string commune, NeedRecord food, double threshold) =>
        $"À {commune}, le besoin « Se nourrir » n'est couvert qu'à {food.Coverage:P0} en moyenne (alerte sous {threshold:P0}).\n"
        + $"Faute d'argent : {food.MoneyShortfall:P0} ; faute de produits au marché : {food.SupplyShortage:P0}.";

    /// <summary>« Chômage à Première commune : 24 % » (22 décembre 2026).</summary>
    public static string Unemployment(string commune, double rate) => $"Chômage à {commune} : {RateText.Percent(rate)}";

    public static string UnemploymentTooltip(string commune, double rate, double threshold) =>
        $"À {commune}, {RateText.Percent(rate)} des membres des groupes sont sans emploi (alerte au-dessus de {RateText.Percent(threshold)}).\n"
        + $"C'est le seuil de la règle : au-delà de {RateText.Percent(threshold)} de chômeurs dans un groupe, une partie d'entre eux descend d'un rang chaque saison.";

    /// <summary>« Se distraire en creux à Première commune : 72 % ce mois-ci » (22 décembre 2026).</summary>
    public static string NeedDip(string commune, string needId, double average) =>
        $"{FlowText.NeedName(needId)} en creux à {commune} : {average:P0} ce mois-ci";

    public static string NeedDipTooltip(string commune, string needId, NeedMonthView month, double threshold) =>
        $"À {commune}, « {FlowText.NeedName(needId)} » n'est couvert qu'à {month.Average:P0} en moyenne depuis le 1er du mois "
        + $"({month.Days} jour{(month.Days > 1 ? "s" : "")} ; plus bas {month.Lowest:P0}). Alerte sous {threshold:P0} (proposition).\n"
        + "C'est la moyenne du mois que compte la règle de l'Athanor.";

    /// <summary>« Caisse de Première commune vide : −120 ».</summary>
    public static string EmptyTreasury(double balance) => $"Trésor de l'État vide : {balance:N0}";

    public const string EmptyTreasuryTooltip =
        "Le trésor de l'État est à zéro ou en dessous : une dépense de l'État ne se fait que s'il peut la payer.";

    public static string EmptyFund(string commune, double fund) => $"Caisse de {commune} vide : {fund:N0}";

    public const string EmptyFundTooltip =
        "La caisse de la commune est à zéro ou en dessous : ses bâtiments publics ne paient plus leurs salaires ni leurs chantiers.";

    /// <summary>« Ligne bloquée : Ferme (Blé) → Moulin ».</summary>
    public static string BlockedLine(SupplyLineView line) => $"Ligne bloquée : {line.SupplierName} → {line.ClientName}";

    public static string BlockedLineShort(SupplyLineView line) => $"{line.ProductName} : {line.SupplierName} → {line.ClientName}";

    public static string BlockedLineTooltip(SupplyLineView line) =>
        $"La ligne de {line.ProductName} de {line.SupplierName} ({line.SupplierCommune}) à {line.ClientName} ({line.ClientCommune}) "
        + "ne livre pas : aucune des deux communes n'a de bâtiment logistique.";

    /// <summary>« Pôle CO en dette : −12 ».</summary>
    public static string PoleInDebt(Orientation pole, double stock) => $"Pôle {pole.Code} en dette : {stock:N0}";

    public const string PoleInDebtTooltip =
        "La légitimité de ce pôle est sous zéro (vote à crédit) : il ne paie plus rien d'autre tant qu'elle n'est pas remontée.";

    /// <summary>« Jauge de La Promesse sous le seuil : 0,32 ».</summary>
    public static string GaugeBelow(double gauge, double threshold) => $"Jauge sous le seuil : {gauge:0.00} (seuil {threshold:0.0#})";

    public static string GaugeBelowTooltip(int monthsBelow, int ruptureMonths) =>
        $"La jauge de La Promesse est sous son seuil depuis {monthsBelow} mois ; le pacte se déchire après {ruptureMonths} mois de suite.";

    // ---- Liste du suivi -----------------------------------------------------------------------------------------------

    /// <summary>L'onglet du suivi, à côté de l'onglet Alertes (17 décembre 2026).</summary>
    public const string TrackerTab = "Suivi";
    public const string TrackerTabTooltip = "Chantiers, lois votées, budget, lignes bloquées, échéances";
    public const string TrackerFoldTooltip = "Replier ou déplier le panneau";
    /// <summary>La flèche du bouton quand le panneau est déplié (un clic le replie vers le haut).</summary>
    public const string TrackerFolded = "▴";
    /// <summary>La flèche du bouton quand le panneau est replié (un clic le déroule vers le bas).</summary>
    public const string TrackerUnfolded = "▾";
    public const string TrackerEmpty = "Rien en cours.";

    public static string Section(TrackedSection section) => section switch
    {
        TrackedSection.PinnedCommunes => "Communes épinglées",
        TrackedSection.Construction => "Chantiers",
        TrackedSection.Laws => "Lois votées, en attente",
        TrackedSection.Budget => "Budget voté",
        TrackedSection.BlockedLines => "Lignes bloquées",
        _ => "Échéances",
    };

    /// <summary>« Scierie : 12 j ».</summary>
    public static string Site(ConstructionSiteView site) => $"{site.Name} : {Days(site.DaysLeft)}";

    public static string SiteTooltip(ConstructionSiteView site, string? commune) =>
        $"{site.Name}{(commune is null ? "" : $" ({commune})")} : {site.Progress:P0} des travaux faits, {Days(site.DaysLeft)} restant"
        + $"{(site.DaysLeft > 1 ? "s" : "")}.\nUn clic centre la carte sur le chantier.";

    /// <summary>« Loi X (amendement) ».</summary>
    public static string VotedLaw(LawDraftView law) => law.Kind switch
    {
        Demos.Domain.Politics.LawChangeKind.Amend => $"{law.Law.Name} (amendée)",
        Demos.Domain.Politics.LawChangeKind.Repeal => $"{law.Law.Name} (abrogée)",
        _ => law.Law.Name,
    };

    public const string PendingBudget = "Nouveau budget de l'État";

    /// <summary>« Entre en vigueur le 1er mars 1901. »</summary>
    public static string EntersInForce(System.DateOnly date) => $"Entre en vigueur le 1er {ReviewText.Month(date)}.";

    /// <summary>« 1er mars : lois et budget (dans 12 j) ».</summary>
    public static string MonthStart(System.DateOnly date, System.DateOnly today) =>
        $"1er {ReviewText.Month(date)} : entrée en vigueur ({In(date, today)})";

    public const string MonthStartTooltip = "Les lois votées et le budget voté entrent en vigueur le 1er du mois ; le jeu se met en pause.";

    public static string YearReview(System.DateOnly date, System.DateOnly today) => $"Bilan de l'an {date.Year - 1} ({In(date, today)})";

    public const string YearReviewTooltip = "Le 1er janvier, le jeu se met en pause et montre le bilan de l'année.";

    public static string SupplementEnds(string commune, int monthsLeft) =>
        $"Rallonge de {commune} : {monthsLeft} mois";

    public const string SupplementTooltip = "La rallonge de dotation de cette commune : les mois qu'il lui reste.";

    public static string LoanOwed(string commune, double owed) => $"Prêt de {commune} : {owed:N0} dus";

    public static string LoanTooltip(CommuneLoan loan) =>
        $"Prêt de {loan.Principal:N0} sur {loan.Months} mois à {loan.AnnualRate:P1} par an : {loan.MonthlyPayment:N0} par mois, {loan.Owed:N0} encore dus.";

    public static string PactCountdown(int monthsLeft) =>
        monthsLeft <= 0 ? "Le pacte se déchire ce mois-ci" : $"Pacte : déchiré dans {monthsLeft} mois sous le seuil";

    private static string Days(int days) => $"{days} j";

    private static string In(System.DateOnly date, System.DateOnly today)
    {
        var days = date.DayNumber - today.DayNumber;
        return days <= 1 ? "demain" : $"dans {days} j";
    }

    // ---- Modes de carte -----------------------------------------------------------------------------------------------

    public const string ModeBarTooltip = "Un mode de carte colore chaque commune selon un chiffre ; « Monde » revient à la carte seule.";
}
