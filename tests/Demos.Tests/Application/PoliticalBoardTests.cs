using Demos.Application;
using Demos.Domain.Economy;
using Demos.Domain.Politics;

namespace Demos.Tests.Application;

/// <summary>
/// Le tableau politique (Lecture de la nation, étape 2, 17 décembre 2026) : il ne montre que ce que les autres lectures
/// donnent déjà (lois, groupes, relevé de la légitimité, budget), et chaque lien relie deux éléments du tableau.
/// </summary>
public class PoliticalBoardTests
{
    private static (Simulation Simulation, GameView View) Played(int days)
    {
        var simulation = PrototypeScenario.Create(GameData.Content());
        for (var day = 0; day < days; day++)
            simulation.AdvanceDay();
        return (simulation, new GameView(simulation));
    }

    private static HashSet<string> Nodes(PoliticalBoardView board) =>
    [
        .. board.Laws.Select(l => BoardNode.Law(l.Id)),
        .. board.Groups.Select(g => BoardNode.Group(g.Name)),
        .. board.Poles.Select(p => BoardNode.Pole(p.Pole)),
        .. board.Needs.Select(n => BoardNode.Need(n.NeedId)),
        .. board.Budget.Select(b => BoardNode.Budget(b.Item)),
        .. board.Categories.Select(c => BoardNode.Category(c.Name)),
        BoardNode.Treasury,
        BoardNode.CommuneFunds,
    ];

    [Fact]
    public void Le_tableau_de_la_nation_reprend_lois_groupes_poles_et_budget()
    {
        var (_, view) = Played(10);
        var board = view.PoliticalBoard();

        Assert.Null(board.CommuneId);
        Assert.Equal(view.Laws().Select(l => l.Id).Order(), board.Laws.Select(l => l.Id).Order());
        Assert.All(board.Laws, l => Assert.Equal(1, l.Efficiency));
        Assert.Equal(6, board.Poles.Count);
        Assert.All(board.Poles, p => Assert.Equal(view.LegitimacyOf(p.Pole), p.Stock));
        Assert.Equal(BudgetItems.All.Count, board.Budget.Count);
        Assert.Equal(view.TreasuryBalance, board.Treasury.Balance);

        var members = view.Communes().SelectMany(c => c.Classes).Where(g => g.Population > 0).Sum(g => (double)g.Population);
        Assert.Equal(members, board.Groups.Sum(g => g.Members), precision: 3);
        Assert.NotEmpty(board.Needs);
        Assert.All(board.Needs, n => Assert.InRange(n.Short, 0, n.Groups));
    }

    [Fact]
    public void Les_besoins_sont_lies_a_chaque_groupe_avec_sa_part_couverte()
    {
        var (_, view) = Played(10);
        var board = view.PoliticalBoard();
        var locals = view.Communes().SelectMany(c => c.Classes).Where(g => g.Population > 0).ToList();

        foreach (var group in board.Groups)
        {
            var mine = locals.Where(l => l.Name == group.Name).ToList();
            var members = mine.Sum(l => (double)l.Population);
            var needIds = mine.SelectMany(l => l.NeedDetails?.Keys ?? []).Distinct().ToList();
            var links = board.Links.Where(l => l.Kind == BoardLinkKind.GroupNeed && l.From == BoardNode.Group(group.Name)).ToList();

            // Un lien par besoin du groupe, avec la part couverte pour ce groupe (ses groupes locaux pondérés par leurs membres).
            Assert.Equal(needIds.Order(), links.Select(l => l.To[BoardNode.Need("").Length..]).Order());
            foreach (var need in needIds)
            {
                var concerned = mine.Where(l => l.NeedDetails?.ContainsKey(need) == true).ToList();
                var expected = concerned.Sum(l => l.NeedDetails![need].Coverage * l.Population) / concerned.Sum(l => (double)l.Population);
                Assert.Equal(System.Math.Clamp(expected, 0, 1), links.Single(l => l.To == BoardNode.Need(need)).Share, precision: 9);
                Assert.Equal(group.Needs[need], links.Single(l => l.To == BoardNode.Need(need)).Share, precision: 12);
            }
            Assert.All(links, l => Assert.Equal(members, l.Value, precision: 6));
        }

        // Chaque besoin compte les groupes qui l'ont et ceux qui en manquent.
        foreach (var need in board.Needs)
        {
            var links = board.Links.Where(l => l.Kind == BoardLinkKind.GroupNeed && l.To == BoardNode.Need(need.NeedId)).ToList();
            Assert.Equal(links.Count, need.Groups);
            Assert.Equal(links.Count(l => l.Share < GameView.FullCoverage), need.Short);
        }
    }

    [Fact]
    public void Chaque_lien_relie_deux_elements_du_tableau()
    {
        var (_, view) = Played(10);
        foreach (var board in view.Communes().Select(c => view.PoliticalBoard(c.Id)).Prepend(view.PoliticalBoard()))
        {
            var nodes = Nodes(board);
            Assert.All(board.Links, link =>
            {
                Assert.Contains(link.From, nodes);
                Assert.Contains(link.To, nodes);
                Assert.True(link.Value >= 0);
                Assert.InRange(link.Share, 0, 1);
            });
        }
    }

    [Fact]
    public void La_legitimite_des_liens_est_celle_du_releve()
    {
        var (_, view) = Played(15);
        var board = view.PoliticalBoard();
        var gains = view.LegitimacyLedger().Gains;
        Assert.NotEmpty(gains);

        foreach (var pole in Orientation.All)
        {
            var total = gains.Where(g => g.Pole == pole).Sum(g => g.Total);
            Assert.Equal(total, board.Poles.Single(p => p.Pole == pole).Gained, precision: 6);
            Assert.Equal(total, board.Links.Where(l => l.Kind == BoardLinkKind.LawPole && l.To == BoardNode.Pole(pole)).Sum(l => l.Value), precision: 6);
            Assert.Equal(total, board.Links.Where(l => l.Kind == BoardLinkKind.GroupPole && l.To == BoardNode.Pole(pole)).Sum(l => l.Value), precision: 6);
        }
    }

    [Fact]
    public void Le_lien_loi_groupe_suit_le_jugement_du_groupe()
    {
        var (_, view) = Played(5);
        var board = view.PoliticalBoard();
        var locals = view.Communes().SelectMany(c => c.Classes).Where(g => g.Population > 0).ToList();
        var stances = locals.SelectMany(g => (g.LawStances ?? []).Select(s => (Group: g, Stance: s))).ToList();
        Assert.NotEmpty(stances);

        foreach (var (group, stance) in stances.Where(s => locals.Count(g => g.Name == s.Group.Name) == 1))
        {
            var link = board.Links.Single(l => l.Kind == BoardLinkKind.LawGroup
                && l.From == BoardNode.Law(stance.LawId) && l.To == BoardNode.Group(group.Name));
            Assert.Equal(stance.Share, link.Share, precision: 9);
            Assert.Equal(stance.Weight * group.Population, link.Value, precision: 6);
        }
    }

    [Fact]
    public void Chaque_poste_du_budget_est_relie_au_pole_qui_paie_son_vote()
    {
        var (_, view) = Played(1);
        var board = view.PoliticalBoard();

        foreach (var item in BudgetItems.All)
        {
            var link = board.Links.Single(l => l.Kind == BoardLinkKind.BudgetPole && l.From == BoardNode.Budget(item));
            Assert.Equal(BoardNode.Pole(BudgetItems.PoleOf(item)), link.To);
        }
    }

    [Fact]
    public void Le_tableau_d_une_commune_ne_garde_que_ses_groupes_et_ses_lois()
    {
        var (_, view) = Played(10);
        var commune = view.Communes().First();
        var board = view.PoliticalBoard(commune.Id);

        Assert.Equal(commune.Id, board.CommuneId);
        Assert.Equal(commune.Name, board.CommuneName);
        Assert.Equal(commune.Fund, board.Treasury.CommuneFund);
        Assert.Equal(view.LawsApplyingTo(commune.Id).Select(l => l.Id).Order(), board.Laws.Select(l => l.Id).Order());
        Assert.Equal(commune.Classes.Where(g => g.Population > 0).Select(g => g.Name).Distinct().Order(), board.Groups.Select(g => g.Name).Order());
        Assert.All(board.Laws, l => Assert.Equal(view.LawEfficiencyIn(l.Id, commune.Id), l.Efficiency));

        var gained = view.LegitimacyLedger().Gains.Where(g => g.CommuneId == commune.Id).Sum(g => g.Total);
        Assert.Equal(gained, board.Poles.Sum(p => p.Gained), precision: 6);
    }

    [Fact]
    public void Une_commune_inconnue_donne_le_tableau_de_la_nation()
    {
        var (_, view) = Played(1);
        var board = view.PoliticalBoard("commune-qui-n-existe-pas");
        Assert.Null(board.CommuneId);
        Assert.Equal(view.Laws().Count, board.Laws.Count);
    }

    [Fact]
    public void Tous_les_batiments_sont_sur_le_tableau_par_categorie()
    {
        var (_, view) = Played(10);
        var board = view.PoliticalBoard();
        var buildings = board.Categories.SelectMany(c => c.Buildings).ToList();
        Assert.NotEmpty(buildings);
        Assert.Equal(buildings.Count, buildings.Select(b => b.Id).Distinct().Count());
        Assert.All(board.Categories, c => Assert.All(c.Buildings, b => Assert.Equal(c.Name, b.Category)));

        // Ceux de la chaîne de production et ceux sans recette de chaque commune y sont, avec leurs travailleurs.
        foreach (var commune in view.Communes())
        {
            foreach (var chain in view.ProductionChain(commune.Id))
            {
                var building = Assert.Single(buildings, b => b.Id == chain.Id);
                Assert.Equal(chain.Workers, building.Workers, precision: 9);
                Assert.Equal(chain.NeedId, building.NeedId);
            }
            foreach (var plain in view.BuildingsWithoutRecipe(commune.Id))
                Assert.Contains(buildings, b => b.Id == plain.Id && b.HousingPlaces == plain.HousingPlaces);

            // Le tableau d'une commune ne garde que ses bâtiments.
            var local = view.PoliticalBoard(commune.Id).Categories.SelectMany(c => c.Buildings).ToList();
            Assert.All(local, b => Assert.Equal(commune.Name, b.CommuneName));
        }
    }

    [Fact]
    public void Les_liens_d_une_categorie_reunissent_ceux_de_ses_batiments()
    {
        var (_, view) = Played(10);
        var board = view.PoliticalBoard();
        var categoryOf = board.Categories.SelectMany(c => c.Buildings).ToDictionary(b => BoardNode.Building(b.Id), b => BoardNode.Category(b.Category));
        string Up(string node) => categoryOf.GetValueOrDefault(node, node);

        Assert.Contains(board.BuildingLinks, l => l.Kind == BoardLinkKind.GroupBuilding);
        Assert.Contains(board.BuildingLinks, l => l.Kind == BoardLinkKind.BuildingFund);
        foreach (var kind in new[] { BoardLinkKind.GroupBuilding, BoardLinkKind.BuildingNeed, BoardLinkKind.BuildingFund })
            foreach (var byCategory in board.BuildingLinks.Where(l => l.Kind == kind).GroupBy(l => (From: Up(l.From), To: Up(l.To))))
            {
                var link = Assert.Single(board.Links, l => l.Kind == kind && l.From == byCategory.Key.From && l.To == byCategory.Key.To);
                Assert.Equal(byCategory.Sum(l => l.Value), link.Value, precision: 6);
            }
        foreach (var byCategory in board.BuildingLinks.Where(l => l.Kind == BoardLinkKind.LawBuilding).GroupBy(l => (l.From, To: Up(l.To))))
            Assert.Equal(byCategory.Count(), board.Links.Single(l => l.Kind == BoardLinkKind.LawBuilding && l.From == byCategory.Key.From && l.To == byCategory.Key.To).Value);

        // Pour chaque bâtiment, ses liens se lisent par LinksOf.
        foreach (var building in board.Categories.SelectMany(c => c.Buildings))
            Assert.All(board.LinksOf(BoardNode.Building(building.Id)), l => Assert.Contains(BoardNode.Building(building.Id), new[] { l.From, l.To }));
    }

    [Fact]
    public void Le_lien_groupe_batiment_suit_les_lieux_de_travail_des_groupes()
    {
        var (_, view) = Played(10);
        var board = view.PoliticalBoard();
        var places = view.Communes().SelectMany(c => c.Classes).Where(g => g.Population > 0)
            .SelectMany(g => (g.Workplaces ?? []).Select(w => (g.Name, w.StructureId, w.Members)))
            .Where(w => w.Members > 0)
            .GroupBy(w => (w.Name, w.StructureId)).ToList();
        Assert.NotEmpty(places);

        foreach (var place in places)
        {
            var link = Assert.Single(board.BuildingLinks, l => l.Kind == BoardLinkKind.GroupBuilding
                && l.From == BoardNode.Group(place.Key.Name) && l.To == BoardNode.Building(place.Key.StructureId));
            Assert.Equal(place.Sum(w => w.Members), link.Value, precision: 6);
        }
    }

    [Fact]
    public void Une_loi_sur_le_salaire_minimum_d_un_rang_vise_les_batiments_qui_emploient()
    {
        var (_, view) = Played(5);
        var board = view.PoliticalBoard();
        var law = board.Laws.FirstOrDefault(l => l.Name == "Salaire minimum ouvrier");
        Assert.NotNull(law);
        var targets = board.BuildingLinks.Where(l => l.Kind == BoardLinkKind.LawBuilding && l.From == BoardNode.Law(law.Id)).Select(l => l.To).ToHashSet();
        var commune = view.Communes().Single(c => c.Id == view.Laws().Single(l => l.Id == law.Id).StructureId);

        // La loi est votée dans sa commune : elle vise chaque bâtiment de la commune qui a des emplois, et aucun autre.
        foreach (var building in board.Categories.SelectMany(c => c.Buildings).Where(b => b.DaysLeft is null))
            Assert.Equal(building.Jobs > 0 && building.CommuneName == commune.Name, targets.Contains(BoardNode.Building(building.Id)));
    }
}
