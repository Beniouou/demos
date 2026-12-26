using System.Collections.Generic;
using System.Linq;
using Demos.Application;
using Demos.Domain.Politics;
using Demos.Game;

namespace Demos.Tests.Game;

/// <summary>
/// La partie centrale de la barre du haut (décidé le 26 décembre 2026) : le lieu choisi, les cinq indicateurs au choix, leurs
/// tendances et les ressources de la nation.
/// </summary>
public class TopBarTests
{
    private static readonly (string Id, string Name)[] Places = [("A", "Alba"), ("B", "Brume")];

    private static CommuneView Commune(string id, double residents, int housing, long members, double unemployed, double needs,
        double adhesion, double stored, int capacity) =>
        new(id, id, residents, housing, 0, 0, 0, false, 0, 0.01, stored, capacity,
            new Dictionary<string, double>(), new Dictionary<string, double>(), new Dictionary<string, double>(),
            [new SocialClassView("ouvriers", "Ouvriers", members, 0, needs, 1, adhesion, 0, 0, Unemployed: unemployed)]);

    [Fact]
    public void Les_fleches_font_le_tour_de_la_nation_et_des_communes()
    {
        var focus = new CommuneFocus();
        var place = new BarPlace(focus);
        Assert.Null(place.CommuneId(Places));

        var seen = new List<string?>();
        for (var step = 0; step < 4; step++)
        {
            place.Step(Places, +1);
            seen.Add(place.CommuneId(Places));
        }
        Assert.Equal(["A", "B", null, "A"], seen);

        place.Step(Places, -1);
        place.Step(Places, -1);
        Assert.Equal("B", place.CommuneId(Places));
    }

    [Fact]
    public void Le_bouton_de_la_nation_revient_a_la_meme_commune()
    {
        var focus = new CommuneFocus();
        var place = new BarPlace(focus);
        place.Show("B");

        place.Toggle(Places);
        Assert.Null(place.CommuneId(Places));
        Assert.Equal("B", focus.Id);

        place.Toggle(Places);
        Assert.Equal("B", place.CommuneId(Places));
    }

    [Fact]
    public void Une_commune_choisie_dans_les_menus_se_montre_dans_la_barre_meme_si_c_etait_deja_elle()
    {
        var focus = new CommuneFocus();
        var place = new BarPlace(focus);
        focus.Select("B");
        Assert.Equal("B", place.CommuneId(Places));

        place.Show(null);
        focus.Select("B");
        Assert.Equal("B", place.CommuneId(Places));
    }

    [Fact]
    public void La_premiere_commune_prise_par_defaut_dans_un_menu_ne_quitte_pas_la_nation()
    {
        var focus = new CommuneFocus();
        var place = new BarPlace(focus);

        focus.Current([Commune("A", 1, 1, 1, 0, 1, 1, 0, 1)]);

        Assert.Equal("A", focus.Id);
        Assert.True(place.IsNation);
    }

    [Fact]
    public void Sans_commune_la_barre_reste_sur_la_nation()
    {
        var place = new BarPlace(new CommuneFocus());
        place.Toggle([]);
        place.Step([], +1);
        Assert.Null(place.CommuneId([]));

        // Une commune disparue : la première prend sa place.
        place.Show("disparue");
        Assert.Equal("A", place.CommuneId(Places));
    }

    [Fact]
    public void Les_indicateurs_de_la_nation_pesent_chaque_commune_par_ses_membres()
    {
        var a = Commune("A", 100, 90, 100, 30, 0.6, 0.5, 100, 100);
        var b = Commune("B", 300, 350, 300, 10, 1, 0.9, 50, 200);

        var nation = PlaceFigures.Of([a, b]);

        Assert.Equal(400, nation.Residents);
        Assert.Equal(0.1, nation.Of(BarIndicator.Unemployment), 6);
        Assert.Equal(0.9, nation.Of(BarIndicator.Needs), 6);
        Assert.Equal(40, nation.Of(BarIndicator.FreeHousing), 6);
        Assert.Equal(0.8, nation.Of(BarIndicator.Adhesion), 6);
        Assert.Equal(0.5, nation.Of(BarIndicator.Storage), 6);
        Assert.All(System.Enum.GetValues<BarIndicator>(), i => Assert.False(nation.IsBad(i)));

        var alone = PlaceFigures.Of([a]);
        Assert.Equal(System.Enum.GetValues<BarIndicator>().Where(i => i != BarIndicator.Adhesion),
            System.Enum.GetValues<BarIndicator>().Where(alone.IsBad));
    }

    [Fact]
    public void Un_lieu_sans_habitant_ni_stockage_donne_des_zeros()
    {
        var empty = PlaceFigures.Of([]);
        Assert.All(System.Enum.GetValues<BarIndicator>(), i => Assert.Equal(0, empty.Of(i)));
    }

    [Fact]
    public void Chaque_indicateur_est_le_meme_chiffre_que_sa_colonne_du_comparatif()
    {
        var a = Commune("A", 100, 90, 100, 30, 0.6, 0.5, 80, 100);
        var row = CommuneComparison.Rows([a], new CommunePins(), (_, _) => null, []).Single();
        var figures = PlaceFigures.Of([a]);

        foreach (var indicator in System.Enum.GetValues<BarIndicator>())
        {
            var column = PlaceFigures.ComparisonOf(indicator).Column switch
            {
                ComparisonColumn.Unemployment => row.Unemployment,
                ComparisonColumn.Needs => row.Needs,
                ComparisonColumn.FreeHousing => row.FreeHousing,
                ComparisonColumn.Adhesion => row.Adhesion,
                _ => row.StorageShare,
            };
            Assert.Equal(column, figures.Of(indicator), 6);
        }
    }

    [Fact]
    public void Les_ressources_de_la_nation_sont_la_somme_des_communes()
    {
        var simulation = PrototypeScenario.Create(GameData.Content());
        var world = simulation.World;
        world.AddStructure(new Structure("autre", "Autre commune", StructureKind.PoliticalEntity, PrototypeScenario.StateId));
        world.MarketOf("autre").Offer("ble", 12, Demos.Domain.Economy.Market.StateSellerId("autre"));
        var view = new GameView(simulation);

        var nation = view.NationResources();

        Assert.Equal(view.TreasuryBalance, nation.Fund);
        var lines = view.CommuneNames().SelectMany(c => view.CommuneResources(c.Id).Products).ToList();
        Assert.Contains(lines, l => l.ProductId == "ble" && l.State >= 12);
        Assert.Equal(lines.Select(l => l.ProductId).Distinct().Count(), nation.Products.Count);
        foreach (var product in nation.Products)
        {
            var parts = lines.Where(l => l.ProductId == product.ProductId).ToList();
            Assert.Equal(parts.Sum(p => p.State), product.State, 6);
            Assert.Equal(parts.Sum(p => p.Commune), product.Commune, 6);
            Assert.Equal(parts.Sum(p => p.Private), product.Private, 6);
        }
    }

    [Fact]
    public void Les_tendances_suivent_le_lieu()
    {
        var simulation = PrototypeScenario.Create(GameData.Content());
        var view = new GameView(simulation);
        var trends = new TrendHistory();
        trends.Record(view);
        var id = PrototypeScenario.FirstCommuneId;
        var before = PlaceFigures.Of(view.Communes().Where(c => c.Id == id).ToList());
        Assert.Null(trends.IndicatorChange(null, BarIndicator.Storage, 0));

        simulation.AdvanceDay();
        trends.Record(view);

        var now = PlaceFigures.Of(view.Communes().Where(c => c.Id == id).ToList());
        foreach (var indicator in System.Enum.GetValues<BarIndicator>())
            Assert.Equal(now.Of(indicator) - before.Of(indicator), trends.IndicatorChange(id, indicator, now.Of(indicator))!.Value, 6);
        Assert.NotNull(trends.IndicatorChange(null, BarIndicator.Storage, 0));
        Assert.Null(trends.IndicatorChange("inconnue", BarIndicator.Storage, 0));
    }
}
