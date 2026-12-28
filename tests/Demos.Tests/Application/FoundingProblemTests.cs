using Demos.Application;
using Demos.Domain.Economy;
using Demos.Domain.Politics;
using Demos.Domain.Population;

namespace Demos.Tests.Application;

/// <summary>
/// Fonder une commune (décidé le 28 décembre 2026) : l'État paie, des communes peuvent s'associer (argent, matériaux,
/// habitants), et ce qui empêche de fonder se dit avant l'essai. Avant, avec assez de légitimité, la deuxième fondation de
/// l'année était refusée par le poste Investissements sans que la page l'annonce.
/// </summary>
[Collection(GlobalBalanceCollection.Name)]
public class FoundingProblemTests
{
    private const string Capital = PrototypeScenario.FirstCommuneId;
    private const string Materials = "materiaux-de-construction";
    private static readonly Orientation Liberal = new(IdeologicalAxis.Property, Pole.B);
    private static readonly FoundingPartner GivesMaterials = new(Capital, Materials: 600);

    private static Simulation Sandbox()
    {
        var simulation = PrototypeScenario.Create(GameData.Content());
        simulation.World.Legitimacy.Add(Simulation.FoundingPole, 200);
        simulation.World.Treasury.Deposit(200_000);
        simulation.World.ConstructionReserveOf(Capital).Add(Materials, 2_000);
        return simulation;
    }

    private static double Investment(Simulation simulation) => simulation.World.EnvelopeOf(BudgetItem.Investment).Balance;

    [Fact]
    public void Avec_assez_de_legitimite_la_deuxieme_fondation_de_l_annee_dit_que_le_poste_Investissements_manque()
    {
        var simulation = Sandbox();
        Assert.Null(simulation.FoundingProblem([GivesMaterials]));
        Assert.NotNull(simulation.TryFoundCommune("Deuxième", Liberal, [GivesMaterials]));

        // 50 000 − 27 000 : il reste 23 000 pour une dotation de 27 000, alors que la légitimité suffit.
        Assert.True(simulation.World.Legitimacy[Simulation.FoundingPole] > simulation.FoundingLegitimacyCost);
        Assert.Contains("poste Investissements", simulation.FoundingProblem([GivesMaterials]));
        var legitimacy = simulation.World.Legitimacy[Simulation.FoundingPole];
        Assert.Null(simulation.TryFoundCommune("Troisième", Liberal, [GivesMaterials]));
        Assert.Equal(legitimacy, simulation.World.Legitimacy[Simulation.FoundingPole]);
    }

    [Fact]
    public void L_argent_d_une_commune_associee_permet_la_deuxieme_fondation_de_l_annee()
    {
        var simulation = Sandbox();
        Assert.NotNull(simulation.TryFoundCommune("Deuxième", Liberal, [GivesMaterials]));
        var fund = simulation.World.CommuneFundOf(Capital);
        fund.Deposit(20_000 - fund.Balance);

        var third = simulation.TryFoundCommune("Troisième", Liberal, [GivesMaterials with { Money = 4_000 }]);

        // La commune neuve reçoit toute sa dotation : 23 000 de l'État et 4 000 de la commune associée.
        Assert.NotNull(third);
        Assert.Equal(16_000, fund.Balance, precision: 6);
        Assert.Equal(27_000, simulation.World.CommuneFundOf(third.Id).Balance, precision: 6);
        Assert.Equal(0, Investment(simulation), precision: 6);
    }

    [Fact]
    public void Un_poste_Investissements_augmente_par_le_vote_du_budget_permet_la_deuxieme_fondation_de_l_annee()
    {
        var simulation = Sandbox();
        simulation.World.Legitimacy.Add(BudgetItems.PoleOf(BudgetItem.Investment), 200);
        Assert.NotNull(simulation.TryFoundCommune("Deuxième", Liberal, [GivesMaterials]));

        simulation.SetBudgetDraft(BudgetItem.Investment, 60_000);
        Assert.Equal(BudgetVoteOutcome.Voted, simulation.TryVoteBudget());
        for (var day = 0; day < 32; day++)
            simulation.AdvanceDay();

        Assert.NotNull(simulation.TryFoundCommune("Troisième", Liberal, [GivesMaterials]));
    }

    [Fact]
    public void L_Etat_fonde_seul_en_achetant_les_materiaux_dans_une_commune_qui_echange()
    {
        var simulation = Sandbox();
        var market = simulation.World.MarketOf(Capital);
        Assert.True(simulation.World.HasLogisticsBuilding(Capital));
        Assert.Contains("manque 600 matériaux", simulation.FoundingProblem());
        market.Offer(Materials, 700, Market.CommuneSellerId(Capital));
        var reserve = simulation.World.ConstructionReserveOf(Capital).QuantityOf(Materials);
        var works = simulation.World.EnvelopeOf(BudgetItem.Construction).Balance;

        Assert.NotNull(simulation.TryFoundCommune("Deuxième", Liberal));

        // La réserve de la commune, qui n'est pas associée, ne bouge pas ; le poste Chantiers paie.
        Assert.Equal(reserve, simulation.World.ConstructionReserveOf(Capital).QuantityOf(Materials), precision: 6);
        Assert.Equal(100, market.QuantityOf(Materials), precision: 6);
        Assert.Equal(works - market.CostOf(Materials, 600), simulation.World.EnvelopeOf(BudgetItem.Construction).Balance, precision: 3);
    }

    [Fact]
    public void Les_habitants_promis_arrivent_quand_le_camp_est_fini_et_sont_du_pole_de_la_charte()
    {
        var simulation = Sandbox();
        for (var day = 0; day < 5; day++)
            simulation.AdvanceDay();
        var charter = Orientation.All.MaxBy(p => simulation.FoundingLimitsOf(Capital, p).Settlers);
        var volunteers = simulation.FoundingLimitsOf(Capital, charter).Settlers;
        Assert.InRange(volunteers, 1, simulation.FoundingMaxSettlers);
        IReadOnlyList<SettlerArrival>? arrivals = null;
        simulation.SettlersArrived += (_, arrived) => arrivals = arrived;

        var commune = simulation.TryFoundCommune("Deuxième", charter, [GivesMaterials with { Settlers = volunteers }])!;
        var days = simulation.World.BuildingTypes[Simulation.BaseCampTypeId].Construction!.Days;
        for (var day = 0; day < days - 1; day++)
            simulation.AdvanceDay();
        Assert.Null(arrivals);
        var population = simulation.World.Classes.Sum(c => c.Population);
        simulation.AdvanceDay();

        var arrival = Assert.Single(arrivals!);
        Assert.InRange(arrival.Arrived, 1, volunteers);
        Assert.Equal(arrival.Arrived, simulation.World.Residents(commune.Id), precision: 3);
        Assert.All(simulation.World.Classes.Where(c => c.MembersLivingIn(commune.Id) > 0),
            c => Assert.Equal(charter.Pole, c.Ideology[charter.Axis]));
        Assert.Equal(population, simulation.World.Classes.Sum(c => c.Population));
        Assert.Empty(simulation.World.PledgedSettlers);
    }

    [Fact]
    public void Les_apports_trop_grands_sont_refuses_sans_rien_depenser()
    {
        var simulation = Sandbox();
        var fund = simulation.World.CommuneFundOf(Capital);
        fund.Deposit(10_000 - fund.Balance);
        var treasury = simulation.World.Treasury.Balance;

        Assert.Contains("au plus", simulation.FoundingProblem([GivesMaterials with { Money = 2_501 }]));
        Assert.Contains("réserve de chantier", simulation.FoundingProblem([new FoundingPartner(Capital, Materials: 10_000)]));
        Assert.Contains("n'accueille que", simulation.FoundingProblem([GivesMaterials with { Settlers = simulation.FoundingMaxSettlers + 1 }]));
        Assert.Contains("qu'une fois", simulation.FoundingProblem([GivesMaterials, GivesMaterials]));
        Assert.Null(simulation.TryFoundCommune("Deuxième", Liberal, [GivesMaterials with { Money = 2_501 }]));
        Assert.Equal(10_000, fund.Balance);
        Assert.Equal(treasury, simulation.World.Treasury.Balance);
    }

    [Fact]
    public void Sans_loi_ou_sans_legitimite_la_raison_est_dite()
    {
        Assert.Contains("loi d'extension", PrototypeScenario.Create(GameData.Content(), StartingLaws.None).FoundingProblem());
        Assert.Contains("légitimité PO", PrototypeScenario.Create(GameData.Content()).FoundingProblem());
    }
}
