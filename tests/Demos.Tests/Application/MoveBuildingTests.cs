using Demos.Application;
using Demos.Domain.Economy;
using Demos.Domain.Map;

namespace Demos.Tests.Application;

/// <summary>
/// Déplacer un bâtiment d'extraction (décidé le 29 novembre 2026) : un bâtiment public posé sur la carte change de place
/// dans sa commune, pour 25 % des matériaux de sa construction et 10 jours d'arrêt sans production, salaires payés.
/// </summary>
public class MoveBuildingTests
{
    [Fact]
    public void Un_batiment_deplace_s_arrete_le_temps_du_demenagement_puis_reprend()
    {
        var simulation = PrototypeScenario.Create(GameData.Content());
        var world = simulation.World;
        var forest = world.BuildingPositions["camp-forestier"];
        simulation.AdvanceDay();
        Assert.True(world.Produced.GetValueOrDefault("camp-forestier") > 0);

        // Un peu plus loin dans le Bois des Chênes, plein (300 emplois sur 310) : sa propre place ne compte pas.
        var target = NearbySite(simulation, "camp-forestier");
        var outcome = simulation.MoveBuilding("camp-forestier", target);

        Assert.True(outcome.Started, outcome.Problem);
        Assert.Equal(target, world.BuildingPositions["camp-forestier"]);
        Assert.Equal(Balance.Current.MoveDays + outcome.Plan!.TravelDays, world.Moves["camp-forestier"]);

        for (var day = 0; day < Balance.Current.MoveDays; day++)
        {
            simulation.AdvanceDay();
            Assert.Equal(0, world.Produced.GetValueOrDefault("camp-forestier"));
        }
        Assert.False(world.IsMoving("camp-forestier"));
        simulation.AdvanceDay();
        Assert.True(world.Produced.GetValueOrDefault("camp-forestier") > 0);
    }

    [Fact]
    public void Le_transfert_coute_un_quart_des_materiaux_de_sa_construction_a_sa_taille()
    {
        var simulation = PrototypeScenario.Create(GameData.Content());
        var world = simulation.World;
        // Un bâtiment public qui se déplace et dont la construction demande des matériaux.
        var building = world.Structures.Values.First(s => simulation.MoveProblem(s.Id) is null
            && world.BuildingTypes[s.TypeId!].ConstructionMaterials(1).Count > 0);
        var type = world.BuildingTypes[building.TypeId!];

        var plan = simulation.PlanMove(building.Id)!;

        var expected = type.ConstructionMaterials((double)building.Jobs / type.Jobs)
            .Sum(m => Math.Round(m.Quantity * Balance.Current.MoveMaterialShare));
        Assert.Equal(expected, plan.Parts.Sum(p => p.Quantity));
        Assert.True(expected > 0);
    }

    [Fact]
    public void Le_nouvel_emplacement_suit_les_regles_de_la_construction()
    {
        var simulation = PrototypeScenario.Create(GameData.Content());
        var world = simulation.World;
        var capital = world.CommunePositions[PrototypeScenario.FirstCommuneId];

        // Loin de toute zone qui convient (100 km) : refusé, rien n'est payé ni déplacé.
        var before = world.BuildingPositions["camp-forestier"];
        var refused = simulation.MoveBuilding("camp-forestier", new Point2D(capital.X + 1000, capital.Y));
        Assert.False(refused.Started);
        Assert.NotNull(refused.Problem);
        Assert.Equal(before, world.BuildingPositions["camp-forestier"]);
        Assert.False(world.IsMoving("camp-forestier"));
    }

    [Fact]
    public void Seuls_les_batiments_d_extraction_publics_poses_sur_la_carte_se_deplacent()
    {
        var simulation = PrototypeScenario.Create(GameData.Content());
        var world = simulation.World;

        // Un bâtiment qui n'est pas posé sur la carte (pas d'extraction).
        var housing = world.Structures.Values.First(s => s.TypeId == "logements");
        Assert.Contains("extraction", simulation.MoveProblem(housing.Id));

        // La carrière du départ préréglé est une SCOP : ses coopérateurs la gèrent (la mine de charbon est à l'État depuis le 30 novembre 2026).
        Assert.Equal(Demos.Domain.Politics.Ownership.Cooperative, world.Structures["carriere"].Ownership);
        Assert.Contains("publics", simulation.MoveProblem("carriere"));

        // Un déménagement à la fois.
        Assert.True(simulation.MoveBuilding("camp-forestier", NearbySite(simulation, "camp-forestier")).Started);
        Assert.Contains("déménage déjà", simulation.MoveProblem("camp-forestier"));
    }

    /// <summary>Un emplacement permis à moins de 2 km de la place actuelle du bâtiment (le plus proche trouvé).</summary>
    private static Point2D NearbySite(Simulation simulation, string buildingId)
    {
        var here = simulation.World.BuildingPositions[buildingId];
        for (var distance = 2.0; distance <= 20; distance += 2)
            for (var angle = 0; angle < 16; angle++)
            {
                var candidate = new Point2D(here.X + distance * Math.Cos(angle * Math.PI / 8), here.Y + distance * Math.Sin(angle * Math.PI / 8));
                if (simulation.MoveSiteProblem(buildingId, candidate) is null)
                    return candidate;
            }
        throw new InvalidOperationException("aucun emplacement permis près du bâtiment");
    }
}
