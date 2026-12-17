using Demos.Domain.Economy;
using Demos.Domain.Politics;
using Demos.Domain.Population;

namespace Demos.Application;

/// <summary>
/// Le tableau politique (Lecture de la nation, étape 2, décidé le 17 décembre 2026), en lecture seule : les grandeurs de la
/// nation (lois en vigueur, groupes, pôles, besoins, postes du budget, trésor) et les liens que les règles calculent déjà
/// entre elles. Rien n'y est calculé de neuf : tout vient des autres lectures de <see cref="GameView"/> (jugements des
/// groupes, relevé de la légitimité, budget, relevé du trésor). Le tableau ne propose rien (Socle, « Retour au joueur »).
/// </summary>
public sealed partial class GameView
{
    /// <summary>
    /// Le tableau politique de la nation (<paramref name="communeId"/> null) ou d'une commune : alors seulement ses groupes,
    /// les lois qui s'y appliquent (avec leur efficacité là), et la légitimité produite par ses groupes.
    /// </summary>
    public PoliticalBoardView PoliticalBoard(string? communeId = null)
    {
        var communes = Communes();
        var commune = communeId is null ? null : communes.FirstOrDefault(c => c.Id == communeId);
        if (communeId is not null && commune is null)
            communeId = null;
        var shown = commune is null ? communes : [commune];

        // Les lois : toutes celles en vigueur, ou celles qui s'appliquent à la commune.
        var laws = (communeId is null ? Laws() : LawsApplyingTo(communeId))
            .Select(l => new BoardLawView(l.Id, l.Name, l.Domain, l.StructureName, l.Orientations,
                communeId is null ? 1 : LawEfficiencyIn(l.Id, communeId)))
            .ToList();
        var lawIds = laws.Select(l => l.Id).ToHashSet();

        // Les groupes : les groupes locaux d'une même classe réunis (comme Population → Groupes et attentes).
        var locals = shown.SelectMany(c => c.Classes.Where(g => g.Population > 0)).ToList();
        var groups = locals.GroupBy(g => g.Name).Select(g =>
        {
            var members = g.Sum(x => (double)x.Population);
            double Mean(Func<SocialClassView, double> value) => members > 0 ? g.Sum(x => value(x) * x.Population) / members : 0;
            var needs = CoverageByNeed(g.ToList());
            var weakest = needs.OrderBy(n => n.Value).FirstOrDefault();
            return new BoardGroupView(g.Key, g.First().Rank, g.First().IdeologyName, g.First().Poles ?? [], members,
                Mean(x => x.Adhesion), Mean(x => x.NeedsSatisfaction), g.Count(), weakest.Key, needs.Count > 0 ? weakest.Value : null, needs);
        }).OrderBy(g => g.Rank).ThenByDescending(g => g.Members).ToList();

        // La légitimité des 30 derniers jours, par loi, par groupe et par pôle (seulement celle de la commune choisie).
        var ledger = LegitimacyLedger();
        var gains = ledger.Gains.Where(g => communeId is null || g.CommuneId == communeId).ToList();
        var className = locals.ToDictionary(l => l.Id, l => l.Name);
        foreach (var gain in gains)
            className.TryAdd(gain.ClassId, gain.ClassName);

        var poles = Orientation.All.Select(pole => new BoardPoleView(pole, LegitimacyOf(pole),
            gains.Where(g => g.Pole == pole).Sum(g => g.Total), gains.Where(g => g.Pole == pole).Sum(g => g.LastDay))).ToList();

        var budget = Budget();
        var lines = budget.Lines.Select(l => new BoardBudgetView(l.Item, l.Pole, l.VotedTotal, l.Spent)).ToList();
        var flows = TreasuryFlows();
        // Les caisses : celle de la commune choisie, ou la somme de celles de toutes les communes.
        var treasury = new BoardTreasuryView(budget.Treasury, flows.In, flows.Out, flows.Days, commune?.Fund ?? communes.Sum(c => c.Fund), commune?.Name);

        var links = new List<BoardLinkView>();

        // Loi → groupe : le poids que le groupe juge (par membre, × ses membres) et la part qu'il en accepte.
        foreach (var group in locals.GroupBy(g => g.Name))
        {
            var stances = group.SelectMany(l => (l.LawStances ?? []).Select(s => (Stance: s, Weight: s.Weight * l.Population)))
                .Where(s => lawIds.Contains(s.Stance.LawId))
                .GroupBy(s => s.Stance.LawId);
            foreach (var stance in stances)
            {
                var weight = stance.Sum(s => s.Weight);
                if (weight <= 0)
                    continue;
                links.Add(new BoardLinkView(BoardLinkKind.LawGroup, BoardNode.Law(stance.Key), BoardNode.Group(group.Key), weight,
                    Math.Clamp(stance.Sum(s => s.Stance.Share * s.Weight) / weight, 0, 1)));
            }
        }

        // Loi → pôle et groupe → pôle : la légitimité produite sur les jours gardés.
        foreach (var byLaw in gains.Where(g => lawIds.Contains(g.LawId)).GroupBy(g => (g.LawId, g.Pole)))
            if (byLaw.Sum(g => g.Total) is > 0 and var total)
                links.Add(new BoardLinkView(BoardLinkKind.LawPole, BoardNode.Law(byLaw.Key.LawId), BoardNode.Pole(byLaw.Key.Pole), total));
        foreach (var byGroup in gains.GroupBy(g => (Name: className.GetValueOrDefault(g.ClassId, g.ClassName), g.Pole)))
            if (byGroup.Sum(g => g.Total) is > 0 and var total)
                links.Add(new BoardLinkView(BoardLinkKind.GroupPole, BoardNode.Group(byGroup.Key.Name), BoardNode.Pole(byGroup.Key.Pole), total));

        // Groupe → besoin : chaque besoin du groupe, avec la part couverte pour lui (et non une moyenne de la population).
        foreach (var group in groups)
            foreach (var (need, coverage) in group.Needs)
                links.Add(new BoardLinkView(BoardLinkKind.GroupNeed, BoardNode.Group(group.Name), BoardNode.Need(need), group.Members, coverage));

        // Les besoins : combien de groupes les ont, combien en manquent ; les plus en manque d'abord.
        var needs = groups.SelectMany(g => g.Needs).GroupBy(n => n.Key)
            .Select(n => new BoardNeedView(n.Key, n.Count(), n.Count(x => x.Value < FullCoverage)))
            .OrderByDescending(n => n.Short).ThenBy(n => n.NeedId).ToList();

        // Poste du budget → pôle : le pôle qui paie la hausse de ce poste au vote.
        foreach (var line in lines)
            links.Add(new BoardLinkView(BoardLinkKind.BudgetPole, BoardNode.Budget(line.Item), BoardNode.Pole(line.Pole), line.Voted));

        // Les bâtiments, par catégorie (et un à un, pour le menu de chaque catégorie).
        var (categories, buildingLinks, oneByOne) = BoardBuildings(communeId, locals, lawIds, needs.Select(n => n.NeedId).ToHashSet());
        links.AddRange(buildingLinks);

        return new PoliticalBoardView(communeId, commune?.Name, laws, groups, poles, needs, lines, treasury, links, ledger.Days, categories, oneByOne);
    }

    /// <summary>Un besoin couvert au moins à cette part ne manque pas (les arrondis mis à part).</summary>
    public const double FullCoverage = 0.999;

    /// <summary>La part couverte de chaque besoin d'un groupe : moyenne de ses groupes locaux, pondérée par leurs membres.</summary>
    private static Dictionary<string, double> CoverageByNeed(IReadOnlyList<SocialClassView> locals) =>
        locals.SelectMany(g => g.NeedDetails?.Keys ?? []).Distinct().Select(need =>
        {
            var concerned = locals.Where(g => g.NeedDetails?.ContainsKey(need) == true && g.Population > 0).ToList();
            var members = concerned.Sum(g => (double)g.Population);
            return (Need: need, Members: members,
                Coverage: members > 0 ? Math.Clamp(concerned.Sum(g => g.NeedDetails![need].Coverage * g.Population) / members, 0, 1) : 0);
        }).Where(n => n.Members > 0).ToDictionary(n => n.Need, n => n.Coverage);
}

/// <summary>Les clés des éléments du tableau politique, qui servent aux deux bouts d'un lien.</summary>
public static class BoardNode
{
    public static string Law(string lawId) => "loi:" + lawId;
    public static string Group(string name) => "groupe:" + name;
    public static string Pole(Orientation pole) => "pole:" + pole.Code;
    public static string Need(string needId) => "besoin:" + needId;
    public static string Budget(BudgetItem item) => "budget:" + item;
    public const string Treasury = "tresor";
    public const string CommuneFunds = "caisses";
    public static string Category(string name) => "categorie:" + name;
    public static string Building(string id) => "batiment:" + id;
}

/// <summary>La sorte d'un lien du tableau politique.</summary>
public enum BoardLinkKind
{
    /// <summary>Un groupe juge une loi : <see cref="BoardLinkView.Value"/> = poids jugé × membres, <see cref="BoardLinkView.Share"/> = part acceptée.</summary>
    LawGroup,

    /// <summary>Une loi a produit de la légitimité pour un pôle (sur les jours gardés).</summary>
    LawPole,

    /// <summary>Un groupe a produit de la légitimité pour un pôle (sur les jours gardés).</summary>
    GroupPole,

    /// <summary>Un besoin d'un groupe : <see cref="BoardLinkView.Value"/> = membres du groupe, <see cref="BoardLinkView.Share"/> = part couverte pour ce groupe.</summary>
    GroupNeed,

    /// <summary>Le pôle qui paie la hausse d'un poste du budget : <see cref="BoardLinkView.Value"/> = enveloppe de l'année.</summary>
    BudgetPole,

    /// <summary>Des membres d'un groupe travaillent dans un bâtiment : <see cref="BoardLinkView.Value"/> = ces membres.</summary>
    GroupBuilding,

    /// <summary>Un bâtiment produit pour un besoin : <see cref="BoardLinkView.Value"/> = sa production du dernier jour.</summary>
    BuildingNeed,

    /// <summary>Le bâtiment appartient à l'État (trésor) ou à sa commune (caisses) : <see cref="BoardLinkView.Value"/> = ses travailleurs.</summary>
    BuildingFund,

    /// <summary>Une loi vise un bâtiment : <see cref="BoardLinkView.Value"/> = ses briques qui le visent (pour une catégorie : ses bâtiments visés).</summary>
    LawBuilding,
}

/// <summary>Un lien du tableau politique, d'un élément à un autre (clés de <see cref="BoardNode"/>).</summary>
public sealed record BoardLinkView(BoardLinkKind Kind, string From, string To, double Value, double Share = 1);

/// <summary>Le tableau politique : ses grandeurs, ses liens, et le nombre de jours du relevé de la légitimité.</summary>
public sealed record PoliticalBoardView(
    string? CommuneId,
    string? CommuneName,
    IReadOnlyList<BoardLawView> Laws,
    IReadOnlyList<BoardGroupView> Groups,
    IReadOnlyList<BoardPoleView> Poles,
    IReadOnlyList<BoardNeedView> Needs,
    IReadOnlyList<BoardBudgetView> Budget,
    BoardTreasuryView Treasury,
    IReadOnlyList<BoardLinkView> Links,
    int LedgerDays,
    IReadOnlyList<BoardCategoryView> Categories,
    IReadOnlyList<BoardLinkView> BuildingLinks)
{
    /// <summary>
    /// Les liens qui partent de cet élément ou y arrivent : ceux d'un bâtiment dans <see cref="BuildingLinks"/>, les autres
    /// dans <see cref="Links"/> (où les bâtiments sont réunis par catégorie).
    /// </summary>
    public IEnumerable<BoardLinkView> LinksOf(string node) =>
        (node.StartsWith(BoardNode.Building("")) ? BuildingLinks : Links).Where(l => l.From == node || l.To == node);

    /// <summary>Le bâtiment d'une clé « batiment:… », ou null.</summary>
    public BoardBuildingView? BuildingOf(string node) =>
        Categories.SelectMany(c => c.Buildings).FirstOrDefault(b => BoardNode.Building(b.Id) == node);
}

/// <summary>Une loi en vigueur sur le tableau : son domaine, son niveau, ses pôles et son efficacité (1 pour la nation).</summary>
public sealed record BoardLawView(string Id, string Name, string Domain, string StructureName, IReadOnlyList<Orientation> Poles, double Efficiency);

/// <summary>
/// Un groupe (une classe, ses groupes locaux réunis) : membres, adhésion et besoins couverts (moyennes pondérées), le
/// nombre de communes où il vit, et son besoin le moins couvert.
/// </summary>
public sealed record BoardGroupView(
    string Name,
    Rank Rank,
    string IdeologyName,
    IReadOnlyList<Orientation> Poles,
    double Members,
    double Adhesion,
    double NeedsSatisfaction,
    int Communes,
    string? WeakestNeed,
    double? WeakestCoverage,
    IReadOnlyDictionary<string, double> Needs);

/// <summary>Un pôle : sa légitimité (celle de la nation), et ce qui en a été produit sur les jours gardés et au dernier jour.</summary>
public sealed record BoardPoleView(Orientation Pole, double Stock, double Gained, double LastDay);

/// <summary>Un besoin : le nombre de groupes qui l'ont, et de ceux qui en manquent (couvert sous 100 %). Pas de moyenne de la population : la part couverte est celle de chaque groupe, sur les liens.</summary>
public sealed record BoardNeedView(string NeedId, int Groups, int Short);

/// <summary>Un poste du budget : son pôle, son enveloppe de l'année et ce qui en est dépensé.</summary>
public sealed record BoardBudgetView(BudgetItem Item, Orientation Pole, double Voted, double Spent);

/// <summary>Le trésor, ses entrées et sorties des derniers jours, et la caisse de la commune choisie (sans commune : la somme des caisses).</summary>
public sealed record BoardTreasuryView(double Balance, double In, double Out, int Days, double CommuneFund, string? CommuneName);
