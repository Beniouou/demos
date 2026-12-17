using System.Collections.Generic;
using System.Linq;
using System.Text;
using Demos.Application;
using Demos.Domain.Economy;

namespace Demos.Game;

/// <summary>
/// Les textes du tableau politique (Lois → Tableau politique, 17 décembre 2026) : titres, légende, bulles au survol et
/// fiche de l'élément choisi. Ils disent ce que les règles calculent, jamais quoi faire (Socle, « Retour au joueur »).
/// </summary>
public static class PoliticalBoardText
{
    public const string Nation = "Toute la nation";

    public const string Intro =
        "Les lois en vigueur, les groupes qui les jugent, les pôles qu'elles nourrissent, les besoins et le budget. "
        + "Survolez un élément pour ne voir que ses liens ; un clic le garde choisi.";

    public const string Laws = "Lois en vigueur";
    public const string Groups = "Groupes (adhésion)";
    public const string Poles = "Pôles (légitimité)";
    public const string Needs = "Besoins";
    public const string Budget = "Budget de l'État";
    public const string Treasury = "Trésor";
    public const string NoLaw = "Aucune loi en vigueur.";
    public const string NoGroup = "Personne n'habite ici.";
    public const string NothingChosen = "Aucun élément choisi : survolez ou cliquez une loi, un groupe, un pôle, un besoin ou un poste du budget.";
    public const string See = "Voir";

    public const string Legend =
        "La flèche va de ce qui agit vers ce qui en reçoit l'effet. vert : le groupe accepte la loi · rouge : il la rejette · "
        + "couleur du pôle : légitimité produite sur 30 jours · pointillés : le pôle paie la hausse d'un poste du budget · "
        + "trait sans flèche : besoin le moins couvert du groupe";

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
            text.AppendLine($"Légitimité de la nation : {pole.Stock:N1}");
            text.Append($"Produite {Days(board.LedgerDays)}" + (board.CommuneId is null ? "" : $" dans {board.CommuneName}") + $" : {pole.Gained:N2}");
        }
        else if (board.Needs.FirstOrDefault(n => BoardNode.Need(n.NeedId) == node) is { } need)
        {
            text.AppendLine(FlowText.NeedName(need.NeedId));
            text.Append($"Couvert à {need.Coverage:P0} (moyenne des {Members(need.Members)} membres qui l'ont)");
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
            if (treasury.CommuneFund is { } fund)
                text.Append($"\nCaisse de {treasury.CommuneName} : {fund:N0}");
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
                + SheetText.Muted($"{Members(group.Members)} membres · adhésion {group.Adhesion:P0} · besoins couverts {group.NeedsSatisfaction:P0}"
                    + (group.WeakestNeed is { } need ? $" · le moins couvert : {FlowText.NeedName(need)} {group.WeakestCoverage:P0}" : "")));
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
                + SheetText.Muted($"légitimité {pole.Stock:N1} · produite {Days(board.LedgerDays)} : {pole.Gained:N2} · le dernier jour : {pole.LastDay:N3}"));
            AppendGains(text, "Lois qui le nourrissent", links.Where(l => l.Kind == BoardLinkKind.LawPole).Select(l => (Name(l.From), l.Value)));
            AppendGains(text, "Groupes qui le nourrissent", links.Where(l => l.Kind == BoardLinkKind.GroupPole).Select(l => (Name(l.From), l.Value)));
            var items = links.Where(l => l.Kind == BoardLinkKind.BudgetPole).Select(l => Name(l.From)).ToList();
            if (items.Count > 0)
                text.AppendLine("Paie la hausse de : " + SheetText.Escape(string.Join(", ", items)));
        }
        else if (board.Needs.FirstOrDefault(n => BoardNode.Need(n.NeedId) == node) is { } need)
        {
            text.AppendLine($"[b]{SheetText.Escape(FlowText.NeedName(need.NeedId))}[/b]  "
                + SheetText.Muted($"couvert à {need.Coverage:P0} · {Members(need.Members)} membres l'ont"));
            var weakest = links.Where(l => l.Kind == BoardLinkKind.GroupNeed).OrderBy(l => l.Share).ToList();
            text.AppendLine(weakest.Count == 0
                ? SheetText.Muted("Ce n'est le besoin le moins couvert d'aucun groupe.")
                : "Le moins couvert de : " + SheetText.Escape(string.Join(" · ", weakest.Select(l => $"{Name(l.From)} ({l.Share:P0})"))));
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
            if (treasury.CommuneFund is { } fund)
                text.AppendLine(SheetText.Escape($"Caisse de {treasury.CommuneName} : {fund:N0}"));
            text.AppendLine(SheetText.Muted("Le détail par motif est dans la bulle du trésor, en haut de l'écran."));
        }
        return text.ToString().TrimEnd();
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
        return node == BoardNode.Treasury ? Treasury : node;
    }

    /// <summary>Le menu et l'onglet que « Voir » ouvre pour un élément.</summary>
    public static (string Menu, string Tab)? Destination(string node) => node.Split(':')[0] switch
    {
        "loi" => ("Lois", "Code civil"),
        "groupe" => ("Population", "Groupes et attentes"),
        "pole" => ("Population", "Légitimité"),
        "besoin" => ("Population", "Besoins"),
        "budget" or BoardNode.Treasury => ("Économie", "Budget"),
        _ => null,
    };

    public static string PoleLabel(BoardPoleView pole) => $"{pole.Pole.Code}  {pole.Stock:N1}";

    public static string BudgetLabel(BoardBudgetView line) => $"{Money(line.Spent)} / {Money(line.Voted)}";

    public static string ShortBudgetName(BudgetItem item) => item switch
    {
        BudgetItem.Grants => "Dotations",
        BudgetItem.Supplements => "Rallonges",
        _ => BudgetText.Name(item),
    };
}
