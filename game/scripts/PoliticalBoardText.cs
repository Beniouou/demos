using System.Collections.Generic;
using System.Linq;
using System.Text;
using Demos.Application;
using Demos.Domain.Economy;

namespace Demos.Game;

/// <summary>
/// Les textes du tableau politique (menu Schéma de la nation, 17 décembre 2026) : titres, légende, bulles au survol et
/// fiche de l'élément choisi. Ils disent ce que les règles calculent, jamais quoi faire (Socle, « Retour au joueur »).
/// </summary>
public static class PoliticalBoardText
{
    public const string Nation = "Toute la nation";

    public const string Intro =
        "Les lois en vigueur, les groupes qui les jugent, les pôles qu'elles nourrissent, les bâtiments, les besoins et le budget. "
        + "Survolez un élément pour ne voir que ses liens ; un clic le garde choisi.";

    public const string Laws = "Lois en vigueur";
    public const string Groups = "Groupes (adhésion)";
    public const string Poles = "Pôles (légitimité)";
    public const string Needs = "Besoins";
    public const string Budget = "Budget de l'État";
    public const string Treasury = "Trésor";
    public const string NoLaw = "Aucune loi en vigueur.";
    public const string NoGroup = "Personne n'habite ici.";
    public const string NothingChosen = "Aucun élément choisi : survolez ou cliquez une loi, un groupe, un bâtiment, un pôle, un besoin ou un poste du budget.";
    public const string See = "Voir";

    public const string Legend =
        "La flèche va de ce qui agit vers ce qui en reçoit l'effet. vert : le groupe accepte la loi · rouge : il la rejette · "
        + "couleur du pôle : légitimité produite sur 30 jours · pointillés : le pôle paie la hausse d'un poste du budget · "
        + "trait sans flèche : part d'un besoin couverte pour le groupe (rouge sous 80 %, orange sous 100 % ; hors survol, seuls les manques ; « 2/3 » dans un besoin : 2 groupes en manquent sur 3) · "
        + "bleu : des membres du groupe travaillent dans les bâtiments · vert vers un besoin : ce que les bâtiments produisent pour lui · au survol, "
        + "clair : une loi vise les bâtiments · pointillés vers trésor ou caisses : leur propriétaire";

    public static string ScopeTooltip =>
        "Toute la nation, ou une seule commune : ses groupes, les lois qui s'y appliquent (et leur efficacité là), la légitimité que ses groupes produisent.";

    public static string Members(double members) => members >= 10_000 ? $"{members / 1000:N0} k" : $"{members:N0}";

    public static string Money(double amount) => System.Math.Abs(amount) >= 100_000 ? $"{amount / 1000:N0} k" : $"{amount:N0}";

    private static string Days(int days) => days <= 1 ? "le dernier jour" : $"les {days} derniers jours";

    /// <summary>Le court texte de la bulle, au survol d'un élément.</summary>
    public static string Tooltip(PoliticalBoardView board, string node, IReadOnlyDictionary<string, string> domains)
    {
        var text = new StringBuilder();
        if (board.Laws.FirstOrDefault(l => BoardNode.Law(l.Id) == node) is { } law)
        {
            text.AppendLine(law.Name);
            text.AppendLine($"{domains.GetValueOrDefault(law.Domain, law.Domain)} · votée au niveau : {law.StructureName}");
            if (law.Poles.Count > 0)
                text.AppendLine("Pôles : " + string.Join(", ", law.Poles.Select(WorldText.PoleName)));
            if (board.CommuneId is not null && law.Efficiency < 0.999)
                text.AppendLine($"Efficacité dans {board.CommuneName} : {law.Efficiency:P0}");
            var judged = board.LinksOf(node).Where(l => l.Kind == BoardLinkKind.LawGroup).ToList();
            text.Append(judged.Count == 0 ? "Aucun groupe ne la juge." : $"Jugée par {judged.Count} groupe(s), acceptée par {judged.Count(l => l.Share >= 0.5)}.");
        }
        else if (board.Groups.FirstOrDefault(g => BoardNode.Group(g.Name) == node) is { } group)
        {
            text.AppendLine(group.Name);
            text.AppendLine($"{Members(group.Members)} membres · rang {PopulationText.RankName(group.Rank)}"
                + (board.CommuneId is null ? $" · {group.Communes} commune(s)" : ""));
            text.AppendLine($"Adhésion aux lois : {group.Adhesion:P0} · besoins couverts : {group.NeedsSatisfaction:P0}");
            text.Append("Pôles voulus : " + string.Join(", ", group.Poles.Select(p => p.Code)));
        }
        else if (board.Poles.FirstOrDefault(p => BoardNode.Pole(p.Pole) == node) is { } pole)
        {
            text.AppendLine(WorldText.PoleName(pole.Pole) + $" ({pole.Pole.Code})");
            text.AppendLine($"Légitimité de la nation : {LegitimacyText.Amount(pole.Stock)}");
            text.Append($"Produite {Days(board.LedgerDays)}" + (board.CommuneId is null ? "" : $" dans {board.CommuneName}") + $" : {pole.Gained:N2}");
        }
        else if (board.Needs.FirstOrDefault(n => BoardNode.Need(n.NeedId) == node) is { } need)
        {
            text.AppendLine(FlowText.NeedName(need.NeedId));
            text.Append(NeedSummary(need));
            foreach (var link in board.LinksOf(node).Where(l => l.Kind == BoardLinkKind.GroupNeed).OrderBy(l => l.Share))
                text.Append($"\n{NameOf(board, link.From)} : {link.Share:P0}");
        }
        else if (board.Budget.FirstOrDefault(b => BoardNode.Budget(b.Item) == node) is { } line)
        {
            text.AppendLine(BudgetText.Name(line.Item));
            text.AppendLine($"Dépensé cette année : {line.Spent:N0} sur {line.Voted:N0}");
            text.Append($"Une hausse se paie en légitimité {line.Pole.Code}.");
        }
        else if (node == BoardNode.Treasury)
        {
            var treasury = board.Treasury;
            text.AppendLine($"Trésor de l'État : {treasury.Balance:N0}");
            text.Append($"Sur {Days(treasury.Days)} : +{treasury.In:N0} / −{treasury.Out:N0}");
            var owned = board.LinksOf(node).Count(l => l.Kind == BoardLinkKind.BuildingFund);
            if (owned > 0)
                text.Append($"\nPropriétaire de bâtiments dans {owned} catégorie(s)");
        }
        else if (node == BoardNode.CommuneFunds)
        {
            text.AppendLine($"{FundsLabel(board)} : {board.Treasury.CommuneFund:N0}");
            text.Append("Elles paient les salaires des bâtiments publics communaux et touchent leurs ventes.");
        }
        else if (board.Categories.FirstOrDefault(c => BoardNode.Category(c.Name) == node) is { } category)
        {
            CategoryTooltip(text, category);
        }
        else if (board.BuildingOf(node) is { } building)
        {
            BuildingTooltip(text, building);
        }
        return text.ToString();
    }

    /// <summary>La fiche de l'élément choisi (BBCode) : ce qui le relie au reste du tableau, chiffres compris.</summary>
    public static string Sheet(PoliticalBoardView board, string? node, IReadOnlyDictionary<string, string> domains)
    {
        if (node is null)
            return SheetText.Muted(NothingChosen);

        var text = new StringBuilder();
        string Name(string key) => NameOf(board, key);
        var links = board.LinksOf(node).ToList();

        if (board.Laws.FirstOrDefault(l => BoardNode.Law(l.Id) == node) is { } law)
        {
            text.Append($"[b]{SheetText.Escape(law.Name)}[/b]  {SheetText.Chips(law.Poles)}  "
                + SheetText.Muted($"{domains.GetValueOrDefault(law.Domain, law.Domain)} · {law.StructureName}"));
            if (board.CommuneId is not null)
                text.Append(SheetText.Muted($" · efficacité {law.Efficiency:P0}"));
            text.AppendLine();
            var judged = links.Where(l => l.Kind == BoardLinkKind.LawGroup).OrderByDescending(l => l.Share).ToList();
            AppendShares(text, "Acceptée par", judged.Where(l => l.Share >= 0.5).Select(l => (Name(l.To), l.Share)));
            AppendShares(text, "Rejetée par", judged.Where(l => l.Share < 0.5).Select(l => (Name(l.To), l.Share)), danger: true);
            AppendGains(text, $"Légitimité produite ({Days(board.LedgerDays)})", links.Where(l => l.Kind == BoardLinkKind.LawPole).Select(l => (Name(l.To), l.Value)));
        }
        else if (board.Groups.FirstOrDefault(g => BoardNode.Group(g.Name) == node) is { } group)
        {
            text.AppendLine($"[b]{SheetText.Escape(group.Name)}[/b]  {SheetText.Chips(group.Poles)}  "
                + SheetText.Muted($"{Members(group.Members)} membres · adhésion {group.Adhesion:P0} · besoins couverts {group.NeedsSatisfaction:P0}"));
            if (group.Needs.Count > 0)
                text.AppendLine("Besoins : " + string.Join(" · ", group.Needs.OrderBy(n => n.Value).Select(n => NeedShare(FlowText.NeedName(n.Key), n.Value))));
            var judged = links.Where(l => l.Kind == BoardLinkKind.LawGroup).OrderByDescending(l => l.Share).ToList();
            AppendShares(text, "Accepte", judged.Where(l => l.Share >= 0.5).Select(l => (Name(l.From), l.Share)));
            AppendShares(text, "Rejette", judged.Where(l => l.Share < 0.5).Select(l => (Name(l.From), l.Share)), danger: true);
            AppendGains(text, $"Légitimité produite ({Days(board.LedgerDays)})", links.Where(l => l.Kind == BoardLinkKind.GroupPole).Select(l => (Name(l.To), l.Value)));
        }
        else if (board.Poles.FirstOrDefault(p => BoardNode.Pole(p.Pole) == node) is { } pole)
        {
            var poleName = WorldText.PoleName(pole.Pole);
            poleName = poleName.Length > 0 ? char.ToUpperInvariant(poleName[0]) + poleName[1..] : poleName;
            text.AppendLine($"[b]{SheetText.Escape(poleName)}[/b]  {SheetText.Chips([pole.Pole])}  "
                + SheetText.Muted($"légitimité {LegitimacyText.Amount(pole.Stock)} · produite {Days(board.LedgerDays)} : {pole.Gained:N2} · le dernier jour : {pole.LastDay:N3}"));
            AppendGains(text, "Lois qui le nourrissent", links.Where(l => l.Kind == BoardLinkKind.LawPole).Select(l => (Name(l.From), l.Value)));
            AppendGains(text, "Groupes qui le nourrissent", links.Where(l => l.Kind == BoardLinkKind.GroupPole).Select(l => (Name(l.From), l.Value)));
            var items = links.Where(l => l.Kind == BoardLinkKind.BudgetPole).Select(l => Name(l.From)).ToList();
            if (items.Count > 0)
                text.AppendLine("Paie la hausse de : " + SheetText.Escape(string.Join(", ", items)));
        }
        else if (board.Needs.FirstOrDefault(n => BoardNode.Need(n.NeedId) == node) is { } need)
        {
            text.AppendLine($"[b]{SheetText.Escape(FlowText.NeedName(need.NeedId))}[/b]  " + SheetText.Muted(NeedSummary(need)));
            var shares = links.Where(l => l.Kind == BoardLinkKind.GroupNeed).OrderBy(l => l.Share).ToList();
            if (shares.Count > 0)
                text.AppendLine("Part couverte par groupe : " + string.Join(" · ", shares.Select(l => NeedShare(Name(l.From), l.Share))));
        }
        else if (board.Budget.FirstOrDefault(b => BoardNode.Budget(b.Item) == node) is { } line)
        {
            text.AppendLine($"[b]{SheetText.Escape(BudgetText.Name(line.Item))}[/b]  {SheetText.Chips([line.Pole])}  "
                + SheetText.Muted($"dépensé {line.Spent:N0} sur {line.Voted:N0} cette année"));
            text.AppendLine(SheetText.Escape($"Une hausse de ce poste au vote se paie en légitimité {WorldText.PoleName(line.Pole).ToLowerInvariant()} ({line.Pole.Code})."));
        }
        else if (node == BoardNode.Treasury)
        {
            var treasury = board.Treasury;
            text.AppendLine($"[b]Trésor de l'État[/b]  " + SheetText.Muted($"{treasury.Balance:N0} · {Days(treasury.Days)} : +{treasury.In:N0} / −{treasury.Out:N0}"));
            text.AppendLine(SheetText.Muted("Le détail par motif est dans la bulle du trésor, en haut de l'écran."));
            AppendOwned(text, links, Name);
        }
        else if (node == BoardNode.CommuneFunds)
        {
            text.AppendLine($"[b]{SheetText.Escape(FundsLabel(board))}[/b]  " + SheetText.Muted($"{board.Treasury.CommuneFund:N0}"));
            text.AppendLine(SheetText.Muted("Elles paient les salaires et les chantiers des bâtiments publics communaux et touchent leurs ventes."));
            AppendOwned(text, links, Name);
        }
        else if (board.Categories.FirstOrDefault(c => BoardNode.Category(c.Name) == node) is { } category)
        {
            CategorySheet(text, board, category, links, Name);
        }
        else if (board.BuildingOf(node) is { } building)
        {
            BuildingSheet(text, building, links, Name);
        }
        return text.ToString().TrimEnd();
    }

    /// <summary>Combien de groupes ont ce besoin et combien en manquent (pas de moyenne de la population).</summary>
    public static string NeedSummary(BoardNeedView need) =>
        $"Le besoin de {need.Groups} groupe(s)" + (need.Short > 0 ? $", dont {need.Short} en manque (couvert sous 100 %)" : ", tous couverts");

    /// <summary>« 2/3 », dans la case d'un besoin : les groupes qui en manquent sur ceux qui l'ont.</summary>
    public static string ShortCount(BoardNeedView need) => $"{need.Short}/{need.Groups}";

    /// <summary>Un nom et une part couverte, en rouge sous le seuil des alertes de faim (BBCode).</summary>
    private static string NeedShare(string name, double share)
    {
        var text = SheetText.Escape($"{name} {share:P0}");
        return share < NationStatus.HungerThreshold ? $"[color=#{UiTheme.Danger.ToHtml(false)}]{text}[/color]" : text;
    }

    private static void AppendShares(StringBuilder text, string title, IEnumerable<(string Name, double Share)> items, bool danger = false)
    {
        var list = items.ToList();
        if (list.Count == 0)
            return;
        var head = danger ? $"[color=#{UiTheme.Danger.ToHtml(false)}]{title}[/color]" : title;
        text.AppendLine($"{head} : " + SheetText.Escape(string.Join(" · ", list.Select(i => $"{i.Name} ({i.Share:P0})"))));
    }

    private static void AppendGains(StringBuilder text, string title, IEnumerable<(string Name, double Value)> items)
    {
        var list = items.OrderByDescending(i => i.Value).ToList();
        if (list.Count == 0)
            return;
        text.AppendLine($"{title} : " + SheetText.Escape(string.Join(" · ", list.Select(i => $"{i.Name} {i.Value:N2}"))));
    }

    /// <summary>Le nom d'un élément du tableau, d'après sa clé.</summary>
    public static string NameOf(PoliticalBoardView board, string node)
    {
        if (board.Laws.FirstOrDefault(l => BoardNode.Law(l.Id) == node) is { } law)
            return law.Name;
        if (board.Groups.FirstOrDefault(g => BoardNode.Group(g.Name) == node) is { } group)
            return group.Name;
        if (board.Poles.FirstOrDefault(p => BoardNode.Pole(p.Pole) == node) is { } pole)
            return pole.Pole.Code;
        if (board.Needs.FirstOrDefault(n => BoardNode.Need(n.NeedId) == node) is { } need)
            return FlowText.NeedName(need.NeedId);
        if (board.Budget.FirstOrDefault(b => BoardNode.Budget(b.Item) == node) is { } line)
            return BudgetText.Name(line.Item);
        if (board.Categories.FirstOrDefault(c => BoardNode.Category(c.Name) == node) is { } category)
            return category.Name;
        if (board.BuildingOf(node) is { } building)
            return building.Name;
        return node switch
        {
            BoardNode.Treasury => Treasury,
            BoardNode.CommuneFunds => FundsLabel(board),
            _ => node,
        };
    }

    private static void AppendOwned(StringBuilder text, List<BoardLinkView> links, System.Func<string, string> name)
    {
        var owned = links.Where(l => l.Kind == BoardLinkKind.BuildingFund).OrderByDescending(l => l.Value).ToList();
        if (owned.Count > 0)
            text.AppendLine("Bâtiments possédés (travailleurs) : " + SheetText.Escape(string.Join(" · ", owned.Select(l => $"{name(l.From)} {l.Value:N0}"))));
    }

    /// <summary>Le menu et l'onglet que « Voir » ouvre pour un élément.</summary>
    public static (string Menu, string Tab)? Destination(string node) => node.Split(':')[0] switch
    {
        "loi" => (MainMenu.PoliticsMenu, "Code civil"),
        "groupe" => (MainMenu.SocietyMenu, "Groupes et attentes"),
        "pole" => (MainMenu.PoliticsMenu, MainMenu.NationLegitimacyPage),
        "besoin" => (MainMenu.SocietyMenu, "Besoins"),
        "budget" or BoardNode.Treasury or BoardNode.CommuneFunds => ("Économie", "Budget"),
        "categorie" or "batiment" => (MainMenu.EconomyMenu, "Unités de production"),
        _ => null,
    };

    public static string PoleLabel(BoardPoleView pole) => $"{pole.Pole.Code}  {LegitimacyText.Amount(pole.Stock)}";

    public static string BudgetLabel(BoardBudgetView line) => $"{Money(line.Spent)} / {Money(line.Voted)}";


    // --- Bâtiments (17 décembre 2026) ---

    public const string Buildings = "Bâtiments (par catégorie)";
    public const string MenuTooltip = "Choisir un bâtiment de la catégorie : ses liens prennent la place de ceux de la catégorie.";

    public static string AllBuildings(BoardCategoryView category) => $"Tous ({category.Buildings.Count})";

    public static string BuildingItem(BoardBuildingView building, bool withCommune) =>
        building.Name
        + (building.DaysLeft is { } days ? $" (chantier, {days} j)" : "")
        + (withCommune && building.CommuneName is { } commune ? $" · {commune}" : "");

    public static string CategoryLabel(BoardCategoryView category) => $"{category.Name} ×{category.Buildings.Count}";

    public static string FundsLabel(PoliticalBoardView board) =>
        board.CommuneName is { } name ? $"Caisse de {name}" : "Caisses des communes";

    public static string OwnerName(BoardOwner owner) => owner switch
    {
        BoardOwner.State => "État",
        BoardOwner.Commune => "commune",
        BoardOwner.Private => "privé",
        _ => "SCOP",
    };

    private static string Jobs(double workers, int jobs) => $"{workers:N0} travailleurs / {jobs:N0} emplois";

    private static string Owners(IEnumerable<BoardBuildingView> buildings) =>
        string.Join(" · ", buildings.GroupBy(b => b.Owner).OrderBy(g => g.Key).Select(g => $"{OwnerName(g.Key)} {g.Count()}"));

    private static void CategoryTooltip(StringBuilder text, BoardCategoryView category)
    {
        text.AppendLine($"{category.Name} : {category.Buildings.Count} bâtiment(s)");
        if (category.Jobs > 0)
            text.AppendLine(Jobs(category.Workers, category.Jobs));
        text.Append("Propriétaires : " + Owners(category.Buildings));
    }

    private static void BuildingTooltip(StringBuilder text, BoardBuildingView building)
    {
        text.AppendLine(building.Name);
        text.AppendLine($"{building.Category} · {OwnerName(building.Owner)}" + (building.CommuneName is { } commune ? $" · {commune}" : ""));
        if (building.DaysLeft is { } days)
            text.Append($"Chantier en cours : {days} jour(s) restant(s)");
        else if (building.Jobs > 0)
            text.Append(Jobs(building.Workers, building.Jobs));
        else if (building.HousingPlaces > 0)
            text.Append($"{building.HousingPlaces:N0} places de logement");
    }

    private static void CategorySheet(StringBuilder text, PoliticalBoardView board, BoardCategoryView category, List<BoardLinkView> links, System.Func<string, string> name)
    {
        text.AppendLine($"[b]{SheetText.Escape(category.Name)}[/b]  "
            + SheetText.Muted($"{category.Buildings.Count} bâtiment(s)" + (category.Jobs > 0 ? " · " + Jobs(category.Workers, category.Jobs) : "")
                + " · propriétaires : " + Owners(category.Buildings)));
        BuildingLinks(text, links, name, perLaw: "bâtiment(s)");
    }

    private static void BuildingSheet(StringBuilder text, BoardBuildingView building, List<BoardLinkView> links, System.Func<string, string> name)
    {
        var facts = new List<string> { building.Category, OwnerName(building.Owner) };
        if (building.CommuneName is { } commune)
            facts.Add(commune);
        if (building.DaysLeft is { } days)
            facts.Add($"chantier, {days} jour(s) restant(s)");
        else if (building.Jobs > 0)
            facts.Add(Jobs(building.Workers, building.Jobs));
        if (building.HousingPlaces > 0)
            facts.Add($"{building.HousingPlaces:N0} places de logement");
        text.AppendLine($"[b]{SheetText.Escape(building.Name)}[/b]  " + SheetText.Muted(string.Join(" · ", facts)));
        if (building.ProductName is { } product && building.DaysLeft is null)
            text.AppendLine(SheetText.Escape($"Produit : {product} ({building.Produced:N1} le dernier jour)"
                + (building.NeedId is { } need ? $", pour le besoin {FlowText.NeedName(need)}" : "")));
        BuildingLinks(text, links.Where(l => l.Kind != BoardLinkKind.BuildingNeed).ToList(), name, perLaw: "brique(s)");
    }

    private static void BuildingLinks(StringBuilder text, List<BoardLinkView> links, System.Func<string, string> name, string perLaw)
    {
        var workers = links.Where(l => l.Kind == BoardLinkKind.GroupBuilding).OrderByDescending(l => l.Value).ToList();
        if (workers.Count > 0)
            text.AppendLine("Y travaillent : " + SheetText.Escape(string.Join(" · ", workers.Select(l => $"{name(l.From)} {l.Value:N0}"))));
        var needs = links.Where(l => l.Kind == BoardLinkKind.BuildingNeed).ToList();
        if (needs.Count > 0)
            text.AppendLine("Produit pour : " + SheetText.Escape(string.Join(" · ", needs.Select(l => $"{name(l.To)} ({l.Value:N1} le dernier jour)"))));
        var laws = links.Where(l => l.Kind == BoardLinkKind.LawBuilding).OrderByDescending(l => l.Value).ToList();
        if (laws.Count > 0)
            text.AppendLine("Lois qui le visent : " + SheetText.Escape(string.Join(" · ", laws.Select(l => $"{name(l.From)} ({l.Value:N0} {perLaw})"))));
    }


    // --- Cercle et zoom (17 décembre 2026) ---

    public const string Economy = "Économie";
    public const string Circle = "Cercle";
    public const string Columns = "Colonnes";
    public const string ZoomButton = "Zoom";
    public const string ZoomTooltip = "L'élément choisi au centre, ses voisins autour avec le chiffre de leur lien ; un clic sur un voisin le met au centre.";
    public const string LayoutTooltip = "Cercle : un secteur par sorte d'élément, les liens en cordes. Colonnes : les lois, les groupes et les bâtiments, les pôles et les besoins, le budget.";
    public const string ZoomHint = "Choisissez un élément d'un clic (en cercle ou en colonnes), puis revenez au zoom : il sera au centre.";
    public const string NoLink = "aucun lien";
    public const string BuildingMenuTooltip = "Choisir un bâtiment de la catégorie choisie : ses liens prennent la place de ceux de la catégorie.";

    /// <summary>Le chiffre d'un lien, dans une case du zoom.</summary>
    public static string LinkFigure(BoardLinkView link) => link.Kind switch
    {
        BoardLinkKind.LawGroup => $"accepte {link.Share:P0}",
        BoardLinkKind.GroupNeed => $"couvert {link.Share:P0}",
        BoardLinkKind.LawPole or BoardLinkKind.GroupPole => $"légitimité {link.Value:N2}",
        BoardLinkKind.BudgetPole => $"enveloppe {Money(link.Value)}",
        BoardLinkKind.GroupBuilding => $"{link.Value:N0} y travaillent",
        BoardLinkKind.BuildingNeed => $"{link.Value:N1} produits",
        BoardLinkKind.BuildingFund => $"{link.Value:N0} travailleurs",
        _ => $"vise {link.Value:N0}",
    };

    public static string ShortBudgetName(BudgetItem item) => item switch
    {
        BudgetItem.Grants => "Dotations",
        BudgetItem.Supplements => "Rallonges",
        _ => BudgetText.Name(item),
    };
}
