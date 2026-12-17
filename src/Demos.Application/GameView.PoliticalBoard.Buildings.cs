using Demos.Domain.Politics;

namespace Demos.Application;

/// <summary>
/// Les bâtiments du tableau politique (décidé le 17 décembre 2026) : tous les bâtiments de la nation ou de la commune,
/// chantiers en cours compris, rangés par catégorie. Une case par catégorie ; un menu y choisit un bâtiment, dont les
/// liens remplacent alors ceux de la catégorie. Les liens viennent de ce que les règles calculent déjà : les membres de
/// chaque groupe qui y travaillent, le besoin que nourrit son produit, la caisse de son propriétaire, et les lois dont
/// une brique le vise (<see cref="LawBook.Targets"/>).
/// </summary>
public sealed partial class GameView
{
    /// <summary>La catégorie des chantiers en cours, à la fin de la colonne.</summary>
    public const string SitesCategory = "Chantiers en cours";

    /// <summary>La catégorie d'un bâtiment sans type.</summary>
    public const string OtherCategory = "Autres";

    // Les briques qui fixent une valeur pour un bâtiment (LawBook.RulesFor), et à quels bâtiments elles ont un sens.
    private static readonly (string Brick, Func<Structure, bool> Concerns)[] BuildingBricks =
    [
        (Bricks.MinimumWage, s => s.Jobs > 0),
        (Bricks.Wages, s => s.Jobs > 0),
        (Bricks.Layoffs, s => s.Jobs > 0),
        (Bricks.PaymentInKind, s => s.Jobs > 0),
        (Bricks.Production, s => s.Production is not null),
        (Bricks.Pollution, s => s.PollutionPerWorker > 0),
        (Bricks.MaximumRent, s => s.HousingPlaces > 0),
        (Bricks.CompanyTax, s => s.Ownership != Ownership.Public),
    ];

    private (List<BoardCategoryView> Categories, List<BoardLinkView> Links, List<BoardLinkView> BuildingLinks) BoardBuildings(
        string? communeId, IReadOnlyList<SocialClassView> locals, IReadOnlySet<string> lawIds, IReadOnlySet<string> needIds)
    {
        var communeNames = World.Structures.Values.Where(s => s.IsCommune).ToDictionary(s => s.Id, s => s.Name);
        var productNeeds = World.Products.ToDictionary(p => p.Id, p => (p.Name, NeedId: p.Need?.Id));
        string? CategoryOf(Structure s) =>
            s.TypeId is { } typeId && World.BuildingTypes.TryGetValue(typeId, out var type) ? type.Category : null;

        BoardBuildingView Describe(Structure s, string? commune, int? daysLeft)
        {
            var product = s.Production is { } recipe && productNeeds.TryGetValue(recipe.ProductId, out var p) ? p : default;
            var owner = s.Ownership switch
            {
                Ownership.Private => BoardOwner.Private,
                Ownership.Cooperative => BoardOwner.Cooperative,
                _ => s.StateOwned ? BoardOwner.State : BoardOwner.Commune,
            };
            return new BoardBuildingView(s.Id, World.DisplayNameOf(s), daysLeft is null ? CategoryOf(s) ?? OtherCategory : SitesCategory,
                owner, commune is null ? null : communeNames.GetValueOrDefault(commune), s.Jobs,
                daysLeft is null ? World.Workers.GetValueOrDefault(s.Id) : 0, s.HousingPlaces, product.Name,
                daysLeft is null ? product.NeedId : null, daysLeft is null ? World.Produced.GetValueOrDefault(s.Id) : 0, daysLeft);
        }

        var structures = new Dictionary<string, Structure>();
        var buildings = new List<BoardBuildingView>();
        foreach (var s in World.Structures.Values.Where(s => s.Kind == StructureKind.Building))
            if (World.CommuneOf(s) is var commune && (communeId is null || commune == communeId))
            {
                structures[s.Id] = s;
                buildings.Add(Describe(s, commune, null));
            }
        foreach (var site in World.ConstructionSites)
            if (World.CommuneOf(site.Building) is var commune && (communeId is null || commune == communeId) && !structures.ContainsKey(site.Building.Id))
                buildings.Add(Describe(site.Building, commune, site.DaysLeft));

        var categories = buildings.GroupBy(b => b.Category)
            .OrderBy(g => g.Key == SitesCategory).ThenBy(g => g.Key == OtherCategory).ThenBy(g => g.Key)
            .Select(g => new BoardCategoryView(g.Key, g.OrderBy(b => b.Name).ToList()))
            .ToList();
        var categoryOf = buildings.ToDictionary(b => b.Id, b => b.Category);

        var links = new List<BoardLinkView>();

        // Groupe → bâtiment : les membres du groupe qui y travaillent.
        foreach (var byPlace in locals.SelectMany(g => (g.Workplaces ?? []).Select(w => (Group: g.Name, Place: w)))
                     .Where(w => categoryOf.ContainsKey(w.Place.StructureId) && w.Place.Members > 0)
                     .GroupBy(w => (w.Group, w.Place.StructureId)))
            links.Add(new BoardLinkView(BoardLinkKind.GroupBuilding, BoardNode.Group(byPlace.Key.Group), BoardNode.Building(byPlace.Key.StructureId),
                byPlace.Sum(w => w.Place.Members)));

        foreach (var building in buildings.Where(b => b.DaysLeft is null))
        {
            var node = BoardNode.Building(building.Id);
            // Bâtiment → besoin : le besoin que nourrit son produit (s'il est sur le tableau), et sa production du dernier jour.
            if (building.NeedId is { } need && needIds.Contains(need))
                links.Add(new BoardLinkView(BoardLinkKind.BuildingNeed, node, BoardNode.Need(need), building.Produced));
            // Bâtiment → caisse : l'État ou la commune qui le possède, paie ses salaires et touche ses ventes.
            if (building.Owner is BoardOwner.State or BoardOwner.Commune)
                links.Add(new BoardLinkView(BoardLinkKind.BuildingFund, node,
                    building.Owner == BoardOwner.State ? BoardNode.Treasury : BoardNode.CommuneFunds, building.Workers));
        }

        // Loi → bâtiment : les briques de la loi qui le visent, là où elle s'applique (une loi d'un niveau au-dessus de lui).
        var book = World.LawBook;
        foreach (var law in book.Laws.Where(l => lawIds.Contains(l.Id)))
            foreach (var (id, structure) in structures)
            {
                if (!book.ChainOf(id).Contains(law.StructureId))
                    continue;
                var bricks = law.Bricks.Count(setting => BuildingBricks.Any(b => b.Brick == setting.Brick && b.Concerns(structure))
                    && (setting.Subject.Kind == SubjectKind.Rank ? structure.Jobs > 0 : book.Targets(setting.Subject, structure)));
                if (bricks > 0)
                    links.Add(new BoardLinkView(BoardLinkKind.LawBuilding, BoardNode.Law(law.Id), BoardNode.Building(id), bricks));
            }

        // Les mêmes liens par catégorie : la somme de ses bâtiments (pour une loi, le nombre de bâtiments qu'elle vise).
        string Up(string node) => node.StartsWith(BoardNode.Building("")) ? BoardNode.Category(categoryOf[node[BoardNode.Building("").Length..]]) : node;
        var byCategory = links.GroupBy(l => (l.Kind, From: Up(l.From), To: Up(l.To)))
            .Select(g => new BoardLinkView(g.Key.Kind, g.Key.From, g.Key.To, g.Key.Kind == BoardLinkKind.LawBuilding ? g.Count() : g.Sum(l => l.Value)))
            .ToList();
        return (categories, byCategory, links);
    }
}

/// <summary>Qui possède un bâtiment : l'État, sa commune (public communal), le privé ou une SCOP.</summary>
public enum BoardOwner
{
    State,
    Commune,
    Private,
    Cooperative,
}

/// <summary>Une catégorie de bâtiments sur le tableau, et ses bâtiments (rangés par nom).</summary>
public sealed record BoardCategoryView(string Name, IReadOnlyList<BoardBuildingView> Buildings)
{
    public int Jobs => Buildings.Sum(b => b.Jobs);
    public double Workers => Buildings.Sum(b => b.Workers);
}

/// <summary>
/// Un bâtiment sur le tableau : sa catégorie, son propriétaire, sa commune, ses emplois et travailleurs, ses places de
/// logement, son produit et le besoin qu'il nourrit, sa production du dernier jour ; pour un chantier, les jours restants.
/// </summary>
public sealed record BoardBuildingView(
    string Id,
    string Name,
    string Category,
    BoardOwner Owner,
    string? CommuneName,
    int Jobs,
    double Workers,
    int HousingPlaces,
    string? ProductName,
    string? NeedId,
    double Produced,
    int? DaysLeft);
