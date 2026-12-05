using Demos.Domain.Economy;
using Demos.Domain.Map;
using Demos.Domain.Politics;

namespace Demos.Tests.Domain;

public class RoadsTests
{
    private static readonly BalanceSettings Settings = new();

    // L'État, une préfecture avec deux communes, une commune hors préfecture, et un bâtiment de la commune A.
    private static readonly Dictionary<string, Structure> Structures = new[]
    {
        new Structure("etat", "État", StructureKind.PoliticalEntity, null),
        new Structure("pref", "Préfecture", StructureKind.PoliticalEntity, "etat", EntityType: EntityLevel.Prefecture),
        new Structure("a", "A", StructureKind.PoliticalEntity, "pref"),
        new Structure("b", "B", StructureKind.PoliticalEntity, "pref"),
        new Structure("c", "C", StructureKind.PoliticalEntity, "etat"),
        new Structure("mine", "Mine", StructureKind.Building, "a"),
    }.ToDictionary(s => s.Id);

    private static readonly Dictionary<string, Point2D> Positions = new()
    {
        ["a"] = new(0, 0),
        ["b"] = new(100, 0),
        ["c"] = new(0, 300),
    };

    private static Point2D? PositionOf(string id) => Positions.TryGetValue(id, out var p) ? p : null;

    [Theory]
    [InlineData("a", "b", "pref")]
    [InlineData("a", "c", "etat")]
    [InlineData("mine", "a", "a")]
    [InlineData("mine", "b", "pref")]
    public void La_liaison_est_payee_par_la_plus_petite_structure_qui_contient_les_deux_lieux(string from, string to, string payer)
    {
        Assert.Equal(payer, Roads.PayerOf(from, to, Structures));
        Assert.Equal(payer, Roads.PayerOf(to, from, Structures));
    }

    [Theory]
    [InlineData(0, RoadLevel.None)]
    [InlineData(1000, RoadLevel.Trail)]
    [InlineData(9000, RoadLevel.Trail)]
    public void Le_trafic_d_un_mois_decide_du_niveau(double traffic, RoadLevel level) =>
        Assert.Equal(level, Roads.LevelFor(traffic, Settings));

    [Fact]
    public void Un_sentier_ne_retire_rien_de_la_perte_et_une_route_la_moitie()
    {
        Assert.Equal(1, Roads.LossFactor(RoadLevel.Trail, Settings));
        Assert.Equal(0.5, Roads.LossFactor(RoadLevel.Road, Settings));
    }

    [Fact]
    public void Le_trafic_ouvre_un_sentier_gratuit_et_ne_va_pas_plus_loin()
    {
        var network = new RoadNetwork();
        var planner = new RoadPlanner(null, Settings);
        var traffic = new Dictionary<(string, string), double> { [RoadLink.Key("a", "b")] = 1_000_000 };

        var first = Roads.RunMonthly(network, traffic, PositionOf, planner, (x, y) => Roads.PayerOf(x, y, Structures), Settings);

        var trail = Assert.Single(first);
        Assert.Equal(RoadLevel.Trail, trail.Link.Level);
        Assert.Equal("pref", trail.Link.PayerId);
        Assert.Equal(10, trail.Link.Length, 6); // 100 unités = 10 km
        Assert.Equal(0, trail.Cost);

        // Même un trafic énorme ne fait pas de route : c'est le joueur qui la construit.
        Assert.Empty(Roads.RunMonthly(network, traffic, PositionOf, planner, (x, y) => Roads.PayerOf(x, y, Structures), Settings));
        Assert.Equal(RoadLevel.Trail, network.LevelBetween("b", "a"));
    }

    [Fact]
    public void Un_trafic_trop_faible_n_ouvre_rien()
    {
        var network = new RoadNetwork();
        var traffic = new Dictionary<(string, string), double> { [RoadLink.Key("a", "c")] = Settings.RoadTrailTraffic - 1 };

        var changes = Roads.RunMonthly(network, traffic, PositionOf, new RoadPlanner(null, Settings),
            (x, y) => Roads.PayerOf(x, y, Structures), Settings);

        Assert.Empty(changes);
        Assert.Equal(RoadLevel.None, network.LevelBetween("a", "c"));
    }

    [Fact]
    public void Le_chantier_d_une_route_demande_du_materiau_par_km_monte_comprise()
    {
        var link = new RoadLink("a", "b", RoadLevel.Trail, [new(0, 0), new(100, 0)], 10, 200, "pref");

        var materials = Roads.RoadMaterials(link, Settings);

        // 10 km + 200 m × 0,005 = 11 km ; 50 pierres par km.
        Assert.Equal("pierre", materials.ProductId);
        Assert.Equal(550, materials.Quantity, 6);
        Assert.Equal(30, Roads.RoadDays(Settings));
        Assert.Null(Roads.UpgradeProblem(link, []));
        Assert.NotNull(Roads.UpgradeProblem(link with { Level = RoadLevel.Road }, []));
        Assert.NotNull(Roads.UpgradeProblem(link, [new RoadWork("b", "a", 5, "pref")]));
        Assert.NotNull(Roads.UpgradeProblem(null, []));
    }

    [Fact]
    public void L_entretien_d_une_route_se_paie_chaque_annee_et_impaye_elle_redevient_un_sentier()
    {
        var network = new RoadNetwork();
        network.Set(new RoadLink("a", "b", RoadLevel.Road, [new(0, 0), new(100, 0)], 10, 20, "pref"));
        network.Set(new RoadLink("a", "c", RoadLevel.Trail, [new(0, 0), new(0, 300)], 30, 0, "etat"));
        var fund = new Treasury();
        var upkeep = Roads.Upkeep(network.Between("a", "b")!, Settings);
        fund.Deposit(upkeep);

        // Un sentier n'a pas d'entretien.
        Assert.Equal(0, Roads.Upkeep(network.Between("a", "c")!, Settings));
        Assert.Single(Roads.RunYearly(network, _ => fund, Settings));
        Assert.Equal(RoadLevel.Road, network.LevelBetween("a", "b"));
        Assert.Equal(0, fund.Balance, 6);

        Roads.RunYearly(network, _ => fund, Settings);
        Assert.Equal(RoadLevel.Trail, network.LevelBetween("a", "b"));
        Assert.Equal(RoadLevel.Trail, network.LevelBetween("a", "c"));
    }

    // Une carte d'altitude de 200 × 200 unités (20 × 20 km, un pixel tous les 200 m), décrite par une fonction.
    private static ReliefGrid Relief(Func<double, double, float> altitude)
    {
        var values = new float[100 * 100];
        for (var y = 0; y < 100; y++)
            for (var x = 0; x < 100; x++)
                values[y * 100 + x] = altitude(x * 2 + 1, y * 2 + 1);
        return new ReliefGrid(100, 100, 2, values);
    }

    [Fact]
    public void Le_trace_contourne_une_falaise_par_son_col()
    {
        // Un mur de 2 000 m à x = 100, avec un passage au niveau du sol en bas de la carte (y > 160).
        var relief = Relief((x, y) => x is > 92 and < 108 && y < 160 ? 2000f : 0f);
        var plan = new RoadPlanner(relief, Settings).Plan(new(20, 40), new(180, 40), []);

        Assert.NotNull(plan);
        Assert.Contains(plan.Route, p => p.Y > 150);
        Assert.True(plan.Length > 16); // km : plus long que la ligne droite (16 km)
    }

    [Fact]
    public void La_mer_et_les_pentes_trop_fortes_sont_interdites()
    {
        // Un bras de mer qui coupe toute la carte.
        var sea = Relief((x, _) => x is > 90 and < 110 ? -20f : 10f);
        Assert.Null(new RoadPlanner(sea, Settings).Plan(new(20, 40), new(180, 40), []));
    }

    [Fact]
    public void Le_trace_contourne_un_lac()
    {
        // Un lac (décidé le 24 novembre 2026) au milieu d'une plaine à 50 m : de l'eau, comme la mer, même au-dessus d'elle.
        var plain = Relief((_, _) => 50f);
        plain.SetLakes([new LakeData("Lac", new(100, 40), 50, [new(80, 0), new(120, 0), new(120, 140), new(80, 140)])]);
        var plan = new RoadPlanner(plain, Settings).Plan(new(20, 40), new(180, 40), []);

        Assert.NotNull(plan);
        Assert.DoesNotContain(plan.Route, p => p.X is > 82 and < 118 && p.Y < 138);
        Assert.Contains(plan.Route, p => p.Y >= 138); // par le bas du lac, le long de sa rive
    }

    [Fact]
    public void Le_trace_prefere_une_voie_deja_tracee()
    {
        var flat = Relief((_, _) => 50f);
        var planner = new RoadPlanner(flat, Settings);
        var straight = planner.Plan(new(20, 120), new(180, 120), [])!;
        Assert.DoesNotContain(straight.Route, p => p.Y < 100);

        // Une voie en V, par le haut de la carte : moins chère à suivre (moitié prix) que la ligne droite.
        IReadOnlyList<Point2D> existing = [new(20, 120), new(100, 60), new(180, 120)];
        var branched = planner.Plan(new(20, 120), new(180, 120), [existing])!;
        Assert.Contains(branched.Route, p => p.Y < 80);
    }

    [Fact]
    public void Le_trace_compte_la_montee()
    {
        // Une pente douce : 10 m par unité (10 %) vers l'est.
        var slope = Relief((x, _) => (float)(x * 0.1));
        var plan = new RoadPlanner(slope, Settings).Plan(new(10, 100), new(190, 100), [])!;
        Assert.InRange(plan.Climb, 15, 20);
        Assert.True(Roads.CostLength(plan.Length, plan.Climb, Settings) > plan.Length);
    }
}
