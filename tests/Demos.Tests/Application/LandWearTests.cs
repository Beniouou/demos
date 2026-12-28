using Demos.Application;
using Demos.Domain.Economy;
using Demos.Domain.Politics;

namespace Demos.Tests.Application;

/// <summary>L'usure et la régénération des terres dans la partie de départ (décidé le 28 décembre 2026).</summary>
public class LandWearTests
{
    private const string Camp = "camp-forestier";

    private static Simulation Start(int days = 0)
    {
        var simulation = PrototypeScenario.Create(GameData.Content());
        for (var day = 0; day < days; day++)
            simulation.AdvanceDay();
        return simulation;
    }

    [Fact]
    public void Les_champs_et_la_foret_s_usent_selon_leur_part_occupee_et_les_gisements_non()
    {
        var simulation = Start();
        var view = new GameView(simulation);
        var before = view.Lands();
        Assert.Contains(before, l => l.BuildingId == "ferme" && l.Kind == "fertile");
        Assert.Contains(before, l => l.BuildingId == Camp && l.Kind == "foret");
        Assert.DoesNotContain(before, l => l.BuildingId is "carriere" or "mine" or "mine-charbon");
        Assert.All(before, l => Assert.Equal(1, l.State));

        for (var day = 0; day < 30; day++)
            simulation.AdvanceDay();

        foreach (var land in view.Lands())
        {
            Assert.InRange(land.Occupancy, 0.2, 0.8);
            Assert.InRange(land.YearlyChange, -Balance.Current.LandYearlyWear, -Balance.Current.LandYearlyWear * land.Occupancy + 1e-9);
            Assert.Equal(1 + land.YearlyChange * 30 / 365, land.State, 6);
        }
    }

    [Fact]
    public void L_etat_multiplie_la_production()
    {
        // Même journée, avec et sans une forêt usée à 50 %.
        var normal = Start(1);
        var worn = Start();
        WearOut(worn, Camp, 0.5);
        worn.AdvanceDay();

        Assert.True(normal.World.Produced[Camp] > 0);
        Assert.Equal(normal.World.Produced[Camp] * 0.5, worn.World.Produced[Camp], 3);
        Assert.True(worn.DailyProfitOf(worn.World.Structures[Camp]) < normal.DailyProfitOf(normal.World.Structures[Camp]));
    }

    [Fact]
    public void Regenerer_coute_dix_points_EC_meme_a_credit_et_s_arrete_a_moins_cent()
    {
        var simulation = Start();
        var legitimacy = simulation.World.Legitimacy;
        var pole = Simulation.LandPole;
        Assert.Equal("EC", pole.Code);
        Assert.Contains("intacte", simulation.RegenerateLand(Camp));

        WearOut(simulation, Camp, 0.7);
        // Au-delà de −100 : refusé, rien n'est payé.
        legitimacy.Add(pole, -95 - legitimacy[pole]);
        Assert.Contains("−100", simulation.RegenerateLand(Camp));
        Assert.Equal(-95, legitimacy[pole], 9);

        // Déjà en dette, mais dans la limite : permis.
        legitimacy.Add(pole, 5);
        Assert.Null(simulation.RegenerateLand(Camp));
        Assert.Equal(-100, legitimacy[pole], 9);
        Assert.Contains(legitimacy.Ledger.Spendings, s => s.Kind == LegitimacySpendingKind.LandRegeneration && s.Subject == Camp);

        // Une seule à la fois par terre.
        legitimacy.Add(pole, 200);
        Assert.Contains("déjà en cours", simulation.RegenerateLand(Camp));
        Assert.Equal(100, legitimacy[pole], 9);
    }

    [Fact]
    public void Un_voisin_profite_de_la_partie_partagee_et_ne_peut_pas_en_lancer_une_autre()
    {
        var simulation = Start();
        var world = simulation.World;
        var farm = world.LandCellsOf(world.Structures["ferme"]);
        var flax = world.LandCellsOf(world.Structures["champ-de-lin"]);
        Assert.NotEmpty(farm.Intersect(flax));
        WearOut(simulation, "ferme", 0.7);
        var before = world.LandStateOf(world.Structures["champ-de-lin"]);
        Assert.True(before < 1);

        Assert.Null(simulation.RegenerateLand("ferme"));
        Assert.Contains("Ferme", simulation.LandRegenerationProblem("champ-de-lin"));
        for (var day = 0; day < 60; day++)
            simulation.AdvanceDay();
        Assert.True(world.LandStateOf(world.Structures["champ-de-lin"]) > before);
        Assert.True(new GameView(simulation).LandOf("champ-de-lin")!.RegenerationEnd is not null);
    }

    [Fact]
    public void Un_batiment_deplace_prend_l_etat_du_nouvel_endroit_et_retrouve_l_ancien_s_il_revient()
    {
        var simulation = Start();
        var world = simulation.World;
        var here = world.BuildingPositions[Camp];
        WearOut(simulation, Camp, 0.6);
        var camp = world.Structures[Camp];

        // Loin de tout carré usé : la terre est neuve là-bas, mais l'ancienne garde sa mémoire.
        world.SetBuildingPosition(Camp, new Demos.Domain.Map.Point2D(here.X + 300, here.Y));
        Assert.Equal(1, world.LandStateOf(camp), 9);
        simulation.AdvanceDay();
        world.SetBuildingPosition(Camp, here);
        Assert.Equal(0.6 + Balance.Current.LandYearlyRest / 365, world.LandStateOf(camp), 6);
    }

    [Fact]
    public void La_carte_lit_les_carres_uses_meme_sans_batiment_et_ceux_en_regeneration()
    {
        var simulation = Start();
        var world = simulation.World;
        var view = new GameView(simulation);
        Assert.Empty(view.AlteredLands());

        WearOut(simulation, Camp, 0.7);
        var cells = world.LandCellsOf(world.Structures[Camp]);
        var altered = view.AlteredLands();
        Assert.Equal(cells.Count, altered.Count);
        Assert.All(altered, l => Assert.Equal(("foret", 0.7, false), (l.Kind, Math.Round(l.State, 6), l.Regenerating)));
        // Des carrés de 1 km (10 unités), à leur place sur la carte.
        Assert.All(altered, l => Assert.Equal(10, l.Side, 9));
        Assert.Contains(altered, l => l.Corner.X == cells[0].X * 10 && l.Corner.Y == cells[0].Y * 10);

        // Le camp s'en va : sa forêt reste usée sur la carte.
        world.SetBuildingPosition(Camp, new(0, 0));
        Assert.Equal(cells.Count, view.AlteredLands().Count);

        world.Land.Regenerate(Camp, "Camp", cells);
        Assert.Equal(1, view.LandRegenerationCount);
        Assert.All(view.AlteredLands(), l => Assert.True(l.Regenerating));
    }

    [Fact]
    public void Un_batiment_sans_terre_ne_se_regenere_pas()
    {
        var simulation = Start();
        Assert.Contains("ni forêt ni terre fertile", simulation.RegenerateLand("carriere"));
        Assert.Contains("ni forêt ni terre fertile", simulation.RegenerateLand("inconnu"));
        Assert.Equal(1, simulation.World.LandStateOf(simulation.World.Structures["carriere"]));
    }

    /// <summary>Use la terre d'un bâtiment jusqu'à cet état, sans faire avancer la partie.</summary>
    private static void WearOut(Simulation simulation, string buildingId, double state)
    {
        var world = simulation.World;
        var land = new Demos.Domain.Map.ExploitedLand(buildingId, world.LandCellsOf(world.Structures[buildingId]),
            (1 - state) / Balance.Current.LandYearlyWear);
        for (var day = 0; day < 365; day++)
            world.Land.RunDaily([land]);
    }
}
